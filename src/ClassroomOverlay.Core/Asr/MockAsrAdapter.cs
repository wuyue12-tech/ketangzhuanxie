namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Deterministic, scripted ASR adapter used before any real recognizer is wired
/// in. It emits partial steps followed by a final for each utterance, in script
/// order. With a zero delay it emits synchronously so tests can assert ordering
/// without timers.
/// </summary>
public sealed class MockAsrAdapter : IAsrAdapter
{
    private readonly MockAsrScript _script;
    private readonly TimeSpan _interEventDelay;
    private long _sequence;
    private CancellationTokenSource? _cts;
    private Task? _worker;
    private bool _disposed;

    public MockAsrAdapter(MockAsrScript script, TimeSpan? interEventDelay = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (script.Loop && (interEventDelay ?? TimeSpan.Zero) <= TimeSpan.Zero)
        {
            throw new ArgumentException(
                "A looping script requires a positive inter-event delay to avoid a busy infinite loop.",
                nameof(interEventDelay));
        }

        _script = script;
        _interEventDelay = interEventDelay ?? TimeSpan.Zero;
        Metadata = new AsrAdapterMetadata(
            Provider: "Mock",
            ModelName: "Deterministic script",
            ModelVersion: "1.0",
            ModelLicense: "Proprietary test fixture (no model files required)",
            RuntimeName: ".NET",
            RuntimeVersion: Environment.Version.ToString());
    }

    public AsrAdapterMetadata Metadata { get; }

    public bool IsRunning { get; private set; }

    public event EventHandler<AsrTranscriptEventArgs>? PartialTranscript;

    public event EventHandler<AsrTranscriptEventArgs>? FinalTranscript;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        _cts = new CancellationTokenSource();

        if (_interEventDelay <= TimeSpan.Zero)
        {
            try
            {
                EmitScript(_cts.Token);
            }
            finally
            {
                IsRunning = false;
            }

            return;
        }

        _worker = Task.Run(
            () =>
            {
                try
                {
                    EmitScript(_cts.Token);
                }
                finally
                {
                    IsRunning = false;
                }
            },
            _cts.Token);
    }

    public void Stop()
    {
        _cts?.Cancel();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        _cts?.Dispose();
    }

    private void EmitScript(CancellationToken cancellationToken)
    {
        do
        {
            foreach (var utterance in _script.Utterances)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                foreach (var partial in utterance.PartialSteps)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    Emit(partial, TranscriptStability.Partial);
                    if (!Delay(cancellationToken))
                    {
                        return;
                    }
                }

                Emit(utterance.Final, TranscriptStability.Final);
                if (!Delay(cancellationToken))
                {
                    return;
                }
            }
        }
        while (_script.Loop);
    }

    private bool Delay(CancellationToken cancellationToken)
    {
        if (_interEventDelay <= TimeSpan.Zero)
        {
            return true;
        }

        try
        {
            Task.Delay(_interEventDelay, cancellationToken).Wait(cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private void Emit(string text, TranscriptStability stability)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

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
}
