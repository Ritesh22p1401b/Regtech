using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using Regtech.Domain.Evidence;
using UglyToad.PdfPig;

namespace Regtech.Infrastructure.Evidence
{
    public sealed class InspectionResult
    {
        public bool Readable { get; set; }
        public string Message { get; set; }
        public int? PageCount { get; set; }
        public int? SheetCount { get; set; }
        public int? RowCount { get; set; }
        public bool? HasTextLayer { get; set; }
    }

    /// <summary>
    /// Type checks (extension + leading bytes + package structure) and a readability check per format.
    /// Nothing here interprets content; it only establishes that a person or a later phase can read it.
    /// </summary>
    public static class EvidenceFileInspector
    {
        public const int MaxZipEntries = 10000;
        public const long MaxZipUncompressedBytes = 500L * 1024 * 1024;
        private const int MaxPdfPages = 5000;

        public static readonly IReadOnlyDictionary<string, EvidenceFileType> AllowedExtensions = new Dictionary<string, EvidenceFileType>(StringComparer.OrdinalIgnoreCase)
        {
            { ".pdf", EvidenceFileType.Pdf },
            { ".docx", EvidenceFileType.Docx },
            { ".xlsx", EvidenceFileType.Xlsx },
            { ".xls", EvidenceFileType.Xls },
            { ".csv", EvidenceFileType.Csv },
            { ".png", EvidenceFileType.Png },
            { ".jpg", EvidenceFileType.Jpeg },
            { ".jpeg", EvidenceFileType.Jpeg }
        };

        public static string ContentTypeOf(EvidenceFileType type)
        {
            switch (type)
            {
                case EvidenceFileType.Pdf: return "application/pdf";
                case EvidenceFileType.Docx: return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
                case EvidenceFileType.Xlsx: return "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                case EvidenceFileType.Xls: return "application/vnd.ms-excel";
                case EvidenceFileType.Csv: return "text/csv";
                case EvidenceFileType.Png: return "image/png";
                case EvidenceFileType.Jpeg: return "image/jpeg";
                default: return "application/octet-stream";
            }
        }

        /// <summary>
        /// Checks that the leading bytes match the type the extension declares. Returns an error message, or null when consistent.
        /// </summary>
        public static string CheckSignature(EvidenceFileType declared, byte[] header, int length)
        {
            bool Starts(params byte[] magic) => length >= magic.Length && !magic.Where((b, i) => header[i] != b).Any();
            switch (declared)
            {
                case EvidenceFileType.Pdf: return Starts(0x25, 0x50, 0x44, 0x46, 0x2D) ? null : "The file is not a PDF.";
                case EvidenceFileType.Docx:
                case EvidenceFileType.Xlsx: return Starts(0x50, 0x4B, 0x03, 0x04) ? null : "The file is not an Office Open XML package.";
                case EvidenceFileType.Xls: return Starts(0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1) ? null : "The file is not a legacy Excel (.xls) file.";
                case EvidenceFileType.Png: return Starts(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A) ? null : "The file is not a PNG image.";
                case EvidenceFileType.Jpeg: return Starts(0xFF, 0xD8, 0xFF) ? null : "The file is not a JPEG image.";
                case EvidenceFileType.Csv:
                    if (length == 0) return "The file is empty.";
                    for (var i = 0; i < length; i++) if (header[i] == 0) return "The file is not a text CSV file.";
                    if (Starts(0x25, 0x50, 0x44, 0x46) || Starts(0x50, 0x4B, 0x03, 0x04) || Starts(0x4D, 0x5A)) return "The file is not a text CSV file.";
                    return null;
                default: return "This file type is not accepted.";
            }
        }

        /// <summary>
        /// Structural check that can reject a file (macro-enabled or malformed packages, ZIP bombs). Returns an error message or null.
        /// </summary>
        public static string CheckStructure(EvidenceFileType type, Stream content)
        {
            if (type != EvidenceFileType.Docx && type != EvidenceFileType.Xlsx) return null;
            try
            {
                using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
                {
                    if (zip.Entries.Count > MaxZipEntries) return "The package has too many parts.";
                    if (zip.Entries.Sum(e => e.Length) > MaxZipUncompressedBytes) return "The package expands to more than 500 MB.";
                    var names = new HashSet<string>(zip.Entries.Select(e => e.FullName), StringComparer.OrdinalIgnoreCase);
                    if (!names.Contains("[Content_Types].xml")) return "The file is not a valid Office document.";
                    if (names.Any(n => n.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
                        return "Macro-enabled documents are not accepted.";
                    var main = type == EvidenceFileType.Docx ? "word/document.xml" : "xl/workbook.xml";
                    if (!names.Contains(main)) return type == EvidenceFileType.Docx ? "The file is not a Word document." : "The file is not an Excel workbook.";
                    return null;
                }
            }
            catch (InvalidDataException)
            {
                return "The package is damaged.";
            }
        }

        /// <summary>Opens the file to establish whether it can be read. Never throws for bad content.</summary>
        public static InspectionResult Inspect(EvidenceFileType type, Stream content)
        {
            try
            {
                switch (type)
                {
                    case EvidenceFileType.Pdf: return InspectPdf(content);
                    case EvidenceFileType.Docx: return InspectDocx(content);
                    case EvidenceFileType.Xlsx: return InspectXlsx(content);
                    case EvidenceFileType.Xls:
                        return new InspectionResult { Readable = true, Message = "Legacy Excel binary format: stored as received; contents are not inspected." };
                    case EvidenceFileType.Csv: return InspectCsv(content);
                    case EvidenceFileType.Png: return InspectPng(content);
                    case EvidenceFileType.Jpeg: return InspectJpeg(content);
                    default: return Unreadable("Unsupported file type.");
                }
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return Unreadable("The file could not be opened (" + Describe(ex) + ").");
            }
        }

        private static string Describe(Exception ex)
        {
            var name = ex.GetType().Name;
            return name.IndexOf("Encrypt", StringComparison.OrdinalIgnoreCase) >= 0 || (ex.Message ?? "").IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0
                ? "password-protected or encrypted"
                : "damaged or not in the expected format";
        }

        private static InspectionResult Unreadable(string message) => new InspectionResult { Readable = false, Message = message };

        private static InspectionResult InspectPdf(Stream content)
        {
            using (var memory = new MemoryStream())
            {
                content.CopyTo(memory);
                using (var pdf = PdfDocument.Open(memory.ToArray()))
                {
                    var pages = pdf.NumberOfPages;
                    if (pages == 0) return Unreadable("The PDF has no pages.");
                    if (pages > MaxPdfPages) return new InspectionResult { Readable = true, PageCount = pages, Message = "Very large PDF: text layer not checked." };
                    var sample = Math.Min(pages, 20);
                    var letters = 0;
                    for (var i = 1; i <= sample; i++) letters += pdf.GetPage(i).Text.Count(char.IsLetter);
                    var hasText = letters >= 20 * sample;
                    return new InspectionResult
                    {
                        Readable = true,
                        PageCount = pages,
                        HasTextLayer = hasText,
                        Message = hasText ? null : "No text layer found (probably scanned). Readable by eye; text extraction will need OCR."
                    };
                }
            }
        }

        private static XmlReader SafeXml(Stream stream) => XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            MaxCharactersInDocument = 200L * 1024 * 1024
        });

        private static InspectionResult InspectDocx(Stream content)
        {
            using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
            using (var xml = SafeXml(zip.GetEntry("word/document.xml").Open()))
            {
                long chars = 0;
                var paragraphs = 0;
                while (xml.Read())
                {
                    if (xml.NodeType != XmlNodeType.Element) continue;
                    if (xml.LocalName == "p") paragraphs++;
                    else if (xml.LocalName == "t") chars += xml.ReadElementContentAsString().Length;
                }
                return new InspectionResult
                {
                    Readable = true,
                    HasTextLayer = chars > 0,
                    Message = chars > 0 ? paragraphs + " paragraph(s)." : "The document contains no text (it may hold only images)."
                };
            }
        }

        private static InspectionResult InspectXlsx(Stream content)
        {
            using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
            {
                int sheets;
                using (var xml = SafeXml(zip.GetEntry("xl/workbook.xml").Open()))
                {
                    sheets = 0;
                    while (xml.Read()) if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "sheet") sheets++;
                }
                var rows = 0;
                foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
                {
                    using (var xml = SafeXml(entry.Open()))
                    {
                        while (xml.Read()) if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "row") rows++;
                    }
                }
                return new InspectionResult { Readable = sheets > 0, SheetCount = sheets, RowCount = rows, Message = sheets > 0 ? null : "The workbook has no sheets." };
            }
        }

        private static InspectionResult InspectCsv(Stream content)
        {
            var encoding = new UTF8Encoding(false, true);
            using (var reader = new StreamReader(content, encoding, true, 81920, leaveOpen: true))
            {
                var rows = 0;
                var nonEmpty = 0;
                string line;
                try
                {
                    while ((line = reader.ReadLine()) != null)
                    {
                        rows++;
                        if (line.Trim().Length > 0) nonEmpty++;
                        if (line.IndexOf('\0') >= 0) return Unreadable("The CSV contains binary data.");
                    }
                }
                catch (DecoderFallbackException)
                {
                    return Unreadable("The CSV is not UTF-8 text. Save it as CSV UTF-8 and upload again.");
                }
                return nonEmpty == 0
                    ? Unreadable("The CSV is empty.")
                    : new InspectionResult { Readable = true, RowCount = rows, HasTextLayer = true };
            }
        }

        private static InspectionResult InspectPng(Stream content)
        {
            var header = ReadBytes(content, 24);
            if (header.Length < 24 || Encoding.ASCII.GetString(header, 12, 4) != "IHDR") return Unreadable("The PNG image is damaged.");
            var width = BigEndian(header, 16);
            var height = BigEndian(header, 20);
            return width > 0 && height > 0
                ? new InspectionResult { Readable = true, Message = "Image " + width + " x " + height + " px. Text in images is not read in this phase." }
                : Unreadable("The PNG image is damaged.");
        }

        private static InspectionResult InspectJpeg(Stream content)
        {
            var reader = new BinaryReader(content);
            if (reader.ReadByte() != 0xFF || reader.ReadByte() != 0xD8) return Unreadable("The JPEG image is damaged.");
            while (content.Position < content.Length)
            {
                if (reader.ReadByte() != 0xFF) return Unreadable("The JPEG image is damaged.");
                var marker = reader.ReadByte();
                while (marker == 0xFF) marker = reader.ReadByte();
                if (marker == 0xD9 || marker == 0xDA) break;
                var length = (reader.ReadByte() << 8) | reader.ReadByte();
                if (length < 2) return Unreadable("The JPEG image is damaged.");
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                {
                    reader.ReadByte();
                    var height = (reader.ReadByte() << 8) | reader.ReadByte();
                    var width = (reader.ReadByte() << 8) | reader.ReadByte();
                    return width > 0 && height > 0
                        ? new InspectionResult { Readable = true, Message = "Image " + width + " x " + height + " px. Text in images is not read in this phase." }
                        : Unreadable("The JPEG image is damaged.");
                }
                content.Seek(length - 2, SeekOrigin.Current);
            }
            return Unreadable("The JPEG image has no frame.");
        }

        private static byte[] ReadBytes(Stream stream, int count)
        {
            var buffer = new byte[count];
            var total = 0;
            int read;
            while (total < count && (read = stream.Read(buffer, total, count - total)) > 0) total += read;
            return total == count ? buffer : buffer.Take(total).ToArray();
        }

        private static int BigEndian(byte[] b, int offset) => (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
    }
}
