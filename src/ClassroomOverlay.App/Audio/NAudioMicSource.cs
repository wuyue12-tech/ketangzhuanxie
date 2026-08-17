using ClassroomOverlay.Core.Asr;
using NAudio.Wave;

namespace ClassroomOverlay.App.Audio;

/// <summary>
/// Windows microphone capture backed by NAudio. The cloud adapter requests the
/// exact 16 kHz/mono/16-bit PCM format required by its endpoint.
/// </summary>
internal sealed class NAudioMicSource : IAudioSource
{
    private readonly WaveInEvent _waveIn = new();
    private bool _disposed;

    public NAudioMicSource(int? sampleRate = null, int channels = 1, int bufferMilliseconds = 200)
    {
        if (sampleRate is not null)
        {
            _waveIn.WaveFormat = new WaveFormat(sampleRate.Value, 16, channels);
        }

        _waveIn.BufferMilliseconds = bufferMilliseconds;
        _waveIn.NumberOfBuffers = 3;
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
