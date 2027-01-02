using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>Retain the selected font size; only elide text when a forced narrow constraint cannot fit it.</summary>
public static class XaiverReadableText
{
    public static string FitWithEllipsis(string text, float width, Func<string, float> measure)
    {
        if (!float.IsFinite(width) || width <= 0) return "";
        if (measure(text) <= width) return text;
        const string ellipsis = "…";
        if (measure(ellipsis) > width) return "";
        var elements = StringInfo.ParseCombiningCharacters(text);
        for (var i = elements.Length - 1; i >= 0; i--)
        {
            var result = text[..elements[i]] + ellipsis;
            if (measure(result) <= width) return result;
        }
        return ellipsis;
    }
}
