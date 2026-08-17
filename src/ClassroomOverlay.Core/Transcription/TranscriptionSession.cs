using ClassroomOverlay.Core.Asr;
using ClassroomOverlay.Core.Text;

namespace ClassroomOverlay.Core.Transcription;

/// <summary>
/// Holds the two visual states the overlay needs: committed stable text and the
/// not-yet-stable pending tail. It applies the deterministic cleaner only to final
/// segments, keeps the un-cleaned original alongside the cleaned text, and records
/// every cleaning operation.
/// </summary>
public sealed class TranscriptionSession : IDisposable
{
    private readonly IAsrAdapter _adapter;
    private readonly TextCleaner _cleaner;
    private readonly List<string> _stableCleaned = [];
    private readonly List<string> _stableOriginal = [];
    private readonly List<CleanerResult> _cleanRecords = [];
    private bool _disposed;

    public TranscriptionSession(IAsrAdapter adapter, TextCleaner? cleaner = null)
    {
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _cleaner = cleaner ?? new TextCleaner();
        _adapter.PartialTranscript += OnPartial;
        _adapter.FinalTranscript += OnFinal;
    }

    public bool IsRunning => _adapter.IsRunning;

    public AsrAdapterMetadata Metadata => _adapter.Metadata;

    public string PendingText { get; private set; } = string.Empty;

    public string StableText => string.Concat(_stableCleaned);

    public string StableOriginalText => string.Concat(_stableOriginal);

    public IReadOnlyList<CleanerResult> CleanRecords => _cleanRecords;

    public event EventHandler? StableTextChanged;

    public event EventHandler? PendingTextChanged;

    public event EventHandler? CleanRecordAdded;

    public void Start()
    {
        ThrowIfDisposed();
        _adapter.Start();
    }

    public void Stop()
    {
        ThrowIfDisposed();
        _adapter.Stop();
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _stableCleaned.Clear();
        _stableOriginal.Clear();
        _cleanRecords.Clear();
        PendingText = string.Empty;
        StableTextChanged?.Invoke(this, EventArgs.Empty);
        PendingTextChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _adapter.PartialTranscript -= OnPartial;
        _adapter.FinalTranscript -= OnFinal;
        _adapter.Dispose();
    }

    private void OnPartial(object? sender, AsrTranscriptEventArgs e)
    {
        if (e.Transcript.Stability != TranscriptStability.Partial)
        {
            return;
        }

        PendingText = e.Transcript.Text;
        PendingTextChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnFinal(object? sender, AsrTranscriptEventArgs e)
    {
        if (e.Transcript.Stability != TranscriptStability.Final)
        {
            return;
        }

        var original = e.Transcript.Text;
        var result = _cleaner.Clean(original);
        _cleanRecords.Add(result);
        _stableCleaned.Add(result.Cleaned);
        _stableOriginal.Add(original);
        PendingText = string.Empty;

        CleanRecordAdded?.Invoke(this, EventArgs.Empty);
        StableTextChanged?.Invoke(this, EventArgs.Empty);
        PendingTextChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
