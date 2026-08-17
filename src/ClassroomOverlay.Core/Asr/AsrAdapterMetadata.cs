namespace ClassroomOverlay.Core.Asr;

/// <summary>
/// Describes an ASR adapter and, for local adapters, the exact model and license
/// provenance so deployments can be audited without reading source code.
/// </summary>
public sealed record AsrAdapterMetadata(
    string Provider,
    string ModelName,
    string? ModelVersion = null,
    string? ModelLicense = null,
    string? ModelLicenseUri = null,
    string? ModelSource = null,
    string? ModelPath = null,
    string? RuntimeName = null,
    string? RuntimeVersion = null)
{
    public string Describe()
    {
        var parts = new List<string> { $"Provider={Provider}", $"Model={ModelName}" };
        Add(parts, "Version", ModelVersion);
        Add(parts, "License", ModelLicense);
        Add(parts, "LicenseUri", ModelLicenseUri);
        Add(parts, "Source", ModelSource);
        Add(parts, "Path", ModelPath);
        Add(parts, "Runtime", RuntimeName);
        Add(parts, "RuntimeVersion", RuntimeVersion);
        return string.Join(" | ", parts);
    }

    private static void Add(List<string> parts, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parts.Add($"{label}={value}");
        }
    }
}
