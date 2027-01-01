// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace QuickLook.Plugin.DWGQL
{
    internal sealed partial class DwgPreview : Grid, IDisposable
    {
        private const string Host="viewer.dwgql.local";
        private const string Page="https://"+Host+"/viewer.html";
        private const string Headers="Access-Control-Allow-Origin: https://viewer.dwgql.local\r\nCache-Control: no-store\r\nContent-Type: ";
        private static readonly string DirectoryName=Path.GetDirectoryName(typeof(DwgPreview).Assembly.Location);
        internal static readonly string Assets=Path.Combine(DirectoryName,"Assets");
        private static readonly object Gate=new object();
        private static Task<CoreWebView2Environment> environment;
        private static IntPtr loader;
        private readonly string path;
        private readonly Grid stage=new Grid();
        private readonly ListBox engine=Choices("Rendering engine");
        private readonly TextBlock hint=new TextBlock {Foreground=Brushes.LightGray,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(14,0,0,0)};
        private readonly Grid footer=new Grid {Background=ColorBrush("#242E3C"),MinHeight=28};
        private readonly CadPane cad=new CadPane();
        private bool Comparing => engine.SelectedIndex==2;
        private string ActiveLayout => ready ? layouts.SelectedItem as string ?? "Model" : "Model";
        private readonly TextBlock caption=new TextBlock();
        private readonly TextBlock status=new TextBlock();
        private readonly LayoutStrip layouts=new LayoutStrip();
        private readonly ListBox palette=Choices("Drawing background");
        private static readonly string[] ColorsRgb={"FFFFFF","FFFFF5","211E30","C8C8C8","000000","212830"};
        private static int preferredColor=5;
        private string CanvasRgb => ColorsRgb[palette.SelectedIndex];
        private string resumeLayout;
        private readonly Button fit,alternate,action;
        private readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(500)};
        private readonly Stopwatch elapsed=new Stopwatch();
        private readonly JavaScriptSerializer json=new JavaScriptSerializer();
        private readonly ProgressBar progress=new ProgressBar {Height=2,VerticalAlignment=VerticalAlignment.Top,IsIndeterminate=true};
        private Drawing drawing;
        private WebView2 web;
        private bool started,disposed,ready,saved,selecting,partial;
        private string input,viewUrl,summary,projectRoot;
        private XrefSource xrefSource;
        private readonly TextBlock referenceLabel=Label("Xrefs",11,"#9BD8FF");
        private bool caution;
        private long memoryBase;
        private RenderBudget budget;
        private int ticks;
        private static Brush ColorBrush(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        internal static Button Tool(string title,string hint,RoutedEventHandler handler)
        {
            var b=new Button { Content=title, ToolTip=hint, Height=28, MinWidth=52, Margin=new Thickness(4,0,0,0),
                Background=ColorBrush("#303A49"), Foreground=Brushes.White, BorderThickness=new Thickness(0),
                Padding=new Thickness(11,3,11,3), FontSize=12, Cursor=System.Windows.Input.Cursors.Hand };
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(2));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            b.HorizontalContentAlignment=HorizontalAlignment.Center;
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            frame.AppendChild(content);
            b.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
            b.MouseEnter+=(s,e)=>b.Background=ColorBrush("#53677E");
            b.MouseLeave+=(s,e)=>Mark(b,b.Tag is bool on && on);
            b.Click+=handler;
            return b;
        }
        public DwgPreview(string file)
        {
            path=Path.GetFullPath(file);
            Background=ColorBrush("#131B23");
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
            RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
            foreach(var strip in new[]{layouts,cad.tabs}){
                var line=new DockPanel{Background=ColorBrush("#242D38")};
                line.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=strip});
                foreach(int step in new[]{-1,1}){
                    var move=Tool(step<0?"‹":"›",step<0?"Previous layout":"Next layout",(s,e)=>{
                        if(strip.Items.Count>0)strip.SelectedIndex=(strip.SelectedIndex+strip.Items.Count+step)%strip.Items.Count;
                    });
                    move.MinWidth=22;move.Margin=new Thickness(0);move.Padding=new Thickness(0);move.Height=24;
                    move.FontSize=18;move.Background=Brushes.Transparent;line.Children.Add(move);
                }
                line.Children.Add(strip);
                SetRow(line,3);SetColumnSpan(line,2);Children.Add(line);
            }
            SetRow(stage,1);
            Children.Add(stage);
            SetColumn(cad,1);SetRow(cad,1);SetRowSpan(cad,2);
            cad.Visibility=Visibility.Collapsed;Children.Add(cad);
            var modes=new DockPanel();
            SetColumnSpan(modes,2);Children.Add(modes);
            var colors=new[]{"White","Cream","Deep","Grey","OLED Black","Drafting"};
            for(var i=0;i<colors.Length;i++){
                var item=new ListBoxItem {Tag=colors[i],ToolTip=colors[i]+"  #"+ColorsRgb[i],
                    Content=new Border{Background=ColorBrush("#"+ColorsRgb[i]),Width=15,Height=15,BorderThickness=new Thickness(1),BorderBrush=Brushes.SlateGray}};
                System.Windows.Automation.AutomationProperties.SetName(item,colors[i]);
                palette.Items.Add(item);
            }
            palette.SelectedIndex=preferredColor;
            palette.SelectionChanged+=(s,e)=>{
                if(disposed||palette.SelectedIndex<0)return;
                preferredColor=palette.SelectedIndex;
                Command("background",CanvasRgb);
                if(engine.SelectedIndex!=0)cad.Render(drawing,cad.Requested??ActiveLayout,Comparing,CanvasRgb);
            };

            modes.Visibility=Visibility.Collapsed;
            engine.ItemsSource=new[]{"MLightCAD","CADImport","Compare"};
            engine.SelectedIndex=0;
            engine.ToolTip="CADImport can follow external references. Use only with trusted drawings.";
            hint.Text="CADImport may open linked files. Use trusted drawings only.";
            engine.SelectionChanged+=(s,e)=>SwitchEngine();
            caption.Text="Reading saved preview…";
            caption.TextWrapping=TextWrapping.Wrap;
            caption.Foreground=ColorBrush("#C3D3DE");
            caption.FontSize=15;
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            caption.VerticalAlignment=VerticalAlignment.Center;
            caption.Margin=new Thickness(28);
            stage.Children.Add(caption);
            SetRow(footer,2);Children.Add(footer);
            progress.Foreground=ColorBrush("#269EF3"); progress.Background=Brushes.Transparent;
            footer.Children.Add(progress);
            var bar=new DockPanel{Margin=new Thickness(9,1,6,1)};
            footer.Children.Add(bar);
            var state=Label("MLightCAD",11,"#9BD8FF");
            state.FontWeight=FontWeights.SemiBold;
            state.Margin=new Thickness(0,0,12,0);
            bar.Children.Add(state);
            layouts.ToolTip="Model space and paper layouts";
            layouts.SelectionChanged+=(s,e)=>{
                if(!selecting && ready && layouts.SelectedItem!=null){
                    Status("Changing layout…");Command("layout",layouts.SelectedItem.ToString());
                }
            };
            fit=RibbonTool("fit","Zoom Fit","Fit drawing (Home). Shift-click for all extents.",(s,e)=>
                Command((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift)!=0?"all":"fit"));
            alternate=RibbonTool("saved","Saved","Switch between saved preview and interactive drawing",(s,e)=>Toggle());
            action=RibbonTool("stop","Stop","Stop or start interactive rendering",(s,e)=>{
                if(web!=null || elapsed.IsRunning) Reset("Rendering stopped.");
                else Start();
            });
            BuildHeader(modes);
            status.VerticalAlignment=VerticalAlignment.Center;
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            status.Margin=new Thickness(0,0,8,0);
            status.FontSize=12;
            position.FontFamily=new FontFamily("Consolas");
            position.Margin=new Thickness(4,0,10,0);
            gridSwitch=Quick("grid","Grid · F7",(s,e)=>Command("grid"));
            weightSwitch=Quick("weight","Show lineweight",(s,e)=>Command("weight"));
            commandKey=Quick("coords","Command line · Ctrl+9",(s,e)=>Command("cmdline"));
            tail.Children.Add(spaceLabel);
            tail.Children.Add(Divider());
            foreach(var b in new[]{gridSwitch,weightSwitch,commandKey,
                Quick("layers","Layer properties",(s,e)=>Command("layers")),
                Quick("focus","Clean screen · Ctrl+0",(s,e)=>Clean(!clean))})tail.Children.Add(b);
            DockPanel.SetDock(tail,Dock.Right);bar.Children.Add(tail);
            DockPanel.SetDock(position,Dock.Right);bar.Children.Add(position);
            bar.Children.Add(status);
            Status("Opening…");UpdateControls();
            timer.Tick+=OnTick;
            Loaded+=OnLoaded;
            engineBar=modes;
        }
        private readonly DockPanel engineBar;
        private void SwitchEngine()
        {
            if(disposed||drawing==null)return;
            bool cadOnly=engine.SelectedIndex==1;
            var tab=ActiveLayout;
            if(saved)Toggle();
            stage.Visibility=footer.Visibility=cadOnly?Visibility.Collapsed:Visibility.Visible;
            cad.Visibility=engine.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;
            ColumnDefinitions[0].Width=new GridLength(cadOnly?0:1,GridUnitType.Star);
            ColumnDefinitions[1].Width=new GridLength(engine.SelectedIndex==0?0:1,GridUnitType.Star);
            if(clean)Clean(false);
            if(cadOnly)Command("dismiss");
            BuildPanels();
            hint.Text=Comparing?"Left   MLightCAD     /     Right   CADImport snapshot     ·     Shared layout, independent zoom":
                cadOnly?"CADImport snapshot   ·   Wheel to zoom, drag to pan, double-click to fit":
                "CADImport can open linked files. Use it only with trusted drawings.";
            if(cadOnly){
                if(elapsed.IsRunning)Reset("MLightCAD paused.");
                cad.Render(drawing,tab,false,CanvasRgb);
            }else{
                if(cad.tabs.IsVisible && cad.tabs.SelectedItem is string previous){
                    if(ready && layouts.Items.Contains(previous)){layouts.SelectedItem=previous;tab=previous;}
                    else if(!ready)resumeLayout=previous;
                }
                if(Comparing)cad.Render(drawing,tab,true,CanvasRgb);
                else cad.Dispose();
                if(!ready&&!elapsed.IsRunning)Start();
                if(ready)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>Command("fit")));
            }
            UpdateControls();
        }
        private void Status(string message,bool caution=false)
        {
            status.Text=message;status.ToolTip=message;
            status.Foreground=ColorBrush(caution?"#FFCB7B":"#CFDCE5");
        }
        private void UpdateControls()
        {
            bool cadOnly=engine.SelectedIndex==1;
            inspect.Visibility=cadOnly?Visibility.Collapsed:Visibility.Visible;
            inspect.IsEnabled=ready&&!saved;
            inspect.Opacity=inspect.IsEnabled?1:.46;
            tail.IsEnabled=ready&&!saved;
            spaceLabel.Text=ActiveLayout=="Model"?"MODEL":"PAPER";
            position.Visibility=ActualWidth<735||Comparing?Visibility.Collapsed:Visibility.Visible;
            tail.Visibility=ActualWidth<560||Comparing?Visibility.Collapsed:Visibility.Visible;
            modeLabel.Visibility=engine.IsVisible||ActualWidth<630?Visibility.Collapsed:Visibility.Visible;
            if(!ready){ Mark(layers,false);Mark(measure,false);Mark(weight,false);Mark(windowZoom,false);Mark(pan,false); }
            if(!ready||saved||cadOnly)position.Text="";
            if(!ready&&clean)Clean(false);
            layouts.Visibility=ready&&!saved&&engine.SelectedIndex!=1&&layouts.Items.Count>0?Visibility.Visible:Visibility.Collapsed;
            palette.IsEnabled=!saved;
            alternate.Visibility=!cadOnly&&ready&&!Comparing&&drawing.Thumbnail!=null?Visibility.Visible:Visibility.Collapsed;
            Caption(alternate,"saved",saved?"Drawing":"Saved");
            action.Visibility=!cadOnly&&!ready && drawing!=null && drawing.Length<=Drawing.ManualLimit?Visibility.Visible:Visibility.Collapsed;
            Caption(action,elapsed.IsRunning?"stop":"load",elapsed.IsRunning?"Stop":"Load drawing");
            progress.Visibility=!started||elapsed.IsRunning?Visibility.Visible:Visibility.Collapsed;
        }
        private async void OnLoaded(object sender,RoutedEventArgs e)
        {
            if(started||disposed)return;
            started=true;
            try{
                var result=await Task.Run(()=>Drawing.Inspect(path));
                if(disposed)return;
                drawing=result;
                if(drawing.Bitmap!=null)
                {
                    caption.Visibility=Visibility.Collapsed;
                    var image=new Image {Source=drawing.Bitmap,Stretch=Stretch.Uniform,MaxWidth=700,MaxHeight=460,Margin=new Thickness(30)};
                    RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                    stage.Children.Add(image);
                }
                else caption.Text="Preparing interactive drawing…";
                if(drawing.Length>Drawing.ManualLimit){Reset("Interactive limit is 64 MiB.");return;}
                hasCad=CadPane.Available;
                engine.Visibility=hasCad&&ActualWidth>=512?Visibility.Visible:Visibility.Collapsed;
                hint.Visibility=hasCad?Visibility.Visible:Visibility.Collapsed;
                metrics.Text=(drawing.Length/1048576.0).ToString("0.00")+" MiB    /    READ ONLY";
                engineBar.Visibility=Visibility.Visible;
                CheckForRelease();
                if(drawing.Length>Drawing.AutomaticLimit){Reset("Large drawing · "+(drawing.Length/1048576.0).ToString("0.0")+" MiB. Load on demand.");return;}
                Start();
            }
            catch(Exception ex){if(!disposed)Reset(ex.Message);}
        }
        private static Task<CoreWebView2Environment> EnvironmentForViewer()
        {
            lock(Gate){
                if(loader==IntPtr.Zero){
                    var rid=!Environment.Is64BitProcess?"win-x86":Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")=="ARM64"?"win-arm64":"win-x64";
                    loader=LoadLibraryEx(Path.Combine(DirectoryName,"runtimes",rid,"native","WebView2Loader.dll"),IntPtr.Zero,8);
                    if(loader==IntPtr.Zero)throw new IOException("WebView2 loader is missing.");
                }
                if(environment==null||environment.IsFaulted||environment.IsCanceled)
                    environment=CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickLook","DWGQL","WebView2"),null);
                return environment;
            }
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
        private async void Start()
        {
            if(disposed || drawing==null || web!=null || drawing.Length>Drawing.ManualLimit)return;
            var id=Guid.NewGuid().ToString("N");
            input="https://input.dwgql.local/"+id+"/";
            xrefSource=new XrefSource(path,projectRoot);
            referenceLabel.Text="Checking Xrefs";
            viewUrl=Page+"?id="+id+"&bg="+CanvasRgb+"&folder="+Uri.EscapeDataString(xrefSource.Folder)+(drawing.Thumbnail!=null?"&png=1":"");
            partial=false;ready=false;saved=false;memoryBase=0;ticks=0;
            budget=RenderBudget.For(drawing);
            elapsed.Restart();timer.Start();
            Status(drawing.Bitmap!=null?"Saved preview · Starting viewer…":"Starting viewer…");
            UpdateControls();
            try{
                var fonts=Task.Run(()=>LocalFonts.Shared.Value);
                var env=await EnvironmentForViewer();
                if(disposed||!viewUrl.Contains(id))return;
                var browser=web=new WebView2 {Visibility=Visibility.Hidden,DefaultBackgroundColor=System.Drawing.Color.FromArgb(19,27,35)};
                stage.Children.Add(browser);
                await browser.EnsureCoreWebView2Async(env);
                if(browser!=web)return;
                var core=browser.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDefaultScriptDialogsEnabled=false;
                core.SetVirtualHostNameToFolderMapping(Host,Assets,CoreWebView2HostResourceAccessKind.DenyCors);
                core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=ResourcesRequested;
                core.WebMessageReceived+=Received;
                core.NavigationStarting+=(s,e)=>e.Cancel=e.Uri!=viewUrl;
                core.NewWindowRequested+=(s,e)=>e.Handled=true;
                core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(s,e)=>e.Cancel=true;
                core.ProcessFailed+=(s,e)=>Fail(browser,"Viewer process stopped.");
                core.NavigationCompleted+=(s,e)=>{
                    if(browser!=web)return;
                    if(!e.IsSuccess)Fail(browser,"Offline viewer could not start.");
                    else browser.Visibility=Visibility.Visible;
                };
                await fonts;
                if(browser!=web)return;
                memoryBase=Memory(core);
                core.Navigate(viewUrl);
            }
            catch(Exception ex){if(!disposed&&viewUrl.Contains(id))Reset(ex is WebView2RuntimeNotFoundException?"Microsoft Edge WebView2 runtime is required.":ex.Message);}
        }
        private void ResourcesRequested(object sender,CoreWebView2WebResourceRequestedEventArgs e)
        {
            if(disposed||web==null||sender!=web.CoreWebView2)return;
            var url=e.Request.Uri;
            if(url.StartsWith("https://"+Host+"/",StringComparison.Ordinal)||url.StartsWith("blob:")||url.StartsWith("data:"))return;
            var env=web.CoreWebView2.Environment;
            Stream stream=null;
            string type="application/octet-stream";
            try{
                if(url.StartsWith(input,StringComparison.Ordinal) && e.Request.Method=="GET")
                {
                    string part=Uri.UnescapeDataString(url.Substring(input.Length));
                    var fonts=LocalFonts.Shared.Value;
                    if(part=="input.dwg")stream=drawing.Open();
                    else if(part.StartsWith("xref/",StringComparison.Ordinal))
                        stream=xrefSource.Open(part.Substring(5));
                    else if(part=="preview.png"&&drawing.Thumbnail!=null){stream=new MemoryStream(drawing.Thumbnail,false);type="image/png";}
                    else if(part=="fonts/fonts.json"){stream=new MemoryStream(fonts.Manifest,false);type="application/json";}
                    else if(part.StartsWith("fonts/",StringComparison.Ordinal)&&fonts.Paths.TryGetValue(part.Substring(6),out var file))
                        stream=File.OpenRead(file);
                }
                if(stream!=null){
                    e.Response=env.CreateWebResourceResponse(stream,200,"OK",Headers+type);
                    return;
                }
            }catch{if(stream!=null)stream.Dispose();}
            e.Response=env.CreateWebResourceResponse(null,403,"Unavailable",Headers+"text/plain");
        }
        private void Received(object sender,CoreWebView2WebMessageReceivedEventArgs e)
        {
            if(disposed||web==null||sender!=web.CoreWebView2||e.Source!=viewUrl)return;
            try{
                var msg=json.Deserialize<Dictionary<string,object>>(e.WebMessageAsJson);
                if(msg==null||!msg.ContainsKey("type"))return;
                var type=msg["type"] as string;
                switch(type){
                    case "xy":
                        if(ready&&!saved)position.Text=msg["value"] as string;
                        break;
                    case "clean": Clean(!clean);break;
                    case "layerInfo":
                        countLabel.Text=Convert.ToInt32(msg["count"])+" layers";break;
                    case "navigation":
                        Mark(gridSwitch,Convert.ToBoolean(msg["grid"]));
                        Mark(lineSwitch,Convert.ToBoolean(msg["grid"]));
                        Mark(navSwitch,Convert.ToBoolean(msg["navbar"]));
                        Mark(cmdSwitch,Convert.ToBoolean(msg["cmdline"]));
                        Mark(commandKey,Convert.ToBoolean(msg["cmdline"]));break;
                    case "tools":
                        Mark(isolate,Convert.ToBoolean(msg["isolate"]));
                        Mark(weightSwitch,Convert.ToBoolean(msg["weight"]));
                        Mark(windowZoom,Convert.ToBoolean(msg["window"]));
                        Mark(pan,Convert.ToBoolean(msg["pan"]));
                        Mark(layers,Convert.ToBoolean(msg["layers"]));
                        Mark(measure,Convert.ToBoolean(msg["measure"]));
                        Mark(weight,Convert.ToBoolean(msg["weight"]));break;
                    case "status": Status((string)msg["message"]);break;
                    case "failure": Fail(web,(string)msg["message"]);break;
                    case "warning": Status((string)msg["message"],true);break;
                    case "ready":
                    case "layout":
                        ready=true;
                        elapsed.Stop();
                        partial|=Convert.ToBoolean(msg["partial"]);
                        selecting=true;
                        try{
                            layouts.Items.Clear();
                            foreach(var name in (System.Collections.IEnumerable)msg["layouts"])layouts.Items.Add(name.ToString());
                            layouts.SelectedItem=msg["layout"] as string;
                        }finally{selecting=false;}
                        var alerts=new List<string>();
                        if(Convert.ToBoolean(msg["empty"]))alerts.Add("No visible entities on this tab");
                        if(partial)alerts.Add("Incomplete geometry");
                        if(Convert.ToInt32(msg["adjustedLeaders"])>0)alerts.Add("Some leaders approximated");
                        int refs=Convert.ToInt32(msg["xrefs"]), loadedRefs=Convert.ToInt32(msg["loadedRefs"]);
                        referenceLabel.Text=refs==0?"No DWG Xrefs":loadedRefs+"/"+refs+" Xrefs loaded";
                        if(refs>loadedRefs)alerts.Insert(0,referenceLabel.Text+" \u00b7 Drawing > Xref root");
                        caution=alerts.Count>0;
                        summary=caution?String.Join(" · ",alerts)+" · Check original":
                          "Interactive  ·  "+elapsed.Elapsed.TotalSeconds.ToString("0.00")+" s  ·  Wheel to zoom, middle-drag to pan";
                        if(type=="ready" && Convert.ToInt32(msg["hiddenMasks"])>0)
                            summary="Opened with white masks hidden  ·  Layers > Restore  ·  "+summary;
                        if(refs>0 && refs==loadedRefs)summary=referenceLabel.Text+" \u00b7 "+summary;
                        Status(summary,caution);
                        UpdateControls();
                        if(type=="ready" && !viewUrl.Contains("&bg="+CanvasRgb))Command("background",CanvasRgb);
                        if(resumeLayout!=null){
                            var name=resumeLayout;resumeLayout=null;
                            if(layouts.Items.Contains(name))layouts.SelectedItem=name;
                        }
                        if(Comparing)cad.Render(drawing,ActiveLayout,true,CanvasRgb);
                        break;
                    case "close":
                        Task.Run(()=>{
                            try{
                                using(var pipe=new NamedPipeClientStream(".","QuickLook.App.Pipe."+WindowsIdentity.GetCurrent().User.Value,PipeDirection.Out)){
                                    pipe.Connect(300);
                                    using(var w=new StreamWriter(pipe,new UTF8Encoding(false)))w.WriteLine("QuickLook.App.PipeMessages.Close||");
                                }
                            }catch(IOException){}catch(TimeoutException){}
                        });break;
                }
            }catch(Exception ex){Fail(web,ex.Message);}
        }
        private void Toggle(){
            if(!ready||web==null||drawing.Bitmap==null)return;
            Command("dismiss");saved=!saved;
            web.Visibility=saved?Visibility.Hidden:Visibility.Visible;
            Status(saved?"Saved thumbnail · May differ from current geometry":summary,!saved&&caution);
            UpdateControls();
        }
        private void Command(string action,string name=null){
            if(ready&&web!=null)web.CoreWebView2.PostWebMessageAsJson(json.Serialize(new {action,name}));
        }
        private static long Memory(CoreWebView2 core){
            long total=0;
            try{
                foreach(var info in core.Environment.GetProcessInfos()){
                    if(info.Kind!=CoreWebView2ProcessKind.Renderer)continue;
                    try{using(var p=Process.GetProcessById(info.ProcessId))total+=p.PrivateMemorySize64;}catch{}
                }
            }catch{}
            return total;
        }
        private void OnTick(object sender,EventArgs e){
            var limit=drawing.Length>Drawing.AutomaticLimit?150:60;
            if(elapsed.IsRunning&&elapsed.Elapsed.TotalSeconds>=limit){Reset("Timed out after "+limit+" seconds.");return;}
            if(web==null||web.CoreWebView2==null)return;
            if(ready && ++ticks%8!=0)return;
            if(budget.Exceeded(Memory(web.CoreWebView2)-memoryBase))Reset("Stopped to limit memory use.");
        }
        private void Fail(WebView2 source,string message){
            Dispatcher.BeginInvoke(new Action(()=>{if(!disposed&&source!=null&&web==source)Reset(message);}));
        }
        private void Release(){
            timer.Stop();elapsed.Stop();viewUrl="";ready=false;saved=false;
            var old=web;web=null;
            if(old==null)return;
            if(old.CoreWebView2!=null){
                old.CoreWebView2.WebMessageReceived-=Received;
                old.CoreWebView2.WebResourceRequested-=ResourcesRequested;
            }
            stage.Children.Remove(old);old.Dispose();
        }
        private void Reset(string message){
            Release();
            if(drawing==null || drawing.Bitmap==null)caption.Text=message;
            Status((drawing!=null&&drawing.Bitmap!=null?"Saved preview · ":"")+message,true);
            UpdateControls();
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;Loaded-=OnLoaded;timer.Tick-=OnTick;
            cad.Dispose();Release();stage.Children.Clear();drawing=null;
        }
    }
}

