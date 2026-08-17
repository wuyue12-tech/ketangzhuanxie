namespace ClassroomOverlay.Core.Asr;

public sealed record AsrTranscript(
    string Text,
    TranscriptStability Stability,
    long Sequence,
    DateTimeOffset Timestamp,
    string? SegmentId = null);
