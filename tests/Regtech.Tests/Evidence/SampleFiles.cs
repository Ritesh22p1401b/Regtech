using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Regtech.Domain.Evidence;
using Regtech.Infrastructure.Evidence;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Regtech.Tests.Evidence
{
    /// <summary>Small synthetic files of each accepted type. No real bank data.</summary>
    internal static class SampleFiles
    {
        public static byte[] Pdf(string text = "SYNTHETIC EVIDENCE: cash balance register extract for test purposes only.")
        {
            var builder = new PdfDocumentBuilder();
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            var page = builder.AddPage(PageSize.A4);
            page.AddText(text, 11, new PdfPoint(40, 780), font);
            page.AddText("Second line of synthetic text so the text layer is clearly present.", 11, new PdfPoint(40, 760), font);
            return builder.Build();
        }

        /// <summary>Starts like a PDF but is not one.</summary>
        public static byte[] CorruptPdf() => Encoding.ASCII.GetBytes("%PDF-1.7\n%garbage that is not a PDF body\n" + new string('x', 200));

        public static byte[] Csv(string body = "date,branch,amount\n2026-07-01,BR001,100.00\n2026-07-02,BR001,250.50\n") =>
            new UTF8Encoding(false).GetBytes(body);

        public static byte[] Latin1Csv() => new byte[] { (byte)'n', (byte)'a', (byte)'m', (byte)'e', 10, (byte)'J', 0xE9, (byte)'r', (byte)'o', (byte)'m', 0xE9, 10 };

        /// <summary>A Windows executable header (MZ) used to impersonate other types.</summary>
        public static byte[] Executable()
        {
            var bytes = new byte[256];
            bytes[0] = 0x4D;
            bytes[1] = 0x5A;
            return bytes;
        }

        public static byte[] Png(int width = 3, int height = 2)
        {
            var bytes = new byte[33];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
            BigEndian(width).CopyTo(bytes, 16);
            BigEndian(height).CopyTo(bytes, 20);
            return bytes;
        }

        public static byte[] Jpeg(int width = 4, int height = 5)
        {
            return new byte[]
            {
                0xFF, 0xD8,
                0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,           // APP0, length 4
                0xFF, 0xC0, 0x00, 0x0B, 0x08,                 // SOF0, length 11, precision 8
                (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
                0x01, 0x01, 0x11, 0x00,
                0xFF, 0xD9
            };
        }

        public static byte[] Xls()
        {
            var bytes = new byte[512];
            new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }.CopyTo(bytes, 0);
            return bytes;
        }

        public static byte[] Docx(string text = "Synthetic board note for testing.", bool withMacros = false, bool withContentTypes = true)
        {
            return Zip(zip =>
            {
                if (withContentTypes) Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
                Add(zip, "word/document.xml",
                    "<?xml version=\"1.0\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
                    "<w:p><w:r><w:t>" + text + "</w:t></w:r></w:p><w:p><w:r><w:t>Second paragraph.</w:t></w:r></w:p></w:body></w:document>");
                if (withMacros) Add(zip, "word/vbaProject.bin", "not really macros");
            });
        }

        public static byte[] Xlsx(int rows = 3)
        {
            return Zip(zip =>
            {
                Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
                Add(zip, "xl/workbook.xml",
                    "<?xml version=\"1.0\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheets>" +
                    "<sheet name=\"Sheet1\" sheetId=\"1\"/><sheet name=\"Sheet2\" sheetId=\"2\"/></sheets></workbook>");
                var sheet = new StringBuilder("<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
                for (var i = 1; i <= rows; i++) sheet.Append("<row r=\"" + i + "\"><c r=\"A" + i + "\"><v>" + i + "</v></c></row>");
                sheet.Append("</sheetData></worksheet>");
                Add(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
            });
        }

        /// <summary>An xlsx whose XML declares a DTD (XXE attempt). The inspector must refuse to process it.</summary>
        public static byte[] XlsxWithDtd()
        {
            return Zip(zip =>
            {
                Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\"?><Types/>");
                Add(zip, "xl/workbook.xml", "<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY e SYSTEM \"file:///c:/windows/win.ini\">]><workbook><sheets><sheet name=\"&e;\"/></sheets></workbook>");
            });
        }

        private static byte[] Zip(Action<ZipArchive> build)
        {
            using (var memory = new MemoryStream())
            {
                using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true)) build(zip);
                return memory.ToArray();
            }
        }

        private static void Add(ZipArchive zip, string name, string content)
        {
            var entry = zip.CreateEntry(name);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false))) writer.Write(content);
        }

        private static byte[] BigEndian(int value) => new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };

        public static string Sha256(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create()) return LocalFileEvidenceStore.Hex(sha.ComputeHash(bytes));
        }
    }

    /// <summary>A malware scanner substitute that returns a fixed result and counts calls.</summary>
    internal sealed class FakeScanner : IMalwareScanner
    {
        public MalwareScanStatus Result { get; set; } = MalwareScanStatus.Clean;
        public int Calls { get; private set; }
        public string Name => "Fake scanner (tests)";
        public bool IsConfigured => true;

        public MalwareScanResult Scan(string localPath)
        {
            Calls++;
            if (!File.Exists(localPath)) throw new InvalidOperationException("Scanner was given a path that does not exist.");
            return new MalwareScanResult { Status = Result, Engine = Name, Detail = Result == MalwareScanStatus.Infected ? "Synthetic test detection." : null };
        }
    }
}
