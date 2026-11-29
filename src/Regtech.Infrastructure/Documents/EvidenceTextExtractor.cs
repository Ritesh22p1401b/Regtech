using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using Regtech.Domain.Evidence;
using Regtech.Domain.Regulatory;

namespace Regtech.Infrastructure.Documents
{
    /// <summary>
    /// On-demand text extraction from evidence originals (no OCR). PDF uses the text layer, CSV is read as UTF-8,
    /// DOCX yields its body text. Other types are reported as not extracted. The caller verifies integrity first.
    /// </summary>
    public static class EvidenceTextExtractor
    {
        /// <summary>Largest decompressed document.xml read from a DOCX.</summary>
        public const long MaxDocxXmlBytes = 50L * 1024 * 1024;

        public static bool Supports(EvidenceFileType type) =>
            type == EvidenceFileType.Pdf || type == EvidenceFileType.Csv || type == EvidenceFileType.Docx;

        public static TextExtractionResult Extract(EvidenceFileType type, byte[] content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            switch (type)
            {
                case EvidenceFileType.Pdf:
                    return PdfTextExtractor.Extract(content);
                case EvidenceFileType.Csv:
                    return PdfTextExtractor.FromPlainText(content);
                case EvidenceFileType.Docx:
                    return Docx(content);
                default:
                    return new TextExtractionResult
                    {
                        Status = ExtractionStatus.Failed,
                        Message = "Text is not extracted from " + type + " files yet (spreadsheet and image extraction, including OCR, arrive in Phase 9)."
                    };
            }
        }

        private static TextExtractionResult Docx(byte[] content)
        {
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(content, false), ZipArchiveMode.Read))
                {
                    var entry = zip.GetEntry("word/document.xml");
                    if (entry == null) return Failed("The document has no body part.");
                    if (entry.Length > MaxDocxXmlBytes) return Failed("The document body is too large to extract.");

                    var text = new StringBuilder();
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
                    using (var stream = entry.Open())
                    using (var reader = XmlReader.Create(stream, settings))
                    {
                        while (reader.Read())
                        {
                            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t")
                            {
                                text.Append(reader.ReadElementContentAsString());
                                continue;
                            }
                            if (reader.NodeType == XmlNodeType.Element && (reader.LocalName == "tab")) text.Append('\t');
                            if (reader.NodeType == XmlNodeType.Element && (reader.LocalName == "br" || reader.LocalName == "cr")) text.Append('\n');
                            if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "p") text.Append('\n');
                        }
                    }
                    var result = text.ToString().Trim();
                    return result.Count(char.IsLetter) == 0
                        ? new TextExtractionResult { Status = ExtractionStatus.NoTextLayer, Message = "The document contains no text." }
                        : new TextExtractionResult { Status = ExtractionStatus.Extracted, Pages = new[] { new PageText(1, result) }, PageCount = 1 };
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is NotSupportedException)
            {
                return Failed("The document could not be read.");
            }
        }

        private static TextExtractionResult Failed(string message) =>
            new TextExtractionResult { Status = ExtractionStatus.Failed, Message = message };
    }
}
