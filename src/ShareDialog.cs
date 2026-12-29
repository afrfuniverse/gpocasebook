using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static GPOCasebook.L;

namespace GPOCasebook
{
    internal sealed partial class Workbench
    {
        private bool CanShare { get { return !busy && comparedBefore != null && comparedAfter != null &&
            comparedBefore.Id != Guid.Empty && comparedAfter.Id != Guid.Empty && comparedBefore.Id != comparedAfter.Id; } }

        private async Task ShareCounts()
        {
            if (!CanShare) return;
            var summary = ComparisonSummary.Create(comparedBefore, comparedAfter);
            var view = CreateCountsDialog(summary);
            view.Owner = View;
            if (view.ShowDialog() != true) return;
            var picker = new SaveFileDialog { AddExtension=true, DefaultExt=".pdf", FileName="GPOCasebook-counts",
                Filter="PDF (*.pdf)|*.pdf|Excel (*.xlsx)|*.xlsx|HTML (*.html)|*.html" };
            if (picker.ShowDialog(View) != true) return;
            var path = picker.FileName;
            await Run("Saving…", async () =>
            {
                await Task.Run(() => PortableReports.SaveCounts(path, summary));
                Status("Counts report saved");
            });
        }

        internal Window CreateCountsDialog(ComparisonSummary summary)
        {
            var dialog=Dialog(T("Share counts"),614,false);
            var form=(StackPanel)dialog.Content;
            form.Children.Add(new TextBlock{Text=T(ComparisonSummary.Title),FontSize=23,FontWeight=FontWeights.SemiBold});
            form.Children.Add(new TextBlock{Text=T(ComparisonSummary.Scope),Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,16)});
            var rows=summary.Rows();
            for(int i=0;i<rows.Count;i++)
            {
                var g=new Grid {Margin=new Thickness(6,0,6,0)};
                foreach(var weight in new[]{1.32,1,1,1})g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
                for(int j=0;j<4;j++){
                    var value=rows[i][j];
                    var cell=new TextBlock {
                        Text=value, Foreground=i==0||value==T("No data")?Muted:j==3?Success:BrushOf("#E9EFF8"),
                        FontSize=i==0?13:j==0||value==T("No data")?14:20, FontWeight=FontWeights.SemiBold,
                        FlowDirection=i>0&&j>0&&value!=T("No data")?FlowDirection.LeftToRight:L.Direction,
                        VerticalAlignment=VerticalAlignment.Center, TextAlignment=j==0?TextAlignment.Left:TextAlignment.Center,
                        TextWrapping=TextWrapping.Wrap, Margin=new Thickness(8,10,8,10)
                    };
                    if(j==0&&L.Direction==FlowDirection.RightToLeft)cell.TextAlignment=TextAlignment.Right;
                    Grid.SetColumn(cell,j);g.Children.Add(cell);
                }
                form.Children.Add(new Border{Background=BrushOf(i==0?"#203349":"#162334"),CornerRadius=new CornerRadius(6),Child=g,Margin=new Thickness(0,0,0,3)});
            }
            form.Children.Add(new TextBlock{Text=T(ComparisonSummary.Note),Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,4)});
            form.Children.Add(new TextBlock{Text="PDF   /   Excel   /   HTML",Foreground=Success,FlowDirection=FlowDirection.LeftToRight,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,6,0,0)});
            AddDialogButtons(dialog,new Button{Content=T("Choose save location"),IsDefault=true});
            return dialog;
        }

        private static Image Brand(string resource,string alt,double width)
        {
            using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                return new Image{Source=BitmapFrame.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad),
                    FlowDirection=FlowDirection.LeftToRight,Stretch=Stretch.Uniform,Width=width,ToolTip=alt};
        }

        private void AddBrandLinks(Window dialog,StackPanel form)
        {
            var icons=new StackPanel{Orientation=Orientation.Horizontal,FlowDirection=FlowDirection.LeftToRight};
            icons.Children.Add(Brand("AFRF-Universe-Logo.png","AFRF Universe",126));
            var mascot=Brand("mini-riff.png","RiFF",34);
            mascot.Margin=new Thickness(12,0,0,0);
            icons.Children.Add(mascot);
            var banner=new Border{Child=icons,Background=BrushOf("#05090A"),CornerRadius=new CornerRadius(7),Padding=new Thickness(10,2,10,2),
                HorizontalAlignment=HorizontalAlignment.Left};
            form.Children.Add(banner);
            var official=new WrapPanel{Margin=new Thickness(0,8,0,4)};
            void AddLink(WrapPanel panel,string label,string url){
                var button=new Button {Content=label,ToolTip=url,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,6,5),FlowDirection=FlowDirection.LeftToRight};
                button.Click+=(s,e)=>{
                    try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                    catch(Exception error){MessageBox.Show(dialog,error.Message,label);}
                };
                panel.Children.Add(button);
            }
            AddLink(official,"afrfuniverse.com","https://afrfuniverse.com/");
            AddLink(official,"Instagram","https://www.instagram.com/afrfuniverse/");
            AddLink(official,"YouTube","https://www.youtube.com/@afrfuniverse");
            AddLink(official,"TikTok","https://www.tiktok.com/@afrfuniverse");
            AddLink(official,"GitHub",ProjectUrl);
            form.Children.Add(official);
            form.Children.Add(new TextBlock{Text=T("Developed by Alireza Foroughifar · MIT License"),Foreground=Muted,Margin=new Thickness(0,2,0,6)});
            var personal=new WrapPanel{Margin=new Thickness(0,0,0,8)};
            AddLink(personal,"LinkedIn","https://www.linkedin.com/in/alireza-foroughifar/");
            AddLink(personal,"Facebook","https://www.facebook.com/Alirezafrf/");
            AddLink(personal,"X","https://x.com/AlirezaFRF");
            AddLink(personal,"Threads","https://www.threads.com/@alirezafrf");
            form.Children.Add(personal);
        }
    }
}
