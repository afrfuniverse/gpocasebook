using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using System.Globalization;

namespace GPOCasebook
{
    internal static partial class PortableReports
    {
        public static void Save(string path, CaseData data, CaseData before, CaseData after, bool details)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html": HtmlReport.Save(path, data, before, after, details); break;
                case ".xlsx": Archive.WriteFile(path, true, f => Excel(f, data, before, after, details)); break;
                case ".pdf": Archive.WriteFile(path, true, f => Pdf(f, data, before, after)); break;
                default: throw new InvalidDataException("Choose HTML, XLSX or PDF.");
            }
        }

        private const string Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string RelRoot = "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
        private const string Mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        private static void Part(ZipArchive zip, string name, string text)
        {
            using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(text);
        }
        private static string Clean(string value)
        {
            var b = new StringBuilder();
            if (value == null) return "";
            for (int i = 0; i < value.Length && b.Length < 32766; i++)
            {
                if (XmlConvert.IsXmlChar(value[i])) b.Append(value[i]);
                else if (Char.IsSurrogatePair(value, i)) { b.Append(value[i]); b.Append(value[++i]); }
            }
            return b.ToString();
        }
        private static void Excel(Stream output, CaseData data, CaseData before, CaseData after, bool details)
        {
            var sheets = new Dictionary<string, List<string[]>>();
            var runs = PolicyRun.From(data);
            sheets["Overview"] = new List<string[]> {
                new[] { "AFRF GPOCasebook", details ? "Private report" : "Shareable summary" },
                new[] { "UTC", data.CapturedUtc }, new[] { "Events", data.Events.Count.ToString() },
                new[] { "Errors", data.Events.Count(e => e.IsError).ToString() },
                new[] { "Warnings", data.Events.Count(e => e.IsWarning).ToString() },
                new[] { "Longest paired run", Insights.Longest(data) },
                new[] { "Collection notes", data.Notes.Count.ToString() } };
            if (details) sheets["Overview"].Add(new[] { "Computer", data.Host });
            sheets["Runs"] = new List<string[]> { new[] { "First observation UTC", "Scope", "Outcome", "Duration" } };
            sheets["Runs"].AddRange(runs.Select(r => new[] { r.Events.First().Utc, r.Scope, r.Outcome, Insights.Duration(r) }));
            sheets["Events"] = new List<string[]> { new[] { "UTC", "Event ID", "Severity", "Observation", "Message" } };
            sheets["Events"].AddRange(data.Events.Select(e => new[] { e.Utc, e.EventNumber, e.Severity, e.Summary, details ? e.Message : "" }));
            if (details)
            {
                sheets["Policies"] = new List<string[]> { new[] { "Policy or setting", "Scope", "Reported state", "Evidence" } };
                sheets["Policies"].AddRange(data.Policies.Select(p => new[] { p.Name, p.Scope, p.State, p.Reason }));
            }
            if (before != null && after != null && before.Id != after.Id)
            {
                sheets["Comparison"] = new List<string[]> { new[] { "Observation", "Before", "After" },
                    new[] { "Captured UTC", before.CapturedUtc, after.CapturedUtc },
                    new[] { "Sources", ComparisonRow.SourceContext(before, after), "" } };
                var rows = ComparisonRow.Build(before, after);
                sheets["Comparison"].AddRange((details ? rows : rows.Take(2)).Select(r => new[] { r.Item, r.Before, r.After }));
            }
            Workbook(output, sheets);
        }

        private static void Workbook(Stream output, Dictionary<string,List<string[]>> sheets, bool numericCounts=false)
        {
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                Part(zip, "_rels/.rels", RelRoot + "<Relationship Id='rId1' Type='" + Relations + "/officeDocument' Target='xl/workbook.xml'/></Relationships>");
                string types = "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='" + Mime + "sheet.main+xml'/>";
                string book = "<workbook xmlns='" + Sheet + "' xmlns:r='" + Relations + "'><sheets>", rel = RelRoot;
                int index = 0;
                foreach (var sheet in sheets)
                {
                    index++;
                    string path = "worksheets/sheet" + index + ".xml";
                    book += "<sheet name='" + sheet.Key + "' sheetId='" + index + "' r:id='rId" + index + "'/>";
                    rel += "<Relationship Id='rId" + index + "' Type='" + Relations + "/worksheet' Target='" + path + "'/>";
                    types += "<Override PartName='/xl/" + path + "' ContentType='" + Mime + "worksheet+xml'/>";
                    using (var stream = zip.CreateEntry("xl/" + path).Open())
                    using (var w = XmlWriter.Create(stream))
                    {
                        w.WriteStartElement("worksheet", Sheet);
                        var rtl = numericCounts && L.Direction == System.Windows.FlowDirection.RightToLeft;
                        w.WriteRaw("<sheetViews><sheetView workbookViewId='0'"+(rtl?" rightToLeft='1'":"")+"><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews>");
                        w.WriteRaw(numericCounts ? "<cols><col min='1' max='4' width='23' customWidth='1'/></cols>" :
                            "<cols><col min='1' max='1' width='38' customWidth='1'/><col min='2' max='3' width='32' customWidth='1'/><col min='4' max='5' width='52' customWidth='1'/></cols>");
                        w.WriteStartElement("sheetData", Sheet);
                        foreach (var row in sheet.Value)
                        {
                            w.WriteStartElement("row", Sheet);
                            foreach (string value in row)
                            {
                                w.WriteStartElement("c", Sheet);
                                int n;
                                if (numericCounts && Int32.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n))
                                {
                                    w.WriteElementString("v", Sheet, n.ToString(CultureInfo.InvariantCulture));
                                }
                                else
                                {
                                    w.WriteAttributeString("t","inlineStr");
                                    w.WriteStartElement("is", Sheet);
                                    w.WriteElementString("t", Sheet, Clean(value));
                                    w.WriteEndElement();
                                }
                                w.WriteEndElement();
                            }
                            w.WriteEndElement();
                        }
                        w.WriteEndElement();
                        if (sheet.Key != "Overview")
                            w.WriteRaw("<autoFilter ref='A1:" + (char)('A' + sheet.Value[0].Length - 1) + sheet.Value.Count + "'/>");
                        w.WriteEndElement();
                    }
                }
                Part(zip, "[Content_Types].xml", types + "</Types>");
                Part(zip, "xl/workbook.xml", book + "</sheets></workbook>");
                Part(zip, "xl/_rels/workbook.xml.rels", rel + "</Relationships>");
            }
        }

        // Single-page executive summary. Only validated timestamps, numbers and built-in labels.
        private static void Pdf(Stream stream, CaseData data, CaseData before, CaseData after)
        {
            var b = new StringBuilder("0.05 0.13 0.22 rg 0 699 595 143 re f\n0.12 0.75 0.66 rg 0 694 595 5 re f\n");
            Action<int,int,int,string> line = (x,pos,size,text) => b.AppendFormat(CultureInfo.InvariantCulture,
                "BT /F1 {0} Tf {1} {2} Td ({3}) Tj ET\n", size, x, pos,
                text.Replace("\\","\\\\").Replace("(","\\(").Replace(")","\\)").Replace("—","N/A"));
            b.Append("1 1 1 rg\n");
            line(42,798,13,"AFRF    /    GPOCasebook                                              GROUP POLICY     /     01");
            line(42,755,26,"Capture summary");
            line(42,725,11,data.CapturedUtc.Substring(0,19).Replace('T',' ') + " UTC     /     Shareable report");
            b.Append("0.05 0.13 0.22 rg\n");
            var runs = PolicyRun.From(data);
            int i = 0;
            foreach (var field in new[] { "Events", "Errors", "Warnings", "Longest run" })
                line(42 + 132 * i++, 651, 11, field);
            i = 0;
            foreach (var value in new[] { data.Events.Count.ToString(), data.Events.Count(e=>e.IsError).ToString(),
                data.Events.Count(e=>e.IsWarning).ToString(), Insights.Longest(data) })
                line(42 + 132 * i++, 621, 20, value);
            line(42,570,16,"Most recent processing activity");
            int y = 541;
            foreach (var r in runs.Take(6))
            {
                line(42,y,11,r.Events.First().Clock + " UTC"); line(152,y,11,r.Scope);
                line(250,y,11,r.Outcome); line(469,y,11,Insights.Duration(r)); y -= 22;
            }
            if (runs.Count == 0) line(42,y,11,"No events available.");
            line(42,383,16,"Most frequent errors and warnings");
            y = 355;
            foreach (var g in data.Events.Where(e=>e.IsError || e.IsWarning).GroupBy(e=>e.Id).OrderByDescending(g=>g.Count()).Take(4))
            {
                line(42,y,11,"ID " + g.Key); line(130,y,11,g.First().Summary); line(469,y,11,"x " + g.Count()); y -= 22;
            }
            if (y == 355) line(42,y,11,"No errors or warnings in the available evidence.");
            if (before != null && after != null && before.Id != after.Id)
            {
                line(42,242,16,"Comparison    /    before and after");
                line(42,217,10,ComparisonRow.SourceContext(before, after));
                line(42,198,10,before.CapturedUtc.Substring(0,19) + " UTC      to      " + after.CapturedUtc.Substring(0,19) + " UTC");
                y = 171;
                foreach (var r in ComparisonRow.Build(before,after).Take(2))
                { line(42,y,11,r.Item.Replace("·","/")); line(198,y,11,r.Before); line(385,y,11,r.After); y -= 21; }
            }
            b.Append("0.03 0.39 0.38 rg\n");
            line(42,90,11,"Policy records   " + data.Policies.Count + "        /        Collection notes   " + data.Notes.Count);
            line(42,65,10,"N/A means no matched start and completion. Counts apply only to the evidence supplied.");
            line(42,45,10,"Names, paths, original messages and case notes are omitted.");
            WritePdf(stream,b.ToString());
        }
        private static void WritePdf(Stream stream, string content)
        {
            Action<string> write = text => { var bytes = Encoding.ASCII.GetBytes(text); stream.Write(bytes,0,bytes.Length); };
            write("%PDF-1.4\n");
            var offsets = new List<long>();
            foreach (var obj in new[] { "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Count 1 /Kids [3 0 R] >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
                "<< /Length " + Encoding.ASCII.GetByteCount(content) + " >>\nstream\n" + content + "endstream" })
            {
                offsets.Add(stream.Position);
                write(offsets.Count + " 0 obj\n" + obj + "\nendobj\n");
            }
            long start = stream.Position;
            write("xref\n0 6\n0000000000 65535 f \n");
            foreach (long offset in offsets) write(offset.ToString("D10",CultureInfo.InvariantCulture) + " 00000 n \n");
            write("trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" + start + "\n%%EOF\n");
        }
    }
}
