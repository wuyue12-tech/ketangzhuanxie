namespace ClassroomOverlay.Core.Asr;

public sealed record VolcengineAsrOptions(
    string ApiKey,
    IAudioSource AudioSource,
    string ResourceId = "volc.seedasr.sauc.duration",
    string Endpoint = "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async",
    bool EnableNonStream = true,
    bool EnableItn = true,
    bool EnablePunctuation = true,
    bool EnableDdc = false,
    int EndWindowSize = 800,
    int ForceToSpeechTime = 1000,
    Func<string>? ApiKeyProvider = null);
