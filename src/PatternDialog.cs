using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using static GPOCasebook.L;

namespace GPOCasebook
{
    internal sealed partial class Workbench
    {
        internal const string PatternHelp = "In Compare, open Event patterns. Filter by event ID, severity or occurrence. Select a row for a hint. Only before means the event was absent from the second capture, not that a repair is proven.";
        private const string PatternScope = "Errors and warnings grouped by event ID, severity and channel. Each row is one pattern.";
        internal Window CreatePatternDialog(CaseData before,CaseData after)
        {
            var list = EventPattern.Build(before,after);
            var view = Dialog(T("Event patterns"),1040,false);
            view.FontFamily = View.FontFamily;
            view.SizeToContent=SizeToContent.Manual;
            view.ResizeMode=ResizeMode.CanResize;
            view.Width=Math.Min(1040,SystemParameters.WorkArea.Width-10);
            view.Height=Math.Min(708,SystemParameters.WorkArea.Height-10);
            view.MinWidth=Math.Min(820,view.Width);
            view.MinHeight=Math.Min(600,view.Height);
            view.Icon=View.Icon;
            view.Content=null;
            NameScope.SetNameScope(view,new NameScope());
            var shell = new Grid{Background=view.Background, FlowDirection=L.Direction};
            view.Content=shell;
            var panel = new DockPanel{Margin=new Thickness(22,16,22,18)};
            shell.Children.Add(panel);
            void Register(FrameworkElement el,string id,string description)
            {
                view.RegisterName(id,el);
                AutomationProperties.SetName(el,description);
            }
            void Place(UIElement el,Dock dock=Dock.Top)
            {
                DockPanel.SetDock(el,dock);
                panel.Children.Add(el);
            }
            TextBlock Line(string value, Brush color, double size=13,bool bold=false)
            {
                return new TextBlock {Text=value, TextWrapping=TextWrapping.Wrap, Foreground=color, FontSize=size,
                    FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
            }
            var text=BrushOf("#E9EFF8");
            var header=new DockPanel();
            var close = new Button{Content=T("Close"),IsCancel=true,VerticalAlignment=VerticalAlignment.Center};
            close.Click+=(s,e)=>view.Close();
            DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
            header.Children.Add(Line(T("Event patterns"),text,24,true)); Place(header);
            var caption=Line(T(PatternScope),Muted,14);
            caption.Margin=new Thickness(0,4,0,12);Place(caption);
            var stats=new UniformGrid{Rows=1,Columns=5,Margin=new Thickness(-3,0,-3,14)};
            Place(stats);
            var actions=new DockPanel{Margin=new Thickness(0,0,0,12)};
            var reset=new Button{Content=T("Clear filters"),Margin=new Thickness(10,0,0,0)};
            Register(reset,"PatternReset",T("Clear filters"));
            DockPanel.SetDock(reset,Dock.Right);actions.Children.Add(reset);
            var severity=new ComboBox{ItemsSource=new[]{T("All severities"),T("Errors"),T("Warnings")},SelectedIndex=0,Width=196,Margin=new Thickness(9,0,0,0)};
            Register(severity,"PatternSeverity",T("Severity"));
            DockPanel.SetDock(severity,Dock.Right);actions.Children.Add(severity);
            var label=Line(T("Event ID"),text,14,true);
            label.Margin=new Thickness(0,0,10,0);
            DockPanel.SetDock(label,Dock.Left);actions.Children.Add(label);
            var query=new TextBox{MaxLength=16,FlowDirection=FlowDirection.LeftToRight,VerticalContentAlignment=VerticalAlignment.Center};
            Register(query,"PatternQuery",T("Event ID"));
            actions.Children.Add(query); Place(actions);

            var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
            var save=new Button{Content=T("Export totals")+"  ·  HTML",Style=(Style)View.Resources["PrimaryButton"],
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(13,0,0,0)};
            Register(save,"PatternSave",T("Export totals"));
            DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);
            var note=Line(T(PatternTotals.Caption),Muted);
            footer.Children.Add(note); Place(footer,Dock.Bottom);
            var context=Line(T(PatternTotals.Caution),Muted);
            context.Margin=new Thickness(0,10,0,0); Place(context,Dock.Bottom);
            var guidance=Line("",text,14);
            Register(guidance,"PatternHint",T("Error assistant"));
            var hint=new Border{Child=guidance,Background=BrushOf("#203349"),Padding=new Thickness(12,10,12,10),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,10,0,0)};
            Place(hint,Dock.Bottom);
            var grid=new DataGrid{RowHeight=39,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,
                SelectionUnit=DataGridSelectionUnit.FullRow,CanUserAddRows=false,EnableRowVirtualization=true,AutoGenerateColumns=false};
            Register(grid,"PatternRows",T("Event patterns"));
            void Column(string name,string property,string sort,double size,double minWidth,bool numeric=false)
            {
                var cell=new Style(typeof(TextBlock));
                cell.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center));
                cell.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
                if(numeric)cell.Setters.Add(new Setter(TextBlock.FlowDirectionProperty,FlowDirection.LeftToRight));
                if(numeric)cell.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
                if(numeric&&L.Direction==FlowDirection.RightToLeft)cell.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,TextAlignment.Right));
                var col=new DataGridTextColumn{Header=T(name), Binding=new Binding(property),SortMemberPath=sort,
                    Width=new DataGridLength(size,DataGridLengthUnitType.Star),MinWidth=minWidth,ElementStyle=cell};
                grid.Columns.Add(col);
            }
            Column("Event ID","Number","Number",1.14,105,true);
            Column("Channel","Channel","Channel",1,107);
            Column("Severity","Level","Level",1.13,116);
            Column("Before","FirstCount","Before",.96,110,true);
            Column("After","LastCount","After",.96,110,true);
            Column("Difference","Delta","Difference",1,108,true);
            Column("Status","Status","Status",1.58,162);
            Place(grid);
            var cards=new List<Button>();
            var numbers=new List<TextBlock>();
            var kind=PatternKind.All;
            var visible=new List<EventPattern>();
            void Details()
            {
                var item=grid.SelectedItem as EventPattern;
                if(item==null){
                    guidance.Text=T(list.Count==0 ? (before.Events?.Count??0)==0 || (after.Events?.Count??0)==0 ?
                        "No event evidence" : "No recorded errors or warnings" : "No patterns match these filters.");
                    return;
                }
                guidance.Text=T("Event ID")+" "+item.Number.ToString(CultureInfo.InvariantCulture)+"  ·  "+T(Insights.Hint(item.Latest));
            }
            void Refresh()
            {
                var needle=EventPattern.Digits(query.Text);
                var filtered=list.Where(x=>(severity.SelectedIndex==0 || x.Error==(severity.SelectedIndex==1)) &&
                    x.Number.ToString(CultureInfo.InvariantCulture).Contains(needle)).ToList();
                for(int i=0;i<cards.Count;i++)
                {
                    int n=i==0 ? filtered.Count : filtered.Count(x=>(int)x.Kind==i);
                    numbers[i].Text=n.ToString(CultureInfo.InvariantCulture);
                    cards[i].Background=BrushOf(i==(int)kind?"#203349":"#162334");
                    cards[i].BorderBrush=i==(int)kind?Success:BrushOf("#334B64");
                    AutomationProperties.SetName(cards[i],EventPattern.Label((PatternKind)i)+"  "+n);
                    AutomationProperties.SetItemStatus(cards[i],i==(int)kind?T("Selected"):"");
                }
                visible=filtered.Where(x=>kind==PatternKind.All||x.Kind==kind).ToList();
                grid.ItemsSource=visible;
                grid.SelectedIndex=visible.Count==0?-1:0;
                if(grid.SelectedItem!=null)grid.ScrollIntoView(grid.SelectedItem);
                save.IsEnabled=visible.Count>0;
                Details();
            }
            foreach(PatternKind k in Enum.GetValues(typeof(PatternKind)))
            {
                var box=new StackPanel();
                var title=Line(EventPattern.Label(k),text,13,true);
                title.TextAlignment=TextAlignment.Center;
                box.Children.Add(title);
                var count=Line("",k==PatternKind.AfterOnly?Error:k==PatternKind.Unknown?Warm:Success,24,true);
                count.TextAlignment=TextAlignment.Center;
                numbers.Add(count);box.Children.Add(count);
                var card=new Button{Content=box,Margin=new Thickness(3,0,3,0),Padding=new Thickness(4,6,4,6)};
                Register(card,"Pattern"+k,EventPattern.Label(k));
                card.Click+=(s,e)=>{kind=k;Refresh();};
                cards.Add(card);stats.Children.Add(card);
            }
            severity.SelectionChanged+=(s,e)=>Refresh();
            query.TextChanged+=(s,e)=>Refresh();
            reset.Click+=(s,e)=>{kind=PatternKind.All;severity.SelectedIndex=0;query.Clear();Refresh();query.Focus();};
            grid.SelectionChanged+=(s,e)=>Details();
            save.Click+=(s,e)=>{
                if(visible.Count==0)return;
                var picker=new SaveFileDialog {AddExtension=true,DefaultExt=".html",Filter="HTML (*.html)|*.html",
                    FileName="GPOCasebook-patterns",Title=T("Choose save location")};
                if(picker.ShowDialog(view)!=true)return;
                try {
                    new PatternTotals(visible).Save(picker.FileName);
                    note.Text=T("Counts report saved")+"   ·   "+T(PatternTotals.Caption);
                }catch(Exception err){
                    MessageBox.Show(view,err.Message,view.Title,MessageBoxButton.OK,MessageBoxImage.Warning);
                }
            };
            Refresh();
            return view;
        }

        private void OpenPatterns()
        {
            if(!CanShare)return;
            var dialog=CreatePatternDialog(comparedBefore,comparedAfter);
            dialog.Owner=View;
            dialog.ShowDialog();
        }
    }
}
