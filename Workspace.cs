// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

namespace QuickLook.Plugin.DWGQL
{
    internal sealed partial class DwgPreview
    {
        private readonly ListBox sections=Choices("Ribbon tabs");
        private readonly TextBlock countLabel=Label("Layers",12,"#F4F7FC");
        private readonly TextBlock spaceLabel=Label("MODEL",11,"#E4ECF6");
        private readonly TextBlock canvasName=Label("",12,"#EBF2F9");
        private readonly StackPanel tail=new StackPanel {Orientation=Orientation.Horizontal};
        private Button minimize,isolate,gridSwitch,navSwitch,lineSwitch,weightSwitch,cmdSwitch,commandKey;
        private bool collapsed,hasCad;
        private static StackPanel Row(params UIElement[] items)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var item in items)Attach(row,item);
            return row;
        }
        private static void Attach(Panel panel,UIElement item)
        {
            if(VisualTreeHelper.GetParent(item) is Panel old)old.Children.Remove(item);
            panel.Children.Add(item);
        }
        private static StackPanel Stack(params UIElement[] items)
        {
            var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,2,0)};
            foreach(var item in items)Attach(p,item);
            return p;
        }
        private static Button Small(string glyph,string text,string tip,RoutedEventHandler click)
        {
            var b=Tool("",tip,click);
            b.Margin=new Thickness(0);b.Background=Brushes.Transparent;
            b.Height=22;b.MinWidth=0;b.Padding=new Thickness(5,0,7,0);
            var icon=Symbol(glyph,16);icon.Margin=new Thickness(0,0,5,0);
            b.Content=Row(icon,Label(text,12,"#F2F6FA"));
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            AutomationProperties.SetName(b,text);
            return b;
        }
        private static Button Quick(string glyph,string title,RoutedEventHandler click)
        {
            var b=Tool("",title,click);
            b.Content=Symbol(glyph,17);b.MinWidth=27;b.Height=25;
            b.Margin=new Thickness(1,0,1,0);b.Padding=new Thickness(4,0,4,0);
            b.Background=Brushes.Transparent;
            AutomationProperties.SetName(b,title);
            return b;
        }
        private static Border Group(string caption,params UIElement[] items)
        {
            var content=Row(items);
            content.Height=68;
            content.Margin=new Thickness(5,0,5,0);
            content.HorizontalAlignment=HorizontalAlignment.Center;
            var title=Label(caption,11.5,"#D5DFEA");
            title.HorizontalAlignment=HorizontalAlignment.Center;
            var p=new StackPanel();
            p.Children.Add(content);
            p.Children.Add(new Border{Height=19,Background=ColorBrush("#303945"),Child=title});
            return new Border{Child=p,BorderThickness=new Thickness(0,0,1,0),BorderBrush=ColorBrush("#202936")};
        }
        private Button versionButton,releaseButton;
        private int releaseLookup;
        private readonly TextBlock checkResult=Label("",11.5,"#D7E3F0");
        private readonly TextBlock installedVersion=Label("v"+ReleaseCheck.Installed,11.5,"#97DBFF");
        private readonly TextBlock releaseText=Label("GitHub",12,"#D7E3F0");
        private bool hasUpdate;

        private void AddReleaseButton(DockPanel title)
        {
            versionButton=Tool("","Check for updates",(s,e)=>CheckForRelease(true));
            versionButton.Height=23;
            versionButton.MinWidth=0;
            versionButton.Padding=new Thickness(6,0,6,0);
            versionButton.Margin=new Thickness(5,0,0,0);
            installedVersion.Margin=new Thickness(0,0,4,0);
            checkResult.Margin=new Thickness(5,0,0,0);
            versionButton.Content=Row(installedVersion,Symbol("refresh",15),checkResult);
            AutomationProperties.SetName(versionButton,"Check for updates · DWGQL v"+ReleaseCheck.Installed);
            ToolTipService.SetShowOnDisabled(versionButton,true);
            title.Children.Add(versionButton);
            releaseButton=Tool("","View releases on GitHub",(s,e)=>{
                try{
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        ReleaseCheck.Releases){UseShellExecute=true});
                }catch(Exception){Status("Could not open GitHub. Visit github.com/alazycomputer/DWGQL/releases/latest",true);}
            });
            releaseButton.Height=23;
            releaseButton.MinWidth=0;
            releaseButton.Padding=new Thickness(6,0,6,0);
            releaseButton.Margin=new Thickness(1,0,0,0);
            releaseButton.MouseLeave+=(s,e)=>ColorReleaseButton();
            releaseButton.Content=Row(releaseText,Symbol("release",15));
            releaseText.Margin=new Thickness(0,0,4,0);
            releaseText.FontWeight=FontWeights.SemiBold;
            title.Children.Add(releaseButton);
            ShowRelease(null);
        }
        private void ColorReleaseButton()
        {
            releaseButton.Background=ColorBrush(hasUpdate?"#155B46":"#313E4E");
        }
        private void SizeReleaseButton()
        {
            // Leave the engine selector and the four ribbon tabs accessible.
            var available=ActualWidth-(ActualWidth<635?215:300)-(ActualWidth>=512?290:65);
            bool feedback=checkResult.Text.Length>0 && available>=(hasUpdate?380:225);
            checkResult.Visibility=feedback?Visibility.Visible:Visibility.Collapsed;
            releaseText.Visibility=available>=(hasUpdate?265:feedback?300:155)?Visibility.Visible:Visibility.Collapsed;
            installedVersion.Visibility=available>=110?Visibility.Visible:Visibility.Collapsed;
            versionButton.Visibility=available>=66?Visibility.Visible:Visibility.Collapsed;
            releaseButton.Visibility=available>=35?Visibility.Visible:Visibility.Collapsed;
        }
        private void ShowRelease(Version latest) => DisplayRelease(latest,false);

        private void DisplayRelease(Version latest,bool manual)
        {
            hasUpdate=latest!=null && latest>ReleaseCheck.Installed;
            releaseText.Text=hasUpdate?"Plugin update available":"GitHub";
            installedVersion.Foreground=ColorBrush(hasUpdate?"#BCFFE0":"#97DBFF");
            string message=hasUpdate?"Plugin update available · v"+latest:
                latest==null?ReleaseCheck.Status:
                latest<ReleaseCheck.Installed?"Local build is newer":"Up to date";
            checkResult.Text=manual && !hasUpdate?(latest==null?"Check failed":message):"";
            checkResult.Foreground=ColorBrush(latest==null?"#FFCD61":"#D7E3F0");
            versionButton.ToolTip="Check for updates · DWGQL v"+ReleaseCheck.Installed+" · "+message;
            AutomationProperties.SetHelpText(versionButton,message);
            string tip="DWGQL v"+ReleaseCheck.Installed+" · "+message+" · Open GitHub";
            releaseButton.ToolTip=tip;
            AutomationProperties.SetName(releaseButton,tip);
            ColorReleaseButton();
            SizeReleaseButton();
        }
        private async void CheckForRelease(bool manual=false)
        {
            int id=++releaseLookup;
            if(manual){
                versionButton.IsEnabled=false;
                checkResult.Text="Checking…";
                checkResult.Foreground=ColorBrush("#97DBFF");
                SizeReleaseButton();
            }
            versionButton.ToolTip="Checking GitHub for updates";
            var latest=await (manual?ReleaseCheck.Refresh():ReleaseCheck.Latest());
            if(disposed || id!=releaseLookup)return;
            versionButton.IsEnabled=true;
            DisplayRelease(latest,manual);
        }
        private void BuildHeader(DockPanel modes)
        {
            System.Windows.Documents.TextElement.SetFontFamily(this,new FontFamily("Segoe UI"));
            UseLayoutRounding=true;
            modes.Background=ColorBrush("#252D38");
            var title=new DockPanel{Height=32,LastChildFill=false};
            DockPanel.SetDock(title,Dock.Top);modes.Children.Add(title);
            var brand=Label("DWGQL",13,"#FFFFFF");brand.FontWeight=FontWeights.SemiBold;
            var identity=Tool("","Drawing information",(s,e)=>sections.SelectedIndex=3);
            identity.Background=Brushes.Transparent;identity.Content=Row(Logo(),brand);
            identity.Margin=new Thickness(0);identity.Padding=new Thickness(0,0,7,0);
            AutomationProperties.SetName(identity,"Drawing information");
            title.Children.Add(identity);
            sections.ItemsSource=new[]{"Home","View","Inspect","Drawing"};
            sections.FontSize=12.5;sections.SelectedIndex=0;
            sections.VerticalAlignment=VerticalAlignment.Bottom;
            title.Children.Add(sections);
            minimize=Quick("collapse","Minimize ribbon",(s,e)=>CollapseRibbon(!collapsed));
            focus=Quick("focus","Clean screen · Ctrl+0",(s,e)=>Clean(!clean));
            foreach(var docked in new UIElement[]{minimize,focus,Divider(),engine,modeLabel}){
                DockPanel.SetDock(docked,Dock.Right);title.Children.Add(docked);
            }
            AddReleaseButton(title);
            minimize.Margin=new Thickness(1,0,6,0);
            engine.FontSize=12;
            modeLabel.Margin=new Thickness(0,0,9,0);
            var surface=new ScrollViewer{Content=ribbon,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=ColorBrush("#3B4553")};
            surface.PreviewMouseWheel+=(s,e)=>{
                if(surface.ScrollableWidth<=0)return;
                surface.ScrollToHorizontalOffset(surface.HorizontalOffset-e.Delta);e.Handled=true;
            };
            var ribbonBox=new DockPanel();
            var left=Tool("‹","Previous panels",(s,e)=>surface.ScrollToHorizontalOffset(surface.HorizontalOffset-280));
            var right=Tool("›","More panels",(s,e)=>surface.ScrollToHorizontalOffset(surface.HorizontalOffset+280));
            foreach(var b in new[]{left,right}){
                b.MinWidth=18;b.Width=18;b.Height=87;b.Padding=new Thickness(0);b.Margin=new Thickness(0);
                b.FontSize=22;b.Visibility=Visibility.Collapsed;
                DockPanel.SetDock(b,b==left?Dock.Left:Dock.Right);ribbonBox.Children.Add(b);
            }
            ribbonBox.Children.Add(surface);modes.Children.Add(ribbonBox);
            void CheckOverflow(){
                bool overflow=ribbon.IsVisible&&ribbon.DesiredSize.Width>ribbonBox.ActualWidth;
                left.Visibility=right.Visibility=overflow?Visibility.Visible:Visibility.Collapsed;
                left.IsEnabled=surface.HorizontalOffset>0;
                right.IsEnabled=surface.HorizontalOffset<surface.ScrollableWidth;
                left.Opacity=left.IsEnabled?1:.45;right.Opacity=right.IsEnabled?1:.45;
            }
            surface.ScrollChanged+=(s,e)=>CheckOverflow();
            ribbonBox.SizeChanged+=(s,e)=>CheckOverflow();
            ribbon.IsVisibleChanged+=(s,e)=>CheckOverflow();
            action.IsVisibleChanged+=(s,e)=>{if(action.IsVisible)action.BringIntoView();};
            all=Small("all","Extents","Include all geometry · Shift+Home",(s,e)=>Command("all"));
            windowZoom=Small("window","Window","Zoom into a rectangular window · Z",(s,e)=>Command("window"));
            pan=RibbonTool("pan","Pan","Pan · P or middle-drag",(s,e)=>Command("pan"));
            layers=RibbonTool("layers","Layers","Layer properties · LA",(s,e)=>Command("layers"));
            isolate=Small("layers","Isolate","Pick a single layer to inspect · LAYISO",(s,e)=>Command("isolate"));
            measure=RibbonTool("measure","Distance","Measure in drawing units · DI · F3 toggles object snap",(s,e)=>Command("measure"));
            weight=Small("weight","Lineweight","Display lineweights · LW",(s,e)=>Command("weight"));
            navSwitch=Small("pan","Navigation Bar","Show the navigation bar",(s,e)=>Command("navbar"));
            lineSwitch=Small("grid","Grid","Toggle drawing grid · F7",(s,e)=>Command("grid"));
            cmdSwitch=Small("coords","Command Line","Command line · Ctrl+9",(s,e)=>Command("cmdline"));
            palette.ToolTip="Drawing background";
            Action name=()=>canvasName.Text=((ListBoxItem)palette.SelectedItem).Tag.ToString();
            palette.SelectionChanged+=(s,e)=>{if(palette.SelectedIndex>=0)name();};name();
            sections.SelectionChanged+=(s,e)=>{
                if(collapsed)CollapseRibbon(false);
                BuildPanels();surface.ScrollToLeftEnd();
            };
            sections.PreviewMouseLeftButtonDown+=(s,e)=>{
                if(clean)Clean(false);
                if(collapsed)CollapseRibbon(false);
                else if(e.ClickCount==2)CollapseRibbon(true);
            };
            PreviewKeyDown+=(s,e)=>{
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.D0){e.Handled=true;Clean(!clean);}
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.D9){e.Handled=true;Command("cmdline");}
                if(e.Key==Key.F7){e.Handled=true;Command("grid");}
            };
            SizeChanged+=(s,e)=>{
                engine.FontSize=ActualWidth<680?11:12;
                SizeReleaseButton();
                identity.Visibility=ActualWidth<635?Visibility.Collapsed:Visibility.Visible;
                engine.Visibility=hasCad&&ActualWidth>=512?Visibility.Visible:Visibility.Collapsed;
                modeLabel.Visibility=!engine.IsVisible&&ActualWidth>=630?Visibility.Visible:Visibility.Collapsed;
                position.Visibility=ActualWidth<735||Comparing?Visibility.Collapsed:Visibility.Visible;
                tail.Visibility=ActualWidth<560||Comparing?Visibility.Collapsed:Visibility.Visible;
            };
            BuildPanels();
        }
        private void SelectProjectRoot()
        {
            if(!ready||disposed)return;
            using(var picker=new System.Windows.Forms.FolderBrowserDialog{
                Description="Select a local project folder containing this DWG and its references. The drawing will reload.",
                SelectedPath=projectRoot??Path.GetDirectoryName(path),ShowNewFolderButton=false
            }){
                if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK||disposed)return;
                try{
                    var root=picker.SelectedPath;
                    if(root.Length<=3 || root[1]!=':' || new DriveInfo(root.Substring(0,3)).DriveType!=DriveType.Fixed)
                        throw new ArgumentException("Choose a local project folder, not a drive.");
                    new XrefSource(path,root);
                    projectRoot=root;
                    resumeLayout=ActiveLayout;
                    Release();
                    Start();
                }catch(ArgumentException ex){Status(ex.Message,true);}
            }
        }
        private void BuildPanels()
        {
            ribbon.Children.Clear();inspect.Children.Clear();
            var previous=Small("previous","Previous","Previous view · ZP",(s,e)=>Command("previous"));
            var restore=Small("restore","Restore","Restore drawing layer visibility",(s,e)=>Command("restoreLayers"));
            var countIcon=Symbol("layers",15);countIcon.Margin=new Thickness(4,0,6,0);
            var count=Row(countIcon,countLabel);count.Height=21;
            countLabel.MinWidth=73;
            var navigation=Group("Navigate",fit,pan,Stack(windowZoom,all,previous));
            var layerTools=Group("Layers",layers,Stack(count,isolate,restore));
            var display=Group("Display",Stack(weight,lineSwitch,cmdSwitch));
            var inquiry=Group("Inquiry",measure);
            var colorIcon=Symbol("color",16);colorIcon.Margin=new Thickness(6,0,6,0);
            var color=Row(colorIcon,canvasName);color.Margin=new Thickness(0,0,0,3);
            var canvas=Group("Background",Stack(color,palette));
            var screen=RibbonTool("focus","Clean Screen","Maximize the drawing · Ctrl+0",(s,e)=>Clean(!clean));
            var shared=Group("Preview",alternate,action,screen);
            var zoom=Group("Zoom",RibbonTool("in","Zoom In","Zoom in · ZI",(s,e)=>Command("in")),
                RibbonTool("out","Zoom Out","Zoom out · ZO",(s,e)=>Command("out")));
            var info=Stack(Label(Path.GetFileName(path),13,"#FFFFFF"),metrics);
            info.MaxWidth=300;
            var detail=Group("Drawing information",Symbol("info",32),info);
            hint.FontSize=11.5;hint.MaxWidth=330;hint.TextWrapping=TextWrapping.Wrap;
            bool cadOnly=engine.SelectedIndex==1;
            if(!cadOnly){
                switch(sections.SelectedIndex){
                    case 1:
                        foreach(var g in new[]{navigation,zoom,display,Group("Interface",navSwitch)})inspect.Children.Add(g);
                        break;
                    case 2:
                        foreach(var g in new[]{inquiry,layerTools,display,navigation})inspect.Children.Add(g);
                        break;
                    case 3:break;
                    default:
                        foreach(var g in new[]{navigation,layerTools,inquiry,display})inspect.Children.Add(g);
                        break;
                }
                ribbon.Children.Add(inspect);
            }
            if(sections.SelectedIndex==3||cadOnly){
                ribbon.Children.Add(detail);
                if(!cadOnly){
                    var choose=Small("layers","Xref root","Choose a parent folder for relative DWG references and reload",(s,e)=>SelectProjectRoot());
                    ribbon.Children.Add(Group("References",Stack(referenceLabel,choose)));
                }
                if(hasCad)ribbon.Children.Add(Group("Rendering engine",Symbol("compare",28),hint));
            }
            ribbon.Children.Add(canvas);
            ribbon.Children.Add(shared);
            if(cadOnly)shared.Visibility=Visibility.Collapsed;
            if(!cadOnly&&sections.SelectedIndex==2)ribbon.Children.Add(detail);
        }
        private void CollapseRibbon(bool value){
            collapsed=value;
            ribbon.Visibility=clean||collapsed?Visibility.Collapsed:Visibility.Visible;
            minimize.Content=Symbol(value?"expand":"collapse",16);
            minimize.ToolTip=value?"Expand ribbon":"Minimize ribbon";
        }
        private void Clean(bool value){
            clean=value;
            if(value)Command("dismiss");
            Command(value?"quiet":"normal");
            CollapseRibbon(collapsed);Mark(focus,clean);UpdateControls();
            RowDefinitions[3].MaxHeight=value?0:double.PositiveInfinity;
            RowDefinitions[2].MaxHeight=value?0:double.PositiveInfinity;
        }
    }
}
