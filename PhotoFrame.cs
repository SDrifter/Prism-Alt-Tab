using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Prism {
    internal static class PhotoFrame {
        // Keep the selected subject centered until a source edge reaches the frame.
        internal static Rect Place(Rect area,int w,int h,bool fill,int x,int y) {
            double scale=fill?Math.Max(area.Width/w,area.Height/h):Math.Min(area.Width/w,area.Height/h);
            double width=w*scale,height=h*scale;
            double left=(area.Width-width)/2,top=(area.Height-height)/2;
            if(fill){
                left=Math.Min(0,Math.Max(area.Width-width,area.Width/2-width*x/100));
                top=Math.Min(0,Math.Max(area.Height-height,area.Height/2-height*y/100));
            }
            return new Rect(area.X+left,area.Y+top,width,height);
        }
        internal static void Draw(DrawingContext d,Preferences prefs,Rect area){
            var image=prefs.Photo;
            if(image==null || area.IsEmpty)return;
            if(prefs.PhotoFit=="Tile"){
                double side=Math.Min(160,Math.Max(image.PixelWidth,image.PixelHeight));
                var tile=Place(new Rect(0,0,side,side),image.PixelWidth,image.PixelHeight,false,50,50);
                var brush=new ImageBrush(image){TileMode=TileMode.Tile,Stretch=Stretch.Fill,
                    Viewport=new Rect(0,0,tile.Width,tile.Height),ViewportUnits=BrushMappingMode.Absolute};
                brush.Freeze();
                d.DrawRectangle(brush,null,area);
            } else {
                d.PushClip(new RectangleGeometry(area));
                d.DrawImage(image,Place(area,image.PixelWidth,image.PixelHeight,prefs.PhotoFit=="Fill",prefs.PhotoX,prefs.PhotoY));
                d.Pop();
            }
        }
        internal static void Background(DrawingContext d,Preferences prefs,StyleSet theme,DeckLayout layout){
            Rect frame=new Rect(0,0,layout.Width,layout.Height);
            Draw(d,prefs,frame);
            bool bold=prefs.PhotoStrength=="Bold", subtle=prefs.PhotoStrength=="Subtle";
            // A stronger scrim beneath controls keeps labels legible even on white photos.
            var veil=StyleSet.Fade(theme.Surface,subtle?.87:bold?.67:.77);
            if(layout.Art.IsEmpty){d.DrawRectangle(veil,null,frame);return;}
            var art=layout.Art;
            if(art.X>0)d.DrawRectangle(veil,null,new Rect(0,0,art.X,frame.Height));
            if(art.Y>0)d.DrawRectangle(veil,null,new Rect(0,0,frame.Width,art.Y));
            if(art.Bottom<frame.Bottom)d.DrawRectangle(veil,null,new Rect(0,art.Bottom,frame.Width,frame.Height-art.Bottom));
            var ink=Color.FromRgb(10,12,19);
            double dim=bold?.02:subtle?.49:.19;
            var shade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            shade.GradientStops.Add(new GradientStop(StyleSet.Fade(ink,layout.List?.78:dim).Color,0));
            shade.GradientStops.Add(new GradientStop(StyleSet.Fade(ink,dim).Color,.26));
            shade.GradientStops.Add(new GradientStop(StyleSet.Fade(ink,dim).Color,.72));
            shade.GradientStops.Add(new GradientStop(StyleSet.Fade(ink,.86).Color,1));
            d.DrawRectangle(shade,null,art);
        }
    }
}
