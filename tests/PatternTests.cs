using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GPOCasebook
{
    internal static partial class Tests
    {
        private static void PatternTests()
        {
            Test("Group event IDs by channel and severity, sort, reverse and preserve repeated counts",()=>{
                var a=CaseData.Create("a","test");
                var b=CaseData.Create("b","test");
                var first=new PolicyEvent{Id=6016,Channel=Evidence.Operational,Level=3,Utc="2026-03-01T18:44:09Z"};
                a.Events.Add(first);
                a.Events.Add(new PolicyEvent{Id=6016,Channel=Evidence.Operational,Level=2});
                a.Events.Add(new PolicyEvent{Id=6016,Channel="System",Level=3});
                b.Events.Add(new PolicyEvent{Id=6016,Channel=Evidence.Operational,Level=3,Utc="2026-03-02T18:45:20Z"});
                b.Events.Add(new PolicyEvent{Id=6016,Channel=Evidence.Operational,Level=3,Utc="2026-03-02T18:44:09Z"});
                b.Events.Add(new PolicyEvent{Id=1096,Channel="System",Level=3});
                b.Events.Add(new PolicyEvent{Id=5016,Channel="System",Level=4});
                var items=EventPattern.Build(a,b);
                Require(items.Count==4 && items.Count(x=>x.Number==6016)==3,"Channel or severity conflated");
                Require(items[0].Number==1096 && items[0].Error && items[0].Kind==PatternKind.AfterOnly && items[0].Delta=="+1","Missing after-only");
                var both=items.Single(x=>x.Kind==PatternKind.Both);
                Require(!both.Error&&both.Before==1&&both.After==2&&both.Latest==b.Events[0],"Bad counts or latest event");
                Require(items.Count(x=>x.Kind==PatternKind.BeforeOnly&&x.Difference==-1)==2,"Missed disappearing patterns");
                Require(EventPattern.Build(b,a).Single(x=>x.Kind==PatternKind.Both).Delta=="-1","Reverse delta");
                Require(a.Events[0]==first && a.Events.Count==3 && b.Events.Count==4,"Capture changed");
            });
            Test("No channel, empty input and reversed cases preserve unknowns",()=>{
                var a=Examples.Sample(false);
                var b=Examples.Sample(true);
                var none=CaseData.Create("empty","synthetic");
                var items=EventPattern.Build(a,b);
                Require(items.Single(x=>x.Number==1096).Kind==PatternKind.Unknown,"Missing System channel appeared repaired");
                Require(items.Single(x=>x.Number==7016).Kind==PatternKind.BeforeOnly,"Comparable channel not recognized");
                Require(EventPattern.Build(a,none).All(x=>x.Before==1&&x.After==null&&x.Difference==null),"Missing data shown as zero");
                Require(EventPattern.Build(none,a).All(x=>x.Before==null&&x.After==1&&x.Difference==null),"Reverse missing data");
                Require(EventPattern.Build(none,b).Count==0,"Invented errors");
                foreach(var alt in new[]{null,a}) {
                    try { EventPattern.Build(a,alt); throw new Exception("Invalid pair accepted"); }
                    catch(InvalidDataException){}
                }
            });
            Test("Exported HTML contains visible group totals only, never raw evidence",()=>{
                var a=Examples.Sample(false);
                var b=Examples.Sample(true);
                var x=a.Events.First(e=>e.Id==7016);
                x.Message=x.Activity=x.Computer=x.Channel=a.Title="DO-NOT-INCLUDE";
                b.Events.Add(x);
                b.Events.Add(x);
                var items=EventPattern.Build(a,b).Where(p=>p.Kind==PatternKind.Both);
                var totals=new PatternTotals(items);
                Require(totals.Groups(PatternKind.Both,true)==1 && totals.Groups(PatternKind.Unknown,true)==0,"Expected groups, not occurrences");
                string path=Path.Combine(Root,"event-patterns.html");
                totals.Save(path);
                string html=File.ReadAllText(path);
                Require(!new[]{"DO-NOT-INCLUDE","7016","1096","<script",x.Utc}.Any(html.Contains)&&html.Contains("In both")&&html.Contains("<td>1</td>"),"Privacy or group count");
                try{totals.Save(Path.Combine(Root,"event-patterns.txt"));throw new Exception("Invalid extension accepted");}
                catch(InvalidDataException){}
            });
            Test("Demo, five locales, two themes, ID filters, severity, reset and clearing selection",()=>{
                try{
                    for(int i=0;i<10;i++){
                        L.Index=i%5;L.Light=i>=5;
                        var workbench=new Workbench(new Archive(Path.Combine(Root,"patterns"+i)));
                        var launch=(Button)workbench.View.FindName("EventPatterns");
                        Require(!launch.IsEnabled,"Stale patterns");
                        workbench.Demo();
                        Require(launch.IsEnabled && launch.Content.ToString()==L.T("Event patterns"),"Missing localized action");
                        var dialog=workbench.CreatePatternDialog(Examples.Sample(false),Examples.Sample(true));
                        Require(dialog.FlowDirection==L.Direction && (L.Index==0)==(dialog.Title=="Event patterns"),"Language not applied");
                        var grid=(DataGrid)dialog.FindName("PatternRows");
                        var query=(TextBox)dialog.FindName("PatternQuery");
                        var severity=(ComboBox)dialog.FindName("PatternSeverity");
                        var export=(Button)dialog.FindName("PatternSave");
                        void Press(string name){ ((Button)dialog.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
                        Require(grid.Items.Count==2 && grid.IsReadOnly,"Wrong group count");
                        Press("PatternUnknown");
                        Require(grid.Items.Count==1 && ((EventPattern)grid.SelectedItem).Number==1096,"Unknown filter");
                        Press("PatternAll");
                        foreach(var digits in new[]{"۷۰۱۶","٧٠١٦","7016"}){
                            query.Text=digits;
                            Require(grid.Items.Count==1&&((EventPattern)grid.SelectedItem).Number==7016,"ID filter");
                        }
                        severity.SelectedIndex=2;
                        Require(grid.Items.Count==0&&!export.IsEnabled,"Warning filter");
                        Press("PatternReset");
                        Require(grid.Items.Count==2&&query.Text==""&&severity.SelectedIndex==0&&export.IsEnabled,"Reset");
                        foreach(var key in new[]{"All patterns","Coverage gap","Export totals",PatternTotals.Caption,PatternTotals.Caution,Workbench.PatternHelp})
                            Require((L.Index==0)==(L.T(key)==key),"Missing translation "+key);
                        workbench.ShowComparison(null,null);
                        Require(!launch.IsEnabled,"Stale comparison");
                    }
                }finally{L.Index=0;L.Light=false;}
            });
        }
    }
}
