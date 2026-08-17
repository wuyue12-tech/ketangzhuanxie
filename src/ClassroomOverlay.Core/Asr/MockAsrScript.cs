namespace ClassroomOverlay.Core.Asr;

public sealed record MockAsrUtterance
{
    public MockAsrUtterance(IReadOnlyList<string> partialSteps, string final)
    {
        ArgumentNullException.ThrowIfNull(partialSteps);
        if (string.IsNullOrWhiteSpace(final))
        {
            throw new ArgumentException("Final text must not be empty.", nameof(final));
        }

        PartialSteps = partialSteps;
        Final = final;
    }

    public MockAsrUtterance(string final, params string[] partialSteps)
        : this(partialSteps, final)
    {
    }

    public IReadOnlyList<string> PartialSteps { get; }

    public string Final { get; }
}

public sealed record MockAsrScript
{
    public MockAsrScript(IReadOnlyList<MockAsrUtterance> utterances, bool loop = false)
    {
        ArgumentNullException.ThrowIfNull(utterances);
        if (utterances.Count == 0)
        {
            throw new ArgumentException("Script must contain at least one utterance.", nameof(utterances));
        }

        Utterances = utterances;
        Loop = loop;
    }

    public IReadOnlyList<MockAsrUtterance> Utterances { get; }

    public bool Loop { get; }

    public static MockAsrScript FromFinals(params string[] finals)
    {
        var utterances = finals
            .Select(final => new MockAsrUtterance(Array.Empty<string>(), final))
            .ToArray();
        return new MockAsrScript(utterances);
    }

    public static MockAsrScript Demo()
    {
        return new MockAsrScript(
        [
            new MockAsrUtterance("同学们好，今天我们来学习地球的运动。", "同学", "同学们好", "同学们好，今天"),
            new MockAsrUtterance("首先，地球会自转。", "首先", "首先，地球"),
            new MockAsrUtterance("其次，地球还会绕着太阳公转。", "其次", "其次，地球还"),
        ]);
    }
}
