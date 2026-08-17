using System.Text.Json;

namespace ClassroomOverlay.Core.Asr;

public sealed record VolcengineMappedTranscript(
    string Text,
    TranscriptStability Stability,
    string? SegmentId);

/// <summary>
/// Converts full-history Volcengine responses into deduplicated final segments plus one pending tail.
/// </summary>
public sealed class VolcengineResultMapper
{
    private readonly HashSet<string> _finalizedSegments = new(StringComparer.Ordinal);

    public IReadOnlyList<VolcengineMappedTranscript> Map(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return [];
        }

        using var document = JsonDocument.Parse(payloadJson);
        var root = document.RootElement;
        if (!TryGetObject(root, "result", out var result))
        {
            return [];
        }

        var mapped = new List<VolcengineMappedTranscript>();
        var pending = new List<string>();
        if (result.TryGetProperty("utterances", out var utterances) &&
            utterances.ValueKind == JsonValueKind.Array)
        {
            foreach (var utterance in utterances.EnumerateArray())
            {
                var text = GetString(utterance, "text");
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var segmentId = BuildSegmentId(utterance);
                var definite = utterance.TryGetProperty("definite", out var definiteNode) &&
                    definiteNode.ValueKind == JsonValueKind.True;
                if (definite)
                {
                    if (_finalizedSegments.Add(segmentId))
                    {
                        mapped.Add(new VolcengineMappedTranscript(text, TranscriptStability.Final, segmentId));
                    }
                }
                else if (!_finalizedSegments.Contains(segmentId))
                {
                    pending.Add(text);
                }
            }
        }

        if (pending.Count > 0)
        {
            mapped.Add(new VolcengineMappedTranscript(
                string.Concat(pending),
                TranscriptStability.Partial,
                null));
        }
        else if (mapped.Count == 0)
        {
            var fallback = GetString(result, "text");
            if (!string.IsNullOrWhiteSpace(fallback))
            {
                mapped.Add(new VolcengineMappedTranscript(fallback, TranscriptStability.Partial, null));
            }
        }

        return mapped;
    }

    public void Reset()
    {
        _finalizedSegments.Clear();
    }

    private static bool TryGetObject(JsonElement parent, string name, out JsonElement value)
    {
        if (parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        value = default;
        return false;
    }

    private static string? GetString(JsonElement parent, string name)
    {
        return parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static string BuildSegmentId(JsonElement utterance)
    {
        var start = GetNumberText(utterance, "start_time");
        var source = GetString(utterance, "source") ?? string.Empty;
        return $"{start}:{source}";
    }

    private static string GetNumberText(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            return string.Empty;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString() ?? string.Empty,
            _ => value.ToString(),
        };
    }
}
