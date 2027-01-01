// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickLook.Plugin.DWGQL
{
    // One killable process per snapshot. Never load the optional plugin into QuickLook ourselves.
    internal sealed class CadPane : Grid, IDisposable
    {
        internal static readonly string Helper=Path.Combine(Path.GetDirectoryName(typeof(CadPane).Assembly.Location),"DwgqlCadHost.exe");
        internal static bool Available => File.Exists(Helper) && File.Exists(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.CADImport\QuickLook.Plugin.CADImport.dll"));

        private sealed class Result {
            public string layout {get;set;}
            public string[] layouts {get;set;}
            public string png {get;set;}
            public int xrefs {get;set;}
            public bool blank {get;set;}
            public bool missing {get;set;}
            public BitmapImage image;
        }
        private readonly TextBlock status=new TextBlock{Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis, Margin=new Thickness(10,0,8,0)};
        internal readonly LayoutStrip tabs=new LayoutStrip();
        private string canvas="000000";
        internal string Requested => requested;
        private readonly Image image=new Image{Stretch=Stretch.Uniform};
        private readonly Border viewport=new Border{Background=Brushes.Black,ClipToBounds=true};
        private readonly Button action, fit;
        private CancellationTokenSource pending;
        private Drawing current;
        private string requested;
        private bool selecting,paired;
        private Point drag;
        private Matrix matrix=Matrix.Identity;

        internal CadPane()
        {
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            viewport.Child=image;
            Children.Add(viewport);
            var tools=new DockPanel{Background=new SolidColorBrush(Color.FromRgb(36,46,60)),MinHeight=28};
            SetRow(tools,1);Children.Add(tools);
            action=DwgPreview.Tool("Stop","Cancel or retry this CADImport snapshot",(s,e)=>{
                if(pending!=null){Cancel();Message("CADImport stopped");}
                else Render(current,requested,paired);
            });
            fit=DwgPreview.Tool("Fit","Reset snapshot zoom and pan",(s,e)=>ResetView());
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,10,0)};
            DockPanel.SetDock(buttons,Dock.Right);tools.Children.Add(buttons);
            fit.Height=24;action.Height=24;
            buttons.Children.Add(fit);buttons.Children.Add(action);
            tools.Children.Add(status);
            tabs.SelectionChanged+=(s,e)=>{
                if(!selecting && !paired && tabs.SelectedItem!=null)Render(current,tabs.SelectedItem.ToString(),false);
            };
            viewport.MouseWheel+=(s,e)=>{
                var p=e.GetPosition(viewport);
                var step=e.Delta>0?1.25:0.8;
                if(matrix.M11*step<=1) ResetView();
                else if(matrix.M11*step<=20){matrix.ScaleAt(step,step,p.X,p.Y);Apply();}
                e.Handled=true;
            };
            viewport.MouseLeftButtonDown+=(s,e)=>{
                if(e.ClickCount==2){ResetView();return;}
                drag=e.GetPosition(viewport);viewport.CaptureMouse();
            };
            viewport.MouseMove+=(s,e)=>{
                if(!viewport.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
                var p=e.GetPosition(viewport);matrix.Translate(p.X-drag.X,p.Y-drag.Y);drag=p;Apply();
            };
            viewport.MouseLeftButtonUp+=(s,e)=>viewport.ReleaseMouseCapture();
            viewport.SizeChanged+=(s,e)=>ResetView();
        }
        private void Message(string text){status.Text=text;status.ToolTip=text;}
        private void Apply(){image.RenderTransform=new MatrixTransform(matrix);}
        private void ResetView(){matrix=Matrix.Identity;Apply();}
        private void Cancel(){
            var old=pending;pending=null;
            if(old!=null)old.Cancel();
            action.Visibility=Visibility.Visible;action.Content="Retry";
        }
        public void Dispose(){Cancel();image.Source=null;current=null;requested=null;tabs.Visibility=Visibility.Collapsed;}

        private static Result Capture(Drawing file,string layout,string rgb,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using(file.Open()){} // Same size and last-write checks as the WebView.
            var args="\""+file.Path+"\" "+Convert.ToBase64String(Encoding.UTF8.GetBytes(layout))+" "+rgb;
            using(var process=new Process{StartInfo=new ProcessStartInfo(Helper,args){
                WorkingDirectory=Path.GetDirectoryName(Helper),CreateNoWindow=true,UseShellExecute=false,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8}})
            {
                var budget=RenderBudget.For(file);
                process.Start();
                using(token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
                    var output=process.StandardOutput.ReadToEndAsync();
                    var error=process.StandardError.ReadToEndAsync();
                    while(!process.WaitForExit(250)){
                        token.ThrowIfCancellationRequested();
                        try{
                            process.Refresh();
                            if(budget.Exceeded(process.PrivateMemorySize64)){
                                process.Kill();throw new IOException("CADImport exceeded the memory limit.");
                            }
                        }catch(InvalidOperationException) when(process.HasExited){
                            // A completed render can exit between WaitForExit and reading its counters.
                            break;
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    var text=output.GetAwaiter().GetResult();
                    if(process.ExitCode!=0)throw new IOException(error.GetAwaiter().GetResult().Trim());
                    var data=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Result>(text);
                    if(data.missing)return data;
                    if(!string.Equals(data.layout,layout,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Layout mismatch.");
                    using(file.Open()){}
                    using(var buffer=new MemoryStream(Convert.FromBase64String(data.png),false)){
                        var bitmap=new BitmapImage();
                        bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                        bitmap.StreamSource=buffer;bitmap.EndInit();bitmap.Freeze();
                        data.image=bitmap;
                    }
                    return data;
                }
            }
        }
        internal async void Render(Drawing file,string layout,bool compare,string rgb=null)
        {
            paired=compare;
            tabs.Visibility=paired||tabs.Items.Count==0?Visibility.Collapsed:Visibility.Visible;
            if(file==null||file.Length>Drawing.ManualLimit)return;
            rgb=rgb??canvas;
            if(current==file && requested==layout && canvas==rgb && (pending!=null||image.Source!=null))return;
            bool recolor=current==file && requested==layout;
            Cancel();
            current=file;requested=layout;
            canvas=rgb;
            viewport.Background=(Brush)new BrushConverter().ConvertFromString("#"+rgb);
            image.Source=null;
            if(!recolor)ResetView();
            fit.Visibility=Visibility.Collapsed;
            action.Content="Stop";
            Message("CADImport  ·  Rendering "+layout+"…");
            var job=pending=new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var watch=Stopwatch.StartNew();
            try{
                var data=await Task.Run(()=>Capture(file,layout,rgb,job.Token));
                if(pending!=job)return;
                image.Source=data.image;
                selecting=true;
                try{tabs.ItemsSource=data.layouts;tabs.SelectedItem=data.layout;}
                finally{selecting=false;}
                tabs.Visibility=paired?Visibility.Collapsed:Visibility.Visible;
                if(data.missing){
                    action.Visibility=Visibility.Collapsed;
                    Message("Layout unavailable in CADImport. Try Model.");
                    return;
                }
                fit.Visibility=Visibility.Visible;action.Visibility=Visibility.Collapsed;
                Message(data.blank?"Blank CADImport view. Try another layout or MLightCAD.":"CADImport  ·  "+data.layout+"  ·  "+watch.Elapsed.TotalSeconds.ToString("0.00")+
                    " s  ·  "+data.xrefs+" Xrefs loaded  ·  Snapshot  ·  Wheel to zoom, drag to pan");
            }catch(Exception ex){
                if(pending!=job)return;
                action.Content="Retry";
                Message(job.IsCancellationRequested?"CADImport timed out after 90 s.":"CADImport  ·  "+ex.Message);
            }finally{
                if(pending==job)pending=null;
                job.Dispose();
            }
        }
    }
}
