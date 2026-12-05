using System;
using System.Text.RegularExpressions;

namespace PixelBoardDesktop
{
    /// <summary>
    /// Pixel "Rambler" natural speech cleaner (Unicode-safe for all languages):
    /// - Strips filler words ("um", "uh", "ah", "er", "erm", "hmm")
    /// - Removes stuttered duplicate words ("I I", "the the")
    /// - Resolves self-corrections ("at 5, actually 6" -> "at 6", "Tuesday, no wait Wednesday" -> "Wednesday")
    /// - Auto-capitalizes sentences and detects questions for '?' vs '.'
    /// </summary>
    public static class RamblerCleaner
    {
        private static readonly Regex FillerRegex = new Regex(
            @"(?i)(?:^|\s)(?:u+m+|u+h+|a+h+|e+r+m*|h+m+)(?=\s|,|\.|$)",
            RegexOptions.Compiled
        );

        private static readonly Regex StutterWordRegex = new Regex(
            @"(?i)\b(\w+)\s+\1\b",
            RegexOptions.Compiled
        );

        private static readonly Regex SelfCorrectionRegex = new Regex(
            @"(?i)\b[\w':-]+\s*,?\s*\b(?:actually|i mean|no wait|wait no|oh wait|sorry|make that)\b[\s,]+",
            RegexOptions.Compiled
        );

        private static readonly Regex QuestionStartRegex = new Regex(
            @"(?i)^(?:what|where|when|why|who|whom|whose|which|how|is|are|am|was|were|do|does|did|can|could|will|would|shall|should|have|has|had)\b",
            RegexOptions.Compiled
        );

        private static readonly Regex MultiSpaceRegex = new Regex(@"\s{2,}", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctRegex = new Regex(@"\s+([,\.\!\?])", RegexOptions.Compiled);

        public static string Clean(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return string.Empty;
            }

            string text = rawText.Trim();
            text = FillerRegex.Replace(text, " ");
            text = SelfCorrectionRegex.Replace(text, "");
            text = StutterWordRegex.Replace(text, "$1");
            text = MultiSpaceRegex.Replace(text, " ").Trim();
            text = SpaceBeforePunctRegex.Replace(text, "$1");

            if (text.Length == 0)
            {
                return string.Empty;
            }

            char[] chars = text.ToCharArray();
            bool capitalizeNext = true;
            for (int i = 0; i < chars.Length; i++)
            {
                if (capitalizeNext && char.IsLetter(chars[i]))
                {
                    chars[i] = char.ToUpper(chars[i]);
                    capitalizeNext = false;
                }
                else if (chars[i] == '.' || chars[i] == '!' || chars[i] == '?' || chars[i] == '\u0964' || chars[i] == '\u3002')
                {
                    capitalizeNext = true;
                }
            }
            text = new string(chars);

            char last = text[text.Length - 1];
            if (last != '.' && last != '!' && last != '?' && last != '\u0964' && last != '\u3002' && last != '\uFF01' && last != '\uFF1F')
            {
                text += QuestionStartRegex.IsMatch(text) ? "?" : ".";
            }

            return text;
        }
    }
}
