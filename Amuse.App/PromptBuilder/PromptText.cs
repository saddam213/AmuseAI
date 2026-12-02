using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TensorStack.WPF.Services;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// The text handling of the Prompt Studio: tidies the reply of a language model into a prompt or a list of prompts, and measures a prompt.
    /// </summary>
    public static partial class PromptText
    {
        private const int SummaryLength = 160;
        private static readonly char[] WrapCharacters = ['"', '\'', '`', '*', '“', '”', ' ', '\t'];
        private static readonly char[] SentenceEnds = ['.', '!', '?'];

        [GeneratedRegex(@"^\s*(?:[-*•]|\(?\d{1,2}[.):])\s+")]
        private static partial Regex ListMarkerRegex { get; }

        [GeneratedRegex(@"^\W*(?:(?:enhanced|improved|rewritten|final|new|variation\s*\d*)\s+)?(?:prompt|variation)\s*\d*\W*?:\s*", RegexOptions.IgnoreCase)]
        private static partial Regex LabelRegex { get; }

        [GeneratedRegex(@"\s*\r?\n\s*")]
        private static partial Regex LineBreakRegex { get; }

        [GeneratedRegex(@"\r?\n[ \t]*\r?\n")]
        private static partial Regex ParagraphRegex { get; }


        /// <summary>
        /// Tidies the reply of a language model that was asked for a single prompt: the thinking, a label such as "Prompt:",
        /// quotes and code fences around it are removed and its lines are joined.
        /// </summary>
        /// <param name="response">The reply.</param>
        public static string Clean(string response)
        {
            var text = Strip(response);
            text = LineBreakRegex.Replace(text, " ");
            return StripLine(text);
        }


        /// <summary>
        /// Gets the prompts of the reply of a language model that was asked for several: the items of a numbered or bulleted list,
        /// otherwise its paragraphs, otherwise its lines. A line that introduces the list is left out.
        /// </summary>
        /// <param name="response">The reply.</param>
        /// <param name="count">The most prompts to return.</param>
        public static List<string> GetList(string response, int count)
        {
            var text = Strip(response);
            var lines = text.Split('\n', StringSplitOptions.TrimEntries);
            List<string> prompts;
            if (lines.Count(x => ListMarkerRegex.IsMatch(x)) > 1)
            {
                // List, a line without a marker continues the item before it
                prompts = [];
                foreach (var line in lines.Where(x => x.Length > 0))
                {
                    if (ListMarkerRegex.IsMatch(line))
                        prompts.Add(line);
                    else if (prompts.Count > 0)
                        prompts[^1] = $"{prompts[^1]} {line}";
                }
            }
            else
            {
                prompts = ParagraphRegex.Split(text)
                    .Select(x => LineBreakRegex.Replace(x.Trim(), " "))
                    .Where(x => x.Length > 0)
                    .ToList();
                if (prompts.Count < 2)
                    prompts = lines.Where(x => x.Length > 0).ToList();
            }

            return prompts
                .Select(StripLine)
                .Where(x => x.Length > 0 && !x.EndsWith(':'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(1, count))
                .ToList();
        }


        /// <summary>
        /// Tidies the reply of a language model that was asked for a single prompt of several lines, the form a prompt skill sets:
        /// the thinking and the code fence around it are removed, its lines are kept.
        /// </summary>
        /// <param name="response">The reply.</param>
        public static string CleanBlock(string response)
        {
            return Strip(response);
        }


        /// <summary>
        /// Determines whether two prompts are the same text, however their lines end.
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        /// <param name="other">The other prompt.</param>
        public static bool IsSame(string prompt, string other)
        {
            return string.Equals(NormalizeLines(prompt), NormalizeLines(other), StringComparison.Ordinal);
        }


        /// <summary>
        /// Removes the thinking and the code fence around the reply of a language model.
        /// </summary>
        /// <param name="response">The reply.</param>
        public static string Strip(string response)
        {
            var text = MarkdownConverter.GetResponseText(response ?? string.Empty).Replace("\r\n", "\n").Trim();
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                var start = text.IndexOf('\n');
                var end = text.LastIndexOf("```", StringComparison.Ordinal);
                text = start >= 0 && end > start ? text[(start + 1)..end] : text.Trim('`');
            }
            return text.Trim();
        }


        /// <summary>
        /// Gets the start of a prompt, its first sentence or its first phrases: enough to tell a language model what the prompt is about.
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        public static string GetSummary(string prompt)
        {
            var text = LineBreakRegex.Replace((prompt ?? string.Empty).Trim(), " ");
            var end = text.IndexOfAny(SentenceEnds);
            if (end > 0 && end < SummaryLength)
                return text[..(end + 1)];
            if (text.Length <= SummaryLength)
                return text;

            // No sentence to end at, the text ends at its last whole phrase or word
            var cut = text.LastIndexOf(',', SummaryLength);
            if (cut <= 0)
                cut = text.LastIndexOf(' ', SummaryLength);

            return text[..(cut > 0 ? cut : SummaryLength)].TrimEnd(',', ' ');
        }


        /// <summary>
        /// Counts the words of a text.
        /// </summary>
        /// <param name="text">The text.</param>
        public static int CountWords(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return 0;

            return text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length;
        }


        /// <summary>
        /// Gets a text with every line ending as a line feed.
        /// </summary>
        /// <param name="text">The text.</param>
        private static string NormalizeLines(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }


        /// <summary>
        /// Removes the list marker, the label and the quotes around a prompt.
        /// </summary>
        /// <param name="line">The line.</param>
        private static string StripLine(string line)
        {
            var text = ListMarkerRegex.Replace(line ?? string.Empty, string.Empty);
            text = text.Trim(WrapCharacters);
            text = LabelRegex.Replace(text, string.Empty);
            return text.Trim(WrapCharacters);
        }
    }
}
