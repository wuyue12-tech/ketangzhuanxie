using ClassroomOverlay.Core.Asr;
using NAudio.Wave;

namespace ClassroomOverlay.App.Audio;

/// <summary>
/// Windows microphone capture backed by NAudio. It reports the device's actual
/// format; the sherpa-onnx adapter handles sample-rate conversion internally.
/// </summary>
internal sealed class NAudioMicSource : IAudioSource
{
    private readonly WaveInEvent _waveIn = new();
    private bool _disposed;

    public NAudioMicSource()
    {
        _waveIn.DataAvailable += OnDataAvailable;
    }

    public AudioFormat Format =>
        new(_waveIn.WaveFormat.SampleRate, _waveIn.WaveFormat.Channels, _waveIn.WaveFormat.BitsPerSample);

    public event EventHandler<AudioDataEventArgs>? DataAvailable;

    public void Start()
    {
        _waveIn.StartRecording();
    }

    public void Stop()
    {
        _waveIn.StopRecording();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _waveIn.DataAvailable -= OnDataAvailable;
        _waveIn.Dispose();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0)
        {
            return;
        }

        var copy = new byte[e.BytesRecorded];
        Array.Copy(e.Buffer, copy, e.BytesRecorded);
        DataAvailable?.Invoke(this, new AudioDataEventArgs(copy));
    }
}
