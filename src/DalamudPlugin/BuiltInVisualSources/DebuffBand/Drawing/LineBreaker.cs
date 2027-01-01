using System;
using System.Collections.Generic;
using System.Linq;

namespace DebuffBand.Drawing;

/// <summary>文章を、決まった幅で折り返す。日本語は文字ごとに、空白のある言語は単語ごとに折り返す。</summary>
internal static class LineBreaker
{
    /// <summary>行の先頭に置かない文字。前の行の終わりに、少しはみ出させて置く。</summary>
    private const string NeverFirst = "、。,.・:;!?!?)]}」』】〕〉》’”ー…ゃゅょっャュョッァィゥェォ%%";

    /// <summary>上と同じ意味の、全角の「,.:;!?)]}%」。見分けにくいので番号で書く。</summary>
    private const string NeverFirstWide = "\uFF0C\uFF0E\uFF1A\uFF1B\uFF01\uFF1F\uFF09\uFF3D\uFF5D\uFF05";

    /// <summary>はみ出させる文字の上限。これを超えたら折り返す。</summary>
    private const int MaxHanging = 2;

    /// <summary>漢字、かな、全角の記号の始まり。これより前の文字は、単語の途中で切らない。</summary>
    private const char FirstWide = '\u2E80';

    public static string[] Break(string text, float width, int maxLines, Func<char, float> widthOf)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var start = 0;
            var used = 0f;
            var hanging = 0;
            for (var i = 0; i < paragraph.Length; i++)
            {
                var next = widthOf(paragraph[i]);
                if (i > start && used + next > width)
                {
                    if ((NeverFirst.Contains(paragraph[i]) || NeverFirstWide.Contains(paragraph[i])) && hanging < MaxHanging)
                    {
                        hanging++;
                    }
                    else
                    {
                        var end = EndOf(paragraph, start, i);
                        lines.Add(paragraph[start..end].TrimEnd(' '));
                        start = AfterSpaces(paragraph, end);
                        used = 0f;
                        hanging = 0;

                        // 単語の始めまで戻ることがあるので、次の行の頭から数え直す。
                        i = start - 1;
                        continue;
                    }
                }

                used += next;
            }

            if (start < paragraph.Length) lines.Add(paragraph[start..]);
        }

        if (lines.Count <= maxLines) return [.. lines];
        lines[maxLines - 1] = Cut(lines[maxLines - 1], width, widthOf);
        return [.. lines[..maxLines]];
    }

    /// <summary>
    /// start から始まる行に、i の文字が入らないとき、行をどこで終えるか。
    /// 単語の途中なら、その前の空白か「-」まで戻る。どちらもなければ、i で切る。
    /// </summary>
    public static int EndOf(string text, int start, int i)
    {
        if (!InWord(text[i]) || !InWord(text[i - 1])) return i;
        for (var at = i - 1; at > start; at--)
        {
            if (text[at] == ' ') return at;
            if (!InWord(text[at])) return i;
            if (text[at] == '-' && InWord(text[at - 1]) && char.IsLetter(text[at + 1])) return at + 1;
        }

        return i;
    }

    /// <summary>at から続く空白を飛ばした位置。</summary>
    public static int AfterSpaces(string text, int at)
    {
        while (at < text.Length && text[at] == ' ') at++;
        return at;
    }

    /// <summary>続きが入りきらないことを、終わりの「…」で示す。日本語は最後の1文字を、ほかの言語は必要なら最後の単語を落とす。</summary>
    private static string Cut(string line, float width, Func<char, float> widthOf)
    {
        const string mark = "…";
        var space = line.LastIndexOf(' ');
        if (space <= 0 || !InWord(line[^1])) return line[..Math.Max(0, line.Length - 1)] + mark;
        if (line.Sum(widthOf) + widthOf(mark[0]) > width) line = line[..space];
        return line.TrimEnd(' ', ',', '.') + mark;
    }

    private static bool InWord(char letter) => letter is not ' ' and < FirstWide;
}
