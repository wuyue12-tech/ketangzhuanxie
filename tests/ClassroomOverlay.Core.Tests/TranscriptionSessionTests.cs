using ClassroomOverlay.Core.Asr;
using ClassroomOverlay.Core.Text;
using ClassroomOverlay.Core.Transcription;

namespace ClassroomOverlay.Core.Tests;

public sealed class TranscriptionSessionTests
{
    [Fact]
    public void Partial_text_goes_to_pending_without_cleaning()
    {
        using var adapter = new RecordingAdapter();
        using var session = new TranscriptionSession(adapter);

        adapter.RaisePartial("嗯，我们先");

        Assert.Equal("嗯，我们先", session.PendingText);
        Assert.Equal(string.Empty, session.StableText);
        Assert.Empty(session.CleanRecords);
    }

    [Fact]
    public void Final_text_is_cleaned_and_appended_to_stable()
    {
        using var adapter = new RecordingAdapter();
        using var session = new TranscriptionSession(adapter);

        adapter.RaiseFinal("嗯，今天我们来学习。");

        Assert.Equal("今天我们来学习。", session.StableText);
        Assert.Equal("嗯，今天我们来学习。", session.StableOriginalText);
        Assert.Equal(string.Empty, session.PendingText);
        Assert.Single(session.CleanRecords);
    }

    [Fact]
    public void Multiple_finals_are_appended_in_order()
    {
        using var adapter = new RecordingAdapter();
        using var session = new TranscriptionSession(adapter);

        adapter.RaiseFinal("首先我们学习");
        adapter.RaiseFinal("其次我们复习");

        Assert.Equal("首先，我们学习。其次，我们复习。", session.StableText);
        Assert.Equal("首先我们学习其次我们复习", session.StableOriginalText);
    }

    [Fact]
    public void Clear_resets_both_states()
    {
        using var adapter = new RecordingAdapter();
        using var session = new TranscriptionSession(adapter);
        adapter.RaiseFinal("我们学习");
        adapter.RaisePartial("还在");

        session.Clear();

        Assert.Equal(string.Empty, session.StableText);
        Assert.Equal(string.Empty, session.PendingText);
        Assert.Empty(session.CleanRecords);
    }

    private sealed class RecordingAdapter : IAsrAdapter
    {
        public AsrAdapterMetadata Metadata { get; } =
            new("Recording", "In-memory", ModelLicense: "test");

        public bool IsRunning => false;

        public event EventHandler<AsrTranscriptEventArgs>? PartialTranscript;

        public event EventHandler<AsrTranscriptEventArgs>? FinalTranscript;

        public void RaisePartial(string text)
        {
            PartialTranscript?.Invoke(this, new AsrTranscriptEventArgs(
                new AsrTranscript(text, TranscriptStability.Partial, 1, DateTimeOffset.UtcNow)));
        }

        public void RaiseFinal(string text)
        {
            FinalTranscript?.Invoke(this, new AsrTranscriptEventArgs(
                new AsrTranscript(text, TranscriptStability.Final, 1, DateTimeOffset.UtcNow)));
        }

        public void Start()
        {
        }

        public void Stop()
        {
        }

        public void Dispose()
        {
        }
    }
}
