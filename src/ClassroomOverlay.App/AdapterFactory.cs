using ClassroomOverlay.App.Audio;
using ClassroomOverlay.App.Security;
using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.App;

internal static class AdapterFactory
{
    public static IAsrAdapter Create(string[] args)
    {
        var provider = ReadOption(args, "--provider");
        if (string.Equals(provider, "volcengine", StringComparison.OrdinalIgnoreCase))
        {
            return new VolcengineAsrAdapter(new VolcengineAsrOptions(
                ApiKey: string.Empty,
                AudioSource: new NAudioMicSource(sampleRate: 16000, channels: 1, bufferMilliseconds: 200),
                ApiKeyProvider: VolcengineCredentialStore.ReadApiKey));
        }

        var modelDirectory = ReadOption(args, "--model-dir");
        if (!string.IsNullOrWhiteSpace(modelDirectory))
        {
            return new SherpaOnnxAsrAdapter(new SherpaOnnxAsrOptions(
                ModelDirectory: modelDirectory,
                AudioSource: new NAudioMicSource(),
                ModelName: ReadOption(args, "--model-name"),
                ModelVersion: ReadOption(args, "--model-version"),
                ModelLicense: ReadOption(args, "--model-license") ?? "见 docs/models-and-licenses.md",
                ModelLicenseUri: ReadOption(args, "--model-license-uri"),
                ModelSource: ReadOption(args, "--model-source")));
        }

        return new MockAsrAdapter(MockAsrScript.Demo(), TimeSpan.FromMilliseconds(450));
    }

    private static string? ReadOption(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
