using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace GPOCasebook
{
    internal static class SampleData
    {
        internal static CaseData Sample(bool after)
        {
            string kind = after ? "after" : "before";
            var result = CaseData.Create(L.T(after ? "After repair" : "LocalGPO registry error"), L.T("Sample data"));
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("demo-" + kind + ".xml"))
            {
                result.Events = Evidence.LatestEvents(XDocument.Load(stream).Root.Elements()
                    .Select(e => Evidence.ParseEvent(e, null)).Where(e => e != null));
            }
            result.CapturedUtc = result.Events.Last().Utc;
            result.Policies.Add(new PolicyRecord { Name = "Local Group Policy", Scope = "Computer",
                State = after ? "Applied" : "Listed", Reason = after ? "Sample RSoP records an application order." :
                    "Sample RSoP does not record successful application." });
            result.Policies.Add(new PolicyRecord { Name = "Workstation preferences", Scope = "User",
                State = "Applied", Reason = "Sample RSoP records an application order." });
            return result;
        }
    }
}
