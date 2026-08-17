using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.Core.Tests;

public sealed class SherpaOnnxAsrAdapterTests
{
    [Fact]
    public void Metadata_records_model_and_license_without_loading_native_library()
    {
        var audio = new SilentAudioSource(new AudioFormat(16000, 1, 16));
        var options = new SherpaOnnxAsrOptions(
            ModelDirectory: "/tmp/example-model",
            AudioSource: audio,
            ModelName: "sherpa-onnx-streaming-zipformer-zh-14M",
            ModelVersion: "2023-02-23",
            ModelLicense: "Apache-2.0",
            ModelLicenseUri: "https://github.com/k2-fsa/sherpa-onnx/blob/master/README.md",
            ModelSource: "https://k2-fsa.github.io/sherpa/onnx/pretrained_models/online-transducer/zipformer-transducer-models.html");

        using var adapter = new SherpaOnnxAsrAdapter(options);

        Assert.Equal("sherpa-onnx", adapter.Metadata.Provider);
        Assert.Equal("sherpa-onnx-streaming-zipformer-zh-14M", adapter.Metadata.ModelName);
        Assert.Equal("Apache-2.0", adapter.Metadata.ModelLicense);
        Assert.Equal("/tmp/example-model", adapter.Metadata.ModelPath);
        Assert.StartsWith("sherpa-onnx", adapter.Metadata.RuntimeName);
        Assert.NotNull(adapter.Metadata.RuntimeVersion);
    }

    [Fact]
    public void Rejects_missing_model_directory()
    {
        var audio = new SilentAudioSource(new AudioFormat(16000, 1, 16));

        Assert.Throws<ArgumentException>(() => new SherpaOnnxAsrAdapter(
            new SherpaOnnxAsrOptions(" ", audio)));
    }

    private sealed class SilentAudioSource : IAudioSource
    {
        public SilentAudioSource(AudioFormat format)
        {
            Format = format;
        }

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
