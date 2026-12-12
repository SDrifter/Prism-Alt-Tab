using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prism;

// Uses only synthetic windows and app artwork. Never enumerate or capture the desktop.
internal static class RenderSamples {
    static string destination;
    static BitmapSource SamplePhoto(){
        var visual=new DrawingVisual();
        using(var d=visual.RenderOpen())d.DrawImage(SampleScene.Bay(),new Rect(0,0,960,540));
        var bmp=new RenderTargetBitmap(960,540,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.Freeze();
        return bmp;
    }
    static void Write(FrameworkElement view,string name,double width,double height) {
        for(int i=0;i<3;i++){
            view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));view.UpdateLayout();
        }
        var bitmap=new RenderTargetBitmap((int)width,(int)height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(destination,name+".png")))png.Save(file);
    }
    static void Page(string section,string name,string theme,string layout,int width=1072,int height=662) {
        var p=new Preferences{Theme=theme,Layout=layout,CustomAccent="#34BCAA",Artwork="Aurora"};
        if(section=="Photo" && name!="empty"){
            p.Photo=SamplePhoto();p.PhotoEnabled=true;p.PhotoStrength="Bold";p.PhotoX=65;p.PhotoY=43;
            p.Preview=false;
        }
        if(layout=="Grid")p.Highlight="Outline";
        var panel=new SettingsPanel(p,StyleSet.Styles("#FF5867",p),delegate{});
        panel.OpenSection(section);
        var inner=(FrameworkElement)panel.Content;
        panel.Content=null;
        var shell=new Border{Background=panel.Background,Child=inner};
        Write(shell,name,width,height);
        panel.Close();
    }
    [STAThread] static void Main(string[] args){
        Program.SetProcessDpiAwarenessContext(new IntPtr(-4));
        new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        destination=args.Length>0?args[0]:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"samples");
        Directory.CreateDirectory(destination);
        Page("Themes","themes","Crimson","Studio");
        Page("Custom","custom","Custom","Focus");
        Page("Layout","layouts","Glacier","Grid");
        Page("Style","style","Fjord","Strip");
        Page("Photo","photo","Orchid","Studio");
        if(args.Length>1){
            Page("Photo","empty","Crimson","Studio");
            Page("Photo","photo-narrow","Sakura","Compact",550,820);
            Page("Photo","photo-grid","Fjord","Grid");
            Page("Themes","narrow","Butter","Compact",550,1020);
            Page("Style","small","Graphite","Strip",620,450);
            Page("Custom","medium","Sakura","Studio",948,600);
        }
        var themes=StyleSet.Styles("#FF5867");
        var scene=new SampleScene();
        foreach(string layout in Preferences.Layouts){
            var prefs=new Preferences{Layout=layout};
            if(layout=="Grid"){prefs.Highlight="Outline";prefs.Corners="Soft";}
            if(layout=="Compact"){prefs.Highlight="Bar";}
            scene.Setup(prefs,themes[new[]{3,2,12,8,17}[Array.IndexOf(Preferences.Layouts,layout)]],false);
            Write(scene,layout.ToLowerInvariant(),scene.Width,scene.Height);
            if(args.Length>1){
                prefs.Photo=SamplePhoto();prefs.PhotoEnabled=true;prefs.PhotoStrength="Bold";prefs.Preview=false;
                scene.Setup(prefs,themes[layout=="Compact"?2:4],false);
                Write(scene,"back-"+layout,scene.Width,scene.Height);
            }
        }
        Console.WriteLine("Wrote sample views to "+destination);
    }
}
