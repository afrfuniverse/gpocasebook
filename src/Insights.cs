using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;

namespace GPOCasebook
{
    // Review metadata is deliberately separate from the immutable, version 1 capture.
    internal sealed class Review
    {
        public static readonly string[] Stages = { "Open", "In review", "Resolved" };
        public string Stage = Stages[0];
        public string Note = "";
        public bool Unreadable;
        private static string FileFor(string root, Guid id)
        {
            return Path.Combine(root, "Reviews", id.ToString("N") + ".txt");
        }
        public static Review Load(string root, Guid id)
        {
            string path = FileFor(root, id);
            try
            {
                if (!File.Exists(path)) return new Review();
                using (var stream = File.OpenRead(path))
                using (var r = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (stream.Length > 24000) return Invalid();
                    var review = new Review { Stage = r.ReadLine(), Note = r.ReadToEnd() };
                    return Stages.Contains(review.Stage) && review.Note.Length <= 5000 ? review : Invalid();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)
            { return Invalid(); }
        }
        private static Review Invalid() { return new Review { Stage = "Unreadable", Unreadable = true }; }
        public void Save(string root, Guid id)
        {
            if (Unreadable || !Stages.Contains(Stage) || Note == null || Note.Length > 5000)
                throw new InvalidDataException("Invalid case review.");
            string path = FileFor(root, id);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Archive.WriteFile(path, true, f => {
                byte[] bytes = Encoding.UTF8.GetBytes(Stage + "\n" + Note);
                f.Write(bytes, 0, bytes.Length);
            });
        }
    }

    internal static class Insights
    {
        public static double? Milliseconds(PolicyRun run)
        {
            // Require one matching start and completion in the same correlated activity.
            var starts = run.Events.Where(e => e.Channel == Evidence.Operational && e.Id >= 4000 && e.Id <= 4007).ToList();
            var ends = run.Events.Where(e => e.Channel == Evidence.Operational && e.Id >= 8000 && e.Id <= 8007).ToList();
            if (starts.Count != 1 || ends.Count != 1 || ends[0].Id != starts[0].Id + 4000) return null;
            var a = starts[0];
            var b = ends[0];
            if (String.IsNullOrEmpty(a.Computer) || String.IsNullOrEmpty(a.Activity) ||
                !String.Equals(a.Activity, b.Activity, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(a.Computer, b.Computer, StringComparison.OrdinalIgnoreCase)) return null;
            double ms = (DateTimeOffset.Parse(b.Utc, CultureInfo.InvariantCulture) -
                         DateTimeOffset.Parse(a.Utc, CultureInfo.InvariantCulture)).TotalMilliseconds;
            return ms >= 0 ? (double?)ms : null;
        }
        public static string Time(double? ms)
        {
            if (!ms.HasValue) return "—";
            return ms.Value < 1000 ? ms.Value.ToString("0.##", CultureInfo.InvariantCulture) + " ms" :
                (ms.Value / 1000).ToString("0.###", CultureInfo.InvariantCulture) + " s";
        }
        public static string Longest(CaseData item) { return Time(PolicyRun.From(item).Select(Milliseconds).Max()); }
        public static string Duration(PolicyRun run) { return Time(Milliseconds(run)); }
        public static string Hint(PolicyEvent e)
        {
            if (e == null) return "No event selected";
            switch (e.Id)
            {
                case 1096: return "Check the reported Registry.pol path and error code. Compare the next run for this scope.";
                case 7016: case 6016: return "Match the extension name with its start event and review earlier errors in this activity.";
                case 5312: case 5313: return "Compare the policy list with the RSoP scope and reported filtering reason.";
                case 4016: case 5016: return "Check the extension name and the completion of the entire run.";
                default: return "Check the event details and related activity. Missing evidence does not establish success.";
            }
        }
        public static void Compare(List<ComparisonRow> rows, CaseData a, CaseData b)
        {
            rows.Add(new ComparisonRow { Item = "Longest run", Before = Longest(a), After = Longest(b) });
            var left = a.Events.Where(e => e.IsError || e.IsWarning).ToLookup(e => e.Id);
            var right = b.Events.Where(e => e.IsError || e.IsWarning).ToLookup(e => e.Id);
            foreach (int id in left.Select(g => g.Key).Union(right.Select(g => g.Key)).OrderBy(x => x))
                rows.Add(new ComparisonRow { Item = "Errors / warnings · " + id,
                    Before = left[id].Count().ToString(), After = right[id].Count().ToString() });
        }
    }
}
