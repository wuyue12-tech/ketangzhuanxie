namespace ClassroomOverlay.Core.Asr;

public sealed class AsrTranscriptEventArgs : EventArgs
{
    public AsrTranscriptEventArgs(AsrTranscript transcript)
    {
        Transcript = transcript;
    }

    public AsrTranscript Transcript { get; }
}
