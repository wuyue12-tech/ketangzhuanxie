namespace ClassroomOverlay.Core.Text;

public enum CleanerEditKind
{
    RemoveFiller,
    NormalizePunctuation,
    AddPunctuation,
    ParagraphBreak,
}

/// <summary>
/// A single recorded change. <see cref="Before"/> is the removed original text and
/// <see cref="After"/> is the inserted text; either may be empty.
/// </summary>
public sealed record CleanerEdit(CleanerEditKind Kind, string Before, string After, string Reason);
