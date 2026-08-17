namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Isolation boundary for speech-recognition suppliers. The rest of the system
/// depends only on this interface, so Mock, sherpa-onnx, or a future provider can
/// be swapped without touching the overlay or the transcription pipeline.
/// </summary>
public interface IAsrAdapter : IDisposable
{
    AsrAdapterMetadata Metadata { get; }

    bool IsRunning { get; }

    event EventHandler<AsrTranscriptEventArgs>? PartialTranscript;

    event EventHandler<AsrTranscriptEventArgs>? FinalTranscript;

    void Start();

    void Stop();
}
