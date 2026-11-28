using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Regtech.Domain.Regulatory
{
    public sealed class PageText
    {
        public PageText(int pageNumber, string text)
        {
            PageNumber = pageNumber;
            Text = text ?? string.Empty;
        }

        public int PageNumber { get; }
        public string Text { get; }
    }

    public sealed class ClauseCandidate
    {
        public string Reference { get; set; }
        public string Heading { get; set; }
        public int PageNumber { get; set; }
        public int Sequence { get; set; }
        public string Text { get; set; }
    }

    /// <summary>
    /// Deterministic split of extracted text into numbered paragraphs, the citation unit of RBI
    /// directions. A line opens paragraph N only if it reads "N. text" and N follows the previous
    /// paragraph number, so dates, list items and cross-references don't break paragraphs.
    /// Output is always a Draft for a reviewer to check against the source.
    /// </summary>
    public static class ClauseSegmenter
    {
        public const string PreambleReference = "Preamble";

        private static readonly Regex Paragraph = new Regex(@"^\s*(\d{1,3})\.\s+(\S.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex Chapter = new Regex(@"^\s*CHAPTER\s+([IVXLC]+|\d+)\b.*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex PageFurniture = new Regex(@"^\s*(\d{1,4}|Page\s+\d+(\s+of\s+\d+)?)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static IReadOnlyList<ClauseCandidate> Segment(IEnumerable<PageText> pages)
        {
            var result = new List<ClauseCandidate>();
            ClauseCandidate current = null;
            var lines = new List<string>();
            string heading = null;
            var lastNumber = 0;
            var expectHeadingTitle = false;

            void Close()
            {
                if (current == null) return;
                current.Text = string.Join("\n", lines).Trim();
                if (current.Text.Length > 0) result.Add(current);
                current = null;
                lines.Clear();
            }

            foreach (var page in pages.OrderBy(p => p.PageNumber))
            {
                foreach (var raw in page.Text.Replace("\r\n", "\n").Split('\n'))
                {
                    var line = raw.TrimEnd();
                    if (line.Trim().Length == 0) { expectHeadingTitle = false; continue; }
                    if (PageFurniture.IsMatch(line)) continue;

                    if (Chapter.IsMatch(line))
                    {
                        Close();
                        heading = line.Trim();
                        expectHeadingTitle = true;
                        continue;
                    }

                    var match = Paragraph.Match(line);
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var number) && number == lastNumber + 1)
                    {
                        Close();
                        lastNumber = number;
                        expectHeadingTitle = false;
                        current = new ClauseCandidate
                        {
                            Reference = number.ToString(),
                            Heading = heading,
                            PageNumber = page.PageNumber,
                            Sequence = result.Count + 1
                        };
                        lines.Add(line.Trim());
                        continue;
                    }

                    if (expectHeadingTitle && current == null && line.Trim().Length <= 120)
                    {
                        heading = heading + " - " + line.Trim();
                        expectHeadingTitle = false;
                        continue;
                    }

                    if (current == null)
                    {
                        current = new ClauseCandidate
                        {
                            Reference = lastNumber == 0 ? PreambleReference : lastNumber + " (continued)",
                            Heading = heading,
                            PageNumber = page.PageNumber,
                            Sequence = result.Count + 1
                        };
                    }
                    lines.Add(line.Trim());
                }
            }
            Close();

            for (var i = 0; i < result.Count; i++) result[i].Sequence = i + 1;
            return result;
        }
    }

    /// <summary>
    /// Finds candidate obligation sentences by modal wording. The output is the source sentence
    /// itself (whitespace normalised), never a paraphrase, and is only a suggestion for review.
    /// </summary>
    public static class ObligationCandidateFinder
    {
        public const string RuleName = "modal-verb-sentence/v1";

        private static readonly Regex Modal = new Regex(@"\b(shall|must|should|is required to|are required to)\b",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex SentenceBreak = new Regex(@"(?<=[.;])\s+(?=[A-Z(])|\n(?=\s*\(([a-z]{1,3}|[ivx]{1,5}|\d{1,2})\)\s)",
            RegexOptions.CultureInvariant);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.CultureInvariant);

        public static IReadOnlyList<string> Find(string clauseText)
        {
            if (string.IsNullOrWhiteSpace(clauseText)) return new string[0];
            return SentenceBreak.Split(clauseText)
                .Where(s => s != null)
                .Select(s => Whitespace.Replace(s, " ").Trim())
                .Where(s => s.Length >= 20 && Modal.IsMatch(s))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
    }
}
