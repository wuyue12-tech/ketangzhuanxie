using System.Collections.Concurrent;
using SherpaOnnx;

namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Local, offline streaming ASR through the official org.k2fsa.sherpa.onnx NuGet
/// package. It receives PCM from an <see cref="IAudioSource"/>, feeds a streaming
/// transducer model, and emits the same partial/final events as the mock adapter.
/// </summary>
public sealed class SherpaOnnxAsrAdapter : IAsrAdapter
{
    private readonly SherpaOnnxAsrOptions _options;
    private readonly ConcurrentQueue<byte[]> _pending = new();
    private readonly object _gate = new();
    private OnlineRecognizer? _recognizer;
    private OnlineStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _worker;
    private string _lastPartial = string.Empty;
    private long _sequence;
    private bool _running;
    private bool _disposed;

    public SherpaOnnxAsrAdapter(SherpaOnnxAsrOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrWhiteSpace(options.ModelDirectory))
        {
            throw new ArgumentException("Model directory is required.", nameof(options));
        }

        if (options.AudioSource is null)
        {
            throw new ArgumentNullException(nameof(options.AudioSource));
        }

        Metadata = BuildMetadata(options);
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

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            if (_running)
            {
                return;
            }

            if (_options.AudioSource.Format.BitsPerSample != 16)
            {
                throw new NotSupportedException(
                    $"sherpa-onnx adapter currently requires 16-bit PCM input, got {_options.AudioSource.Format.BitsPerSample}-bit.");
            }

            while (_pending.TryDequeue(out _))
            {
            }

            BuildRecognizer();
            _cts = new CancellationTokenSource();
            _options.AudioSource.DataAvailable += OnAudioData;
            _options.AudioSource.Start();
            _worker = Task.Run(() => DecodeLoop(_cts.Token), _cts.Token);
            _running = true;
        }
    }

    public void Stop()
    {
        CancellationTokenSource? cts;
        Task? worker;
        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            cts = _cts;
            worker = _worker;
        }

        cts?.Cancel();
        _options.AudioSource.DataAvailable -= OnAudioData;
        try
        {
            _options.AudioSource.Stop();
        }
        catch (Exception)
        {
            // Audio devices can throw during shutdown; the adapter still releases resources below.
        }

        try
        {
            worker?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
        }

        lock (_gate)
        {
            _stream?.Dispose();
            _stream = null;
            _recognizer?.Dispose();
            _recognizer = null;
            _cts?.Dispose();
            _cts = null;
            _worker = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private void BuildRecognizer()
    {
        var config = new OnlineRecognizerConfig
        {
            FeatConfig =
            {
                SampleRate = _options.SampleRate,
                FeatureDim = _options.FeatureDim,
            },
            ModelConfig =
            {
                Transducer =
                {
                    Encoder = Path.Combine(_options.ModelDirectory, _options.EncoderFile),
                    Decoder = Path.Combine(_options.ModelDirectory, _options.DecoderFile),
                    Joiner = Path.Combine(_options.ModelDirectory, _options.JoinerFile),
                },
                Tokens = Path.Combine(_options.ModelDirectory, _options.TokensFile),
                NumThreads = _options.NumThreads,
                Provider = _options.Provider,
                Debug = 0,
            },
            EnableEndpoint = _options.EnableEndpoint ? 1 : 0,
            Rule1MinTrailingSilence = _options.Rule1MinTrailingSilence,
            Rule2MinTrailingSilence = _options.Rule2MinTrailingSilence,
            Rule3MinUtteranceLength = _options.Rule3MinUtteranceLength,
        };

        _recognizer = new OnlineRecognizer(config);
        _stream = _recognizer.CreateStream();
    }

    private void OnAudioData(object? sender, AudioDataEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _pending.Enqueue(e.Samples.ToArray());
    }

    private async Task DecodeLoop(CancellationToken cancellationToken)
    {
        var recognizer = _recognizer!;
        var stream = _stream!;
        var sampleRate = _options.AudioSource.Format.SampleRate;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                while (_pending.TryDequeue(out var chunk))
                {
                    var samples = ToFloatMono(chunk);
                    if (samples.Length > 0)
                    {
                        stream.AcceptWaveform(sampleRate, samples);
                    }
                }

                if (recognizer.IsReady(stream))
                {
                    recognizer.Decode(stream);
                }

                var text = recognizer.GetResult(stream)?.Text ?? string.Empty;
                if (!string.Equals(text, _lastPartial, StringComparison.Ordinal))
                {
                    _lastPartial = text;
                    if (!string.IsNullOrEmpty(text))
                    {
                        Emit(text, TranscriptStability.Partial);
                    }
                }

                if (_options.EnableEndpoint && recognizer.IsEndpoint(stream))
                {
                    if (!string.IsNullOrEmpty(text))
                    {
                        Emit(text, TranscriptStability.Final);
                    }

                    recognizer.Reset(stream);
                    _lastPartial = string.Empty;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private float[] ToFloatMono(ReadOnlySpan<byte> bytes)
    {
        var format = _options.AudioSource.Format;
        var bytesPerSample = format.BitsPerSample / 8;
        var channels = Math.Max(1, format.Channels);
        var frameBytes = bytesPerSample * channels;
        var frameCount = bytes.Length / frameBytes;
        var mono = new float[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                var offset = (frame * frameBytes) + (channel * bytesPerSample);
                var value = (short)(bytes[offset] | (bytes[offset + 1] << 8));
                sum += value / 32768f;
            }

            mono[frame] = sum / channels;
        }

        return mono;
    }

    private void Emit(string text, TranscriptStability stability)
    {
        var transcript = new AsrTranscript(
            text,
            stability,
            Interlocked.Increment(ref _sequence),
            DateTimeOffset.UtcNow);

        var args = new AsrTranscriptEventArgs(transcript);
        if (stability == TranscriptStability.Final)
        {
            FinalTranscript?.Invoke(this, args);
        }
        else
        {
            PartialTranscript?.Invoke(this, args);
        }
    }

    private static AsrAdapterMetadata BuildMetadata(SherpaOnnxAsrOptions options)
    {
        var runtimeVersion = typeof(OnlineRecognizer).Assembly.GetName().Version?.ToString() ?? "unknown";
        var directoryName = Path.GetFileName(Path.TrimEndingDirectorySeparator(options.ModelDirectory));
        var modelName = options.ModelName ?? directoryName ?? "local-model";

        return new AsrAdapterMetadata(
            Provider: "sherpa-onnx",
            ModelName: modelName,
            ModelVersion: options.ModelVersion,
            ModelLicense: options.ModelLicense ?? "未提供（请核对模型目录内的 LICENSE）",
            ModelLicenseUri: options.ModelLicenseUri,
            ModelSource: options.ModelSource,
            ModelPath: options.ModelDirectory,
            RuntimeName: "sherpa-onnx",
            RuntimeVersion: runtimeVersion);
    }
}
