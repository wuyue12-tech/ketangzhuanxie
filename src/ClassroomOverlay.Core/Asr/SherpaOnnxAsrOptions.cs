namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Configuration for the local sherpa-onnx streaming recognizer. Model and license
/// fields are surfaced through <see cref="SherpaOnnxAsrAdapter.Metadata"/> so the
/// exact provenance can be audited.
/// </summary>
public sealed record SherpaOnnxAsrOptions(
    string ModelDirectory,
    IAudioSource AudioSource,
    int SampleRate = 16000,
    int FeatureDim = 80,
    int NumThreads = 2,
    string Provider = "cpu",
    bool EnableEndpoint = true,
    float Rule1MinTrailingSilence = 2.4f,
    float Rule2MinTrailingSilence = 1.2f,
    float Rule3MinUtteranceLength = 300f,
    string EncoderFile = "encoder-epoch-99-avg-1.onnx",
    string DecoderFile = "decoder-epoch-99-avg-1.onnx",
    string JoinerFile = "joiner-epoch-99-avg-1.onnx",
    string TokensFile = "tokens.txt",
    string? ModelName = null,
    string? ModelVersion = null,
    string? ModelLicense = null,
    string? ModelLicenseUri = null,
    string? ModelSource = null);
