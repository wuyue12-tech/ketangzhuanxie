using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Volcengine bidirectional streaming ASR 2.0 adapter using API-key authentication.
/// </summary>
public sealed class VolcengineAsrAdapter : IAsrAdapter, IAsrStatusSource
{
    private readonly VolcengineAsrOptions _options;
    private readonly object _gate = new();
    private readonly VolcengineResultMapper _resultMapper = new();
    private CancellationTokenSource? _cts;
    private Channel<byte[]>? _audio;
    private Task? _worker;
    private bool _running;
    private bool _disposed;
    private long _transcriptSequence;

    public VolcengineAsrAdapter(VolcengineAsrOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(options.AudioSource);
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out _))
        {
            throw new ArgumentException("火山引擎 WebSocket 地址无效。", nameof(options));
        }

        Metadata = new AsrAdapterMetadata(
            Provider: "火山引擎",
            ModelName: "豆包流式语音识别模型2.0",
            ModelVersion: "2.0",
            ModelSource: options.Endpoint,
            RuntimeName: ".NET ClientWebSocket");
    }

    public AsrAdapterMetadata Metadata { get; }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running;
            }
        }
    }

    public event EventHandler<AsrTranscriptEventArgs>? PartialTranscript;

    public event EventHandler<AsrTranscriptEventArgs>? FinalTranscript;

    public event EventHandler<AsrStatusEventArgs>? StatusChanged;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            if (_running)
            {
                return;
            }

            var apiKey = _options.ApiKeyProvider?.Invoke() ?? _options.ApiKey;
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("尚未配置火山引擎 API Key，请点击软件中的“API 设置”。");
            }

            ValidateAudioFormat(_options.AudioSource.Format);
            _resultMapper.Reset();
            _audio = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
            });
            _cts = new CancellationTokenSource();
            _running = true;
            _options.AudioSource.DataAvailable += OnAudioData;
            _worker = Task.Run(() => RunAsync(apiKey, _audio.Reader, _cts.Token));
        }

        PublishStatus(AsrConnectionState.Connecting, "正在连接火山引擎");
    }

    public void Stop()
    {
        Task? worker;
        CancellationTokenSource? cts;
        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            _options.AudioSource.DataAvailable -= OnAudioData;
            _audio?.Writer.TryComplete();
            worker = _worker;
            cts = _cts;
        }

        TryStopAudio();
        try
        {
            if (worker?.Wait(TimeSpan.FromSeconds(3)) == false)
            {
                cts?.Cancel();
                worker.Wait(TimeSpan.FromSeconds(1));
            }
        }
        catch (Exception)
        {
        }

        CleanupRun();
        PublishStatus(AsrConnectionState.Stopped, "已停止");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
        _options.AudioSource.Dispose();
    }

    private async Task RunAsync(
        string apiKey,
        ChannelReader<byte[]> audio,
        CancellationToken cancellationToken)
    {
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("X-Api-Key", apiKey);
        socket.Options.SetRequestHeader("X-Api-Resource-Id", _options.ResourceId);
        socket.Options.SetRequestHeader("X-Api-Request-Id", Guid.NewGuid().ToString());
        socket.Options.SetRequestHeader("X-Api-Sequence", "-1");

        try
        {
            await socket.ConnectAsync(new Uri(_options.Endpoint), cancellationToken).ConfigureAwait(false);
            var initialJson = JsonSerializer.Serialize(new
            {
                user = new { uid = "classroom-overlay" },
                audio = new { format = "pcm", codec = "raw", rate = 16000, bits = 16, channel = 1 },
                request = new
                {
                    model_name = "bigmodel",
                    enable_nonstream = _options.EnableNonStream,
                    enable_itn = _options.EnableItn,
                    enable_punc = _options.EnablePunctuation,
                    enable_ddc = _options.EnableDdc,
                    show_utterances = true,
                    result_type = "full",
                    end_window_size = _options.EndWindowSize,
                    force_to_speech_time = _options.ForceToSpeechTime,
                },
            });
            await SendAsync(socket, VolcengineAsrProtocol.CreateFullClientRequest(initialJson), cancellationToken)
                .ConfigureAwait(false);

            using (var initTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                initTimeout.CancelAfter(TimeSpan.FromSeconds(10));
                var initialFrame = await ReceiveAsync(socket, initTimeout.Token).ConfigureAwait(false);
                HandleFrame(initialFrame);
            }

            _options.AudioSource.Start();
            PublishStatus(AsrConnectionState.Listening, "识别中");

            using var runCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var sendTask = SendAudioLoopAsync(socket, audio, runCts.Token);
            var receiveTask = ReceiveLoopAsync(socket, runCts.Token);
            await sendTask.ConfigureAwait(false);

            var receiveFinished = await Task.WhenAny(receiveTask, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken))
                .ConfigureAwait(false);
            if (receiveFinished != receiveTask)
            {
                runCts.Cancel();
            }

            try
            {
                await receiveTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "stop", CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _running = false;
            }

            _options.AudioSource.DataAvailable -= OnAudioData;
            TryStopAudio();
            CleanupRun();
            PublishStatus(AsrConnectionState.Error, ToUserMessage(ex));
        }
    }

    private async Task SendAudioLoopAsync(
        ClientWebSocket socket,
        ChannelReader<byte[]> audio,
        CancellationToken cancellationToken)
    {
        var sequence = 2;
        await foreach (var chunk in audio.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            await SendAsync(
                socket,
                VolcengineAsrProtocol.CreateAudioRequest(chunk, sequence++, isLast: false),
                cancellationToken).ConfigureAwait(false);
        }

        await SendAsync(
            socket,
            VolcengineAsrProtocol.CreateAudioRequest([], sequence, isLast: true),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            var frame = await ReceiveAsync(socket, cancellationToken).ConfigureAwait(false);
            HandleFrame(frame);
            if (frame.IsLastPackage)
            {
                return;
            }
        }
    }

    private void HandleFrame(VolcengineServerFrame frame)
    {
        if (frame.ErrorCode is not null)
        {
            throw new InvalidOperationException($"火山引擎返回错误 {frame.ErrorCode}：{frame.PayloadJson}");
        }

        if (string.IsNullOrWhiteSpace(frame.PayloadJson))
        {
            return;
        }

        foreach (var mapped in _resultMapper.Map(frame.PayloadJson))
        {
            var transcript = new AsrTranscript(
                mapped.Text,
                mapped.Stability,
                Interlocked.Increment(ref _transcriptSequence),
                DateTimeOffset.UtcNow,
                mapped.SegmentId);
            var args = new AsrTranscriptEventArgs(transcript);
            if (mapped.Stability == TranscriptStability.Final)
            {
                FinalTranscript?.Invoke(this, args);
            }
            else
            {
                PartialTranscript?.Invoke(this, args);
            }
        }
    }

    private void OnAudioData(object? sender, AudioDataEventArgs e)
    {
        _audio?.Writer.TryWrite(e.Samples.ToArray());
    }

    private static async Task SendAsync(
        ClientWebSocket socket,
        byte[] data,
        CancellationToken cancellationToken)
    {
        await socket.SendAsync(data, WebSocketMessageType.Binary, true, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<VolcengineServerFrame> ReceiveAsync(
        ClientWebSocket socket,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(chunk), cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("火山引擎连接已关闭。");
            }

            buffer.Write(chunk, 0, result.Count);
        }
        while (!result.EndOfMessage);

        if (result.MessageType != WebSocketMessageType.Binary)
        {
            throw new InvalidDataException("火山引擎返回了非二进制消息。");
        }

        return VolcengineAsrProtocol.ParseServerFrame(buffer.ToArray());
    }

    private static void ValidateAudioFormat(AudioFormat format)
    {
        if (format != new AudioFormat(16000, 1, 16))
        {
            throw new NotSupportedException(
                $"火山引擎适配器要求 16000 Hz、单声道、16 位 PCM；当前为 {format.SampleRate} Hz/{format.Channels} 声道/{format.BitsPerSample} 位。");
        }
    }

    private void TryStopAudio()
    {
        try
        {
            _options.AudioSource.Stop();
        }
        catch (Exception)
        {
        }
    }

    private void CleanupRun()
    {
        lock (_gate)
        {
            _cts?.Dispose();
            _cts = null;
            _audio = null;
            _worker = null;
        }
    }

    private void PublishStatus(AsrConnectionState state, string message)
    {
        StatusChanged?.Invoke(this, new AsrStatusEventArgs(state, message));
    }

    private static string ToUserMessage(Exception exception)
    {
        return exception switch
        {
            WebSocketException => "无法连接火山引擎，请检查网络、API Key 和服务是否已开通。",
            OperationCanceledException => "连接火山引擎超时，请检查网络后重试。",
            _ => exception.Message,
        };
    }
}
