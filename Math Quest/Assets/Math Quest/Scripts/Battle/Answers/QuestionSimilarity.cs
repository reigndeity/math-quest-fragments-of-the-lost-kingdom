using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MathQuest.Battle.Answers
{
    /// <summary>
    /// How alike two questions are in structure, from 0 (nothing alike) to 1 (the same shape), ignoring the actual
    /// numbers and letters. Used by the guide to pick practice questions close to the one the player got wrong.
    ///
    /// Two parts are compared:
    /// - the words, with every number (digits and words like "fifteen" or "twice"), every single-letter variable and
    ///   every bit of $math$ blanked out. A quoted phrase (as in "Translate the phrase "The sum of r and 15"") is what
    ///   the player actually practises, so it counts more than the sentence around it.
    /// - the math's own shape: "6z-10" and "3k-4" match, "\frac{1}{2}p+7" does not.
    /// </summary>
    public static class QuestionSimilarity
    {
        private const float WordsWeight = 0.6f;     // the rest goes to the math's shape
        private const float QuotedWeight = 0.65f;   // inside the words: the quoted phrase versus the sentence around it

        private static readonly Regex MathPart = new(@"\$([^$]*)\$");
        private static readonly Regex Quoted = new("[\"\u201C\u201D]([^\"\u201C\u201D]+)[\"\u201C\u201D]");
        private static readonly Regex NumberWord = new(
            @"\b(\d+(\.\d+)?|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|" +
            @"fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|" +
            @"hundred|half|twice|double|triple|thrice)\b");
        private static readonly Regex Letter = new(@"\b[a-z]\b");
        private static readonly Regex NotWord = new(@"[^a-z#@]+");
        private static readonly Regex MathToken = new(@"\\[a-zA-Z]+|\d+(\.\d+)?|[a-zA-Z]|[^\s\w]");

        /// <summary>A question broken into the pieces that are compared, made once per question.</summary>
        public sealed class Shape
        {
            internal string[] Words;    // the whole sentence, blanked
            internal string[] Phrase;   // the quoted phrase, blanked (null when there is none)
            internal string[] Frame;    // the sentence without the quoted phrase, blanked
            internal string[] Math;     // the math's shape (null when there is no math)
        }

        public static Shape Of(string question)
        {
            string text = (question ?? string.Empty).Replace("\\\"", "\"");
            var shape = new Shape();

            // The math's shape: numbers become N, letters V; operators, brackets and commands like \frac stay.
            var math = new StringBuilder();
            foreach (Match m in MathPart.Matches(text))
            {
                math.Append(m.Groups[1].Value).Append(' ');
            }

            shape.Math = math.Length > 0 ? MathTokens(math.ToString()) : null;

            Match quote = Quoted.Match(text);
            shape.Words = Words(text);
            if (quote.Success)
            {
                shape.Phrase = Words(quote.Groups[1].Value);
                shape.Frame = Words(text.Remove(quote.Index, quote.Length));
            }
            return shape;
        }

        /// <summary>How alike two questions are, 0 to 1.</summary>
        public static float Score(Shape a, Shape b)
        {
            float words = a.Phrase != null && b.Phrase != null
                ? QuotedWeight * Ratio(a.Phrase, b.Phrase) + (1f - QuotedWeight) * Ratio(a.Frame, b.Frame)
                : Ratio(a.Words, b.Words);

            // When neither question has real math (none, or just a variable like $n$), the math says nothing about
            // how alike they are: only the words count.
            int mathA = a.Math != null ? a.Math.Length : 0;
            int mathB = b.Math != null ? b.Math.Length : 0;
            if (mathA <= 1 && mathB <= 1)
            {
                return words;
            }

            float math = mathA == 0 || mathB == 0 ? 0f : Ratio(a.Math, b.Math);
            return WordsWeight * words + (1f - WordsWeight) * math;
        }

        // Lower case; math becomes "@", numbers "#", single letters "#" too (a variable is just a blank to fill).
        private static string[] Words(string text)
        {
            string s = MathPart.Replace(text.ToLowerInvariant(), " @ ");
            s = NumberWord.Replace(s, " # ");
            s = Letter.Replace(s, " # ");
            s = NotWord.Replace(s, " ");
            return s.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        }

        private static string[] MathTokens(string math)
        {
            var tokens = new List<string>();
            foreach (Match m in MathToken.Matches(math))
            {
                string t = m.Value;
                if (char.IsDigit(t[0]))
                {
                    tokens.Add("N");
                }
                else if (t.Length == 1 && char.IsLetter(t[0]))
                {
                    tokens.Add("V");
                }
                else
                {
                    tokens.Add(t);
                }
            }
            return tokens.ToArray();
        }

        // 2 x (longest common run of tokens, in order) / (both lengths): 1 for the same sequence, 0 for nothing shared.
        private static float Ratio(string[] a, string[] b)
        {
            if (a.Length == 0 && b.Length == 0)
            {
                return 1f;
            }

            if (a.Length == 0 || b.Length == 0)
            {
                return 0f;
            }

            var row = new int[b.Length + 1];
            for (int i = 1; i <= a.Length; i++)
            {
                int diagonal = 0;
                for (int j = 1; j <= b.Length; j++)
                {
                    int above = row[j];
                    row[j] = a[i - 1] == b[j - 1] ? diagonal + 1 : System.Math.Max(row[j], row[j - 1]);
                    diagonal = above;
                }
            }
            return 2f * row[b.Length] / (a.Length + b.Length);
        }
    }
}
