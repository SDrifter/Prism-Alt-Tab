using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Prism {
    internal static class Draw {
        static readonly FontFamily UI=new FontFamily("Segoe UI Variable Text, Segoe UI");
        static readonly Typeface Regular=new Typeface(UI,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
        static readonly Typeface Medium=new Typeface(UI,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        static readonly Typeface Icons=new Typeface("Segoe Fluent Icons, Segoe MDL2 Assets");
        internal static void Text(DrawingContext d,string text,double x,double center,double size,Color color,double max,
                                  bool bold=false,TextAlignment align=TextAlignment.Left,bool glyph=false) {
            var line=new FormattedText((text??"").Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                glyph?Icons:(bold?Medium:Regular),size,StyleSet.Paint(color),1.0);
            line.MaxTextWidth=Math.Max(1,max);line.MaxLineCount=1;
            line.Trimming=TextTrimming.CharacterEllipsis;line.TextAlignment=align;
            d.DrawText(line,new Point(x,Math.Round(center-line.Height*.5)));
        }
        internal static void Symbol(DrawingContext d,string glyph,double x,double y,double size,Color color) {
            double width=Math.Max(30,Math.Ceiling(size*.8)*2);
            Text(d,glyph,x-width/2,y,size,color,width,false,TextAlignment.Center,true);
        }
        internal static void Box(DrawingContext d,Brush paint,Rect r,double radius) {
            d.DrawRoundedRectangle(paint,null,r,radius,radius);
        }
        internal static void Edge(DrawingContext d,Brush paint,Rect r,double radius) {
            d.DrawRoundedRectangle(null,new Pen(paint,1),r,radius,radius);
        }
        internal static void Move(TranslateTransform t,double y,double speed) {
            Move(t,TranslateTransform.YProperty,y,speed);
        }
        internal static void Move(TranslateTransform t,Vector by,double speed) {
            Move(t,TranslateTransform.XProperty,by.X,speed);
            Move(t,TranslateTransform.YProperty,by.Y,speed);
        }
        static void Move(TranslateTransform t,DependencyProperty axis,double value,double speed) {
            double from=(double)t.GetValue(axis);
            t.BeginAnimation(axis,null);
            t.SetValue(axis,value);
            if(Math.Abs(value-from)<.1 || speed==0)return;
            var ease=new CubicEase {EasingMode=EasingMode.EaseOut};
            var animation=new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(speed)){
                EasingFunction=ease,FillBehavior=FillBehavior.Stop};
            Timeline.SetDesiredFrameRate(animation,240);
            t.BeginAnimation(axis,animation);
        }
    }

    // Keep content, hover and selection in independent layers. Moving between two
    // visible apps animates only the selection and leaves all of the cell art intact.
    internal sealed class Deck : FrameworkElement {
        readonly DrawingVisual baseLayer=new DrawingVisual(),focus=new DrawingVisual(),rows=new DrawingVisual(),
            header=new DrawingVisual(),stage=new DrawingVisual(),over=new DrawingVisual();
        readonly ContainerVisual scroller=new ContainerVisual();
        readonly TranslateTransform marker=new TranslateTransform(),scroll=new TranslateTransform();
        readonly VisualCollection visuals;
        readonly Dictionary<IntPtr,ImageSource> icons;
        sealed class RowArt {
            public DrawingGroup Layer;
            public ImageSource Icon;
            public AppWindow Window;
        }
        readonly Dictionary<IntPtr,RowArt> cached=new Dictionary<IntPtr,RowArt>();
        internal const double Tall=404, Wide=862, Rail=326, Top=54, Row=56;
        internal const int Page=6;
        internal static readonly Rect BoundsPreview=new Rect(Rail+25,46,Wide-Rail-50,Tall-105);
        DeckLayout layout=new DeckLayout("Studio",Page,true);
        internal int Columns {get{return layout.Columns;}}
        internal int Capacity {get{return layout.Capacity;}}
        internal Rect PreviewBounds {get;private set;}
        internal double Radius {get;private set;}
        internal bool Compact {get{return layout.Name=="Compact";}}
        internal bool Glass;
        internal StyleSet Theme;
        internal double Speed;
        internal int Index=-1,First;
        internal string Query="";
        internal List<AppWindow> Items=new List<AppWindow>();
        internal Rect Thumb=Rect.Empty;
        internal string ScreenText="";
        bool showTitles=true,photoVisible;
        Color secondary;
        int hovered=-1;
        bool gearHover;
        internal Action<int> Pick;
        internal Action Configure;
        internal Action<int> Cycle;

        internal static int GridColumns(int total) {
            if(total<=4)return Math.Max(1,total);
            // Keep small collections balanced (six windows form two rows of three).
            return total<=6 || total==9?3:4;
        }

        internal Deck(Dictionary<IntPtr,ImageSource> cache) {
            icons=cache;
            Width=Wide;Height=Tall;
            visuals=new VisualCollection(this){baseLayer,scroller,stage,header,over};
            scroller.Children.Add(focus);scroller.Children.Add(rows);
            focus.Transform=marker;rows.Transform=scroll;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            MouseMove+=delegate(object sender,MouseEventArgs e) {Point p=e.GetPosition(this);Hover(Hit(p),Gear(p));};
            MouseLeave+=delegate {Hover(-1,false);};
            MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                Point p=e.GetPosition(this);
                if(Gear(p)){if(Configure!=null)Configure();return;}
                int i=Hit(p);
                if(i<0 && layout.Art.Contains(p))i=Index;
                if(i>=0 && Pick!=null)Pick(i);
            };
            MouseWheel+=delegate(object sender,MouseWheelEventArgs e){if(Cycle!=null && e.Delta!=0)Cycle(e.Delta>0?-1:1);};
        }
        protected override int VisualChildrenCount {get{return visuals.Count;}}
        protected override Visual GetVisualChild(int i){return visuals[i];}
        protected override HitTestResult HitTestCore(PointHitTestParameters p) {
            return new PointHitTestResult(this,p.HitPoint);
        }
        int Hit(Point p){return layout.Hit(p,Items.Count,new Vector(scroll.X,scroll.Y));}
        bool Gear(Point p){return p.Y<50 && p.X>=layout.HeaderWidth-48 && p.X<layout.HeaderWidth-3;}
        void Hover(int i,bool gear) {
            if(hovered==i && gearHover==gear)return;
            hovered=i;gearHover=gear;DrawHover();
        }

        internal void Init(StyleSet theme,bool compact,double speed,int count=Page) {
            Init(theme,new Preferences{Layout=compact?"Compact":"Studio"},speed,count);
        }
        internal void Init(StyleSet theme,Preferences prefs,double speed,int count) {
            if(Theme!=theme || photoVisible!=prefs.UsingPhoto || layout.Name!=prefs.Layout || showTitles!=prefs.ShowTitles || cached.Count>48)cached.Clear();
            Theme=theme;Speed=speed;showTitles=prefs.ShowTitles;
            photoVisible=prefs.UsingPhoto;
            secondary=photoVisible?StyleSet.Mix(Theme.Ink,Theme.Surface,.08):Theme.Muted;
            layout=new DeckLayout(prefs.Layout,count,showTitles);
            Width=layout.Width;Height=layout.Height;
            PreviewBounds=prefs.Preview?layout.Preview:Rect.Empty;
            Radius=prefs.Corners=="Square"?0:prefs.Corners=="Soft"?7:14;
            First=0;Index=-1;hovered=-1;gearHover=false;
            Thumb=Rect.Empty;ScreenText="";
            scroller.Clip=new RectangleGeometry(layout.Viewport);
            using(var d=baseLayer.RenderOpen()) {
                d.DrawRectangle(StyleSet.Fade(theme.Surface,Glass?.86:1),null,new Rect(0,0,Width,Height));
            if(photoVisible)PhotoFrame.Background(d,prefs,theme,layout);
            else if(!layout.Art.IsEmpty)DrawArtwork(d,prefs.Backdrop);
                if(layout.Name!="Focus")
                    d.DrawLine(new Pen(StyleSet.Paint(theme.Rule),1),new Point(20,49.5),new Point(layout.HeaderWidth-20,49.5));
            }
            DrawMarker(prefs.Highlight);
        }

        void DrawArtwork(DrawingContext d,string backdrop) {
            var r=layout.Art;
            if(backdrop!="Artwork"){
                var dark=Color.FromRgb(19,20,26);
                var baseColor=Theme.Paper?dark:Theme.Surface;
                Brush brush=StyleSet.Paint(baseColor);
                if(backdrop=="Tint")brush=StyleSet.Ramp(StyleSet.Mix(baseColor,Theme.Accent,.32),baseColor,72);
                d.DrawRectangle(brush,null,r);
                return;
            }
            double scale=Math.Max(r.Width/640,r.Height/420);
            d.PushClip(new RectangleGeometry(r));
            d.DrawRectangle(Theme.Art,null,new Rect(r.X+(r.Width-640*scale)/2,r.Y+(r.Height-420*scale)/2,640*scale,420*scale));
            var veil=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            Color shadow=Color.FromRgb(9,9,16);
            veil.GradientStops.Add(new GradientStop(StyleSet.Fade(shadow,layout.List?.62:.12).Color,0));
            veil.GradientStops.Add(new GradientStop(StyleSet.Fade(shadow,.04).Color,.38));
            veil.GradientStops.Add(new GradientStop(StyleSet.Fade(shadow,.09).Color,.62));
            veil.GradientStops.Add(new GradientStop(StyleSet.Fade(shadow,.84).Color,1));
            d.DrawRectangle(veil,null,r);d.Pop();
        }

        double SelectionRadius {get{return Radius==0?0:Radius<10?4:10;}}
        void DrawMarker(string highlight) {
            using(var d=focus.RenderOpen()){
                var r=layout.Marker(0,Capacity);
                r.Location=new Point(0,0);
                if(highlight=="Outline") {
                    d.DrawRoundedRectangle(StyleSet.Fade(Theme.Accent,.055),new Pen(StyleSet.Paint(Theme.Accent),2),
                        r,SelectionRadius,SelectionRadius);
                } else {
                    bool bar=highlight=="Bar";
                    Draw.Box(d,bar?StyleSet.Fade(Theme.Accent,.055):StyleSet.Paint(Theme.Selection),r,SelectionRadius);
                    double length=bar?(layout.List?r.Height-10:r.Width-12):24;
                    Rect accent=layout.List
                        ?new Rect(0,(r.Height-length)/2,bar?4:3,length)
                        :new Rect((r.Width-length)/2,r.Bottom-3,length,3);
                    Draw.Box(d,StyleSet.Paint(Theme.Accent),accent,Radius==0?0:1.5);
                }
            }
        }

        internal void UpdateList(List<AppWindow> list,int index,string search,bool animate) {
            bool reset=Index<0 || list!=Items || Query!=search;
            int oldFirst=First, oldIndex=Index;
            Items=list;Query=search??"";
            Index=list.Count==0?-1:Math.Max(0,Math.Min(index,list.Count-1));
            First=layout.FirstVisible(Index,Items.Count,First,reset);
            bool slide=animate && !reset && Math.Abs(oldFirst-First)<=Columns;
            focus.Opacity=Index<0?0:1;
            Draw.Move(scroll,layout.ScrollOffset(First),slide?Speed:0);
            var destination=layout.Marker(Math.Max(0,Index-First),Items.Count);
            bool near=Math.Abs(oldIndex-Index)<=Columns;
            Draw.Move(marker,new Vector(destination.X,destination.Y),slide && near?Speed:0);
            hovered=-1;gearHover=false;
            if(reset || First!=oldFirst)DrawRows();
            DrawHeader();DrawHover();
        }
        void DrawHeader(){
            using(var d=header.RenderOpen()){
                double w=layout.HeaderWidth;
                Draw.Symbol(d,"\uE721",28,26,15,Query.Length==0?secondary:Theme.Accent);
                Draw.Text(d,Query.Length==0?"Type to search":Query,47,26,13,Query.Length==0?secondary:Theme.Ink,w-170);
                string count=Items.Count==0?"0":(Index+1)+" / "+Items.Count;
                Draw.Text(d,count,w-119,26,12,secondary,63,false,TextAlignment.Right);
                Draw.Symbol(d,"\uE713",w-27,26,16,secondary);
                if(Items.Count<=Capacity)return;
                var area=layout.Viewport;
                int total=((Items.Count+Columns-1)/Columns)*Columns;
                double length=layout.Horizontal?area.Width:area.Height;
                double thumb=Math.Max(14,length*Capacity/total);
                double pos=(length-thumb)*First/(total-Capacity);
                var track=layout.Horizontal?new Rect(area.X+pos+3,Height-6,thumb-6,2)
                    :new Rect(w-6,area.Y+pos+3,2,thumb-6);
                Draw.Box(d,StyleSet.Fade(secondary,.43),track,1);
            }
        }
        void DrawHover() {
            if(Theme==null)return;
            using(var d=over.RenderOpen()){
                if(gearHover)Draw.Box(d,StyleSet.Fade(Theme.Ink,.10),new Rect(layout.HeaderWidth-44,9,34,34),SelectionRadius);
                if(hovered>=First && hovered<First+Capacity && hovered!=Index)
                    Draw.Box(d,StyleSet.Fade(Theme.Ink,.075),layout.Marker(hovered-First,Items.Count),SelectionRadius);
                Draw.Edge(d,StyleSet.Fade(Theme.Paper?Colors.Black:Colors.White,.14),new Rect(.5,.5,Width-1,Height-1),Radius);
            }
        }

        internal void DrawRows() {
            using(var d=rows.RenderOpen()){
                // Include cells still crossing the viewport during fast key repeats.
                int entering=layout.Horizontal?(int)Math.Floor(-scroll.X/layout.CellWidth)
                    :(int)Math.Floor(-scroll.Y/layout.CellHeight)*Columns;
                int start=Math.Max(0,Math.Min(entering,First));
                int end=Math.Min(Items.Count,Math.Max(entering,First)+Capacity+Columns);
                for(int i=start;i<end;i++){
                    AppWindow w=Items[i];
                    ImageSource icon;
                    icons.TryGetValue(w.Handle,out icon);
                    RowArt hit;
                    if(!cached.TryGetValue(w.Handle,out hit) || hit.Icon!=icon || hit.Window.ProcessId!=w.ProcessId ||
                        hit.Window.Title!=w.Title || hit.Window.AppName!=w.AppName || hit.Window.Minimized!=w.Minimized) {
                        hit=new RowArt {Window=w,Icon=icon,Layer=MakeCell(w,icon)};
                        cached[w.Handle]=hit;
                    }
                    Point cell=layout.Cell(i,Items.Count);
                    d.PushTransform(new TranslateTransform(cell.X,cell.Y));
                    d.DrawDrawing(hit.Layer);
                    d.Pop();
                }
            }
        }
        string AppName(AppWindow w) {
            // WindowSource can fall back to a caption for an unidentified process.
            if(!showTitles && w.AppName==w.Title && (String.IsNullOrEmpty(w.ProcessName) ||
                String.Equals(w.ProcessName,"ApplicationFrameHost",StringComparison.OrdinalIgnoreCase)))return "Application";
            return w.AppName;
        }
        string Caption(AppWindow w) {
            if(!showTitles || String.IsNullOrWhiteSpace(w.Title))return "";
            string title=w.Title;
            foreach(string separator in new[]{" - "," — "," – "," | "})
                if(title.EndsWith(separator+w.AppName,StringComparison.OrdinalIgnoreCase))
                    title=title.Substring(0,title.Length-separator.Length-w.AppName.Length);
            return String.Equals(title,w.AppName,StringComparison.OrdinalIgnoreCase)?"":title;
        }
        static void Icon(DrawingContext d,ImageSource icon,double x,double y,double size,Color fallback) {
            if(icon!=null)d.DrawImage(icon,new Rect(x-size/2,y-size/2,size,size));
            else Draw.Symbol(d,"\uE737",x,y,size*.72,fallback);
        }
        DrawingGroup MakeCell(AppWindow w,ImageSource icon) {
            var cell=new DrawingGroup();
            using(var d=cell.Open()){
                double width=layout.CellWidth,height=layout.CellHeight;
                if(layout.Horizontal) {
                    Icon(d,icon,width/2,height/2-1,layout.Name=="Strip"?46:30,secondary);
                } else {
                    string caption=Caption(w);
                    bool single=String.IsNullOrWhiteSpace(caption);
                    if(layout.List) {
                        Icon(d,icon,40,height/2,30,secondary);
                        double available=width-94-(w.Minimized?17:0);
                        Draw.Text(d,AppName(w),68,height/2-(single?0:10),14,Theme.Ink,available,true);
                        if(!single)Draw.Text(d,caption,68,height/2+10,12.5,secondary,available);
                        if(w.Minimized)Draw.Symbol(d,"\uE921",width-30,height/2,10,secondary);
                    } else {
                        double offset=showTitles && single?8:0;
                        Icon(d,icon,width/2,41+offset,42,secondary);
                        Draw.Text(d,AppName(w),12,80+offset,14,Theme.Ink,width-24,true,TextAlignment.Center);
                        if(!single)Draw.Text(d,caption,12,99,12,secondary,width-24,false,TextAlignment.Center);
                        if(w.Minimized)Draw.Symbol(d,"\uE921",width-22,21,10,secondary);
                    }
                }
            }
            cell.Freeze();
            return cell;
        }

        void EmptyMessage(DrawingContext d) {
            var area=layout.List?layout.Viewport:new Rect(0,Top,Width,Height-Top);
            double middle=area.Y+area.Height/2;
            Color ink=Theme.Ink,muted=secondary;
            if(layout.Name=="Focus") {
                d.DrawRectangle(StyleSet.Fade(Colors.Black,.6),null,layout.Art);
                middle=layout.Art.Y+layout.Art.Height/2;
                ink=muted=Colors.White;
            }
            if(area.Height>116)Draw.Symbol(d,"\uE721",area.Width/2,middle-36,24,muted);
            Draw.Text(d,"No matching windows",12,middle-9,15,ink,area.Width-24,true,TextAlignment.Center);
            Draw.Text(d,"Backspace to edit your search",12,middle+11,12,muted,area.Width-24,false,TextAlignment.Center);
        }
        internal void DrawStage(Rect thumb,string screen) {
            Thumb=PreviewBounds.IsEmpty?Rect.Empty:thumb;
            ScreenText=screen??"";
            using(var d=stage.RenderOpen()) {
                if(Index<0){EmptyMessage(d);return;}
                var w=Items[Index];
                if(layout.Name=="Strip") {
                    var caption=Caption(w);
                    double y=layout.Viewport.Bottom+(caption.Length==0?(Height-layout.Viewport.Bottom)/2-2:17);
                    Draw.Text(d,AppName(w),20,y,15,Theme.Ink,Width-40,true,TextAlignment.Center);
                    if(caption.Length>0)Draw.Text(d,caption,20,y+20,13,secondary,Width-40,false,TextAlignment.Center);
                    return;
                }
                if(layout.Art.IsEmpty)return;
                Rect r=layout.Art;
                bool live=!Thumb.IsEmpty && Thumb.Width>0 && Thumb.Height>0;
                if(live) {
                    for(int i=12;i>=1;i--) {
                        var shadow=Thumb;shadow.Inflate(i*1.1,i);shadow.Offset(0,6);
                        Draw.Box(d,StyleSet.Fade(Colors.Black,.025),shadow,i+2);
                    }
                    var rim=Thumb;rim.Inflate(.6,.6);
                    Draw.Edge(d,StyleSet.Fade(Colors.White,.40),rim,1);
                } else {
                    ImageSource icon;
                    icons.TryGetValue(w.Handle,out icon);
                    double center=r.X+r.Width/2,middle=r.Y+r.Height/2-8;
                    var halo=new RadialGradientBrush(StyleSet.Fade(Colors.Black,.68).Color,Color.FromArgb(0,0,0,0));
                    d.PushClip(new RectangleGeometry(r));
                    d.DrawEllipse(halo,null,new Point(center,middle+28),r.Width*.64,r.Height*.55);
                    d.Pop();
                    Icon(d,icon,center,middle-21,54,Colors.White);
                    Draw.Text(d,AppName(w),r.X+20,middle+35,21,Colors.White,r.Width-40,true,TextAlignment.Center);
                }
                if(layout.List) {
                    if(ScreenText.Length!=0) {
                        Draw.Symbol(d,"\uE7F4",r.Left+32,24,14,Colors.White);
                        Draw.Text(d,ScreenText,r.Left+48,24,12,Colors.White,r.Width-162,true);
                    }
                    if(w.Minimized)Draw.Text(d,"Minimized",r.Right-150,24,12,Colors.White,125,false,TextAlignment.Right);
                }
                string label=live?(showTitles?w.Title:AppName(w)):Caption(w);
                if(!layout.List && w.Minimized)label=String.IsNullOrEmpty(label)?"Minimized":label+"   ·   Minimized";
                if(!String.IsNullOrWhiteSpace(label))
                    Draw.Text(d,label,r.Left+24,r.Bottom-(layout.List?30:22),14,Colors.White,r.Width-48,true,TextAlignment.Center);
            }
        }
        internal void Release() {
            Items=new List<AppWindow>();Query="";Index=-1;First=0;
            Thumb=Rect.Empty;ScreenText="";
            if(photoVisible)using(baseLayer.RenderOpen()){}
            using(rows.RenderOpen()){} using(header.RenderOpen()){} using(stage.RenderOpen()){}
        }
    }
}
