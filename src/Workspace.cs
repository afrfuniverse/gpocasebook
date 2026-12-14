using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading.Tasks;
using static GPOCasebook.L;

namespace GPOCasebook
{
    internal sealed partial class Workbench
    {
        private List<ComparisonRow> comparisons;
        private CaseData demoAfter;
        internal void Demo()
        {
            var before = SampleData.Sample(false);
            var after = SampleData.Sample(true);
            Show(before);
            demoAfter = after;
            ResetComparison();
            updating = true;
            At<ComboBox>("BeforePicker").SelectedIndex = 0;
            At<ComboBox>("AfterPicker").SelectedIndex = 1;
            updating = false;
            ShowComparison(before, after);
            Status("Sample data");
        }
        private void Configure()
        {
            var language = At<ComboBox>("Language");
            language.ItemsSource = L.Names;
            language.SelectedIndex = L.Index;
            At<Button>("Theme").Content = T(L.Light ? "Dark mode" : "Light mode");
            language.SelectionChanged += (s, e) => { if (language.SelectedIndex >= 0 && language.SelectedIndex != L.Index) Switch(language.SelectedIndex, L.Light); };
            At<Button>("Theme").Click += (s, e) => Switch(L.Index, !L.Light);
            At<Button>("ReviewButton").Click += async (s, e) => await EditReview();
            At<DataGrid>("History").MouseDoubleClick += async (s, e) =>
            {
                var row = At<DataGrid>("History").SelectedItem as ArchiveEntry;
                if (row != null && !busy && ItemsControl.ContainerFromElement(At<DataGrid>("History"), e.OriginalSource as DependencyObject) is DataGridRow)
                    await Run("Opening saved capture…", async () => { Show(await Task.Run(() => archive.Load(row.Id))); Status("Ready"); });
            };
            At<CheckBox>("ChangesOnly").Click += (s, e) => FilterComparison();
            View.Loaded += (s, e) => {
                if (!SystemParameters.ClientAreaAnimation) return;
                var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                panel.Children.Add(new Image { Source = View.Icon, Width = 72, Height = 72 });
                panel.Children.Add(new TextBlock { Text = "AFRF GPOCasebook", FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,14,0,14) });
                panel.Children.Add(new ProgressBar { Height = 4, IsIndeterminate = true, Foreground = Success });
                var overlay = new Border { Background = View.Background, Child = panel, IsHitTestVisible = false };
                Grid.SetRowSpan(overlay, 3);
                var root = At<Grid>("Root");
                root.Children.Add(overlay);
                var fade = new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(300) };
                fade.Completed += (sender, args) => root.Children.Remove(overlay);
                overlay.BeginAnimation(UIElement.OpacityProperty,fade);
            };
            At<Button>("Demo").Click += (s, e) => Demo();
            Overview(null);
        }
        private void Switch(int index, bool light)
        {
            if (busy) return;
            int language = L.Index;
            bool old = L.Light;
            try
            {
                L.Index = index;
                L.Light = light;
                var next = new Workbench(archive, false, packageFamily);
                next.entries = entries;
                if (current != null) next.Show(current);
                if (demoAfter != null) { next.demoAfter = demoAfter; next.ResetComparison(); }
                next.At<TextBox>("ArchiveSearch").Text = At<TextBox>("ArchiveSearch").Text;
                next.At<TabControl>("Tabs").SelectedIndex = At<TabControl>("Tabs").SelectedIndex;
                next.At<CheckBox>("ChangesOnly").IsChecked = At<CheckBox>("ChangesOnly").IsChecked;
                next.updating = true;
                foreach (string key in new[] { "BeforePicker", "AfterPicker" })
                {
                    var value = At<ComboBox>(key).SelectedItem as ArchiveEntry;
                    var picker = next.At<ComboBox>(key);
                    if (value != null) picker.SelectedItem = picker.Items.OfType<ArchiveEntry>().FirstOrDefault(a => a.Id == value.Id);
                }
                next.updating = false;
                next.ShowComparison(comparedBefore, comparedAfter);
                next.View.WindowStartupLocation = WindowStartupLocation.Manual;
                next.View.Left = View.RestoreBounds.Left;
                next.View.Top = View.RestoreBounds.Top;
                next.View.Width = View.RestoreBounds.Width;
                next.View.Height = View.RestoreBounds.Height;
                next.View.WindowState = View.WindowState;
                next.View.Show();
                Application.Current.MainWindow = next.View;
                L.Save(archive.FolderPath);
                View.Close();
            }
            catch (Exception ex)
            {
                L.Index = language;
                L.Light = old;
                At<ComboBox>("Language").SelectedIndex = language;
                MessageBox.Show(View, ex.Message, "AFRF GPOCasebook");
            }
        }

        private void FilterComparison()
        {
            var grid = At<DataGrid>("CompareGrid");
            if (comparisons == null) { grid.ItemsSource = null; return; }
            grid.ItemsSource = comparisons.Where(x => At<CheckBox>("ChangesOnly").IsChecked != true || x.Before != x.After)
                .Select(x => new { Item = T(x.Item), Before = T(x.Before), After = T(x.After), Change = T(x.Change) }).ToList();
        }

        private void Overview(CaseData item)
        {
            var findings = At<ItemsControl>("Findings").Items;
            var durations = At<ItemsControl>("Durations").Items;
            findings.Clear();
            durations.Clear();
            var events = item == null ? new List<PolicyEvent>() : item.Events;
            var runs = item == null ? new List<PolicyRun>() : PolicyRun.From(item);
            int errors = events.Count(e => e.IsError), warnings = events.Count(e => e.IsWarning);
            var measured = runs.Select(r => new { Run = r, Ms = Insights.Milliseconds(r) })
                .Where(x => x.Ms.HasValue).OrderByDescending(x => x.Ms).ToList();
            double? max = measured.Select(x => x.Ms).FirstOrDefault();
            var health = At<TextBlock>("Health");
            health.Foreground = errors > 0 ? Error : warnings > 0 ? Warm : Success;
            health.Text = T(item == null ? "Start with a capture" : errors > 0 ? "Errors recorded" : warnings > 0 ?
                "Warnings recorded" : events.Count == 0 ? "No event evidence" : "No recorded errors or warnings");
            Text("HealthNote", T(item == null ? "Collect this PC or import event files and an optional RSoP report." :
                "Counts cover this capture only. Times require a matching start and end."));
            string[] values = { errors.ToString(), warnings.ToString(), runs.Count.ToString(), Insights.Time(max) };
            for (int i = 0; i < 4; i++) Text("Value" + i, item == null ? "—" : values[i]);
            foreach (var group in events.Where(e => e.IsError || e.IsWarning).GroupBy(e => e.Id)
                .OrderByDescending(g => g.Any(e => e.IsError)).ThenByDescending(g => g.Count()).Take(10))
            {
                var ev = group.Last();
                var link = new Button { Content = new TextBlock { Text = ev.Id + "   × " + group.Count() + "     " + T(Insights.Hint(ev)),
                    TextWrapping = TextWrapping.Wrap }, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,0,0,6) };
                link.Click += (s, e) => {
                    At<TabControl>("Tabs").SelectedIndex = 1;
                    At<ComboBox>("RunPicker").SelectedItem = At<ComboBox>("RunPicker").Items.OfType<PolicyRun>().First(r => r.Events.Contains(ev));
                    At<DataGrid>("Timeline").SelectedItem = ev;
                    At<DataGrid>("Timeline").ScrollIntoView(ev);
                };
                findings.Add(link);
            }
            if (findings.Count == 0) findings.Add(new TextBlock { Text = T("No findings to display"), Foreground = Muted });
            foreach (var x in measured.Take(8))
            {
                var bar = new DockPanel { Margin = new Thickness(0,3,0,5) };
                var label = new TextBlock { Text = T(x.Run.Scope) + "   ·   " + x.Run.Events[0].Clock + " UTC", Width = 205 };
                var time = new TextBlock { Text = Insights.Time(x.Ms), FlowDirection = FlowDirection.LeftToRight, Width = 115, TextAlignment = TextAlignment.Center };
                DockPanel.SetDock(time, Dock.Right);
                bar.Children.Add(time);
                bar.Children.Add(label);
                bar.Children.Add(new ProgressBar { Height = 7, Foreground = Success, BorderThickness = new Thickness(0),
                    Background = (Brush)View.Resources["Border"], Maximum = Math.Max(1, max.Value), Value = x.Ms.Value });
                durations.Add(bar);
            }
            if (!max.HasValue) durations.Add(new TextBlock { Text = T("No matching start and end"), Foreground = Muted });
        }

        internal static void Trends(IEnumerable<ArchiveEntry> list)
        {
            foreach (var group in list.GroupBy(x => x.Host, StringComparer.OrdinalIgnoreCase))
            {
                ArchiveEntry previous = null;
                foreach (var row in group.OrderBy(x => x.CapturedUtc, StringComparer.Ordinal))
                {
                    row.Trend = previous == null || row.Host == "Computer unknown" || row.Host == "Multiple computers" ||
                        previous.CapturedUtc == row.CapturedUtc ? "—" : (row.ErrorCount - previous.ErrorCount).ToString("+0;-0;0");
                    previous = row;
                }
            }
        }

        private void History(List<ArchiveEntry> visible)
        {
            Trends(entries);
            At<DataGrid>("History").ItemsSource = visible;
            int hosts = visible.Select(x => x.Host).Where(x => x != "Multiple computers" && x != "Computer unknown")
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            Text("FleetInfo", T("Computers") + "   " + hosts + "     /     " + T("Captures") + "   " + visible.Count);
            bool saved = current != null && entries.Any(x => x.Id == current.Id);
            var review = saved ? Review.Load(archive.FolderPath, current.Id) : null;
            Text("ReviewText", saved ? current.Title + "   ·   " + T(review.Stage) + "   " + review.Note : T("Save a capture to add notes."));
            At<Button>("ReviewButton").IsEnabled = saved && !review.Unreadable;
        }

        private async Task EditReview()
        {
            if (current == null || busy) return;
            Guid id = current.Id;
            var review = Review.Load(archive.FolderPath, id);
            if (review.Unreadable) return;
            var dialog = Dialog(T("Edit case"), 490);
            var form = (StackPanel)dialog.Content;
            var stage = new ComboBox { ItemsSource = Review.Stages.Select(T).ToList(), SelectedIndex = Array.IndexOf(Review.Stages, review.Stage) };
            var note = new TextBox { Text = review.Note, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxLength = 5000,
                Height = 145, Padding = new Thickness(8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            form.Children.Add(new TextBlock { Text = current.Title, FontSize = 17, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0,0,0,12) });
            form.Children.Add(stage);
            form.Children.Add(new TextBlock { Text = T("Private notes · excluded from reports"), Margin = new Thickness(0,12,0,6) });
            form.Children.Add(note);
            AddDialogButtons(dialog, new Button { Content = T("Save"), IsDefault = true });
            if (dialog.ShowDialog() != true || stage.SelectedIndex < 0) return;
            await Run("Saving…", async () => {
                review.Stage = Review.Stages[stage.SelectedIndex];
                review.Note = note.Text;
                review.Save(archive.FolderPath, id);
                await RefreshArchive();
                Status("Ready");
            });
        }
    }
}
