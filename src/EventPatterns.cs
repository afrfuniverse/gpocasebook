using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using static GPOCasebook.L;

namespace GPOCasebook
{
    // Every supported event belongs to Microsoft-Windows-GroupPolicy. The channel,
    // ID and severity form the key within that provider, never the message or host.
    internal enum PatternKind { All, AfterOnly, Both, BeforeOnly, Unknown }

    internal sealed class EventPattern
    {
        internal readonly bool Error;
        internal readonly PolicyEvent Latest;
        public int Number { get; private set; }
        public string Channel { get; private set; }
        public string Level { get { return T(Error ? "Error" : "Warning"); } }
        public int? Before { get; private set; }
        public int? After { get; private set; }
        public int? Difference { get { return After - Before; } }
        public PatternKind Kind { get; private set; }
        public string Status { get { return Label(Kind); } }
        public string FirstCount { get { return Count(Before); } }
        public string LastCount { get { return Count(After); } }
        public string Delta { get { return Difference?.ToString("+0;-0;0",CultureInfo.InvariantCulture) ?? "—"; } }
        private static string Count(int? n)
        {
            return n?.ToString(CultureInfo.InvariantCulture) ?? T("No data");
        }

        internal static string Label(PatternKind kind)
        {
            switch(kind)
            {
                case PatternKind.AfterOnly: return T("Only after");
                case PatternKind.BeforeOnly: return T("Only before");
                case PatternKind.Both: return T("In both");
                case PatternKind.Unknown: return T("Coverage gap");
                default: return T("All patterns");
            }
        }

        private EventPattern(int? before, int? after, PolicyEvent latest)
        {
            Before = before; After = after;
            Latest = latest;
            Error = latest.IsError;
            Number = latest.Id;
            Channel = latest.Channel == Evidence.Operational ? "Operational" : latest.Channel;
            Kind = !Difference.HasValue ? PatternKind.Unknown : before == 0 ? PatternKind.AfterOnly :
                after == 0 ? PatternKind.BeforeOnly : PatternKind.Both;
        }

        internal static List<EventPattern> Build(CaseData before, CaseData after)
        {
            if (before == null || after == null || before.Id == Guid.Empty || after.Id == Guid.Empty || before.Id == after.Id)
                throw new InvalidDataException(T("Choose two distinct captures to compare their latest runs and RSoP observations."));
            var a = before.Events ?? new List<PolicyEvent>();
            var b = after.Events ?? new List<PolicyEvent>();
            var first = new HashSet<string>(a.Select(e => e.Channel));
            var last = new HashSet<string>(b.Select(e => e.Channel));
            var items = a.Select(e => new { Event = e, After = false })
                .Concat(b.Select(e => new { Event = e, After = true }))
                .Where(x => x.Event.IsError || x.Event.IsWarning)
                .GroupBy(x => new { x.Event.Channel, x.Event.Id, x.Event.IsError });
            var list = new List<EventPattern>();
            foreach (var group in items)
            {
                int left = 0, right = 0;
                PolicyEvent latest = null;
                bool fromAfter = false;
                foreach(var e in group)
                {
                    if(e.After) right++; else left++;
                    if(latest == null || (e.After && !fromAfter) ||
                       (e.After == fromAfter && String.CompareOrdinal(e.Event.Utc, latest.Utc) > 0))
                    {
                        latest = e.Event;
                        fromAfter = e.After;
                    }
                }
                // Absence of all events on a channel is not evidence of zero errors.
                list.Add(new EventPattern(first.Contains(group.Key.Channel) ? (int?)left : null,
                    last.Contains(group.Key.Channel) ? (int?)right : null, latest));
            }
            return list.OrderBy(x => x.Kind).ThenByDescending(x => x.Error).ThenByDescending(x => x.Difference)
                .ThenByDescending(x => x.After).ThenBy(x => x.Number).ThenBy(x => x.Channel,StringComparer.Ordinal).ToList();
        }

        internal static string Digits(string raw)
        {
            return new string(raw.Trim().Select(c => c >= '۰' && c <= '۹' ? (char)(c-'۰'+'0') :
                c >= '٠' && c <= '٩' ? (char)(c-'٠'+'0') : c).ToArray());
        }
    }

    // Only the aggregate matrix crosses this boundary. No EventPattern, message, event ID,
    // timestamp, path, channel name, case metadata or user-entered filter text is retained.
    internal sealed class PatternTotals
    {
        private readonly int[,] counts = new int[5,2];
        internal PatternTotals(IEnumerable<EventPattern> patterns)
        {
            foreach(var p in patterns) counts[(int)p.Kind, p.Error ? 0 : 1]++;
        }
        internal int Groups(PatternKind kind, bool error) { return counts[(int)kind,error?0:1]; }
        internal const string Caption = "The report counts visible groups by status and severity. It contains no event IDs or recorded text.";
        internal const string Caution = "A missing channel means there is no count for that side. Different collection periods can change the results.";
        internal string Html()
        {
            string lang = new[]{"en","fa","tr","ru","ar"}[L.Index];
            string dir = L.Direction == System.Windows.FlowDirection.RightToLeft ? "rtl" : "ltr";
            string E(string key) { return WebUtility.HtmlEncode(T(key)); }
            var output = new StringBuilder("<!doctype html><html lang='"+lang+"' dir='"+dir+"'><head><meta charset='utf-8'>");
            output.Append("<meta name='viewport' content='width=device-width, initial-scale=1'><title>AFRF GPOCasebook · ")
                .Append(E("Event patterns")).Append("</title><style>body{background:#edf3f7;color:#132739;font:16px/1.6 'Segoe UI',Tahoma,sans-serif;padding:4vw 2vw}main{max-width:780px;margin:auto;background:white;border-radius:20px;overflow:hidden}header{color:#92ecd5;background:#102438;padding:24px 5%;border-bottom:5px solid #46cdaf}h1{color:white;margin:.3em 0 0}section{padding:10px 5% 22px}table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums}th,td{text-align:center;border-bottom:1px solid #dae4ed;padding:14px 3px}th:first-child{text-align:start}thead{background:#e8f8f6}td{font-weight:600;direction:ltr}</style></head><body><main><header>AFRF GPOCasebook<h1>")
                .Append(E("Event patterns")).Append("</h1></header><section><p>").Append(E(Caption))
                .Append("</p><table><thead><tr><th>").Append(E("Status")).Append("</th><th>").Append(E("Errors"))
                .Append("</th><th>").Append(E("Warnings")).Append("</th></tr></thead><tbody>");
            foreach(PatternKind k in Enum.GetValues(typeof(PatternKind)))
            {
                if(k == PatternKind.All || counts[(int)k,0]+counts[(int)k,1]==0) continue;
                output.Append("<tr><th scope='row'>").Append(WebUtility.HtmlEncode(EventPattern.Label(k)))
                    .Append("</th><td>").Append(Groups(k,true)).Append("</td><td>").Append(Groups(k,false)).Append("</td></tr>");
            }
            return output.Append("</tbody></table><p>").Append(E(Caution)).Append("</p></section></main></body></html>").ToString();
        }
        internal void Save(string path)
        {
            if (!String.Equals(Path.GetExtension(path),".html",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("Choose an HTML file."));
            var bytes = Encoding.UTF8.GetBytes(Html());
            Archive.WriteFile(path,true,s => s.Write(bytes,0,bytes.Length));
        }
    }
}
