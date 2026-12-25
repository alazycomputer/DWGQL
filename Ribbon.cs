// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Xml;
using Shape=System.Windows.Shapes.Path;

namespace QuickLook.Plugin.DWGQL
{
    internal sealed partial class DwgPreview
    {
        private readonly StackPanel ribbon=new StackPanel {Background=ColorBrush("#303A49"),Orientation=Orientation.Horizontal};
        private readonly TextBlock metrics=Label("",11,"#B2C2D6");
        private readonly TextBlock modeLabel=Label("MLightCAD",12,"#CBD8E9");
        private readonly StackPanel inspect=new StackPanel{Orientation=Orientation.Horizontal};
        private Button layers,measure,weight,all,focus,windowZoom,pan;
        private readonly TextBlock position=Label("",11,"#AFC9DF");
        private bool clean;
        private static TextBlock Label(string text,double size,string color) =>
            new TextBlock {Text=text,FontSize=size,Foreground=ColorBrush(color),VerticalAlignment=VerticalAlignment.Center};
        private static Shape Stroke(string data,string color) => new Shape {
            Data=Geometry.Parse(data), Stroke=ColorBrush(color),StrokeThickness=1.55,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round };
        private static Viewbox Logo()
        {
            var doc=new XmlDocument {XmlResolver=null};
            using(var s=typeof(DwgPreview).Assembly.GetManifestResourceStream("DWGQL.Mark"))doc.Load(s);
            var surface=new Canvas{Width=96,Height=96};
            foreach(XmlElement element in doc.GetElementsByTagName("path"))
                surface.Children.Add(new Shape{Data=Geometry.Parse(element.GetAttribute("d")),Fill=ColorBrush(element.GetAttribute("fill"))});
            return new Viewbox{Width=28,Height=28,Child=surface,Margin=new Thickness(10,0,6,0)};
        }
        // Two-tone drafting symbols, kept in device-independent units at any Windows scale.
        private static Viewbox Symbol(string name)
        {
            string line,accent,color="#6ECAFF";
            switch(name){
                case "fit": line="M3 10V4H9 M17 4H23V10 M23 16V22H17 M9 22H3V16";accent="M8 8H18V18H8Z M13 6V20 M6 13H20";break;
                case "all": line="M3 6V3H23V23H3V20 M3 10V16";accent="M6 8L11 5L20 8V18L13 21L6 17Z M6 8L13 12L20 8 M13 12V21";break;
                case "window": line="M16 10A6.5 6.5 0 1 1 3 10A6.5 6.5 0 1 1 16 10 M14 15L23 24";accent="M7 7H12V13H7Z M19 4H23V9 M4 19V23H9";break;
                case "pan": line="M8 14V6Q10 3 12 6V12V3Q14 0 16 3V12V5Q18 3 20 5V13V8Q23 6 23 9V16L20 23H10L3 14Q2 11 5 11L8 14";accent="M11 19H19 M13 16H18";break;
                case "layers": line="M2 13L13 19L24 13 M2 18L13 24L24 18";accent="M2 8L13 2L24 8L13 14Z";break;
                case "measure": line="M2 18L18 2 M8 24L24 8 M6 20L20 6";accent="M6 14V20H12 M14 6H20V12";color="#FFC669";break;
                case "weight": line="M3 5H23 M3 11H23V12H3Z";accent="M3 18H23V21H3Z M3 19.5H23";break;
                case "saved": line="M3 4H23V22H3Z M3 17L10 10L17 17 M14 14L17 11L23 17";accent="M17 7H19V9H17Z M5 19H21";break;
                case "focus": line="M3 10V4H9 M17 4H23V10 M23 16V22H17 M9 22H3V16";accent="M10 13H16 M13 10V16";break;
                case "stop": line="M13 2A11 11 0 1 1 12.99 2";accent="M9 9H17V17H9Z";color="#FCA38C";break;
                default: line="M2 6H10L13 9H24L21 22H3Z";accent="M9 14H17 M13 10V18";break;
            }
            var c=new Canvas {Width=26,Height=26};
            c.Children.Add(Stroke(line,"#E2ECF7"));c.Children.Add(Stroke(accent,color));
            return new Viewbox{Width=23,Height=23,Child=c};
        }
        private static void Caption(Button button,string symbol,string name){
            var panel=new StackPanel {Orientation=Orientation.Vertical};
            panel.Children.Add(Symbol(symbol));
            var label=Label(name,11.5,"#F1F5FA");label.Margin=new Thickness(0,3,0,0);
            panel.Children.Add(label);button.Content=panel;
            System.Windows.Automation.AutomationProperties.SetName(button,name);
        }
        private static Button RibbonTool(string icon,string name,string tip,RoutedEventHandler click)
        {
            var button=Tool("",tip,click);
            button.MinWidth=62;button.Height=54;button.Padding=new Thickness(7,3,7,3);
            button.Margin=new Thickness(1,3,1,3);
            button.IsEnabledChanged+=(s,e)=>button.Opacity=button.IsEnabled?1:.42;
            Caption(button,icon,name);
            return button;
        }
        private static void Mark(Button b,bool active){
            b.Tag=active;b.Background=ColorBrush(active?"#245D89":"#303A49");
        }
        private static Border Divider() => new Border{Width=1,Background=ColorBrush("#505D6C"),Margin=new Thickness(6,8,6,8)};
        private static ListBox Choices(string label)
        {
            var list=new ListBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,
                VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(0)};
            System.Windows.Automation.AutomationProperties.SetName(list,label);
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            var row=new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
            list.ItemsPanel=new ItemsPanelTemplate(row);
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.PaddingProperty,new Thickness(8,5,8,5));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,0,2));
            frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
            frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=frame}));
            style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderBrushProperty,Brushes.Transparent));
            style.Setters.Add(new Setter(Control.ForegroundProperty,ColorBrush("#DAE4F3")));
            style.Setters.Add(new Setter(CursorProperty,Cursors.Hand));
            var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
            hover.Setters.Add(new Setter(Control.BackgroundProperty,ColorBrush("#40546A")));style.Triggers.Add(hover);
            var active=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
            active.Setters.Add(new Setter(Control.BackgroundProperty,ColorBrush("#324B66")));
            active.Setters.Add(new Setter(Control.BorderBrushProperty,ColorBrush("#5CB8FF")));
            active.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));style.Triggers.Add(active);
            list.ItemContainerStyle=style;
            return list;
        }
        private void BuildHeader(DockPanel modes){
            modes.Background=ColorBrush("#202936");
            var title=new DockPanel{Height=36};
            DockPanel.SetDock(title,Dock.Top);modes.Children.Add(title);
            title.Children.Add(Logo());
            var brand=Label("DWGQL",14,"#FFFFFF");brand.FontWeight=FontWeights.SemiBold;
            brand.Margin=new Thickness(0,0,9,0);title.Children.Add(brand);
            title.Children.Add(Divider());
            title.Children.Add(engine);
            focus=Tool("","Clean screen · Ctrl+0",(s,e)=>Clean(!clean));
            focus.Content=Symbol("focus");focus.MinWidth=36;focus.Margin=new Thickness(5,0,7,0);
            DockPanel.SetDock(focus,Dock.Right);title.Children.Add(focus);
            metrics.Margin=new Thickness(4,0,8,0);DockPanel.SetDock(metrics,Dock.Right);title.Children.Add(metrics);
            modeLabel.Margin=new Thickness(10,0,0,0);title.Children.Add(modeLabel);
            hint.TextTrimming=TextTrimming.CharacterEllipsis;hint.FontSize=11;
            hint.Foreground=ColorBrush("#AEBED0");hint.Margin=new Thickness(6,0,8,0);
            title.Children.Add(hint);
            var surface=new ScrollViewer{Content=ribbon,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=ColorBrush("#303A49")};
            modes.Children.Add(surface);
            all=RibbonTool("all","Extents","Include all geometry, including distant objects",(s,e)=>Command("all"));
            windowZoom=RibbonTool("window","Window","Drag a box to zoom into a detail",(s,e)=>Command("window"));
            pan=RibbonTool("pan","Pan","Drag with the left button to pan · Esc to end",(s,e)=>Command("pan"));
            layers=RibbonTool("layers","Layers","Toggle a layer · Shift-click to isolate it",(s,e)=>Command("layers"));
            measure=RibbonTool("measure","Distance","Pick two points to estimate distance in drawing units",(s,e)=>Command("measure"));
            weight=RibbonTool("weight","Lineweight","Toggle display of lineweights",(s,e)=>Command("weight"));
            foreach(var b in new[]{fit,all,windowZoom,pan})inspect.Children.Add(b);
            inspect.Children.Add(Divider());
            foreach(var b in new[]{layers,measure,weight})inspect.Children.Add(b);
            inspect.Children.Add(Divider());
            inspect.Margin=new Thickness(7,0,0,0);
            ribbon.Children.Add(inspect);
            ribbon.Children.Add(alternate);ribbon.Children.Add(action);ribbon.Children.Add(Divider());
            var swatches=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,4,0)};
            swatches.Children.Add(palette);
            var name=Label("",11,"#CEDAEA");name.HorizontalAlignment=HorizontalAlignment.Center;
            Action update=()=>name.Text="Canvas   /   "+((ListBoxItem)palette.SelectedItem).Tag;
            palette.SelectionChanged+=(s,e)=>{if(palette.SelectedIndex>=0)update();};update();
            swatches.Children.Add(name);ribbon.Children.Add(swatches);
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.D0 && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Clean(!clean);}
            };
            SizeChanged+=(s,e)=>{metrics.Visibility=ActualWidth<690?Visibility.Collapsed:Visibility.Visible;};
        }
        private void Clean(bool value){
            clean=value;
            ribbon.Visibility=value?Visibility.Collapsed:Visibility.Visible;
            if(value)Command("dismiss");
            Mark(focus,clean);
            UpdateControls();
            RowDefinitions[3].MaxHeight=value?0:double.PositiveInfinity;
            RowDefinitions[2].MaxHeight=value?0:double.PositiveInfinity;
        }
    }
}

