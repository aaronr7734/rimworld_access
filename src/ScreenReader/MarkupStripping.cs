using System.Text.RegularExpressions;

namespace RimWorldAccess
{
    /// <summary>
    /// Stands in for <c>Verse.ColoredText.StripTags</c>, whose <c>&lt;[^&gt;]*&gt;</c> reads the "less
    /// than" in "&lt; 500 (3 &lt;color=...&gt;colonists&lt;/color&gt;)" as an opening tag and deletes
    /// everything up to the next "&gt;". Calls inside this namespace bind here ahead of
    /// <c>using Verse</c>, so every <c>text.StripTags()</c> in the mod gets it.
    /// </summary>
    internal static class MarkupStripping
    {
        // A "<" before a number is a comparison, never a tag, and no tag contains another "<".
        internal static readonly Regex TagRegex =
            new Regex(@"<(?![=\u200b \t]*[-+]?\d)[^<>]*>", RegexOptions.Compiled);

        // The game's own (*Name)...(/Name) colour tags, as ColoredText strips them.
        private static readonly Regex NameTagRegex = new Regex(@"\([*/][^)]*\)", RegexOptions.Compiled);

        public static string StripTags(this string text)
        {
            if (string.IsNullOrEmpty(text) || (text.IndexOf('<') < 0 && text.IndexOf("(*") < 0))
            {
                return text;
            }
            return NameTagRegex.Replace(TagRegex.Replace(text, ""), "");
        }
    }
}
