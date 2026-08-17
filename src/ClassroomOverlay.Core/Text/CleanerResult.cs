namespace ClassroomOverlay.Core.Text;

public sealed record CleanerResult(string Original, string Cleaned, IReadOnlyList<CleanerEdit> Edits)
{
    public bool Changed => !string.Equals(Original, Cleaned, StringComparison.Ordinal);
}
