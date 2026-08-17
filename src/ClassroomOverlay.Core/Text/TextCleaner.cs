using System.Text;

namespace ClassroomOverlay.Core.Text;

/// <summary>
/// Deterministic, conservative cleanup for committed (final) transcript text.
///
/// It never invokes a language model. It only:
///   1. deletes a small whitelist of standalone filler words (嗯/呃/额 and repeats),
///   2. collapses duplicate punctuation and removes stray pauses,
///   3. inserts a trailing sentence terminator,
///   4. starts a new paragraph before 首先/其次/第一/第二/... markers and adds a
///      comma after the marker when content follows.
///
/// Ambiguous cases are left unchanged. Every change is recorded as a
/// <see cref="CleanerEdit"/> so callers can show exactly what happened.
/// </summary>
public sealed class TextCleaner
{
    private static readonly HashSet<char> Punctuation = new("，。！？；：、, . ! ? ; : …～—·");
    private static readonly HashSet<char> SentenceTerminals = new("。！？…!?.");
    private static readonly HashSet<char> Pauses = new("，、；：,;:");

    private static readonly HashSet<string> Fillers = new(StringComparer.Ordinal)
    {
        "嗯", "呃", "额", "嗯嗯", "呃呃", "额额",
    };

    private static readonly string[] ParagraphMarkers =
    [
        "首先", "其次", "第一", "第二", "第三", "第四", "第五", "第六",
    ];

    private static readonly HashSet<char> OrdinalMeasureGuard = new(
        "名个课章节条题问点步次位组年天周月件种类项号句段期批届关轮集卷页行");

    private static readonly HashSet<char> ClauseOpenerWhitelist = new(
        "我你他她它大家先要是就来需应该会能得请让把对从在有没不再另讲说谈讨论介绍分析比较总结注意记住了解掌握运用");

    public CleanerResult Clean(string original)
    {
        ArgumentNullException.ThrowIfNull(original);
        var edits = new List<CleanerEdit>();

        var text = original.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        text = RemoveFillers(text, edits);
        text = NormalizePunctuation(text, edits);
        text = AddMarkers(text, edits);
        text = EnsureTrailingPunctuation(text, edits);

        return new CleanerResult(original, text, edits);
    }

    private string RemoveFillers(string text, List<CleanerEdit> edits)
    {
        var tokens = Tokenize(text);
        var contentTokens = tokens.Where(IsContent).ToList();
        var hasNonFiller = contentTokens.Any(token => !Fillers.Contains(token));

        // A complete utterance consisting only of fillers (for example a student
        // answering "嗯" to mean yes) is ambiguous, so keep it unchanged.
        if (!hasNonFiller)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var token in tokens)
        {
            if (IsContent(token) && Fillers.Contains(token))
            {
                edits.Add(new CleanerEdit(
                    CleanerEditKind.RemoveFiller,
                    token,
                    string.Empty,
                    $"删除独立口头语“{token}”"));
                continue;
            }

            builder.Append(token);
        }

        return builder.ToString();
    }

    private string NormalizePunctuation(string text, List<CleanerEdit> edits)
    {
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var current = text[i];
            if (!Punctuation.Contains(current))
            {
                builder.Append(current);
                continue;
            }

            if (builder.Length > 0 && builder[builder.Length - 1] == current)
            {
                var removed = new StringBuilder();
                while (i < text.Length && text[i] == current)
                {
                    removed.Append(text[i]);
                    i++;
                }

                i--;
                edits.Add(new CleanerEdit(
                    CleanerEditKind.NormalizePunctuation,
                    removed.ToString(),
                    string.Empty,
                    $"合并连续标点“{removed}”"));
                continue;
            }

            if (Pauses.Contains(current))
            {
                var atLineStart = builder.Length == 0 || builder[builder.Length - 1] == '\n';
                var afterTerminal = builder.Length > 0 && SentenceTerminals.Contains(builder[builder.Length - 1]);
                if (atLineStart || afterTerminal)
                {
                    edits.Add(new CleanerEdit(
                        CleanerEditKind.NormalizePunctuation,
                        current.ToString(),
                        string.Empty,
                        afterTerminal ? "删除句末标点后多余的停顿" : "删除段首停顿"));
                    continue;
                }
            }

            builder.Append(current);
        }

        return builder.ToString();
    }

    private string AddMarkers(string text, List<CleanerEdit> edits)
    {
        var builder = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var match = TryMatchMarker(text, i);
            if (match is null)
            {
                builder.Append(text[i]);
                i++;
                continue;
            }

            var (marker, isParagraph) = match.Value;
            var atLineStart = builder.Length == 0 || builder[builder.Length - 1] == '\n';
            if (isParagraph && !atLineStart)
            {
                builder.Append('\n');
                edits.Add(new CleanerEdit(
                    CleanerEditKind.ParagraphBreak,
                    string.Empty,
                    "\n",
                    $"在“{marker}”前插入换行分段"));
            }

            builder.Append(marker);
            i += marker.Length;

            if (i < text.Length && !Punctuation.Contains(text[i]) && !char.IsWhiteSpace(text[i]))
            {
                builder.Append('，');
                edits.Add(new CleanerEdit(
                    CleanerEditKind.AddPunctuation,
                    string.Empty,
                    "，",
                    $"在“{marker}”后补逗号"));
            }
        }

        return builder.ToString();
    }

    private (string Text, bool IsParagraph)? TryMatchMarker(string text, int index)
    {
        foreach (var marker in ParagraphMarkers)
        {
            if (!Matches(text, index, marker))
            {
                continue;
            }

            if (IsOrdinal(marker) && !IsOrdinalMarkerValid(text, index, marker.Length))
            {
                return null;
            }

            return (marker, true);
        }

        return null;
    }

    private static bool IsOrdinal(string marker)
    {
        return marker is "第一" or "第二" or "第三" or "第四" or "第五" or "第六";
    }

    private bool IsOrdinalMarkerValid(string text, int index, int markerLength)
    {
        var after = index + markerLength;
        if (after >= text.Length)
        {
            return true;
        }

        var next = text[after];
        if (char.IsWhiteSpace(next) || Punctuation.Contains(next))
        {
            return true;
        }

        if (OrdinalMeasureGuard.Contains(next))
        {
            return false;
        }

        return ClauseOpenerWhitelist.Contains(next);
    }

    private string EnsureTrailingPunctuation(string text, List<CleanerEdit> edits)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var last = text[text.Length - 1];
        if (SentenceTerminals.Contains(last))
        {
            return text;
        }

        if (Pauses.Contains(last))
        {
            edits.Add(new CleanerEdit(
                CleanerEditKind.AddPunctuation,
                last.ToString(),
                "。",
                "句尾停顿改为句号"));
            return text[..^1] + "。";
        }

        if (Punctuation.Contains(last))
        {
            return text;
        }

        edits.Add(new CleanerEdit(
            CleanerEditKind.AddPunctuation,
            string.Empty,
            "。",
            "句尾补句号"));
        return text + "。";
    }

    private static bool Matches(string text, int index, string marker)
    {
        if (index + marker.Length > text.Length)
        {
            return false;
        }

        return string.CompareOrdinal(text, index, marker, 0, marker.Length) == 0;
    }

    private static bool IsContent(string token)
    {
        return token.Length > 0
            && !Punctuation.Contains(token[0])
            && !char.IsWhiteSpace(token[0]);
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var builder = new StringBuilder();
        foreach (var ch in text)
        {
            if (Punctuation.Contains(ch) || char.IsWhiteSpace(ch))
            {
                if (builder.Length > 0)
                {
                    tokens.Add(builder.ToString());
                    builder.Clear();
                }

                tokens.Add(ch.ToString());
            }
            else
            {
                builder.Append(ch);
            }
        }

        if (builder.Length > 0)
        {
            tokens.Add(builder.ToString());
        }

        return tokens;
    }
}
