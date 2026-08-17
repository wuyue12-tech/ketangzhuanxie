using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.Core.Tests;

public sealed class VolcengineAsrAdapterTests
{
    [Fact]
    public void Metadata_identifies_model_2_and_duration_resource_adapter()
    {
        using var adapter = new VolcengineAsrAdapter(new VolcengineAsrOptions(
            "test-key",
            new SilentAudioSource(new AudioFormat(16000, 1, 16))));

        Assert.Equal("火山引擎", adapter.Metadata.Provider);
        Assert.Equal("豆包流式语音识别模型2.0", adapter.Metadata.ModelName);
        Assert.Equal("2.0", adapter.Metadata.ModelVersion);
    }

    [Fact]
    public void Missing_api_key_is_rejected_before_any_network_call()
    {
        using var adapter = new VolcengineAsrAdapter(new VolcengineAsrOptions(
            string.Empty,
            new SilentAudioSource(new AudioFormat(16000, 1, 16))));

        var error = Assert.Throws<InvalidOperationException>(adapter.Start);

        Assert.Contains("API Key", error.Message);
        Assert.False(adapter.IsRunning);
    }

    [Fact]
    public void Unsupported_audio_format_is_rejected_before_any_network_call()
    {
        using var adapter = new VolcengineAsrAdapter(new VolcengineAsrOptions(
            "test-key",
            new SilentAudioSource(new AudioFormat(48000, 2, 16))));

        Assert.Throws<NotSupportedException>(adapter.Start);
    }

    private sealed class SilentAudioSource : IAudioSource
    {
        public SilentAudioSource(AudioFormat format) => Format = format;

        public AudioFormat Format { get; }

#pragma warning disable CS0067
        public event EventHandler<AudioDataEventArgs>? DataAvailable;
#pragma warning restore CS0067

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
