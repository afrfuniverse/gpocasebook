using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Media;
using static GPOCasebook.L;

namespace GPOCasebook
{
    // This is the entire data boundary for the counts-only report. No original text or case objects.
    internal sealed class ComparisonSummary
    {
        internal const string Title = "Event counts";
        internal const string Scope = "Only error and warning counts from the two selected captures are included.";
        internal const string Note = "No data means there were no events to count. It does not mean zero errors.";
        private readonly int?[] errors, warnings;
        private ComparisonSummary(CaseData a, CaseData b)
        {
            errors = new[] { Count(a, true), Count(b, true) };
            warnings = new[] { Count(a, false), Count(b, false) };
        }

        private static int? Count(CaseData data, bool error)
        {
            if (data.Events == null || data.Events.Count == 0) return null;
            return data.Events.Count(e => error ? e.IsError : e.IsWarning);
        }

        internal static ComparisonSummary Create(CaseData before, CaseData after)
        {
            if (before == null || after == null || before.Id == after.Id ||
                before.Id == Guid.Empty || after.Id == Guid.Empty)
                throw new InvalidDataException(T("Choose two distinct captures to compare their latest runs and RSoP observations."));
            return new ComparisonSummary(before,after);
        }

        private static string[] Values(string title, int?[] v)
        {
            var diff = v[1] - v[0];
            return new[] { T(title), v[0]?.ToString(CultureInfo.InvariantCulture) ?? T("No data"),
                v[1]?.ToString(CultureInfo.InvariantCulture) ?? T("No data"),
                diff?.ToString("+0;-0;0",CultureInfo.InvariantCulture) ?? T("No data") };
        }

        internal List<string[]> Rows()
        {
            return new List<string[]> {
                new[] { T("Severity"), T("Before"), T("After"), T("Difference") },
                Values("Errors",errors), Values("Warnings",warnings)
            };
        }
    }

    internal static partial class PortableReports
    {
        internal static void SaveCounts(string path, ComparisonSummary summary)
        {
            if (summary == null) throw new ArgumentNullException("summary");
            var rows = summary.Rows();
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html":
                    Archive.WriteFile(path,true,s => {
                        var content = CountsHtml(rows);
                        var bytes = Encoding.UTF8.GetBytes(content);
                        s.Write(bytes,0,bytes.Length);
                    });
                    break;
                case ".xlsx":
                    Archive.WriteFile(path,true,s => Workbook(s,
                        new Dictionary<string,List<string[]>> { { T(ComparisonSummary.Title), rows } },true));
                    break;
                case ".pdf":
                    Archive.WriteFile(path,true,s => WritePdf(s,CountsPdf(rows)));
                    break;
                default: throw new InvalidDataException("Choose HTML, XLSX or PDF.");
            }
        }

        private static string CountsHtml(List<string[]> rows)
        {
            var dir = L.Direction == FlowDirection.RightToLeft ? "rtl" : "ltr";
            var lang = new[] { "en","fa","tr","ru","ar" }[L.Index];
            string title = WebUtility.HtmlEncode(T(ComparisonSummary.Title));
            var h = new StringBuilder("<!doctype html><html lang='"+lang+"' dir='"+dir+"'><meta charset='utf-8'>");
            h.Append("<meta name='viewport' content='width=device-width, initial-scale=1'><title>"+title+" · AFRF GPOCasebook</title>");
            h.Append("<style>*{box-sizing:border-box}body{background:#edf3f7;color:#132739;font:16px/1.6 'Segoe UI',Tahoma,sans-serif;margin:0;padding:5vw 3vw}main{max-width:780px;margin:auto;background:white;border-radius:20px;overflow:hidden;border:1px solid #d6e0e8}header{background:#102438;color:#fff;padding:26px 5%;border-bottom:5px solid #46cdaf}b{color:#92ecd5;letter-spacing:1px}h1{margin:.5em 0 0;font-size:30px}section{padding:10px 5% 20px}table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums}th,td{text-align:center;border-bottom:1px solid #dae4ed;padding:18px 3px}th:first-child{text-align:start}thead{color:#50647a}td{font-weight:600;direction:ltr}td:last-child{background:#e8f8f6}p{color:#465f75}small{display:block;margin:20px 0 5px;color:#516378}@media(max-width:540px){section{padding:8px}table{font-size:13px}th,td{overflow-wrap:anywhere}}@media print{body{padding:0}header,b{color:#102438}}</style>");
            h.Append("<main><header><b dir='ltr'>AFRF &nbsp; / &nbsp; GPOCasebook</b><h1>"+title+"</h1></header><section><p>");
            h.Append(WebUtility.HtmlEncode(T(ComparisonSummary.Scope))).Append("</p><table>");
            for (int i=0;i<rows.Count;i++)
            {
                if(i==0)h.Append("<thead>");
                h.Append("<tr>");
                for(int j=0;j<4;j++){
                    var value=WebUtility.HtmlEncode(rows[i][j]);
                    h.Append(i==0?"<th scope='col'>"+value+"</th>":j==0?"<th scope='row'>"+value+"</th>":"<td><bdi>"+value+"</bdi></td>");
                }
                h.Append("</tr>");
                if(i==0)h.Append("</thead><tbody>");
            }
            return h.Append("</tbody></table><small>").Append(WebUtility.HtmlEncode(T(ComparisonSummary.Note)))
                .Append("</small></section></main></html>").ToString();
        }

        private static string CountsPdf(List<string[]> rows)
        {
            var b = new StringBuilder("0.05 0.13 0.22 rg 0 665 595 177 re f\n0.12 0.75 0.66 rg 0 660 595 5 re f\n1 1 1 rg\n");
            bool rtl = L.Direction == FlowDirection.RightToLeft;
            PdfLabel(b,"AFRF    /    GPOCasebook",42,792,510,14,false);
            PdfLabel(b,T(ComparisonSummary.Title),42,726,510,30,rtl);
            b.Append("0.05 0.13 0.22 rg\n");
            PdfLabel(b,T(ComparisonSummary.Scope),42,613,510,13,rtl);
            b.Append("0.91 0.95 0.97 rg 42 514 511 48 re f\n0.91 0.98 0.96 rg ");
            b.Append(rtl ? "42" : "430").Append(" 354 123 160 re f\n");
            b.Append("0.78 0.85 0.88 rg 42 434 511 1 re f 42 354 511 1 re f\n0.05 0.13 0.22 rg\n");
            int[] x={53,201,321,441},width={139,109,108,102},baseline={532,470,390};
            for(int i=0;i<3;i++)
                for(int j=0;j<4;j++)
                    PdfLabel(b,rows[i][j],rtl?595-x[j]-width[j]:x[j],baseline[i],width[j],i==0?12:j==0?15:19,rtl);
            b.Append("0.23 0.33 0.44 rg\n");
            PdfLabel(b,T(ComparisonSummary.Note),42,302,510,11,rtl);
            return b.ToString();
        }

        // Standard PDF text for Latin ASCII and numbers. Windows shapes the other labels,
        // preserving joined scripts offline without embedding system fonts or identifying metadata.
        private static void PdfLabel(StringBuilder b,string label,int left,int baseline,int width,int size,bool rtl)
        {
            var inv=CultureInfo.InvariantCulture;
            if(label.All(c=>c>=32&&c<=126)){
                int start=rtl?left+width-(int)(label.Length*size*.59):left;
                string safe=label.Replace("\\","\\\\").Replace("(","\\(").Replace(")","\\)");
                b.AppendFormat(inv,"BT /F1 {0} Tf {1} {2} Td ({3}) Tj ET\n",size,start,baseline,safe);
                return;
            }
            var formatted=new FormattedText(label,inv,L.Direction,new Typeface("Segoe UI"),size,Brushes.Black,1);
            double scale=Math.Min(1,width/Math.Max(1,formatted.Width));
            var path=formatted.BuildGeometry(new Point()).GetFlattenedPathGeometry(.16,ToleranceType.Absolute);
            var bounds=path.Bounds;
            double offset=left-scale*bounds.X+(rtl?width-scale*bounds.Width:0);
            Action<Point,string> point=(p,op)=>b.AppendFormat(inv,"{0:0.##} {1:0.##} {2}\n",
                offset+p.X*scale,baseline+(formatted.Baseline-p.Y)*scale,op);
            foreach(var figure in path.Figures){
                point(figure.StartPoint,"m");
                foreach(var seg in figure.Segments){
                    if(seg is PolyLineSegment lines) foreach(var p in lines.Points)point(p,"l");
                    else if(seg is LineSegment line)point(line.Point,"l");
                }
                b.Append("h\n");
            }
            b.Append("f*\n");
        }
    }
}
