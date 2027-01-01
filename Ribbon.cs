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
        private readonly StackPanel ribbon=new StackPanel {Background=ColorBrush("#3B4553"),Orientation=Orientation.Horizontal};
        private readonly TextBlock metrics=Label("",11,"#B2C2D6");
        private readonly TextBlock modeLabel=Label("MLightCAD",12,"#CBD8E9");
        private readonly StackPanel inspect=new StackPanel{Orientation=Orientation.Horizontal};
        private Button layers,measure,weight,all,focus,windowZoom,pan;
        private readonly TextBlock position=Label("",11,"#AFC9DF");
        private bool clean;
        private static TextBlock Label(string text,double size,string color) =>
            new TextBlock {Text=text,FontSize=size,Foreground=ColorBrush(color),VerticalAlignment=VerticalAlignment.Center};
        private static Viewbox Logo()
        {
            var doc=new XmlDocument {XmlResolver=null};
            using(var s=typeof(DwgPreview).Assembly.GetManifestResourceStream("DWGQL.Mark"))doc.Load(s);
            var surface=new Canvas{Width=96,Height=96};
            foreach(XmlElement element in doc.GetElementsByTagName("path"))
                surface.Children.Add(new Shape{Data=Geometry.Parse(element.GetAttribute("d")),Fill=ColorBrush(element.GetAttribute("fill"))});
            return new Viewbox{Width=24,Height=24,Child=surface,Margin=new Thickness(8,0,5,0)};
        }
        // Original drafting glyphs share a 32-unit artboard. Freeze the drawings
        // so compact controls and large ribbon buttons can reuse the same vectors.
        private static readonly System.Collections.Generic.Dictionary<string,DrawingImage> IconArt =
            new System.Collections.Generic.Dictionary<string,DrawingImage>();
        private static Viewbox Symbol(string name,double size=28)
        {
            DrawingImage art;
            lock(IconArt){
                if(!IconArt.TryGetValue(name,out art))IconArt[name]=art=DrawSymbol(name);
            }
            return new Viewbox{Width=size,Height=size,Child=new Image{Width=32,Height=32,Source=art}};
        }
        private static DrawingImage DrawSymbol(string name)
        {
            const string white="#F1F5F9",silver="#CAD4DD",muted="#93A6B8",dark="#253343",
                         blue="#58B6FF",pale="#97DBFF",slate="#3D6585",gold="#FFCD61",
                         green="#8BD989",coral="#FF8C85";
            var drawing=new DrawingGroup();
            using(var dc=drawing.Open()){
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
                void Fill(string color,string path) =>
                    dc.DrawGeometry(ColorBrush(color),null,Geometry.Parse(path));
                void Line(string color,string path,double width=2){
                    var pen=new Pen(ColorBrush(color),width){
                        StartLineCap=PenLineCap.Square,EndLineCap=PenLineCap.Square,LineJoin=PenLineJoin.Round};
                    dc.DrawGeometry(null,pen,Geometry.Parse(path));
                }
                void Disc(string color,double x,double y,double radius) =>
                    dc.DrawEllipse(ColorBrush(color),null,new Point(x,y),radius,radius);
                void Lens(){
                    Line(dark,"M19 19L28 28",6);
                    Line(muted,"M19 19L28 28",4);
                    Line(white,"M21 19L29 27",1.5);
                    Disc(silver,12,12,11);
                    Disc(dark,12,12,9);
                }
                switch(name){
                    case "refresh":
                        Line(pale,"M26 13A10.5 10.5 0 1 0 25 22 M26 5V13H18",3);
                        break;
                    case "release":
                        Line(blue,"M4 11V27H21 M13 5H27V19 M26 6L12 20",3);
                        break;
                    case "fit":
                        Line(silver,"M2 10V3H10 M22 3H30V10 M30 22V29H22 M10 29H2V22");
                        Fill(slate,"M6 9H26V23H6Z");
                        Line(blue,"M6 9H26V23H6Z");
                        Line(pale,"M10 19V14H15V19 M15 14L19 12L23 14V19H17",1.5);
                        break;
                    case "all":
                        Lens();
                        Line(blue,"M6 10V6H10 M14 6H18V10 M18 14V18H14 M10 18H6V14");
                        Fill(pale,"M9 10H15V14H9Z");
                        break;
                    case "in":
                    case "out":
                        Lens();
                        Line(pale,"M7 12H17",2.5);
                        if(name=="in")Line(pale,"M12 7V17",2.5);
                        break;
                    case "window":
                        Lens();
                        Fill(slate,"M6 8H18V16H6Z");
                        Line(blue,"M6 8H18V16H6Z",1.6);
                        Fill(white,"M4 6H8V10H4Z M16 14H20V18H16Z");
                        break;
                    case "previous":
                        Lens();
                        Line(blue,"M7 11H14Q18 11 17 15Q16 17 13 17H11",2);
                        Fill(pale,"M5 11L11 6V16Z");
                        break;
                    case "pan":
                        const string palm="M10 29V27L2 17Q1 14 4.5 14L9 17.5L7 7Q7 4 10.5 5L13 13L12 3Q13 0 16 2L18 12V4Q19 1 22 3L22.5 13L24 7Q26 4 28 7L27 21L24 27V29Z";
                        Fill(silver,palm);
                        Line(white,palm,1.5);
                        Line(muted,"M10 18L14 21 M13 14L12 10 M18 13L17.5 10 M22.5 14V11",1.5);
                        Fill(muted,"M13 26H23L26 20L24 28H13Z");
                        break;
                    case "layers":
                    case "restore":
                        Fill(muted,"M1 21L4 19L16 25L28 19L31 21L16 29Z");
                        Fill(silver,"M1 15L4 13L16 19L28 13L31 15L16 23Z");
                        Fill(slate,"M2 9L16 2L30 9L16 16Z");
                        Line(pale,"M2 9L16 2L30 9L16 16Z",1.8);
                        if(name=="restore"){
                            Disc(dark,23,23,9.5);
                            Line(green,"M18 20A6 6 0 1 1 18 26",2.5);
                            Fill(green,"M15 15L23 22H15Z");
                        }
                        break;
                    case "measure":
                        Line(silver,"M3 16L16 29 M16 3L29 16",1.8);
                        Line(gold,"M8 21L21 8",2);
                        Fill(gold,"M6 23L10 15L14 19Z M23 6L19 14L15 10Z");
                        Fill(blue,"M1 14H6V19H1Z M14 1H19V6H14Z");
                        Line(white,"M18 29L29 18 M23 24L25 26 M27 20L29 22",1.6);
                        break;
                    case "weight":
                        Fill(silver,"M2 4H30V5.5H2Z M2 10H30V13H2Z");
                        Fill(blue,"M2 17H30V21H2Z M2 24H30V30H2Z");
                        break;
                    case "saved":
                        Fill(dark,"M2 5H30V27H2Z");
                        Line(silver,"M2 5H30V27H2Z M5 8H27",1.8);
                        Disc(gold,22,13,2.5);
                        Fill(blue,"M5 23L13 12L18 19L21 16L27 23Z");
                        break;
                    case "focus":
                        Line(silver,"M2 10V4H10 M22 4H30V10 M30 22V28H22 M10 28H2V22");
                        Line(blue,"M6 8L12 14 M26 8L20 14 M6 24L12 18 M26 24L20 18",2.5);
                        break;
                    case "stop":
                        Fill(coral,"M10 2H22L30 10V22L22 30H10L2 22V10Z");
                        Fill(dark,"M10 10H22V22H10Z");
                        break;
                    case "load":
                        Fill(gold,"M2 26V6H12L16 10H28V26Z");
                        Fill(slate,"M2 27L6 14H31L27 27Z");
                        Line(pale,"M2 27L6 14H31L27 27Z",1.7);
                        Line(white,"M14 20H22 M19 17L22 20L19 23",1.7);
                        break;
                    case "compare":
                        Fill(slate,"M2 6H14V26H2Z M18 6H30V26H18Z");
                        Line(blue,"M2 6H14V26H2Z M5 11H11 M7 14V21H11",1.8);
                        Line(green,"M18 6H30V26H18Z M21 11H27 M23 14V21H27",1.8);
                        break;
                    case "grid":
                        Line(silver,"M4 4H28V28H4Z M4 12H28 M4 20H28 M12 4V28 M20 4V28",1.8);
                        break;
                    case "crosshair":
                        Line(silver,"M1 16H11 M21 16H31 M16 1V11 M16 21V31");
                        Line(pale,"M11 11H21V21H11Z");
                        break;
                    case "model":
                    case "drawing":
                        Fill(slate,"M3 9L16 2L29 9V23L16 30L3 23Z");
                        Fill(blue,"M3 9L16 2L29 9L16 16Z");
                        Line(silver,"M3 9L16 2L29 9V23L16 30L3 23Z M3 9L16 16L29 9 M16 16V30");
                        break;
                    case "sheet":
                        Fill(silver,"M5 2H19L27 10V30H5Z");
                        Fill(muted,"M18 2V11H27Z");
                        Line(slate,"M9 15H23V26H9Z M16 26V22H23");
                        break;
                    case "info":
                        Disc(blue,16,16,14);
                        Disc(dark,16,16,11.5);
                        Disc(white,16,10,2);
                        Line(white,"M14 15H16V23 M14 23H18",2.5);
                        break;
                    case "color":
                        Fill(blue,"M1 2H19V20H1Z");
                        Fill(gold,"M13 12H31V30H13Z");
                        Fill(green,"M13 12H19V20H13Z");
                        break;
                    case "coords":
                        Line(green,"M6 25V6",2.5);
                        Fill(green,"M2 9L6 1L10 9Z");
                        Line(coral,"M6 25H26",2.5);
                        Fill(coral,"M23 21L31 25L23 29Z");
                        Line(blue,"M6 25L18 13",2.5);
                        Fill(silver,"M3 22H9V28H3Z");
                        break;
                    case "collapse":
                        Line(silver,"M5 21L16 10L27 21",3);
                        break;
                    case "expand":
                        Line(silver,"M5 11L16 22L27 11",3);
                        break;
                    case "home":
                        Fill(slate,"M6 14L16 5L26 14V28H6Z");
                        Line(silver,"M6 15V28H26V15 M1.5 16L16 3L30.5 16",2.3);
                        Fill(pale,"M13 18H19V27H13Z");
                        break;
                    default:
                        Line(silver,"M3 3H29V29H3Z M9 16H23 M16 9V23",2);
                        break;
                }
            }
            var result=new DrawingImage(drawing);
            result.Freeze();
            return result;
        }
        private static void Caption(Button button,string symbol,string name){
            var panel=new StackPanel {Orientation=Orientation.Vertical};
            panel.Children.Add(Symbol(symbol,31));
            var label=Label(name,12,"#F1F5FA");label.Margin=new Thickness(0,4,0,0);
            panel.Children.Add(label);button.Content=panel;
            System.Windows.Automation.AutomationProperties.SetName(button,name);
        }
        private static Button RibbonTool(string icon,string name,string tip,RoutedEventHandler click)
        {
            var button=Tool("",tip,click);
            button.Background=Brushes.Transparent;button.MinWidth=55;button.Height=62;button.Padding=new Thickness(6,3,6,3);
            button.Margin=new Thickness(1,1,1,1);
            button.IsEnabledChanged+=(s,e)=>button.Opacity=button.IsEnabled?1:.42;
            Caption(button,icon,name);
            return button;
        }
        private static void Mark(Button b,bool active){
            b.Tag=active;b.Background=ColorBrush(active?"#336799":"#00000000");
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
            frame.SetValue(Border.PaddingProperty,new Thickness(7,4,7,4));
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
            active.Setters.Add(new Setter(Control.BackgroundProperty,ColorBrush("#3E5067")));
            active.Setters.Add(new Setter(Control.BorderBrushProperty,ColorBrush("#5CB8FF")));
            active.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));style.Triggers.Add(active);
            list.ItemContainerStyle=style;
            return list;
        }
    }
}
