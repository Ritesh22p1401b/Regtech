using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Regtech.Domain.Analytics;

namespace Regtech.Infrastructure.Analytics
{
    public sealed class TabularRow
    {
        public TabularRow(int rowNumber, IReadOnlyList<string> cells) { RowNumber = rowNumber; Cells = cells; }
        /// <summary>1-based row number in the file or sheet.</summary>
        public int RowNumber { get; }
        public IReadOnlyList<string> Cells { get; }
        public string Cell(int index) => index >= 0 && index < Cells.Count ? Cells[index] : null;
        public bool IsBlank => Cells.All(string.IsNullOrWhiteSpace);
    }

    public sealed class TabularFormatException : Exception
    {
        public TabularFormatException(string message) : base(message) { }
    }

    /// <summary>
    /// Reads CSV (RFC 4180, UTF-8 with or without BOM) and XLSX (Office Open XML via ZipArchive/XmlReader, DTDs prohibited).
    /// XLSX formulas give their cached values and are never evaluated; date cells come back as ISO text. Pure parsing: no
    /// network, no external entities, bounded memory.
    /// </summary>
    public static class TabularReader
    {
        /// <summary>Largest uncompressed XLSX part read (defends against compression bombs).</summary>
        public const long MaxPartBytes = 200L * 1024 * 1024;

        // ------------------------------------------------------------------ CSV

        public static IReadOnlyList<TabularRow> ReadCsv(Stream content, CsvDelimiter delimiter, int maxRecords)
        {
            var sep = delimiter == CsvDelimiter.Semicolon ? ';' : delimiter == CsvDelimiter.Pipe ? '|' : delimiter == CsvDelimiter.Tab ? '\t' : ',';
            string text;
            try
            {
                using (var reader = new StreamReader(content, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true, bufferSize: 65536, leaveOpen: true))
                    text = reader.ReadToEnd();
            }
            catch (DecoderFallbackException)
            {
                throw new TabularFormatException("The CSV file is not valid UTF-8. Export it as CSV UTF-8.");
            }
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);

            var rows = new List<TabularRow>();
            var cells = new List<string>();
            var cell = new StringBuilder();
            var record = 1;
            var inQuotes = false;
            var quotedCell = false;
            var i = 0;

            void EndCell() { cells.Add(RowCodec.Clean(cell.ToString())); cell.Clear(); quotedCell = false; }
            void EndRecord()
            {
                EndCell();
                var row = new TabularRow(record, cells.ToArray());
                if (!row.IsBlank)
                {
                    if (rows.Count >= maxRecords) throw new TabularFormatException("The file has more than " + (maxRecords - 1) + " data rows; split the extract.");
                    rows.Add(row);
                }
                cells.Clear();
                record++;
            }

            while (i < text.Length)
            {
                var ch = text[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i += 2; continue; }
                        inQuotes = false; i++; continue;
                    }
                    cell.Append(ch); i++; continue;
                }
                if (ch == '"')
                {
                    if (cell.Length == 0 && !quotedCell) { inQuotes = true; quotedCell = true; i++; continue; }
                    throw new TabularFormatException("Row " + record + ": a quote appears inside an unquoted value (RFC 4180).");
                }
                if (quotedCell && ch != sep && ch != '\r' && ch != '\n')
                    throw new TabularFormatException("Row " + record + ": text follows a closing quote (RFC 4180).");
                if (ch == sep) { EndCell(); i++; continue; }
                if (ch == '\r' || ch == '\n')
                {
                    EndRecord();
                    i += ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
                    continue;
                }
                if (cell.Length >= DatasetCatalogue.MaxCellLength * 4) throw new TabularFormatException("Row " + record + ": a value is too long.");
                cell.Append(ch); i++;
            }
            if (inQuotes) throw new TabularFormatException("Row " + record + ": a quoted value is never closed.");
            if (cell.Length > 0 || cells.Count > 0) EndRecord();
            return rows;
        }

        // ------------------------------------------------------------------ XLSX

        private static XmlReaderSettings Settings => new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = false, CloseInput = true
        };

        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        public static IReadOnlyList<string> SheetNames(Stream content) => Guarded(() =>
        {
            using (var zip = Open(content))
                return Sheets(zip).Select(s => s.Name).ToList();
        });

        public static IReadOnlyList<TabularRow> ReadXlsx(Stream content, string sheetName, int maxRecords, out string resolvedSheet)
        {
            string resolved = null;
            var rows = Guarded(() =>
            {
                using (var zip = Open(content))
                {
                    var sheets = Sheets(zip);
                    if (sheets.Count == 0) throw new TabularFormatException("The workbook has no worksheets.");
                    var sheet = string.IsNullOrEmpty(sheetName) ? sheets[0] : sheets.FirstOrDefault(s => s.Name == sheetName);
                    if (sheet == null) throw new TabularFormatException("The workbook has no sheet named '" + sheetName + "'.");
                    resolved = sheet.Name;
                    var shared = SharedStrings(zip);
                    var dateStyles = DateStyles(zip);
                    var date1904 = Date1904(zip);
                    var entry = Entry(zip, sheet.Path) ?? throw new TabularFormatException("Worksheet '" + sheet.Name + "' is missing from the package.");
                    return ReadSheet(entry, shared, dateStyles, date1904, maxRecords);
                }
            });
            resolvedSheet = resolved;
            return rows;
        }

        /// <summary>Malformed XML, a DTD (prohibited) or a damaged package part becomes a format error, never an unhandled exception.</summary>
        private static T Guarded<T>(Func<T> read)
        {
            try { return read(); }
            catch (XmlException) { throw new TabularFormatException("The workbook contains malformed XML or a DTD (not allowed), so it cannot be read."); }
            catch (InvalidDataException) { throw new TabularFormatException("The workbook package is damaged."); }
        }

        private static ZipArchive Open(Stream content)
        {
            try { return new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true); }
            catch (InvalidDataException) { throw new TabularFormatException("The file is not a valid XLSX workbook."); }
        }

        private static ZipArchiveEntry Entry(ZipArchive zip, string path)
        {
            var e = zip.GetEntry(path);
            if (e != null && e.Length > MaxPartBytes) throw new TabularFormatException("A part of the workbook is too large to read.");
            return e;
        }

        private static XmlReader Xml(ZipArchiveEntry entry) => XmlReader.Create(entry.Open(), Settings);

        private sealed class SheetRef { public string Name; public string Path; }

        private static List<SheetRef> Sheets(ZipArchive zip)
        {
            var wb = Entry(zip, "xl/workbook.xml") ?? throw new TabularFormatException("The file is not an XLSX workbook (no xl/workbook.xml).");
            var rels = new Dictionary<string, string>(StringComparer.Ordinal);
            var relEntry = Entry(zip, "xl/_rels/workbook.xml.rels");
            if (relEntry != null)
                using (var x = Xml(relEntry))
                    while (x.Read())
                        if (x.NodeType == XmlNodeType.Element && x.LocalName == "Relationship")
                        {
                            var id = x.GetAttribute("Id");
                            var target = x.GetAttribute("Target") ?? "";
                            if (id == null) continue;
                            target = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
                            rels[id] = target.Replace("\\", "/");
                        }
            var result = new List<SheetRef>();
            using (var x = Xml(wb))
                while (x.Read())
                    if (x.NodeType == XmlNodeType.Element && x.LocalName == "sheet")
                    {
                        var rid = x.GetAttribute("id", RelNs);
                        if (rid != null && rels.TryGetValue(rid, out var path)) result.Add(new SheetRef { Name = x.GetAttribute("name"), Path = path });
                        else if (relEntry == null) result.Add(new SheetRef { Name = x.GetAttribute("name"), Path = "xl/worksheets/sheet" + (result.Count + 1) + ".xml" }); // no package rels: conventional part names
                    }
            return result;
        }

        private static bool Date1904(ZipArchive zip)
        {
            using (var x = Xml(Entry(zip, "xl/workbook.xml")))
                while (x.Read())
                    if (x.NodeType == XmlNodeType.Element && x.LocalName == "workbookPr")
                    {
                        var v = x.GetAttribute("date1904");
                        return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
                    }
            return false;
        }

        private static List<string> SharedStrings(ZipArchive zip)
        {
            var list = new List<string>();
            var entry = Entry(zip, "xl/sharedStrings.xml");
            if (entry == null) return list;
            using (var x = Xml(entry))
            {
                StringBuilder current = null;
                var depthPhonetic = false;
                var advanced = false; // ReadElementContentAsString already moved to the next node
                while (advanced || x.Read())
                {
                    advanced = false;
                    if (x.NodeType == XmlNodeType.Element)
                    {
                        if (x.LocalName == "si") current = new StringBuilder();
                        else if (x.LocalName == "rPh") depthPhonetic = !x.IsEmptyElement;
                        else if (x.LocalName == "t" && current != null && !depthPhonetic && !x.IsEmptyElement) { current.Append(x.ReadElementContentAsString()); advanced = true; }
                    }
                    else if (x.NodeType == XmlNodeType.EndElement)
                    {
                        if (x.LocalName == "rPh") depthPhonetic = false;
                        else if (x.LocalName == "si" && current != null) { list.Add(current.ToString()); current = null; }
                    }
                }
            }
            return list;
        }

        private static readonly HashSet<int> BuiltInDateFormats = new HashSet<int> { 14, 15, 16, 17, 18, 19, 20, 21, 22, 45, 46, 47 };

        /// <summary>Indices of cellXfs whose number format is a date or time.</summary>
        private static HashSet<int> DateStyles(ZipArchive zip)
        {
            var result = new HashSet<int>();
            var entry = Entry(zip, "xl/styles.xml");
            if (entry == null) return result;
            var custom = new Dictionary<int, string>();
            var xfs = new List<int>();
            using (var x = Xml(entry))
            {
                var inCellXfs = false;
                while (x.Read())
                {
                    if (x.NodeType == XmlNodeType.Element && x.LocalName == "numFmt")
                    {
                        if (int.TryParse(x.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) custom[id] = x.GetAttribute("formatCode") ?? "";
                    }
                    else if (x.NodeType == XmlNodeType.Element && x.LocalName == "cellXfs") inCellXfs = !x.IsEmptyElement;
                    else if (x.NodeType == XmlNodeType.EndElement && x.LocalName == "cellXfs") inCellXfs = false;
                    else if (inCellXfs && x.NodeType == XmlNodeType.Element && x.LocalName == "xf")
                        xfs.Add(int.TryParse(x.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var f) ? f : 0);
                }
            }
            for (var i = 0; i < xfs.Count; i++)
                if (BuiltInDateFormats.Contains(xfs[i]) || (custom.TryGetValue(xfs[i], out var code) && IsDateFormat(code))) result.Add(i);
            return result;
        }

        public static bool IsDateFormat(string code)
        {
            var stripped = Regex.Replace(code ?? "", "\"[^\"]*\"|\\[[^\\]]*\\]|\\\\.|_.|\\*.", "");
            return Regex.IsMatch(stripped, "[dmyhs]", RegexOptions.IgnoreCase) && !Regex.IsMatch(stripped, "^[#0.,%E+\\-;() ]*$");
        }

        private static IReadOnlyList<TabularRow> ReadSheet(ZipArchiveEntry entry, List<string> shared, HashSet<int> dateStyles, bool date1904, int maxRecords)
        {
            var rows = new List<TabularRow>();
            using (var x = Xml(entry))
            {
                var lastRow = 0;
                while (x.Read())
                {
                    if (x.NodeType != XmlNodeType.Element || x.LocalName != "row") continue;
                    var rowNumber = int.TryParse(x.GetAttribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var rn) ? rn : lastRow + 1;
                    lastRow = rowNumber;
                    var cells = new SortedDictionary<int, string>();
                    if (!x.IsEmptyElement)
                    {
                        var depth = x.Depth;
                        var nextCol = 0;
                        while (x.Read() && !(x.NodeType == XmlNodeType.EndElement && x.Depth == depth))
                        {
                            if (x.NodeType != XmlNodeType.Element || x.LocalName != "c") continue;
                            var col = ColumnIndex(x.GetAttribute("r")) ?? nextCol;
                            nextCol = col + 1;
                            if (col >= DatasetCatalogue.MaxColumns * 4) throw new TabularFormatException("Row " + rowNumber + ": too many columns.");
                            var type = x.GetAttribute("t") ?? "n";
                            var style = int.TryParse(x.GetAttribute("s"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : 0;
                            string value = null, inline = null;
                            if (!x.IsEmptyElement)
                            {
                                var cDepth = x.Depth;
                                var advanced = false;
                                while ((advanced || x.Read()) && !(x.NodeType == XmlNodeType.EndElement && x.Depth == cDepth))
                                {
                                    advanced = false;
                                    if (x.NodeType != XmlNodeType.Element) continue;
                                    if (x.LocalName == "v" && !x.IsEmptyElement) { value = x.ReadElementContentAsString(); advanced = true; }
                                    else if (x.LocalName == "t" && !x.IsEmptyElement) { inline = (inline ?? "") + x.ReadElementContentAsString(); advanced = true; }
                                }
                            }
                            cells[col] = RowCodec.Clean(CellText(type, value, inline, style, shared, dateStyles, date1904, rowNumber));
                        }
                    }
                    var width = cells.Count == 0 ? 0 : cells.Keys.Max() + 1;
                    var array = new string[width];
                    foreach (var kv in cells) array[kv.Key] = kv.Value;
                    var row = new TabularRow(rowNumber, array);
                    if (row.IsBlank) continue;
                    if (rows.Count >= maxRecords) throw new TabularFormatException("The sheet has more than " + (maxRecords - 1) + " data rows; split the extract.");
                    rows.Add(row);
                }
            }
            return rows;
        }

        private static string CellText(string type, string value, string inline, int style, List<string> shared, HashSet<int> dateStyles, bool date1904, int row)
        {
            switch (type)
            {
                case "s":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0 || i >= shared.Count)
                        throw new TabularFormatException("Row " + row + ": a cell refers to a missing shared string.");
                    return shared[i];
                case "inlineStr": return inline;
                case "str": return value;
                case "b": return value == "1" ? "TRUE" : "FALSE";
                case "e": return value; // an error value (#N/A, …): kept as text, so the field fails validation
                case "d": return value; // ISO 8601 date cell
                default:
                    if (string.IsNullOrEmpty(value)) return null;
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return value;
                    if (dateStyles.Contains(style)) return SerialToIso(number, date1904);
                    return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? FieldParser.Canonical(d) : value;
            }
        }

        public static string SerialToIso(double serial, bool date1904)
        {
            if (serial < 0 || serial > 2958465) return serial.ToString(CultureInfo.InvariantCulture);
            var epoch = date1904 ? new DateTime(1904, 1, 1) : new DateTime(1899, 12, 30); // 1900 system, allowing for the 1900 leap-year quirk (serial ≥ 61)
            var days = Math.Floor(serial);
            var seconds = Math.Round((serial - days) * 86400);
            var dt = epoch.AddDays(days).AddSeconds(seconds);
            return seconds == 0 ? dt.ToString(FieldParser.DateFormat, CultureInfo.InvariantCulture) : dt.ToString(FieldParser.DateTimeFormat, CultureInfo.InvariantCulture);
        }

        private static int? ColumnIndex(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return null;
            var n = 0;
            var any = false;
            foreach (var ch in reference)
            {
                if (ch >= 'A' && ch <= 'Z') { n = n * 26 + (ch - 'A' + 1); any = true; if (n > 16384) return null; }
                else break;
            }
            return any ? n - 1 : (int?)null;
        }
    }
}
