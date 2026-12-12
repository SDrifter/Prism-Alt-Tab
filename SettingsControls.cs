using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Prism {
    internal sealed partial class SettingsPanel {
        void ConfigureScrollbar(){
            var style=new Style(typeof(ScrollBar));
            var track=new FrameworkElementFactory(typeof(ScrollTrack),"PART_Track");
            style.Setters.Add(new Setter(FrameworkElement.WidthProperty,12.0));
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ScrollBar)){VisualTree=track}));
            scroll.Resources[typeof(ScrollBar)]=style;
            redraw.Add(()=>scroll.Resources["ScrollFill"]=StyleSet.Fade(palette.Muted,.52));
        }
        public sealed class ScrollTrack : Track {
            public ScrollTrack(){
                Orientation=Orientation.Vertical;
                IsDirectionReversed=true;
                var grip=new FrameworkElementFactory(typeof(Border));
                grip.SetResourceReference(Border.BackgroundProperty,"ScrollFill");
                grip.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
                grip.SetValue(Border.MarginProperty,new Thickness(3,2,3,2));
                DecreaseRepeatButton=new RepeatButton{Command=ScrollBar.PageUpCommand,Opacity=0,Focusable=false};
                IncreaseRepeatButton=new RepeatButton{Command=ScrollBar.PageDownCommand,Opacity=0,Focusable=false};
                Thumb=new Thumb{MinHeight=18,Template=new ControlTemplate(typeof(Thumb)){VisualTree=grip}};
            }
        }
        // Retain native radio and button automation peers and keyboard semantics.
        sealed class Option : RadioButton {
            static readonly ControlTemplate Blank=new ControlTemplate(typeof(RadioButton)){
                VisualTree=new FrameworkElementFactory(typeof(Border))
            };
            readonly SettingsPanel owner;
            readonly Func<bool> selected;
            readonly int stride;
            readonly TranslateTransform lift=new TranslateTransform();
            readonly string label;
            internal Func<StyleSet> Art;
            internal Option(SettingsPanel owner,string group,string label,int stride,Func<bool> selected,Action choose) {
                this.owner=owner;this.label=label;this.stride=stride;this.selected=selected;
                Template=Blank;GroupName=group;FocusVisualStyle=null;Cursor=Cursors.Hand;
                AutomationProperties.SetName(this,group+", "+label);
                owner.options.Add(this);
                IsKeyboardFocusedChanged+=delegate{InvalidateVisual();};
                MouseEventHandler hover=delegate{
                    if(Art!=null || group=="Layout")Draw.Move(lift,IsMouseOver?-1.5:0,owner.settings.Duration);
                    InvalidateVisual();
                };
                MouseEnter+=hover;MouseLeave+=hover;
                PreviewKeyDown+=Navigate;
                Checked+=delegate{if(!owner.refreshing)choose();};
            }
            internal void Sync(){
                IsChecked=selected();
                IsTabStop=IsChecked==true;
                InvalidateVisual();
            }
            void Navigate(object sender,KeyEventArgs e){
                if(Keyboard.Modifiers!=ModifierKeys.None)return;
                if(e.Key==Key.Enter){IsChecked=true;e.Handled=true;return;}
                var siblings=owner.options.Where(o=>o.GroupName==GroupName).ToList();
                int i=siblings.IndexOf(this);
                switch(e.Key){
                    case Key.Left:i--;break;
                    case Key.Right:i++;break;
                    case Key.Up:i-=stride;break;
                    case Key.Down:i+=stride;break;
                    case Key.Home:i=0;break;
                    case Key.End:i=siblings.Count-1;break;
                    default:return;
                }
                var next=siblings[(i+siblings.Count)%siblings.Count];
                next.Focus();next.IsChecked=true;next.BringIntoView();e.Handled=true;
            }
            protected override void OnRender(DrawingContext d) {
                var style=owner.palette;
                double w=ActualWidth,h=ActualHeight;
                if(style==null || w<12 || h<10)return;
                bool active=IsChecked==true;
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
                d.PushTransform(lift);
                if(Art!=null || GroupName=="Layout"){
                    Rect art=new Rect(3,3,w-6,h-29);
                    if(GroupName=="Layout")Diagram(d,art,style,active);
                    else Miniature(d,art,Art(),GroupName=="Theme");
                    if(active || IsMouseOver){
                        var pen=new Pen(StyleSet.Paint(active?style.Accent:style.Muted),active?2:1);
                        d.DrawRoundedRectangle(null,pen,new Rect(1,1,w-2,art.Height+4),10,10);
                    }
                    Draw.Text(d,label,4,h-11,13,style.Ink,w-(active?24:6),active);
                    if(active){
                        double x=w-11,y=h-11;
                        d.DrawEllipse(StyleSet.Paint(style.Accent),null,new Point(x,y),7,7);
                        var pen=new Pen(StyleSet.Paint(style.Surface),1.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                        d.DrawLine(pen,new Point(x-3.2,y),new Point(x-1,y+2.1));
                        d.DrawLine(pen,new Point(x-1,y+2.1),new Point(x+3.3,y-2.4));
                    }
                } else if(GroupName=="Section"){
                    Draw.Text(d,label,0,h/2,14,active||IsMouseOver?style.Ink:style.Muted,w,active,TextAlignment.Center);
                    if(active)Draw.Box(d,StyleSet.Paint(style.Accent),new Rect(12,h-3,w-24,3),1.5);
                } else if(GroupName=="Swatch"){
                    double rad=Math.Min(13,w*.38);
                    var center=new Point(w/2,h/2);
                    d.DrawEllipse(StyleSet.Paint(StyleSet.Hex(label)),new Pen(StyleSet.Fade(style.Ink,.18),1),center,rad,rad);
                    if(active || IsMouseOver)d.DrawEllipse(null,new Pen(StyleSet.Paint(active?style.Ink:style.Muted),1.5),center,rad+3,rad+3);
                } else {
                    if(active || IsMouseOver)
                        Draw.Box(d,active?StyleSet.Paint(style.Selection):StyleSet.Fade(style.Ink,.06),new Rect(0,0,w,h),6);
                    Draw.Text(d,label,1,h/2,13,active?style.Ink:style.Muted,w-2,active,TextAlignment.Center);
                    if(active)Draw.Box(d,StyleSet.Paint(style.Accent),new Rect(w*.5-9,h-3,18,2),1);
                }
                if(IsKeyboardFocused && owner.keyboard)
                    Draw.Edge(d,StyleSet.Paint(style.Ink),new Rect(.5,.5,w-1,h-1),7);
                d.Pop();
            }
            void Miniature(DrawingContext d,Rect r,StyleSet s,bool railVisible){
                double rail=railVisible?Math.Round(r.Width*.32):0;
                d.PushClip(new RectangleGeometry(r,7,7));
                d.DrawRectangle(StyleSet.Paint(s.Surface),null,r);
                double width=r.Width-rail,scale=Math.Max(width/640,r.Height/420);
                d.PushClip(new RectangleGeometry(new Rect(r.Left+rail,r.Top,width,r.Height)));
                d.DrawRectangle(s.Art,null,new Rect(r.Left+rail+(width-640*scale)/2,r.Top+(r.Height-420*scale)/2,640*scale,420*scale));
                d.Pop();
                if(rail>=26){
                    double x=r.Left+3;
                    for(int i=0;i<3;i++){
                        double y=r.Top+r.Height/2+(i-1)*Math.Min(14,r.Height*.27);
                        if(i==1){
                            Draw.Box(d,StyleSet.Paint(s.Selection),new Rect(x,y-5.5,rail-6,11),2);
                            Draw.Box(d,StyleSet.Paint(s.Accent),new Rect(x,y-3,2,6),1);
                        }
                        d.DrawEllipse(StyleSet.Fade(s.Ink,i==1?.86:.5),null,new Point(x+6,y),2.2,2.2);
                        Draw.Box(d,StyleSet.Fade(s.Ink,i==1?.85:.48),new Rect(x+11,y-1.3,(rail-19)*(i==1?1:.72),2.6),1);
                    }
                }
                d.Pop();
                Draw.Edge(d,StyleSet.Fade(owner.palette.Ink,.16),r,7);
            }
            void Diagram(DrawingContext d,Rect r,StyleSet s,bool active){
                Draw.Box(d,active?StyleSet.Paint(s.Selection):StyleSet.Fade(s.Ink,.055),r,7);
                var tint=StyleSet.Fade(s.Ink,.45); var accent=StyleSet.Paint(s.Accent);
                double x=r.Left+(r.Width-56)/2,y=r.Top+(r.Height-36)/2;
                d.PushTransform(new TranslateTransform(x,y));
                if(label=="Studio" || label=="Compact"){
                    if(label=="Studio")Draw.Box(d,StyleSet.Fade(s.Ink,.24),new Rect(25,1,31,34),3);
                    for(int i=0;i<3;i++)Draw.Box(d,i==1?accent:tint,new Rect(label=="Compact"?12:0,2+12*i,label=="Compact"?32:21,8),2);
                } else if(label=="Grid"){
                    for(int i=0;i<6;i++)Draw.Box(d,i==1?accent:tint,new Rect(1+19*(i%3),2+18*(i/3),15,14),3);
                } else {
                    if(label=="Focus")Draw.Box(d,StyleSet.Fade(s.Ink,.27),new Rect(4,0,48,22),3);
                    for(int i=0;i<4;i++)Draw.Box(d,i==1?accent:tint,new Rect(2+14*i,label=="Focus"?26:13,10,10),2);
                }
                d.Pop();
            }
        }
        sealed class CommandButton : Button {
            static readonly ControlTemplate Blank=new ControlTemplate(typeof(Button)){
                VisualTree=new FrameworkElementFactory(typeof(Border))
            };
            readonly SettingsPanel owner;
            readonly string text,icon;
            internal CommandButton(SettingsPanel owner,string label,double width,Action action,string symbol=null){
                this.owner=owner;this.text=label;this.icon=symbol;
                Template=Blank;FocusVisualStyle=null;Cursor=Cursors.Hand;
                Width=width;Height=34;VerticalAlignment=VerticalAlignment.Center;
                AutomationProperties.SetName(this,label);
                Click+=delegate{action();};
                owner.redraw.Add(InvalidateVisual);
                IsKeyboardFocusedChanged+=delegate{InvalidateVisual();};
                MouseEnter+=delegate{InvalidateVisual();};MouseLeave+=delegate{InvalidateVisual();};
                IsEnabledChanged+=delegate{InvalidateVisual();};
                ToolTip=label;
            }
            protected override void OnRender(DrawingContext d){
                var s=owner.palette;
                if(s==null || ActualWidth<4)return;
                var bounds=new Rect(.5,.5,ActualWidth-1,ActualHeight-1);
                Draw.Box(d,StyleSet.Fade(s.Ink,IsPressed?.14:IsMouseOver&&IsEnabled?.085:.022),bounds,7);
                Draw.Edge(d,StyleSet.Paint(IsKeyboardFocused&&owner.keyboard?s.Ink:s.Rule),bounds,7);
                var ink=IsEnabled?s.Ink:s.Muted;
                if(icon==null)Draw.Text(d,text,1,ActualHeight/2,13,ink,ActualWidth-2,true,TextAlignment.Center);
                else Draw.Symbol(d,icon,ActualWidth/2,ActualHeight/2,13,ink);
            }
        }
    }
}
