using System.Text;
using ClassroomOverlay.Core.Text;

namespace ClassroomOverlay.Core.Tests;

public sealed class TextCleanerTests
{
    private static readonly string NoisePunctuation = "，。！？；：、, . ! ? ; : …～—·";

    private readonly TextCleaner _cleaner = new();

    [Theory]
    [InlineData("嗯，今天我们来学习。", "今天我们来学习。")]
    [InlineData("我们，嗯，继续。", "我们，继续。")]
    [InlineData("今天，呃，天气很好。", "今天，天气很好。")]
    [InlineData("额，我们再看一遍。", "我们再看一遍。")]
    [InlineData("嗯嗯，好的。", "好的。")]
    public void Removes_standalone_fillers(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Theory]
    [InlineData("那个，我们开始吧。", "那个，我们开始吧。")]
    [InlineData("那个问题很重要。", "那个问题很重要。")]
    [InlineData("好啊，那我们继续。", "好啊，那我们继续。")]
    [InlineData("额外的时间要留出来。", "额外的时间要留出来。")]
    [InlineData("就是，我们先看材料。", "就是，我们先看材料。")]
    public void Keeps_ambiguous_words_unchanged(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Theory]
    [InlineData("我们，，开始。", "我们，开始。")]
    [InlineData("开始。，然后我们继续。", "开始。然后我们继续。")]
    [InlineData("，我们先看。", "我们先看。")]
    [InlineData("我们先看，，再说。", "我们先看，再说。")]
    public void Normalizes_punctuation_conservatively(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Theory]
    [InlineData("我们今天学习", "我们今天学习。")]
    [InlineData("我们今天学习，", "我们今天学习。")]
    [InlineData("我们今天学习。", "我们今天学习。")]
    public void Adds_trailing_terminator(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Theory]
    [InlineData("首先我们要理解概念其次要会应用", "首先，我们要理解概念\n其次，要会应用。")]
    [InlineData("第一先看材料第二再看题目", "第一，先看材料\n第二，再看题目。")]
    [InlineData("首先要预习其次要复习", "首先，要预习\n其次，要复习。")]
    [InlineData("首先我们看第一点其次我们看第二点", "首先，我们看第一点\n其次，我们看第二点。")]
    public void Paragraphs_by_markers(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Theory]
    [InlineData("第一天我们去了北京第二天去了上海。", "第一天我们去了北京第二天去了上海。")]
    [InlineData("第一次我们失败了第二次成功了。", "第一次我们失败了第二次成功了。")]
    [InlineData("第一我们先看第二题。", "第一，我们先看第二题。")]
    [InlineData("第一名是谁。", "第一名是谁。")]
    [InlineData("第一重要的事情是安全。", "第一重要的事情是安全。")]
    [InlineData("所以然。", "所以然。")]
    public void Does_not_split_ordinal_or_measure_words(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Fact]
    public void Keeps_already_clean_text_without_edits()
    {
        var result = _cleaner.Clean("首先，我们学习。\n其次，我们复习。");

        Assert.Equal("首先，我们学习。\n其次，我们复习。", result.Cleaned);
        Assert.False(result.Changed);
        Assert.Empty(result.Edits);
    }

    [Fact]
    public void Empty_and_whitespace_are_unchanged()
    {
        Assert.Equal(string.Empty, _cleaner.Clean(string.Empty).Cleaned);
        Assert.Equal(string.Empty, _cleaner.Clean("   ").Cleaned);
        Assert.Empty(_cleaner.Clean(string.Empty).Edits);
    }

    [Theory]
    [InlineData("嗯", "嗯。")]
    [InlineData("嗯，呃", "嗯，呃。")]
    public void Keeps_filler_only_utterance_as_original_content(string input, string expected)
    {
        Assert.Equal(expected, _cleaner.Clean(input).Cleaned);
    }

    [Fact]
    public void Records_each_change_with_kind_and_text()
    {
        var result = _cleaner.Clean("嗯，好的。");

        Assert.Equal("好的。", result.Cleaned);
        Assert.Equal(2, result.Edits.Count);
        Assert.Equal(CleanerEditKind.RemoveFiller, result.Edits[0].Kind);
        Assert.Equal("嗯", result.Edits[0].Before);
        Assert.Equal(string.Empty, result.Edits[0].After);
        Assert.Equal(CleanerEditKind.NormalizePunctuation, result.Edits[1].Kind);
        Assert.Equal("，", result.Edits[1].Before);
    }

    [Fact]
    public void Records_marker_comma_and_paragraph_edits()
    {
        var result = _cleaner.Clean("首先我们先看其次再看");

        Assert.Contains(result.Edits, edit => edit.Kind == CleanerEditKind.ParagraphBreak);
        Assert.Contains(result.Edits, edit => edit.Kind == CleanerEditKind.AddPunctuation && edit.After == "，");
    }

    [Fact]
    public void Changed_flag_reflects_real_transformation()
    {
        Assert.True(_cleaner.Clean("我们今天学习").Changed);
        Assert.False(_cleaner.Clean("我们今天学习。").Changed);
    }

    [Theory]
    [InlineData("嗯，今天我们来学习。")]
    [InlineData("我们，嗯，继续。")]
    [InlineData("那个问题很重要。")]
    [InlineData("额，我们再看一遍。")]
    [InlineData("首先我们要理解概念其次要会应用")]
    [InlineData("第一先看材料第二再看题目")]
    [InlineData("第一天我们去了北京第二天去了上海")]
    [InlineData("第一重要的事情是安全")]
    [InlineData("我们学习，嗯")]
    [InlineData("所以然")]
    public void Never_adds_knowledge_or_deletes_substantive_information(string input)
    {
        var result = _cleaner.Clean(input);

        Assert.Equal(NonFillerContent(input), NonFillerContent(result.Cleaned));
    }

    private static string NonFillerContent(string text)
    {
        var builder = new StringBuilder();
        foreach (var ch in text)
        {
            if (NoisePunctuation.Contains(ch) || char.IsWhiteSpace(ch))
            {
                continue;
            }

            if (ch is '嗯' or '呃' or '额')
            {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}
