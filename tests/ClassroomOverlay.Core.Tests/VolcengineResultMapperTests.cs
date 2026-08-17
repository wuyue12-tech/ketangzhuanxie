using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.Core.Tests;

public sealed class VolcengineResultMapperTests
{
    [Fact]
    public void Maps_definite_utterance_to_final_and_live_tail_to_partial()
    {
        var mapper = new VolcengineResultMapper();
        const string payload = """
            {
              "result": {
                "text": "首先地球会自转。其次地球会公转",
                "utterances": [
                  { "start_time": 0, "end_time": 1200, "text": "首先地球会自转。", "definite": true, "source": "nonstream" },
                  { "start_time": 1300, "end_time": 2100, "text": "其次地球会公转", "definite": false, "source": "stream" }
                ]
              }
            }
            """;

        var mapped = mapper.Map(payload);

        Assert.Collection(
            mapped,
            item =>
            {
                Assert.Equal(TranscriptStability.Final, item.Stability);
                Assert.Equal("首先地球会自转。", item.Text);
            },
            item =>
            {
                Assert.Equal(TranscriptStability.Partial, item.Stability);
                Assert.Equal("其次地球会公转", item.Text);
            });
    }

    [Fact]
    public void Does_not_emit_the_same_definite_segment_twice()
    {
        var mapper = new VolcengineResultMapper();
        const string payload = """
            { "result": { "utterances": [
              { "start_time": 0, "end_time": 1000, "text": "同一句。", "definite": true, "source": "nonstream" }
            ] } }
            """;

        Assert.Single(mapper.Map(payload));
        Assert.Empty(mapper.Map(payload));
    }

    [Fact]
    public void Uses_result_text_as_partial_when_utterances_are_absent()
    {
        var mapper = new VolcengineResultMapper();

        var mapped = mapper.Map("{\"result\":{\"text\":\"正在说话\"}}");

        var item = Assert.Single(mapped);
        Assert.Equal(TranscriptStability.Partial, item.Stability);
        Assert.Equal("正在说话", item.Text);
    }
}
