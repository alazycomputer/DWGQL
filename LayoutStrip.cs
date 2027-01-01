// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace QuickLook.Plugin.DWGQL
{
    // Keep native keyboard selection, focus and automation for every drawing tab.
    internal sealed class LayoutStrip : ListBox
    {
        private static Brush Ink(string color) => (Brush)new BrushConverter().ConvertFromString(color);
        internal LayoutStrip()
        {
            Visibility=Visibility.Collapsed;
            Background=Ink("#242D38");
            BorderThickness=new Thickness(0);
            Padding=new Thickness(10,2,10,2);
            ScrollViewer.SetCanContentScroll(this,false);
            ScrollViewer.SetHorizontalScrollBarVisibility(this,ScrollBarVisibility.Hidden);
            ScrollViewer.SetVerticalScrollBarVisibility(this,ScrollBarVisibility.Disabled);
            var panel=new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
            ItemsPanel=new ItemsPanelTemplate(panel);

            var layer=new FrameworkElementFactory(typeof(Grid));
            var face=new FrameworkElementFactory(typeof(Border));
            face.SetValue(RenderTransformOriginProperty,new Point(.5,.5));
            face.SetValue(RenderTransformProperty,new SkewTransform(-20,0));
            face.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
            face.SetValue(Border.BorderBrushProperty,Ink("#49596C"));
            face.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,1,0));
            layer.AppendChild(face);
            var label=new FrameworkElementFactory(typeof(ContentPresenter));
            label.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            label.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
            label.SetValue(MarginProperty,new Thickness(14,0,14,0));
            layer.AppendChild(label);
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=layer}));
            style.Setters.Add(new Setter(HeightProperty,25d));
            style.Setters.Add(new Setter(CursorProperty,Cursors.Hand));
            style.Setters.Add(new Setter(FontSizeProperty,12d));
            style.Setters.Add(new Setter(ForegroundProperty,Ink("#DBE5F1")));
            style.Setters.Add(new Setter(BackgroundProperty,Ink("#242D38")));
            var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
            hover.Setters.Add(new Setter(BackgroundProperty,Ink("#324357")));
            style.Triggers.Add(hover);
            var active=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
            active.Setters.Add(new Setter(FontWeightProperty,FontWeights.Bold));
            active.Setters.Add(new Setter(BackgroundProperty,Ink("#45566A")));
            active.Setters.Add(new Setter(ForegroundProperty,Brushes.White));
            style.Triggers.Add(active);
            ItemContainerStyle=style;
            PreviewMouseWheel+=(s,e)=>{
                var scroll=FindScroller(this);
                if(scroll==null || scroll.ScrollableWidth<=0)return;
                scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);
                e.Handled=true;
            };
            SelectionChanged+=(s,e)=>Reveal();
            IsVisibleChanged+=(s,e)=>{if(IsVisible)Reveal();};
        }
        private void Reveal(){
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                if(IsVisible && SelectedItem!=null)ScrollIntoView(SelectedItem);
            }));
        }
        private static ScrollViewer FindScroller(DependencyObject parent){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var child=VisualTreeHelper.GetChild(parent,i);
                var found=child as ScrollViewer ?? FindScroller(child);
                if(found!=null)return found;
            }
            return null;
        }
    }
}
