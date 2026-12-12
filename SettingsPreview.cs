using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Prism {
    // These fixtures also render the public screenshots. No enumerated titles,
    // process icons, clipboard data or desktop captures enter the preferences UI.
    internal sealed class SampleScene : Canvas {
        readonly List<AppWindow> samples=new List<AppWindow>();
        readonly Dictionary<IntPtr,ImageSource> icons=new Dictionary<IntPtr,ImageSource>();
        readonly Image picture=new Image {Stretch=Stretch.Fill,IsHitTestVisible=false};
        internal readonly Deck Switcher;
        internal int Selected=1;
        internal int Count {get{return samples.Count;}}
        public SampleScene(){
            Add("Music","Quiet weather","\uE8D6","#E85C7A","#B61752");
            Add("Photos","Last light over the bay","\uEB9F","#3DC5FF","#2852C1");
            Add("Notes","Field journal","\uE70F","#F8B445","#B05A13");
            Add("Files","Camera roll","\uE8B7","#38C79E","#007C65");
            Add("Terminal","Workspace","\uE756","#515765","#23222D");
            Add("Calendar","Weekend plans","\uE787","#977CFC","#5332BB");
            Add("Mail","Inbox","\uE715","#539AFC","#2461DB");
            Add("Browser","Train timetables","\uE774","#1BBCBB","#046584");
            Switcher=new Deck(icons){IsHitTestVisible=false};
            Children.Add(Switcher); Children.Add(picture);
            picture.Source=Bay();
        }
        void Add(string name,string title,string symbol,string top,string bottom) {
            var id=new IntPtr(samples.Count+1);
            var group=new DrawingGroup();
            using(var d=group.Open()){
                Draw.Box(d,StyleSet.Ramp(StyleSet.Hex(top),StyleSet.Hex(bottom),75),new Rect(0,0,48,48),12);
                Draw.Symbol(d,symbol,24,24,25,Colors.White);
            }
            group.Freeze();
            icons[id]=new DrawingImage(group);
            samples.Add(new AppWindow{Handle=id,Title=title,AppName=name,ProcessName=name});
        }
        // A small vector landscape stands in for one DWM thumbnail.
        internal static ImageSource Bay(){
            var group=new DrawingGroup();
            using(var d=group.Open()){
                var sky=new LinearGradientBrush();
                sky.StartPoint=new Point(0,0); sky.EndPoint=new Point(0,1);
                sky.GradientStops.Add(new GradientStop(StyleSet.Hex("#292C67"),0));
                sky.GradientStops.Add(new GradientStop(StyleSet.Hex("#A66892"),.37));
                sky.GradientStops.Add(new GradientStop(StyleSet.Hex("#FFA37F"),.58));
                sky.GradientStops.Add(new GradientStop(StyleSet.Hex("#FAD9A6"),.73));
                sky.GradientStops.Add(new GradientStop(StyleSet.Hex("#7268A5"),1));
                d.DrawRectangle(sky,null,new Rect(0,0,640,360));
                var rnd=new Random(72);
                for(int i=0;i<75;i++) d.DrawEllipse(StyleSet.Fade(Colors.White,.26+rnd.NextDouble()*.6),null,
                    new Point(2+rnd.Next(636),2+rnd.Next(101)),.35+rnd.NextDouble()*.55,.6);
                var glow=new RadialGradientBrush(StyleSet.Fade(StyleSet.Hex("#FFDE8C"),.74).Color,StyleSet.Fade(StyleSet.Hex("#FFA268"),0).Color);
                d.DrawEllipse(glow,null,new Point(414,156),132,125);
                d.DrawEllipse(StyleSet.Paint(StyleSet.Hex("#FFF5D3")),null,new Point(414,156),35,35);
                DrawLand(d,"#A85D83","M0,150 L170,149 218,163 249,160 288,185 320,181 351,196 397,206 440,192 493,154 510,160 573,133 640,117 640,249 0,249 Z");
                DrawLand(d,"#704875","M0,105 L62,114 78,131 98,134 114,145 130,141 168,166 210,173 223,183 289,198 317,209 355,217 440,218 477,209 510,182 544,175 622,135 640,128 640,235 0,235 Z");
                d.DrawRectangle(StyleSet.Ramp(StyleSet.Hex("#EEA29C"),StyleSet.Hex("#474681"),90),null,new Rect(0,218,640,142));
                for(int i=0;i<182;i++){
                    double y=219+rnd.Next(135);
                    d.DrawRectangle(StyleSet.Fade(StyleSet.Hex("#FFDEAA"),rnd.NextDouble()*.55),null,
                        new Rect(399+(rnd.NextDouble()-.5)*(42+(y-216)*.8),y,rnd.Next(5,34),rnd.NextDouble()*1.8));
                }
                DrawLand(d,"#422D61","M0,121 L40,136 52,149 85,158 110,170 172,193 209,218 248,224 290,233 317,241 0,249 Z");
                DrawLand(d,"#302857","M640,151 L615,167 600,183 582,182 574,195 544,204 528,222 500,228 475,241 640,245 Z");
                DrawLand(d,"#191D40","M0,198 L63,223 114,260 141,263 171,279 200,287 260,323 319,332 347,360 0,360 Z");
                DrawLand(d,"#161932","M640,218 L594,270 526,308 503,309 464,325 431,360 640,360 Z");
                for(int i=0;i<135;i++){
                    double x=10+rnd.Next(208),y=217+x*.43+rnd.Next(27),h=10+(220-x)*rnd.NextDouble()*.43;
                    Pine(d,x,y,h);Pine(d,640-x*.7,y+32,h*.74);
                }
            }
            group.Freeze();return new DrawingImage(group);
        }
        static void Pine(DrawingContext d,double x,double y,double h){
            d.PushTransform(new TranslateTransform(x,Math.Min(y,360)));
            d.PushTransform(new ScaleTransform(h/100,h/100));
            DrawLand(d,"#191D40","M0,-100 L-6,-66 -3,-69 -10,-39 -6,-42 -15,0 15,0 6,-42 10,-39 3,-69 6,-66 Z");
            d.Pop();d.Pop();
        }
        static void DrawLand(DrawingContext d,string color,string path){
            d.DrawGeometry(StyleSet.Paint(StyleSet.Hex(color)),null,Geometry.Parse(path));
        }
        internal void Setup(Preferences p,StyleSet palette,bool simulateGlass){
            Switcher.Glass=simulateGlass && p.Material=="Glass";
            Switcher.Init(palette,p,p.Duration,Count);
            Width=Switcher.Width;Height=Switcher.Height;
            Clip=new RectangleGeometry(new Rect(0,0,Width,Height),Switcher.Radius,Switcher.Radius);
            Advance(0);
        }
        internal void Advance(int step){
            Selected=(Selected+step+Count)%Count;
            Switcher.UpdateList(samples,Selected,"",step!=0);
            var bounds=Switcher.PreviewBounds;
            Rect target=Rect.Empty;
            picture.Visibility=Visibility.Collapsed;
            if(!bounds.IsEmpty && Selected==1){
                double s=Math.Min(bounds.Width/640,bounds.Height/360);
                target=new Rect(bounds.X+(bounds.Width-640*s)/2,bounds.Y+(bounds.Height-360*s)/2,640*s,360*s);
                picture.Width=target.Width;picture.Height=target.Height;
                SetLeft(picture,target.X);SetTop(picture,target.Y);picture.Visibility=Visibility.Visible;
            }
            Switcher.DrawStage(target,"Display 1");
        }
    }

    internal sealed class SettingsPreview : Grid {
        internal readonly SampleScene Scene=new SampleScene();
        readonly Viewbox fit;
        readonly Border shadow=new Border{Background=Brushes.Black, IsHitTestVisible=false,
            Effect=new DropShadowEffect{BlurRadius=18,ShadowDepth=5,Opacity=.44,Direction=270}};
        readonly Border shade=new Border{Background=StyleSet.Fade(Colors.Black,.24)};
        Preferences settings;
        internal SettingsPreview(){
            Height=302; ClipToBounds=true;
            fit=new Viewbox{Child=Scene,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            Children.Add(shade);Children.Add(shadow);Children.Add(fit);
            SizeChanged+=delegate{ArrangeSample();};
        }
        internal void Refresh(Preferences prefs,StyleSet theme){
            settings=prefs;
            Background=theme.Art;
            Scene.Setup(prefs,theme,true);
            ArrangeSample();
        }
        void ArrangeSample(){
            if(settings==null || ActualWidth<1)return;
            Clip=new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),14,14);
            double max=Math.Min((ActualWidth-28)/Scene.Width,(ActualHeight-28)/Scene.Height);
            double scale=Math.Min(max,Math.Min(.79,max)*(.88*settings.Scale/100));
            fit.Width=Math.Max(1,Scene.Width*scale);fit.Height=Math.Max(1,Scene.Height*scale);
            fit.VerticalAlignment=settings.Position=="Center"?VerticalAlignment.Center:
                settings.Position=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom;
            fit.Margin=new Thickness(0,14,0,14);
            shadow.Margin=fit.Margin;shadow.VerticalAlignment=fit.VerticalAlignment;
            shadow.Width=fit.Width;shadow.Height=fit.Height;
            shadow.Background=StyleSet.Fade(Scene.Switcher.Theme.Surface,.58);
            shadow.CornerRadius=new CornerRadius(Math.Max(0,Scene.Switcher.Radius*scale));
        }
    }
}
