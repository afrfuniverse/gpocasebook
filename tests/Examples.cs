using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;

namespace GPOCasebook
{
    internal static class Examples
    {
        internal static CaseData Sample(bool after) { return SampleData.Sample(after); }

        internal static void Render(string destination, string archiveRoot)
        {
            Directory.CreateDirectory(destination);
            var app = new Application();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var archive = new Archive(archiveRoot);
            var workbench = new Workbench(archive);
            var before = Sample(false);
            workbench.Show(before);
            RenderWindow(workbench.View, (FrameworkElement)workbench.View.Content, destination, "overview.png", 1440, 900);
            ((TabControl)workbench.View.FindName("Tabs")).SelectedIndex = 1;
            RenderWindow(workbench.View, (FrameworkElement)workbench.View.Content, destination, "timeline.png", 1600, 900);

            var after = Sample(true);
            archive.Save(before);
            archive.Save(after);
            var options = new[] { new ArchiveEntry(before), new ArchiveEntry(after) };
            var earlier = (ComboBox)workbench.View.FindName("BeforePicker");
            var later = (ComboBox)workbench.View.FindName("AfterPicker");
            earlier.ItemsSource = options;
            later.ItemsSource = options;
            earlier.SelectedIndex = 0;
            later.SelectedIndex = 1;
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!later.IsEnabled && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(10);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            }
            if (!later.IsEnabled) throw new InvalidOperationException("The comparison could not be opened for its screenshot.");
            workbench.ShowComparison(before, after);
            ((TabControl)workbench.View.FindName("Tabs")).SelectedIndex = 3;
            RenderWindow(workbench.View, (FrameworkElement)workbench.View.Content, destination, "comparison.png", 1600, 900);

            foreach (var locale in new[] { 0, 1, 2, 3, 4 })
            {
                L.Index = locale;
                L.Light = locale == 1 || locale == 3;
                var localized = new Workbench(archive);
                var name = new[]{"en","fa","tr","ru","ar"}[locale];
                var summary = ComparisonSummary.Create(before,after);
                foreach (var extension in new[]{".xlsx",".pdf",".html"})
                    PortableReports.SaveCounts(Path.Combine(destination,"counts-"+name+extension),summary);
                foreach (var view in new[]{localized.CreateCountsDialog(summary),localized.CreateDocumentationDialog(true)})
                {
                    var box=(FrameworkElement)view.Content;
                    view.Content=null;
                    var outer=new Border{Child=box,Background=view.Background,FlowDirection=L.Direction};
                    view.Content=outer;
                    int width=(int)view.Width-16;
                    outer.Measure(new Size(width,Double.PositiveInfinity));
                    RenderWindow(view,outer,destination,(view.Title==L.T("Share counts")?"counts-":"about-")+name+".png",width,(int)Math.Ceiling(outer.DesiredSize.Height));
                }
                var patterns=localized.CreatePatternDialog(before,after);
                RenderWindow(patterns,(FrameworkElement)patterns.Content,destination,"patterns-"+name+".png",1024,664);
                var monitor=EventPattern.Build(before,after);
                new PatternTotals(monitor).Save(Path.Combine(destination,"patterns-"+name+".html"));
                if(locale==0)continue;
                localized.Show(before);
                var content = (FrameworkElement)localized.View.Content;
                content.FlowDirection = L.Direction;
                RenderWindow(localized.View, content, destination, new[] { "", "fa", "tr", "ru", "ar" }[locale] + ".png", 1366, 810);
            }
            L.Index = 0;
            L.Light = false;
            PortableReports.Save(Path.Combine(destination,"summary.pdf"), before, before, after, false);
            PortableReports.Save(Path.Combine(destination,"summary.xlsx"), before, before, after, false);
            PortableReports.Save(Path.Combine(destination,"details.xlsx"), before, before, after, true);
            var domain = new DomainWindow(workbench.View, archive);
            string[] hosts = { "lab-dc01.example.test", "lab-win11.example.test", "lab-win12.example.test" };
            ((TextBox)domain.View.FindName("DomainName")).Text = "example.test";
            domain.SetComputers(hosts, "example.test");
            var grid = (DataGrid)domain.View.FindName("Computers");
            var rows = grid.Items.Cast<DomainComputerRow>().ToArray();
            rows[0].Reading = new DomainReading(hosts[0], "Saved", "Capture saved to the archive.", Sample(true));
            var partial = Sample(false);
            partial.Policies.Clear();
            rows[1].Reading = new DomainReading(hosts[1], "Partial", "Computer RSoP could not be read with this account.", partial);
            rows[2].Reading = new DomainReading(hosts[2], "Unavailable", "Event Log and Computer RSoP could not connect.");
            foreach (var row in rows) row.Included = true;
            grid.SelectedItem = rows[1];
            ((TextBlock)domain.View.FindName("Status")).Text = "Sample scan · 2 captures saved · 1 without a capture";
            RenderWindow(domain.View, (FrameworkElement)domain.View.Content, destination, "domain-scan.png", 1600, 900);
        }

        private static void RenderWindow(Window window, FrameworkElement content, string destination, string name, int width, int height)
        {
            if (content is Grid grid) grid.Background = window.Background;
            var size = new Size(width, height);
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(destination, name))) encoder.Save(stream);
        }

    }
}
