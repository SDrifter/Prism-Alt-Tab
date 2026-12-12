using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace Prism {
    internal sealed class Overlay : Window {
        [StructLayout(LayoutKind.Sequential)] struct Box {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)] struct SizeI {public int W,H;}
        [StructLayout(LayoutKind.Sequential)] struct PreviewInfo {
            public uint Flags;
            public Box Destination,Source;
            public byte Opacity;
            public int Visible,ClientOnly;
        }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumbnail);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumbnail,out SizeI size);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail,ref PreviewInfo info);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int len);
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Box margins);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l,int t,int r,int b,int ew,int eh);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr region);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point p,uint how);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int kind,out uint x,out uint y);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();

        internal readonly Deck Canvas;
        readonly Viewbox frame;
        readonly IntPtr handle;
        readonly Stopwatch blend=new Stopwatch();
        IntPtr thumb,prior;
        PreviewInfo info;
        double factor=1;
        bool shown;
        int sizePercent=100;
        string placement="Center";
        internal Action AccentChanged;
        public Overlay(Dictionary<IntPtr,ImageSource> icons) {
            Title="Prism Alt+Tab";
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
            ShowActivated=false;Focusable=false;Topmost=true;
            SizeToContent=SizeToContent.Manual;
            Canvas=new Deck(icons);
            Content=frame=new Viewbox {Child=Canvas,Stretch=Stretch.Fill};
            Background=Brushes.Black;
            Width=Deck.Wide;Height=Deck.Tall;
            handle=new WindowInteropHelper(this).EnsureHandle();
            SetWindowLong(handle,-20,(GetWindowLong(handle,-20)|0x08000080)&~0x40000);
            var source=HwndSource.FromHwnd(handle);
            source.AddHook(delegate(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
                if(msg==0x21) {handled=true;return new IntPtr(3);}
                if(msg==0x320 && AccentChanged!=null)AccentChanged(); // WM_DWMCOLORIZATIONCOLORCHANGED
                return IntPtr.Zero;
            });
            int value=1;
            DwmSetWindowAttribute(handle,3,ref value,4);
            Closed+=delegate {DropPreview();};
        }
        internal static double ScaleFor(double dpi,int percent,double width,double height,double availableWidth,double availableHeight){
            return Math.Min(dpi/96.0*percent/100,Math.Min(Math.Max(1,availableWidth-32)/width,Math.Max(1,availableHeight-32)/height));
        }
        internal static int TopOffset(string placement,int remaining) {
            int inset=Math.Min(remaining/2,Math.Max(16,remaining/8));
            return placement=="Top"?inset:placement=="Bottom"?remaining-inset:remaining/2;
        }
        internal void Position(Forms.Screen screen) {
            var work=screen.WorkingArea;
            uint dpi, unused;
            var monitor=MonitorFromPoint(new System.Drawing.Point(work.X+5,work.Y+5),2);
            if(GetDpiForMonitor(monitor,0,out dpi,out unused)!=0)dpi=96;
            factor=ScaleFor(dpi,sizePercent,Canvas.Width,Canvas.Height,work.Width,work.Height);
            int w=(int)Math.Round(Canvas.Width*factor), h=(int)Math.Round(Canvas.Height*factor);
            int x=work.Left+(work.Width-w)/2,y=work.Top+TopOffset(placement,work.Height-h);
            if(!Canvas.Glass){
                Background=StyleSet.Paint(Canvas.Theme.Surface);
                HwndSource.FromHwnd(handle).CompositionTarget.BackgroundColor=Canvas.Theme.Surface;
            }
            SetWindowPos(handle,new IntPtr(-1),x,y,w,h,0x210);
            // WM_DPICHANGED can apply a suggested size during the first monitor move.
            SetWindowPos(handle,new IntPtr(-1),x,y,w,h,0x210);
            int diameter=(int)Math.Round(factor*2*Canvas.Radius);
            IntPtr region=CreateRoundRectRgn(0,0,w+1,h+1,diameter,diameter);
            if(region!=IntPtr.Zero && SetWindowRgn(handle,region,true)==0)DeleteObject(region);
        }
        internal void Prepare(StyleSet theme) {
            // Pay first font/glyph, vector art and layout costs while idle. The window
            // stays hidden, with no screenshots or real titles in the warm-up frame.
            var sample=new AppWindow{Title="Window",AppName="Preview"};
            Canvas.Init(theme,false,0);
            Canvas.UpdateList(new List<AppWindow>{sample,sample},1,"",false);
            Canvas.DrawStage(new Rect(351,59,486,273),"Display");
            var size=new Size(Deck.Wide,Deck.Tall);
            frame.Measure(size);frame.Arrange(new Rect(size));frame.UpdateLayout();
            var warm=new RenderTargetBitmap(24,24,96,96,PixelFormats.Pbgra32);
            warm.Render(frame);
            Canvas.Release();
        }
        internal void Present(Forms.Screen screen) {
            if(shown)return;
            Position(screen);
            Show();shown=true;
            Position(screen);
            UpdateLayout();
            if(Canvas.Speed>0) {
                var appear=new DoubleAnimation(.50,1,TimeSpan.FromMilliseconds(Canvas.Speed*.83)){
                    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                Timeline.SetDesiredFrameRate(appear,240);
                frame.BeginAnimation(OpacityProperty,appear);
            }
            Preview();
        }
        internal void SetGlass(StyleSet theme,Preferences preferences=null) {
            sizePercent=preferences==null?100:preferences.Scale;
            placement=preferences==null?"Center":preferences.Position;
            var margins=new Box{L=-1};
            int dark=theme.Paper?0:1,material=SystemParameters.HighContrast || (preferences!=null && preferences.Material=="Solid")?1:3;
            DwmSetWindowAttribute(handle,20,ref dark,4);
            Canvas.Glass=DwmSetWindowAttribute(handle,38,ref material,4)==0 &&
                material==3 && DwmExtendFrameIntoClientArea(handle,ref margins)==0;
            if(Canvas.Glass) {
                Background=Brushes.Transparent;
                HwndSource.FromHwnd(handle).CompositionTarget.BackgroundColor=Colors.Transparent;
            } else {
                var reset=new Box();
                DwmExtendFrameIntoClientArea(handle,ref reset);
            }
        }
        static string DisplayName(AppWindow w) {
            var screen=Forms.Screen.FromHandle(w.Handle);
            string name=screen.DeviceName;
            int i=name.LastIndexOf("DISPLAY",StringComparison.OrdinalIgnoreCase);
            return i>=0?"Display "+name.Substring(i+7):"Display";
        }
        internal void Preview() {
            AppWindow w=Canvas.Index<0?null:Canvas.Items[Canvas.Index];
            Rect bounds=Canvas.PreviewBounds;
            if(!shown || w==null || bounds.IsEmpty) {
                DropPreview();Canvas.DrawStage(Rect.Empty,w==null?"":DisplayName(w));return;
            }
            EndBlend();prior=thumb;thumb=IntPtr.Zero;
            string label=DisplayName(w);
            SizeI src;
            if(DwmRegisterThumbnail(handle,w.Handle,out thumb)!=0 || thumb==IntPtr.Zero ||
               DwmQueryThumbnailSourceSize(thumb,out src)!=0 || src.W<2 || src.H<2) {
                DropPreview();Canvas.DrawStage(Rect.Empty,label);return;
            }
            double fit=Math.Min(bounds.Width/src.W,bounds.Height/src.H);
            double x=bounds.X+(bounds.Width-src.W*fit)/2, y=bounds.Y+(bounds.Height-src.H*fit)/2;
            var rect=new Box {L=Pixel(x),T=Pixel(y),R=Pixel(x+src.W*fit),B=Pixel(y+src.H*fit)};
            info=new PreviewInfo {Flags=1|4|8,Destination=rect,Visible=1,Opacity=(byte)(Canvas.Speed==0?255:65)};
            if(DwmUpdateThumbnailProperties(thumb,ref info)!=0){
                DropPreview();Canvas.DrawStage(Rect.Empty,label);return;
            }
            Canvas.DrawStage(new Rect(rect.L/factor,rect.T/factor,(rect.R-rect.L)/factor,(rect.B-rect.T)/factor),label);
            if(Canvas.Speed<=0)EndBlend();
            else {blend.Restart(); CompositionTarget.Rendering+=OnFrame;}
        }
        int Pixel(double d){return (int)Math.Round(d*factor);}
        void OnFrame(object sender,EventArgs e) {
            double t=Math.Min(1,blend.Elapsed.TotalMilliseconds/Math.Max(1,Canvas.Speed*.86));
            double eased=1-(1-t)*(1-t);
            if(prior!=IntPtr.Zero) {
                var old=new PreviewInfo{Flags=4,Opacity=(byte)(190*(1-eased))};
                DwmUpdateThumbnailProperties(prior,ref old);
            }
            info.Flags=4; info.Opacity=(byte)(65+190*eased);
            DwmUpdateThumbnailProperties(thumb,ref info);
            if(t>=1)EndBlend();
        }
        void EndBlend() {
            CompositionTarget.Rendering-=OnFrame;blend.Stop();
            if(prior!=IntPtr.Zero){DwmUnregisterThumbnail(prior);prior=IntPtr.Zero;}
        }
        void DropPreview() {
            EndBlend();
            if(thumb!=IntPtr.Zero){DwmUnregisterThumbnail(thumb);thumb=IntPtr.Zero;}
        }
        internal void Dismiss(){
            if(shown)Hide();shown=false;DropPreview();
            frame.BeginAnimation(OpacityProperty,null);Canvas.Release();
        }
    }
}
