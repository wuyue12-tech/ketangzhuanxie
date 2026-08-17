using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.Core.Tests;

public sealed class MockAsrAdapterTests
{
    [Fact]
    public void Emits_partial_then_final_in_script_order()
    {
        var script = new MockAsrScript(
        [
            new MockAsrUtterance("甲", "甲1", "甲12"),
            new MockAsrUtterance("乙", "乙1"),
        ]);

        using var adapter = new MockAsrAdapter(script);
        var events = new List<(string Text, TranscriptStability Stability)>();
        adapter.PartialTranscript += (_, e) => events.Add((e.Transcript.Text, e.Transcript.Stability));
        adapter.FinalTranscript += (_, e) => events.Add((e.Transcript.Text, e.Transcript.Stability));

        adapter.Start();

        Assert.Equal(
            new[]
            {
                ("甲1", TranscriptStability.Partial),
                ("甲12", TranscriptStability.Partial),
                ("甲", TranscriptStability.Final),
                ("乙1", TranscriptStability.Partial),
                ("乙", TranscriptStability.Final),
            },
            events);
    }

    [Fact]
    public void Sequence_is_strictly_increasing()
    {
        var script = MockAsrScript.FromFinals("一", "二", "三");
        using var adapter = new MockAsrAdapter(script);
        var sequences = new List<long>();
        adapter.FinalTranscript += (_, e) => sequences.Add(e.Transcript.Sequence);

        adapter.Start();

        Assert.Equal(new[] { 1L, 2L, 3L }, sequences);
    }

    [Fact]
    public void Exposes_metadata_without_model_files()
    {
        using var adapter = new MockAsrAdapter(MockAsrScript.FromFinals("一"));

        Assert.Equal("Mock", adapter.Metadata.Provider);
        Assert.NotNull(adapter.Metadata.ModelLicense);
        Assert.Contains("test fixture", adapter.Metadata.ModelLicense);
    }

    [Fact]
    public void Rejects_looping_script_without_delay()
    {
        var script = new MockAsrScript([new MockAsrUtterance(Array.Empty<string>(), "一")], loop: true);

        Assert.Throws<ArgumentException>(() => new MockAsrAdapter(script));
    }

}
