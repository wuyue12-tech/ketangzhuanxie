namespace ClassroomOverlay.Core.Asr;

public sealed record AudioFormat(int SampleRate, int Channels, int BitsPerSample);

public sealed class AudioDataEventArgs : EventArgs
{
    public AudioDataEventArgs(ReadOnlyMemory<byte> samples)
    {
        Samples = samples;
    }

    public ReadOnlyMemory<byte> Samples { get; }
}

/// <summary>
/// Abstraction over microphone capture so the sherpa-onnx adapter stays platform
/// agnostic. The Windows app supplies a NAudio-backed implementation.
/// </summary>
public interface IAudioSource : IDisposable
{
    AudioFormat Format { get; }

    event EventHandler<AudioDataEventArgs>? DataAvailable;

    void Start();

    void Stop();
}
