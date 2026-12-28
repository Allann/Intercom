using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Intercom.Speech;

/// <summary>Prepares text for the Kokoro engine.</summary>
public static partial class SpeechText
{
    const int MaxPartLength = 200;
    const int MinPartLength = 20;
    const int LastLatinCodePoint = 0x024F;

    /// <summary>Removes what the engine cannot say. It fails on characters
    /// outside the basic Unicode plane, which includes most emoji.</summary>
    public static string RemoveUnspeakable(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes()) result.Append(IsSpeakable(rune) ? rune.ToString() : " ");
        return RepeatedSpaces().Replace(result.ToString(), " ").Trim();
    }

    /// <summary>The engine knows only English. It is silent or reads nonsense
    /// when the text has letters that are not Latin.</summary>
    public static bool IsSuitableForEnglishVoice(string text) =>
        text.Any(char.IsLetterOrDigit) && text.Where(char.IsLetter).All(letter => letter <= LastLatinCodePoint);

    /// <summary>Divides the text at the ends of sentences, so that the first
    /// part can be heard while the others are prepared.</summary>
    public static IReadOnlyList<string> SplitIntoParts(string text)
    {
        var parts = new List<string>();
        var part = "";
        foreach (var sentence in SentenceEnd().Split(text).SelectMany(LimitLength))
        {
            part = part.Length == 0 ? sentence : $"{part} {sentence}";
            if (part.Length < MinPartLength) continue;
            parts.Add(part);
            part = "";
        }
        if (part.Length > 0) parts.Add(part);
        return parts;
    }

    static IEnumerable<string> LimitLength(string sentence)
    {
        while (sentence.Length > MaxPartLength)
        {
            var space = sentence.LastIndexOf(' ', MaxPartLength - 1);
            var end = space > 0 ? space : MaxPartLength;
            yield return sentence[..end];
            sentence = sentence[end..].TrimStart();
        }
        if (sentence.Length > 0) yield return sentence;
    }

    static bool IsSpeakable(Rune rune) => rune.IsBmp && rune != Rune.ReplacementChar
        && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.OtherSymbol or UnicodeCategory.Format
            or UnicodeCategory.Control or UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned);

    [GeneratedRegex(@"\s+")]
    private static partial Regex RepeatedSpaces();

    [GeneratedRegex(@"(?<=[.!?…])(?<!\b(?:Dr|Mr|Mrs|Ms|St|vs|e\.g|i\.e)\.)\s+")]
    private static partial Regex SentenceEnd();
}
