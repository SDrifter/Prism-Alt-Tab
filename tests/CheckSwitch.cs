using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using System.IO;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prism;

// No keyboard hooks or foreground changes. Supply as the Build.ps1 test entry point.
internal static class CheckSwitch {
    static void Verify(bool result,string what) {
        if(!result)throw new InvalidOperationException(what);
    }
    static void Gesture() {
        var keys=new SwitchKeys.Gesture();
        bool eat;
        Verify(keys.Step(9,false,true,false,true,out eat)==null && !eat,"preserve Ctrl+Alt+Tab");
        Verify(keys.Step(9,false,true,false,false,out eat)=="next" && eat,"open");
        Verify(keys.Release(9),"pair key up");
        Verify(keys.Step(9,false,true,true,false,out eat)=="previous" && eat,"backward");
        Verify(keys.Step(65,false,true,false,false,out eat)=="text:A" && eat,"held search");
        Verify(keys.Step(18,true,false,false,false,out eat)=="commit" && !eat,"Alt release");
        Verify(!keys.Active,"released");
        Verify(keys.Step(65,false,false,false,false,out eat)==null && !eat,"ordinary input");
        keys.Step(9,false,true,false,false,out eat);
        Verify(keys.Step(27,false,true,false,false,out eat)=="cancel" && eat,"Escape");
        Verify(keys.Step(18,true,false,false,false,out eat)==null && !eat,"no stale commit");
    }
    static double Quantile(List<double> xs,int percentile) {
        xs.Sort();return xs[(xs.Count-1)*percentile/100];
    }
    static void Profiles(StyleSet[] themes) {
        var old=Preferences.Parse("{\"Theme\":\"Crimson\",\"Layout\":\"Studio\",\"Enabled\":false}",false);
        Verify(!old.Enabled && old.Preview && old.Scale==100 && old.Theme=="Crimson","existing installation");
        var p=new Preferences{CustomAccent="#FEA754",CustomLight=true,ShowTitles=false,Preview=false,
            Corners="Square",Highlight="Outline",Scale=125,Position="Top",Delay="120 ms",Material="Solid",Backdrop="Plain"};
        int i=0;
        foreach(var s in themes) {
            p.Theme=s.Name;
            p.Layout=Preferences.Layouts[i%Preferences.Layouts.Length];
            p.Artwork=StyleSet.Artworks[i%StyleSet.Artworks.Length];i++;
            string profile=p.Profile();
            Verify(!profile.Contains("Enabled") && !profile.Contains("Users"),"local data in profile");
            var imported=Preferences.Parse(profile,true);
            Verify(Preferences.Parse(profile.Replace("PrismAltTab/1","CrimsonSwitch/1"),true).Profile()==profile,"legacy profile");
            old.Apply(imported);
            Verify(old.Profile()==profile && !old.Enabled,"round trip "+s.Name);
        }
        foreach(string error in new[]{"{}","[]","{","null",new string('x',Preferences.MaxProfileSize+1),
                 p.Profile().Replace("125","-500"),p.Profile().Replace("#FEA754","wrong"),p.Profile().Replace("Custom\"","Unknown\""),
                 p.Profile().Replace("PrismAltTab/1","PrismAltTab/2"),p.Profile().Replace("{","{\"Enabled\":true,"),
                 p.Profile().Replace("{","{\"File\":\"untrusted\",")}){
            bool rejected=false;
            try{Preferences.Parse(error,true);}catch(Exception){rejected=true;}
            Verify(rejected,"bad profile accepted");
        }
        Verify(p.HoldMilliseconds==120 && new Preferences{Motion="Snappy"}.HoldMilliseconds==32,"timing");
        foreach(string name in StyleSet.Artworks)
            foreach(bool paper in new[]{false,true})
                foreach(string hex in new[]{"#FFFFFF","#000000","#190524","#828587","#00FFD2"}){
                    var s=StyleSet.Custom(hex,paper,name);
                    Verify(s.Art!=null && s.Art.IsFrozen,"artwork "+name);
                    foreach(Color bg in new[]{s.Surface,s.Selection}){
                        Verify(StyleSet.Contrast(s.Muted,bg)>=4.5 && StyleSet.Contrast(s.Accent,bg)>=3,"custom contrast");
                    }
                }
    }
    static void Layouts(StyleSet[] themes,Deck deck,List<AppWindow> list) {
        foreach(string name in Preferences.Layouts) {
            foreach(int count in new[]{1,2,3,4,6,7,8,9,10,12,13,19,30,127,1025}){
                var model=new DeckLayout(name,count,true);
                int first=0;
                for(int index=0;index<count;index++){
                    first=model.FirstVisible(index,count,first,false);
                    Verify(first<=index && first+model.Capacity>index,"visible index");
                    var center=model.Marker(index,count);
                    Vector offset=model.ScrollOffset(first);
                    var point=new Point(center.X+center.Width/2,center.Y+center.Height/2)+offset;
                    Verify(model.Hit(point,count,offset)==index,"mouse target "+name);
                    if(name=="Grid"){
                        int down=Controller.GridStep(index,count,model.Columns,true);
                        Verify(down>=0 && down<count && Controller.GridStep(down,count,model.Columns,false)==index,"grid wrap");
                    }
                }
                foreach(int scale in Preferences.Scales)foreach(double dpi in new[]{96,120,144,192}){
                    var factor=Overlay.ScaleFor(dpi,scale,model.Width,model.Height,800,480);
                    int room=480-(int)Math.Round(factor*model.Height);
                    Verify(model.Width*factor<=768.01 && room>=32,"size clamped");
                    foreach(string pos in Preferences.Positions) {
                        int y=Overlay.TopOffset(pos,room);
                        Verify(y>=16 && room-y>=16,"on screen");
                    }
                }
            }
            int n=0;
            foreach(var s in themes) {
                var p=new Preferences {Layout=name,Theme=s.Name,Backdrop=Preferences.Backdrops[n%3],
                    Highlight=Preferences.Highlights[n%3],Corners=Preferences.Shapes[n%3],ShowTitles=n%2==0,Preview=n%4!=1};
                n++;
                deck.Init(s,p,0,list.Count);
                Verify(deck.PreviewBounds.IsEmpty==(!p.Preview || (name!="Focus" && name!="Studio")),"preview "+name);
                for(int k=0;k<list.Count;k++){
                    deck.UpdateList(list,k,"",false);
                    Verify(deck.First<=k && k<deck.First+deck.Capacity,"paging");
                }
                deck.DrawStage(deck.PreviewBounds,"Display 1");
                var size=new Size(deck.Width,deck.Height);
                deck.Measure(size);deck.Arrange(new Rect(size));deck.UpdateLayout();
                new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32).Render(deck);
                deck.UpdateList(new List<AppWindow>(),-1,"test",false);
                deck.DrawStage(Rect.Empty,"");
                Verify(deck.Index==-1 && deck.Width==size.Width && deck.Height==size.Height,"no matches");
                deck.Release();
            }
        }
    }
    static IEnumerable<DependencyObject> Children(DependencyObject parent) {
        foreach(object child in LogicalTreeHelper.GetChildren(parent)){
            var item=child as DependencyObject;if(item==null)continue;
            yield return item;
            foreach(var other in Children(item))yield return other;
        }
    }
    static void Settings() {
        var p=new Preferences{Theme="Crimson",Enabled=false};
        int changes=0;
        var panel=new SettingsPanel(p,StyleSet.Styles("#A22308",p),delegate{changes++;});
        var root=(FrameworkElement)panel.Content;
        var radios=Children(root).OfType<RadioButton>().ToList();
        Action<string> pick=name=>radios.First(o=>AutomationProperties.GetName(o)==name).IsChecked=true;
        Verify(changes==0,"opening altered preferences");
        foreach(string name in new[]{"Theme, Glacier","Section, Layout","Layout, Grid","Size, 125%","Position, Bottom",
            "Previews, Icon","Section, Style","Corners, Square","Selection, Bar","Surface, Solid","Motion, Off","Hold delay, 120 ms",
            "Section, Custom","Base, Light","Artwork, Orbit","Swatch, #12B49A"})pick(name);
        Verify(p.Theme=="Custom" && p.Layout=="Grid" && p.CustomLight && p.Artwork=="Orbit" &&
            p.CustomAccent=="#12B49A" && p.Scale==125 && p.Position=="Bottom" && p.Material=="Solid" &&
            p.Highlight=="Bar" && p.Corners=="Square" && p.Motion=="Off" && p.Delay=="120 ms" &&
            !p.Preview && !p.Enabled && changes==13,"option wiring "+changes);
        var buttons=Children(root).OfType<Button>().ToList();
        Action<string> press=name=>buttons.First(o=>AutomationProperties.GetName(o)==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        press("Next sample");press("Previous sample");
        var profile=p.Profile();
        press("Reset defaults"); Verify(!p.Enabled && p.Layout=="Studio" && p.Theme=="Wallpaper","reset");
        press("Undo"); Verify(!p.Enabled && profile==p.Profile(),"undo");
        foreach(string page in new[]{"Themes","Custom","Photo","Layout","Style"}){
            panel.OpenSection(page);
            foreach(var size in new[]{new Size(1072,662),new Size(550,400),new Size(932,612)}){
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                var scroll=Children(root).OfType<ScrollViewer>().First();
                Verify(scroll.ScrollableWidth==0,"horizontal overflow");
                if(size.Width==1072)Verify(scroll.ScrollableHeight==0,"default overflow "+page);
            }
        }
        panel.Close();
    }

    static void PhotoSettings(){
        var area=new Rect(0,0,300,200);
        Verify(PhotoFrame.Place(area,200,200,false,50,50)==new Rect(50,0,200,200),"fit centered");
        Verify(PhotoFrame.Place(area,100,200,true,50,50)==new Rect(0,-200,300,600),"fill center");
        Verify(PhotoFrame.Place(area,100,200,true,50,100).Bottom==area.Bottom,"pin bottom");
        Verify(PhotoFrame.Place(area,500,200,true,0,90).Left==0,"pin left");
        var frame=new DispatcherFrame();
        Exception failure=null;
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(async delegate {
            string folder=Path.Combine(Path.GetTempPath(),"PrismPanel-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(folder,"a private image.png"),cache=Path.Combine(folder,"background.png");
            try{
                Directory.CreateDirectory(folder);
                var p=new Preferences{Theme="Sakura"};
                string shared=p.Profile();
                var panel=new SettingsPanel(p,StyleSet.Styles("#e14591",p),delegate{},folder);
                panel.OpenSection("Photo");
                var view=(FrameworkElement)panel.Content;
                var buttons=Children(view).OfType<Button>().ToList();
                var radios=Children(view).OfType<RadioButton>().ToList();
                Action<string> choose=name=>radios.First(o=>AutomationProperties.GetName(o)==name).IsChecked=true;
                Action<string> press=name=>buttons.First(o=>AutomationProperties.GetName(o)==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var visual=new DrawingVisual();
                using(var d=visual.RenderOpen())d.DrawImage(SampleScene.Bay(),new Rect(0,0,640,360));
                var photo=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
                photo.Render(visual);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(photo));
                using(var output=File.Create(file))png.Save(output);
                var original=File.ReadAllBytes(file);
                Verify(await panel.ChangePhoto(file) && p.UsingPhoto && File.Exists(cache),"apply background");
                view.Measure(new Size(1072,662));view.Arrange(new Rect(0,0,1072,662));view.UpdateLayout();
                Verify(Children(view).OfType<ScrollViewer>().First().ScrollableHeight==0,"photo controls fit");
                var before=p.Photo;
                Verify(!await panel.ChangePhoto(Path.Combine(folder,"missing")) && p.Photo==before,"bad replacement");
                choose("Framing, Tile");choose("Visibility, Bold");choose("Background, Theme");
                Verify(!p.UsingPhoto && p.Photo!=null && File.Exists(cache),"disable photo");
                press("Undo");Verify(p.UsingPhoto && p.PhotoFit=="Tile" && p.PhotoStrength=="Bold","undo photo options");
                Verify(shared==p.Profile() && !p.Profile().Contains("PhotoEnabled"),"private export");
                string json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(p);
                Verify(!json.Contains("private image") && !json.Contains(folder),"no local file paths");
                var restored=Preferences.Parse(json,false);
                restored.Photo=PhotoStore.Load(folder);
                Verify(restored.UsingPhoto && restored.PhotoFit=="Tile" && restored.PhotoStrength=="Bold","restore photo");
                bool rejected=false;
                try{Preferences.Parse(shared.Replace("{","{\"PhotoEnabled\":true,"),true);}catch(InvalidDataException){rejected=true;}
                Verify(rejected,"profiles cannot activate local photos");
                var scene=new SampleScene();
                var themes=StyleSet.Styles("#149fea");
                foreach(var layout in Preferences.Layouts)foreach(var fit in Preferences.PhotoFits)
                    foreach(var intensity in Preferences.PhotoStrengths){
                        restored.Layout=layout;restored.PhotoFit=fit;restored.PhotoStrength=intensity;
                        scene.Setup(restored,themes[fit=="Fit"?2:1],true);
                        var size=new Size(scene.Width,scene.Height);
                        scene.Measure(size);scene.Arrange(new Rect(size));scene.UpdateLayout();
                        new RenderTargetBitmap((int)scene.Width,(int)scene.Height,96,96,PixelFormats.Pbgra32).Render(scene);
                    }
                Verify(await panel.ChangePhoto(null) && !File.Exists(cache) && p.Photo==null,"remove copy");
                Verify(original.SequenceEqual(File.ReadAllBytes(file)),"original unchanged");
                panel.Close();
            }catch(Exception error){failure=error;}
            finally{
                frame.Continue=false;
                File.Delete(file);File.Delete(cache);
                if(Directory.Exists(folder))Directory.Delete(folder);
            }
        }));
        Dispatcher.PushFrame(frame);
        if(failure!=null)throw new Exception("Photo settings test failed",failure);
        Console.WriteLine("Local photo picker, profile privacy, restart, removal and 45 framing combinations passed.");
    }

    [STAThread] static void Main(){
        Program.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Gesture();
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var themes=StyleSet.Styles("#FF5867");
        Verify(themes.Select(t=>t.Name).Distinct().Count()==25,"unique themes");
        // The adaptive theme can receive very bright or very dark wallpaper hues.
        foreach(string color in new[]{"#000000","#FFFFFF","#0000FF","#00FF00","#FFFF00","#FF00FF","#777777","#111217"}){
            var adaptive=StyleSet.Styles(color)[0];
            foreach(var bg in new[]{adaptive.Surface,adaptive.Selection}) {
                Verify(StyleSet.Contrast(adaptive.Ink,bg)>=4.5 && StyleSet.Contrast(adaptive.Muted,bg)>=4.5,"wallpaper text "+color);
                Verify(StyleSet.Contrast(adaptive.Accent,bg)>=3,"wallpaper focus "+color);
            }
        }
        var windows=Enumerable.Range(1,20).Select(n=>new AppWindow {Handle=new IntPtr(n),AppName="Photos",
            Title=(n==1?"Ocean":new string('W',150))+" "+n,ProcessName="photo"}).ToList();
        Verify(Controller.Matches(windows[0],"OcE Ph") && !Controller.Matches(windows[1],"ocean"),"search");
        var overlay=new Overlay(new Dictionary<IntPtr,ImageSource>());
        overlay.Prepare(themes[0]);
        var deck=overlay.Canvas; Profiles(themes);Settings();PhotoSettings();Layouts(themes,deck,windows);
        foreach(var theme in themes) {
            foreach(Color bg in new[]{theme.Surface,theme.Selection}) {
                Verify(StyleSet.Contrast(theme.Ink,bg)>=4.5 && StyleSet.Contrast(theme.Muted,bg)>=4.5,"contrast "+theme.Name);
                Verify(StyleSet.Contrast(theme.Accent,bg)>=3,"focus "+theme.Name);
            }
            deck.Init(theme,true,0,2);Verify(deck.Height==180,"compact sizing");
            deck.UpdateList(windows.Take(2).ToList(),1,"",false);
            deck.DrawStage(Rect.Empty,"Display");
            deck.UpdateList(new List<AppWindow>(),-1,"no match",true);
            deck.Init(theme,false,0);
            deck.UpdateList(windows,1,"",false);
            for(int i=0;i<20;i++) {
                deck.UpdateList(windows,i,"",true);
                Verify(deck.First<=i && deck.First+Deck.Page>i,"list visibility");
            }
            deck.DrawStage(new Rect(351,59,486,273),"Display 1");
            deck.UpdateLayout();
            new RenderTargetBitmap(862,404,96,96,PixelFormats.Pbgra32).Render(deck);
            deck.Release();
        }
        var tests=new List<double>();var render=new List<double>();
        var sw=new Stopwatch();
        for(int i=0;i<110;i++) {
            sw.Restart();WindowSource.Snapshot();sw.Stop();if(i>=10)tests.Add(sw.Elapsed.TotalMilliseconds);
            sw.Restart();
            deck.Init(themes[0],false,116);
            deck.UpdateList(windows,1,"",false);
            deck.DrawStage(new Rect(351,59,486,273),"Display 1");
            deck.UpdateLayout();sw.Stop();if(i>=10)render.Add(sw.Elapsed.TotalMilliseconds);
            deck.Release();
        }
        Console.WriteLine("125 layout and theme pairs passed. Profile, settings, contrast, gesture, hit testing and scaling checks passed.");
        Console.WriteLine("100 runs, median / p95 in ms. Enumeration {0:F2}/{1:F2}, UI preparation {2:F2}/{3:F2}. Excludes compositor and hold delay.",
            Quantile(tests,50),Quantile(tests,95),Quantile(render,50),Quantile(render,95));
        overlay.Close();
    }
}
