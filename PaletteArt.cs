using System;
using System.Windows;
using System.Windows.Media;

namespace Prism {
    internal sealed partial class StyleSet {
        static readonly Rect Frame=new Rect(0,0,640,420);
        DrawingBrush art;

        // The settings swatches and the live preview reuse the same frozen drawing.
        public DrawingBrush Art {
            get {
                if(art==null) {
                    var group=new DrawingGroup {ClipGeometry=new RectangleGeometry(Frame)};
                    using(var d=group.Open())DrawArt(d);
                    art=new DrawingBrush(group) {
                        ViewboxUnits=BrushMappingMode.Absolute,Viewbox=Frame,Stretch=Stretch.Fill
                    };
                    art.Freeze();
                }
                return art;
            }
        }

        void DrawArt(DrawingContext d) {
            switch(Artworks[Pattern]) {
                case "Orbit": Orbit(d);break;
                case "Dusk": Dusk(d);break;
                case "Peaks": Peaks(d);break;
                case "Aurora": Aurora(d);break;
                case "Fold": Fold(d);break;
                case "Mist": Mist(d);break;
                case "Contour": Contour(d);break;
                case "Horizon": Horizon(d);break;
                default: Waves(d);break;
            }
        }

        static void Bloom(DrawingContext d,Color c,double alpha,double x,double y,double rx,double ry) {
            var haze=new RadialGradientBrush(Fade(c,alpha).Color,Fade(c,0).Color);
            d.DrawEllipse(haze,null,new Point(x,y),rx,ry);
        }

        static void Shape(DrawingContext d,Brush fill,string path) {
            d.DrawGeometry(fill,null,Geometry.Parse(path));
        }

        void Waves(DrawingContext d) {
            Color edge=Mix(Deep,Surface,.55);
            d.DrawRectangle(Ramp(Mix(Deep,pigment,.34),edge,68),null,Frame);
            Bloom(d,Glow,.76,545,70,408,310);
            for(int i=0;i<7;i++) {
                double v=i/6.0;
                var path=new StreamGeometry();
                using(var ctx=path.Open()) {
                    ctx.BeginFigure(new Point(-8,108+i*49),true,true);
                    ctx.BezierTo(new Point(164+i*31,430-i*44),new Point(245+i*44,-235+i*92),new Point(650,72+i*51),true,true);
                    ctx.LineTo(new Point(650,428),true,false);
                    ctx.LineTo(new Point(-8,428),true,false);
                }
                Color a=Mix(Mix(pigment,Glow,.55),edge,.15+.78*v);
                Color b=Mix(Mix(pigment,Deep,.32),Deep,v*.96);
                d.DrawGeometry(Ramp(a,b,34+i*13),new Pen(Fade(Glow,.21),1),path);
            }
        }

        void Orbit(DrawingContext d) {
            d.DrawRectangle(Ramp(pigment,Deep,135),null,Frame);
            for(int i=0;i<8;i++) {
                double size=735-74*i;
                var color=Mix(pigment,Deep,.1+.10*i);
                var fill=Ramp(color,i%3==1?Mix(pigment,Glow,.50):Deep,122+i*17);
                d.DrawEllipse(fill,new Pen(Fade(Glow,.34),1.2),new Point(650,470),size,size*.86);
            }
            Bloom(d,Glow,.36,0,40,510,350);
        }

        void Dusk(DrawingContext d) {
            var near=Paper?Mix(Deep,pigment,.66):Surface;
            var sky=Mix(pigment,Glow,.32);
            d.DrawRectangle(Ramp(Paper?Deep:Surface,sky,82),null,Frame);
            Bloom(d,Glow,.66,490,136,330,240);
            d.DrawEllipse(Paint(Glow),null,new Point(490,136),65,65);
            Shape(d,Ramp(sky,Deep,100),"M0,155 C160,10 198,344 368,203 S590,218 640,143 V420 H0Z");
            Shape(d,Ramp(Mix(sky,pigment,.42),Deep,60),"M0,196 C138,61 208,346 382,236 S560,275 640,184 V420 H0Z");
            Shape(d,Ramp(Mix(sky,near,.53),Deep,160),"M0,249 C195,92 236,390 406,277 S561,287 640,210 V420 H0Z");
            Shape(d,Ramp(Mix(Deep,near,.58),near,100),"M0,282 C130,179 244,430 376,326 S549,318 640,278 V420 H0Z");
        }

        void Peaks(DrawingContext d) {
            Color shadow=Paper?Mix(pigment,Deep,.14):Mix(Surface,Deep,.1);
            Color ridge=Mix(Deep,pigment,.60);
            d.DrawRectangle(Ramp(Paper?Deep:Surface,Glow,84),null,Frame);
            Bloom(d,Glow,.90,149,130,335,240);
            d.DrawEllipse(Paint(Mix(Glow,Colors.White,.64)),null,new Point(145,152),49,49);
            Shape(d,Ramp(ridge,Glow,85),"M0,170 L62,123 213,208 274,167 382,213 533,100 557,118 608,86 640,111 V420 H0Z");
            Shape(d,Ramp(ridge,Deep,82),"M0,265 L111,193 154,218 254,136 281,159 389,68 422,111 447,119 522,211 640,137 V420 H0Z");
            Shape(d,Ramp(Glow,ridge,118),"M154,218 L254,136 223,185 231,187 194,220Z M281,159 L389,68 346,147 353,152 297,207 312,169 275,185Z");
            Shape(d,Ramp(Deep,shadow,99),"M0,265 L83,237 131,262 228,233 381,298 578,182 640,159 V420 H0Z");
            Bloom(d,Glow,.34,275,318,343,95);
            Shape(d,Ramp(Mix(Deep,shadow,.45),shadow,90),"M0,241 L180,311 292,340 330,335 493,291 640,230 V420 H0Z");
        }

        void Aurora(DrawingContext d) {
            Color night=Paper?Mix(Surface,Deep,.68):Surface;
            d.DrawRectangle(Ramp(night,Deep,62),null,Frame);
            Bloom(d,pigment,.54,538,128,364,268);
            Bloom(d,Glow,.31,154,101,258,200);
            var stars=new Random(523);
            for(int i=0;i<55;i++) {
                double size=stars.NextDouble()*.94+.45;
                d.DrawEllipse(Fade(Glow,.74),null,new Point(stars.Next(640),stars.Next(283)),size,size);
            }
            var arc=new LinearGradientBrush {StartPoint=new Point(.40,.19),EndPoint=new Point(.54,1)};
            arc.GradientStops.Add(new GradientStop(Fade(pigment,.01).Color,0));
            arc.GradientStops.Add(new GradientStop(Fade(pigment,.39).Color,.5));
            arc.GradientStops.Add(new GradientStop(Fade(Glow,.86).Color,.93));
            arc.GradientStops.Add(new GradientStop(Fade(Glow,.06).Color,1));
            Shape(d,arc,"M-8,-100 H674 V2 C478,206 415,29 257,178 C190,240 63,280 -8,275Z");
            Shape(d,arc,"M-8,-90 H676 V83 C524,297 398,94 217,264 C151,326 24,311 -8,306Z");
            Bloom(d,Glow,.45,422,162,230,72);
            Shape(d,Ramp(Deep,night,88),"M0,265 L67,300 105,293 186,349 324,309 379,310 454,283 513,292 640,227 V420 H0Z");
            Shape(d,Paint(night),"M0,299 L112,343 215,366 367,342 518,327 640,277 V420 H0Z");
        }

        void Fold(DrawingContext d) {
            d.DrawRectangle(Ramp(pigment,Deep,38),null,Frame);
            Shape(d,Ramp(Mix(pigment,Glow,.27),Deep,75),"M0,374 L177,0 H471 L221,420 H0Z");
            Shape(d,Ramp(Mix(Deep,pigment,.45),Surface,132),"M0,374 L471,0 310,420 H0Z");
            Shape(d,Ramp(Mix(pigment,Glow,.84),pigment,8),"M0,374 L471,0 299,256Z");
            Shape(d,Ramp(Surface,Deep,145),"M265,420 L485,0 H640 V420Z");
            Shape(d,Ramp(Glow,Deep,134),"M265,420 L640,68 V246Z");
            Shape(d,Ramp(pigment,Deep,95),"M265,420 L640,246 V420Z");
        }

        void Mist(DrawingContext d) {
            d.DrawRectangle(Ramp(Deep,Surface,112),null,Frame);
            Bloom(d,pigment,1,74,382,520,398);
            Bloom(d,Glow,.98,572,62,424,258);
            Bloom(d,Deep,.80,410,329,361,245);
            Bloom(d,pigment,.65,640,307,235,251);
            Bloom(d,Glow,.71,214,149,196,147);
        }

        void Contour(DrawingContext d) {
            d.DrawRectangle(Ramp(Deep,Surface,32),null,Frame);
            Bloom(d,pigment,.29,403,216,408,253);
            for(int i=0;i<37;i++) {
                double v=i/36.0;
                var curve=new StreamGeometry();
                using(var ctx=curve.Open()) {
                    ctx.BeginFigure(new Point(-8,30+v*490),false,false);
                    ctx.BezierTo(new Point(130,440+130*v),new Point(286,-224+500*v),new Point(435,90+235*v),true,true);
                    ctx.BezierTo(new Point(506,240+100*v),new Point(565,110+450*v),new Point(648,-120+530*v),true,true);
                }
                var line=Fade(Mix(pigment,Glow,v),.24+.57*Math.Sin(v*Math.PI));
                d.DrawGeometry(null,new Pen(line,i%5==0?2.2:1.12),curve);
            }
        }

        void Horizon(DrawingContext d) {
            var top=Mix(Deep,pigment,.18);
            var glow=Mix(Glow,pigment,.42);
            var bottom=Paper?pigment:Surface;
            d.DrawRectangle(Ramp(top,glow,90),null,Frame);
            Bloom(d,Glow,.63,320,190,390,230);
            d.PushClip(new EllipseGeometry(new Point(320,189),131,131));
            var sun=Mix(Glow,Colors.White,.26);
            d.DrawRectangle(Paint(sun),null,new Rect(185,56,270,100));
            for(int i=0;i<5;i++)
                d.DrawRectangle(Paint(sun),null,new Rect(185,158+i*15,270,12-i*1.5));
            d.Pop();
            d.DrawRectangle(Ramp(Mix(Deep,pigment,.57),bottom,90),null,new Rect(0,226,640,194));
            Bloom(d,Glow,.74,318,228,208,152);
            var ripples=new Random(312);
            for(int i=0;i<56;i++) {
                double y=ripples.NextDouble();
                double width=(1-y)*ripples.Next(5,65);
                double x=320+(ripples.NextDouble()-.5)*(140-36*y);
                d.DrawRectangle(Fade(Glow,(1-y)*.94),null,new Rect(x-width/2,228+y*138,width,1+y*1.7));
            }
        }
    }
}
