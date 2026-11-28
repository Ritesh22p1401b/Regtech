using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Regtech.Domain.Regulatory;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Regtech.Infrastructure.Documents
{
    public sealed class TextExtractionResult
    {
        public ExtractionStatus Status { get; set; }
        public IReadOnlyList<PageText> Pages { get; set; } = new PageText[0];
        public int PageCount { get; set; }
        public string Message { get; set; }
    }

    /// <summary>Text-layer extraction (no OCR). Scanned PDFs are reported as having no text layer.</summary>
    public static class PdfTextExtractor
    {
        public const int MaxPages = 500;

        /// <summary>Below this many letters per page on average the PDF is treated as image-only.</summary>
        private const int MinLettersPerPage = 20;

        public static TextExtractionResult Extract(byte[] pdf)
        {
            if (pdf == null) throw new ArgumentNullException(nameof(pdf));
            try
            {
                using (var document = PdfDocument.Open(pdf))
                {
                    if (document.NumberOfPages > MaxPages)
                    {
                        return new TextExtractionResult
                        {
                            Status = ExtractionStatus.Failed,
                            PageCount = document.NumberOfPages,
                            Message = "The PDF has more than " + MaxPages + " pages."
                        };
                    }

                    var pages = new List<PageText>();
                    foreach (var page in document.GetPages())
                    {
                        // ContentOrderTextExtractor keeps reading order and line breaks, which the
                        // paragraph segmenter needs.
                        var text = ContentOrderTextExtractor.GetText(page);
                        pages.Add(new PageText(page.Number, Normalise(text)));
                    }

                    var letters = pages.Sum(p => p.Text.Count(char.IsLetter));
                    var hasText = pages.Count > 0 && letters >= MinLettersPerPage * pages.Count;
                    return new TextExtractionResult
                    {
                        Status = hasText ? ExtractionStatus.Extracted : ExtractionStatus.NoTextLayer,
                        Pages = hasText ? pages : (IReadOnlyList<PageText>)new PageText[0],
                        PageCount = pages.Count,
                        Message = hasText ? null : "The PDF has no usable text layer (probably scanned). Transcribe clauses manually."
                    };
                }
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return new TextExtractionResult { Status = ExtractionStatus.Failed, Message = "The PDF could not be read." };
            }
        }

        /// <summary>Plain-text sources (for example text copied from an RBI web page) become one page.</summary>
        public static TextExtractionResult FromPlainText(byte[] utf8)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(utf8);
            }
            catch (DecoderFallbackException)
            {
                return new TextExtractionResult { Status = ExtractionStatus.Failed, Message = "The text file is not valid UTF-8." };
            }
            text = Normalise(text.TrimStart('﻿'));
            return text.Count(char.IsLetter) == 0
                ? new TextExtractionResult { Status = ExtractionStatus.NoTextLayer, Message = "The file contains no text." }
                : new TextExtractionResult { Status = ExtractionStatus.Extracted, Pages = new[] { new PageText(1, text) }, PageCount = 1 };
        }

        private static string Normalise(string text) =>
            (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Replace(' ', ' ');
    }

    /// <summary>Detects the file type from its leading bytes; the extension and the browser's content type are not trusted.</summary>
    public static class FileSignature
    {
        public static bool IsPdf(byte[] content) =>
            content != null && content.Length > 5 && content[0] == 0x25 && content[1] == 0x50 && content[2] == 0x44 && content[3] == 0x46 && content[4] == 0x2D;

        /// <summary>Plain UTF-8 text: no NUL bytes in the first 8 KB.</summary>
        public static bool IsPlainText(byte[] content) =>
            content != null && content.Length > 0 && !content.Take(8192).Contains((byte)0);
    }

    /// <summary>
    /// Stores library source files under a configured folder that is never web-served (App_Data by default).
    /// File names are generated; user-supplied names are kept only as metadata.
    /// </summary>
    public sealed class FileSystemDocumentStore
    {
        private readonly string _root;

        public FileSystemDocumentStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("A storage folder is required.", nameof(root));
            _root = Path.GetFullPath(root);
        }

        public string Save(byte[] content, string extension)
        {
            if (extension != ".pdf" && extension != ".txt") throw new ArgumentException("Unsupported extension.", nameof(extension));
            Directory.CreateDirectory(_root);
            var name = Guid.NewGuid().ToString("N") + extension;
            File.WriteAllBytes(Resolve(name), content);
            return name;
        }

        public byte[] Read(string storedName) => File.ReadAllBytes(Resolve(storedName));

        private string Resolve(string storedName)
        {
            if (string.IsNullOrEmpty(storedName) || storedName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || storedName.Contains(".."))
            {
                throw new ArgumentException("Invalid stored file name.", nameof(storedName));
            }
            var full = Path.GetFullPath(Path.Combine(_root, storedName));
            if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Invalid stored file name.", nameof(storedName));
            }
            return full;
        }
    }
}
