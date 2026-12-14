using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using static GPOCasebook.L;

namespace GPOCasebook
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool verify = args.Length == 2 && args[0] == "--verify-ui";
            try
            {
                var app = new Application();
                bool openDomain = (args.Length == 1 || args.Length == 2) && args[0] == "--domain";
                string family = PackageIdentity.CurrentFamily();
                if (openDomain && args.Length == 2)
                {
                    if (!PackageIdentity.IsValidFamily(args[1]) ||
                        (family != null && !String.Equals(family, args[1], StringComparison.OrdinalIgnoreCase)))
                        throw new ArgumentException("The domain window received an invalid package family.");
                    family = args[1];
                }
                var archive = new Archive(Archive.PathForFamily(family));
                if (!verify) L.Load(archive.FolderPath);
                var workbench = new Workbench(archive, openDomain, family);
                if (verify)
                {
                    var domain = new DomainWindow(workbench.View, archive);
                    var help = workbench.CreateDocumentationDialog(false);
                    var about = workbench.CreateDocumentationDialog(true);
                    if (((TextBlock)workbench.View.FindName("CaseTitle")).Text != "No capture open" ||
                        domain.View.FindName("Start") == null ||
                        !((StackPanel)help.Content).Children.OfType<TextBox>().Single().Text.Contains("Scan computers in a domain") ||
                        !((StackPanel)about.Content).Children.OfType<TextBox>().Single().Text.Contains("MIT License"))
                        throw new InvalidOperationException("The workbench did not load its starting view and documentation.");
                    File.WriteAllText(args[1], "PASS empty workbench, domain window, Help and MIT license.");
                    return 0;
                }
                return app.Run(workbench.View);
            }
            catch (Exception e)
            {
                if (verify) File.WriteAllText(args[1], e.ToString());
                else MessageBox.Show("AFRF GPOCasebook could not open.\n\n" + e.Message,
                    "AFRF GPOCasebook", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }

    internal sealed partial class Workbench
    {
        private readonly Archive archive;
        private readonly string packageFamily;
        private const string ProjectUrl = "https://github.com/afrfuniverse/gpocasebook";
        private List<ArchiveEntry> entries = new List<ArchiveEntry>();
        private CaseData current;
        private CaseData comparedBefore;
        private CaseData comparedAfter;
        private bool busy;
        private bool updating;
        private int unreadable;
        private readonly Brush Error = BrushOf("#FFAAA2");
        private readonly Brush Warm = BrushOf("#FFD389");
        private readonly Brush Success = BrushOf("#7ADACD");
        private readonly Brush Muted = BrushOf("#9DB0C6");

        public Window View { get; private set; }

        public Workbench(Archive archive, bool openDomainOnStart = false, string packageFamily = null)
        {
            this.archive = archive;
            this.packageFamily = packageFamily;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Workbench.xaml"))
                View = L.WindowFrom(stream);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GPOCasebook.png"))
                View.Icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            At<Image>("AppMark").Source = View.Icon;

            View.Loaded += async (sender, e) =>
            {
                await Run("Opening archive…", async () =>
                {
                    await RefreshArchive();
                    Status("Ready");
                });
                if (openDomainOnStart) await OpenDomain();
            };
            At<Button>("DomainButton").Click += async (sender, e) => await OpenDomain();
            At<Button>("HelpButton").Click += (sender, e) => ShowDocumentation(false);
            At<Button>("AboutButton").Click += (sender, e) => ShowDocumentation(true);
            At<Button>("RefreshArchiveButton").Click += async (sender, e) => await Run("Refreshing archive…", async () =>
            {
                await RefreshArchive();
                Status("Archive refreshed");
            });
            At<Button>("CaptureButton").Click += async (sender, e) => await Run("Reading Windows Group Policy evidence…", async () =>
            {
                var captured = await Task.Run(() => Capture.Local());
                Show(captured);
                Status(captured.Events.Count + " events and " + captured.Policies.Count + " RSoP records collected");
            });
            At<Button>("ImportButton").Click += async (sender, e) => await Import();
            At<Button>("ArchiveButton").Click += async (sender, e) => await SaveCase();
            At<Button>("ExportButton").Click += async (sender, e) => await Export();
            At<Button>("OpenArchiveButton").Click += async (sender, e) => await Run("Opening archive folder…", () =>
            {
                Directory.CreateDirectory(archive.FolderPath);
                Process.Start(new ProcessStartInfo(archive.FolderPath) { UseShellExecute = true });
                Status("Archive folder opened");
                return Task.CompletedTask;
            });
            At<TextBox>("ArchiveSearch").TextChanged += (sender, e) => RefreshList();
            At<ListBox>("ArchiveList").SelectionChanged += async (sender, e) =>
            {
                if (updating || busy) return;
                var selected = At<ListBox>("ArchiveList").SelectedItem as ArchiveEntry;
                if (selected == null || (current != null && current.Id == selected.Id)) return;
                await Run("Opening saved capture…", async () =>
                {
                    Show(await Task.Run(() => archive.Load(selected.Id)));
                    Status("Saved capture opened");
                });
            };
            At<ComboBox>("RunPicker").SelectionChanged += (sender, e) => SelectRun();
            At<DataGrid>("Timeline").SelectionChanged += (sender, e) => ShowEvent(At<DataGrid>("Timeline").SelectedItem as PolicyEvent);
            At<ComboBox>("BeforePicker").SelectionChanged += async (sender, e) => await UpdateComparison();
            At<ComboBox>("AfterPicker").SelectionChanged += async (sender, e) => await UpdateComparison();
            Configure();
            Text("CaseTitle", T("No capture open"));
            Text("CaseMetadata", T("Collect from this PC, import evidence, or scan selected domain computers."));
            Text("ComputerStatus", T("Unavailable"));
            Text("UserStatus", T("Unavailable"));
            Text("EventCount", "—");
            Text("EventHeadline", T("Select a capture to review its evidence"));
            Text("PolicyHint", T("Open a capture to review resultant policies."));
            Text("CompareHint", T("Open a capture to select a baseline and follow-up."));
            RefreshList();
            UpdateActions();
        }

        private T At<T>(string name) where T : class { return (T)View.FindName(name); }
        private void Text(string name, string value) { At<TextBlock>(name).Text = value; }
        private void Status(string value) { Text("StatusBar", T(value)); }

        private async Task OpenDomain()
        {
            await Run("Domain scan open…", async () =>
            {
                new DomainWindow(View, archive, packageFamily).Show();
                await RefreshArchive();
                Status("Archive refreshed");
            });
        }

        private static string ResourceText(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        private void ShowDocumentation(bool about)
        {
            var dialog = CreateDocumentationDialog(about);
            dialog.Owner = View;
            dialog.ShowDialog();
        }

        internal Window CreateDocumentationDialog(bool about)
        {
            var dialog = Dialog(T(about ? "About AFRF GPOCasebook" : "AFRF GPOCasebook Help"), 707, false);
            var form = (StackPanel)dialog.Content;
            form.Children.Add(new TextBlock
            {
                Text = about ? "AFRF GPOCasebook " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) : T("Review Group Policy evidence"),
                FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8)
            });
            if (about)
            {
                form.Children.Add(new TextBlock
                {
                    Text = T("Developed by Alireza Foroughifar · MIT License"),
                    Foreground = Muted, Margin = new Thickness(0, 0, 0, 10)
                });
                var link = new Button { Content = T("GitHub"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 11) };
                link.Click += (sender, e) =>
                {
                    try { Process.Start(new ProcessStartInfo(ProjectUrl) { UseShellExecute = true }); }
                    catch (Exception error) { MessageBox.Show(dialog, error.Message, "Open GitHub"); }
                };
                var links = new WrapPanel();
                links.Children.Add(link);
                foreach (var pair in new Dictionary<string, string> {
                    {"LinkedIn","https://www.linkedin.com/in/alireza-foroughifar/"},
                    {"Instagram","https://www.instagram.com/alirezafrf/"}, {"Facebook","https://www.facebook.com/Alirezafrf/"},
                    {"X","https://x.com/AlirezaFRF"}, {"Threads","https://www.threads.com/@alirezafrf"} })
                {
                    var social = new Button { Content = pair.Key, Margin = new Thickness(4,0,0,11) };
                    social.Click += (sender, e) => {
                        try { Process.Start(new ProcessStartInfo(pair.Value) { UseShellExecute = true }); }
                        catch (Exception ex) { MessageBox.Show(dialog, ex.Message, pair.Key); }
                    };
                    links.Children.Add(social);
                }
                form.Children.Add(links);
            }
            var text = new TextBox
            {
                Text = about ? ResourceText("LICENSE.txt") : T("Quick guide") + "\n\n" + ResourceText("Help.txt"), IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = Math.Max(235, Math.Min(about ? 385 : 520, SystemParameters.WorkArea.Height - 230)),
                FontFamily = new FontFamily(about ? "Consolas" : "Segoe UI"), Padding = new Thickness(11)
            };
            form.Children.Add(text);
            var close = new Button
            {
                Content = T("Close"), IsCancel = true, IsDefault = true,
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 11, 0, 0)
            };
            close.Click += (sender, e) => dialog.Close();
            form.Children.Add(close);
            return dialog;
        }

        private async Task Import()
        {
            string[] files = new string[0];
            string rsop = null;
            var dialog = Dialog(T("Import Group Policy evidence"), 465);
            var form = (StackPanel)dialog.Content;
            form.Children.Add(new TextBlock { Text = T("Select Windows event exports, an RSoP XML report, or both."),
                Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 13) });
            var events = new Button { Content = T("Choose event files"), HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(13, 6, 13, 6), Margin = new Thickness(0, 0, 0, 5) };
            var result = new Button { Content = T("Choose gpresult XML"), HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(13, 6, 13, 6), Margin = new Thickness(0, 9, 0, 5) };
            var eventsLabel = new TextBlock { Text = T("No event export selected"), Foreground = Muted, TextWrapping = TextWrapping.Wrap };
            var resultLabel = new TextBlock { Text = T("No RSoP report selected"), Foreground = Muted, TextWrapping = TextWrapping.Wrap };
            var confirm = new Button { Content = T("Open capture"), IsDefault = true, IsEnabled = false };
            var title = new TextBox { Text = T("Imported Group Policy capture"), MaxLength = 110, Padding = new Thickness(5) };
            events.Click += (sender, e) =>
            {
                var picker = new OpenFileDialog { Multiselect = true, Filter = "Windows events (*.evtx;*.xml)|*.evtx;*.xml",
                    Title = "Select Group Policy event exports" };
                if (picker.ShowDialog(dialog) != true) return;
                if (picker.FileNames.Length > 8)
                {
                    MessageBox.Show(dialog, "Select up to eight event files per capture.", "Import files");
                    return;
                }
                files = picker.FileNames;
                eventsLabel.Text = files.Length + " event file(s) selected";
                confirm.IsEnabled = true;
            };
            result.Click += (sender, e) =>
            {
                var picker = new OpenFileDialog { Filter = "RSoP XML (*.xml)|*.xml", Title = "Select a gpresult /x report" };
                if (picker.ShowDialog(dialog) != true) return;
                rsop = picker.FileName;
                resultLabel.Text = Path.GetFileName(rsop);
                confirm.IsEnabled = true;
            };
            form.Children.Add(events);
            form.Children.Add(eventsLabel);
            form.Children.Add(result);
            form.Children.Add(resultLabel);
            form.Children.Add(new TextBlock { Text = T("Capture name"), Margin = new Thickness(0, 12, 0, 4) });
            form.Children.Add(title);
            AddDialogButtons(dialog, confirm);
            if (dialog.ShowDialog() != true) return;
            string label = String.IsNullOrWhiteSpace(title.Text) ? "Imported Group Policy capture" : title.Text.Trim();
            await Run("Reading the selected evidence…", async () =>
            {
                Show(await Task.Run(() => Capture.Import(files, rsop, label)));
                Status("Evidence imported");
            });
        }

        private async Task SaveCase()
        {
            if (current == null) return;
            var saved = current;
            var dialog = Dialog(T("Save to archive"), 420);
            var form = (StackPanel)dialog.Content;
            form.Children.Add(new TextBlock { Text = T("Capture name"), Margin = new Thickness(0, 0, 0, 5) });
            var title = new TextBox { Text = saved.Title, MaxLength = 110, Padding = new Thickness(6) };
            form.Children.Add(title);
            AddDialogButtons(dialog, new Button { Content = T("Save capture"), IsDefault = true });
            dialog.Loaded += (sender, e) => { title.Focus(); title.SelectAll(); };
            if (dialog.ShowDialog() != true) return;

            await Run("Saving capture to the archive…", async () =>
            {
                string previous = saved.Title;
                saved.Title = String.IsNullOrWhiteSpace(title.Text) ? previous : title.Text.Trim();
                try { await Task.Run(() => archive.Save(saved)); }
                catch { saved.Title = previous; throw; }
                await RefreshArchive();
                Text("CaseTitle", saved.Title);
                Status("Capture saved to the local archive");
            });
        }

        private async Task Export()
        {
            var item = current;
            if (item == null) return;
            var dialog = Dialog(T("Export report"), 465);
            var form = (StackPanel)dialog.Content;
            form.Children.Add(new TextBlock { Text = T("PDF always contains a one-page summary. Details apply to HTML and Excel only."),
                Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            var details = new CheckBox { Content = T("Include original messages, paths and policy names"), Foreground = BrushOf("#E9EFF8") };
            form.Children.Add(details);
            var before = comparedBefore;
            var after = comparedAfter;
            var comparison = new CheckBox { Content = T("Include the selected comparison"), IsChecked = true,
                IsEnabled = before != null && after != null, Foreground = BrushOf("#E9EFF8"), Margin = new Thickness(0, 8, 0, 0) };
            form.Children.Add(comparison);
            AddDialogButtons(dialog, new Button { Content = T("Choose save location"), IsDefault = true });
            if (dialog.ShowDialog() != true) return;
            var picker = new SaveFileDialog { AddExtension = true, Filter = "HTML (*.html)|*.html|Excel (*.xlsx)|*.xlsx|PDF (*.pdf)|*.pdf",
                FileName = "AFRF-GPOCasebook-" + item.CapturedUtc.Substring(0, 10) };
            if (picker.ShowDialog(View) != true) return;
            bool includeDetails = details.IsChecked == true;
            bool includeComparison = comparison.IsEnabled && comparison.IsChecked == true;
            await Run("Saving…", async () =>
            {
                await Task.Run(() => PortableReports.Save(picker.FileName, item,
                    includeComparison ? before : null, includeComparison ? after : null, includeDetails));
                Status("Report saved as " + Path.GetFileName(picker.FileName));
            });
        }

        private Window Dialog(string title, int width, bool owned = true)
        {
            var form = new StackPanel { Margin = new Thickness(20) };
            var dialog = new Window { Owner = owned ? View : null, Title = title, Width = width, SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = BrushOf("#121D2B"), Foreground = BrushOf("#E9EFF8"), FlowDirection = L.Direction, FontSize = 13,
                ShowInTaskbar = false, Content = form };
            dialog.Resources.MergedDictionaries.Add(View.Resources);
            return dialog;
        }

        private static void AddDialogButtons(Window dialog, Button confirm)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 17, 0, 0) };
            var cancel = new Button { Content = T("Cancel"), IsCancel = true, Padding = new Thickness(13, 6, 13, 6),
                Margin = new Thickness(0, 0, 8, 0) };
            confirm.Padding = new Thickness(13, 6, 13, 6);
            confirm.Click += (sender, e) => dialog.DialogResult = true;
            row.Children.Add(cancel);
            row.Children.Add(confirm);
            ((StackPanel)dialog.Content).Children.Add(row);
        }

        private async Task Run(string state, Func<Task> action)
        {
            if (busy) return;
            busy = true;
            Status(state);
            UpdateActions();
            try { await action(); }
            catch (Exception e)
            {
                Status("The operation could not be completed");
                MessageBox.Show(View, e.Message, "AFRF GPOCasebook", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { busy = false; UpdateActions(); }
        }

        private async Task RefreshArchive()
        {
            int skipped = 0;
            entries = await Task.Run(() => archive.List(out skipped));
            unreadable = skipped;
            RefreshList();
            if (current != null) ResetComparison();
        }

        private void RefreshList()
        {
            string query = At<TextBox>("ArchiveSearch").Text.Trim();
            var visible = entries.Where(entry => (entry.Display + " " + entry.StageLabel).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            updating = true;
            var list = At<ListBox>("ArchiveList");
            list.ItemsSource = visible;
            list.SelectedItem = current == null ? null : visible.FirstOrDefault(entry => entry.Id == current.Id);
            updating = false;
            History(visible);
            string count = T("Captures") + "   " + visible.Count;
            Text("ArchiveCount", count + (unreadable > 0 ? "\n" + unreadable + " unreadable file(s)" : ""));
        }

        internal void Show(CaseData data)
        {
            demoAfter = null;
            comparedBefore = comparedAfter = null;
            current = data;
            Overview(data);
            Text("CaseTitle", data.Title);
            Text("CaseSource", T(data.Source));
            Text("CaseMetadata", data.Host + "   ·   " + data.CapturedUtc.Substring(0, 16).Replace('T', ' ') + " UTC");
            List<PolicyRun> runs = PolicyRun.From(data);
            SetScope(runs, "Computer", "ComputerStatus");
            SetScope(runs, "User", "UserStatus");
            Text("EventCount", data.Events.Count.ToString(CultureInfo.InvariantCulture) +
                "  ·  " + data.Events.Count(e => e.IsError) + " " + T("Errors"));
            var warnings = At<TextBlock>("Warnings");
            warnings.Text = String.Join("  ", data.Notes.Distinct());
            warnings.Visibility = warnings.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            var picker = At<ComboBox>("RunPicker");
            picker.ItemsSource = runs;
            picker.SelectedItem = runs.FirstOrDefault(r => r.Events.Any(e => e.IsError)) ?? runs.FirstOrDefault();
            SelectRun();
            At<DataGrid>("PolicyGrid").ItemsSource = data.Policies;
            Text("PolicyHint", T(data.Policies.Count == 0 ? "No RSoP policy records are available for this capture." :
                "The RSoP snapshot reports resultant settings separately from the event timeline."));
            At<TabControl>("Tabs").SelectedIndex = 0;
            RefreshList();
            ResetComparison();
            UpdateActions();
        }

        private void SetScope(List<PolicyRun> runs, string scope, string name)
        {
            var recent = runs.FirstOrDefault(x => x.Scope == scope);
            string state = recent == null ? "Unavailable" : recent.Outcome;
            var text = At<TextBlock>(name);
            text.Text = T(state);
            text.ToolTip = recent == null ? "No run with this scope was identified" : recent.Label;
            text.Foreground = state.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ? Error :
                state.IndexOf("warning", StringComparison.OrdinalIgnoreCase) >= 0 ? Warm :
                state == "Completed" ? Success : Muted;
        }

        private void SelectRun()
        {
            var run = At<ComboBox>("RunPicker").SelectedItem as PolicyRun;
            var timeline = At<DataGrid>("Timeline");
            timeline.ItemsSource = run == null ? null : run.Events;
            timeline.SelectedItem = run == null ? null : run.Events.FirstOrDefault(e => e.IsError) ?? run.Events[0];
            ShowEvent(timeline.SelectedItem as PolicyEvent);
        }

        private void ShowEvent(PolicyEvent e)
        {
            Text("EventHeadline", T(e == null ? "No event selected" : e.Summary));
            Text("Hint", e == null ? "" : T(Insights.Hint(e)));
            Text("EventProvenance", e == null ? "" : (e.Channel == Evidence.Operational ? "GroupPolicy/Operational" : e.Channel) +
                "   ·   Event " + e.Id + "   ·   Record " + (e.Record == 0 ? "unavailable" : e.Record.ToString()) +
                "\n" + e.Utc + (e.Activity.Length == 0 ? "\nActivity ID unavailable" : "\nActivity " + e.Activity));
            Text("EventMessage", e == null ? "" : String.IsNullOrEmpty(e.Message) ? "Windows message unavailable. Recorded fields appear below." : e.Message);
            At<ItemsControl>("EventFields").ItemsSource = e == null ? null : e.Fields;
        }

        private void ResetComparison()
        {
            var earlier = comparedBefore == null ? null : At<ComboBox>("BeforePicker").SelectedItem as ArchiveEntry;
            var later = comparedAfter == null ? null : At<ComboBox>("AfterPicker").SelectedItem as ArchiveEntry;
            var options = new List<ArchiveEntry> { new ArchiveEntry(current) };
            if (demoAfter != null) options.Add(new ArchiveEntry(demoAfter));
            options.AddRange(entries.Where(item => item.Id != current.Id));
            updating = true;
            var before = At<ComboBox>("BeforePicker");
            var after = At<ComboBox>("AfterPicker");
            before.ItemsSource = options;
            after.ItemsSource = options;
            before.SelectedItem = earlier == null ? null : options.FirstOrDefault(item => item.Id == earlier.Id);
            after.SelectedItem = later == null ? options[0] :
                options.FirstOrDefault(item => item.Id == later.Id) ?? options[0];
            updating = false;
            if (comparedBefore == null || comparedAfter == null ||
                (before.SelectedItem as ArchiveEntry)?.Id != comparedBefore.Id ||
                (after.SelectedItem as ArchiveEntry)?.Id != comparedAfter.Id)
                ShowComparison(null, null);
        }

        private async Task UpdateComparison()
        {
            if (updating || busy || current == null) return;
            var left = At<ComboBox>("BeforePicker").SelectedItem as ArchiveEntry;
            var right = At<ComboBox>("AfterPicker").SelectedItem as ArchiveEntry;
            if (left == null || right == null || left.Id == right.Id)
            {
                ShowComparison(null, null);
                return;
            }
            await Run("Comparing captures…", async () =>
            {
                ShowComparison(await Task.Run(() => Resolve(left.Id)), await Task.Run(() => Resolve(right.Id)));
                Status("Comparison ready");
            });
        }

        private CaseData Resolve(Guid id)
        {
            if (current.Id == id) return current;
            if (demoAfter != null && id == demoAfter.Id) return demoAfter;
            return archive.Load(id);
        }

        internal void ShowComparison(CaseData before, CaseData after)
        {
            comparedBefore = before;
            comparedAfter = after;
            comparisons = null;
            if (before == null || after == null)
            {
                Text("CompareHint", T("Choose two distinct captures to compare their latest runs and RSoP observations."));
                FilterComparison();
                return;
            }
            var context = T(ComparisonRow.SourceContext(before, after));
            if (String.CompareOrdinal(before.CapturedUtc, after.CapturedUtc) > 0)
                context += " " + T("The Before capture has a later capture time.");
            Text("CompareHint", context + " " + T("Missing means absent from that report."));
            comparisons = ComparisonRow.Build(before, after);
            FilterComparison();
        }

        private void UpdateActions()
        {
            foreach (string name in new[] { "DomainButton", "CaptureButton", "ImportButton", "OpenArchiveButton",
                "RefreshArchiveButton", "HelpButton", "AboutButton" })
                At<Button>(name).IsEnabled = !busy;
            At<ListBox>("ArchiveList").IsEnabled = !busy;
            At<Button>("Demo").IsEnabled = !busy;
            At<Button>("Theme").IsEnabled = !busy;
            At<ComboBox>("Language").IsEnabled = !busy;
            At<ComboBox>("BeforePicker").IsEnabled = !busy && current != null;
            At<ComboBox>("AfterPicker").IsEnabled = !busy && current != null;
            bool saved = current != null && entries.Any(x => x.Id == current.Id);
            var button = At<Button>("ArchiveButton");
            button.Content = T(saved ? "In archive" : "Save to archive");
            button.IsEnabled = !busy && current != null && !saved && (current.Events.Count > 0 || current.Policies.Count > 0);
            At<Button>("ExportButton").IsEnabled = !busy && current != null && (current.Events.Count > 0 || current.Policies.Count > 0);
        }

        private static Brush BrushOf(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromInvariantString(L.Color(color));
            brush.Freeze();
            return brush;
        }
    }
}
