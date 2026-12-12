using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Gdi=System.Drawing;

[assembly: System.Reflection.AssemblyTitle("Prism Alt+Tab")]
[assembly: System.Reflection.AssemblyProduct("Prism Alt+Tab")]
[assembly: System.Reflection.AssemblyDescription("Customizable window switching for Windows 11")]
[assembly: System.Reflection.AssemblyCompany("SDrifter")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace Prism {
    internal sealed class Controller : IDisposable {
        readonly Preferences prefs=Preferences.Read();
        readonly Dictionary<IntPtr,ImageSource> icons=new Dictionary<IntPtr,ImageSource>();
        readonly Overlay overlay;
        readonly SwitchKeys keys;
        readonly DispatcherTimer show=new DispatcherTimer(DispatcherPriority.Input);
        readonly DispatcherTimer themeDelay=new DispatcherTimer();
        readonly Forms.NotifyIcon tray;
        readonly Forms.MenuItem pause;
        FileSystemWatcher paletteWatcher;
        StyleSet[] themes;
        string accent;
        SettingsPanel settings;
        Forms.Screen screen;
        List<AppWindow> all,filtered;
        string query;
        int index;
        int epoch;
        bool active,visible;
        internal Controller() {
            accent=StyleSet.ReadAccent();themes=StyleSet.Styles(accent,prefs);
            overlay=new Overlay(icons);
            prefs.LoadingPhoto=true;
            overlay.Dispatcher.BeginInvoke(new Action(LoadPhoto));
            overlay.Canvas.Configure=delegate {Finish(false);OpenSettings();};
            overlay.Canvas.Cycle=Cycle;
            overlay.Canvas.Pick=delegate(int n){index=n;Finish(true);};
            show.Tick+=delegate {show.Stop();if(active)Present();};
            keys=new SwitchKeys(overlay.Dispatcher,Input);
            keys.Enabled=prefs.Enabled;
            pause=new Forms.MenuItem("Use Prism for Alt+Tab",delegate{
                Finish(false);keys.Enabled=prefs.Enabled=!prefs.Enabled; Save();
            }) {Checked=prefs.Enabled};
            var menu=new Forms.ContextMenu(new[]{
                new Forms.MenuItem("Appearance…",delegate {OpenSettings();}){DefaultItem=true},
                pause,new Forms.MenuItem("-"),new Forms.MenuItem("Exit",delegate {Application.Current.Shutdown();})});
            tray=new Forms.NotifyIcon {Text="Prism Alt+Tab",Icon=Gdi.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),ContextMenu=menu,Visible=true};
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)OpenSettings();};
            overlay.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                if(active)return;
                var windows=WindowSource.Snapshot();
                WarmIcons(windows,epoch);
                overlay.Prepare(themes.FirstOrDefault(t=>t.Name==prefs.Theme)??themes[0]);
            }));
            themeDelay.Interval=TimeSpan.FromMilliseconds(350);
            themeDelay.Tick+=delegate {themeDelay.Stop();RefreshPalette();};
            overlay.AccentChanged=delegate{themeDelay.Stop();themeDelay.Start();};
            string dir=Path.GetDirectoryName(StyleSet.AccentPath);
            if(Directory.Exists(dir)){
                paletteWatcher=new FileSystemWatcher(dir,Path.GetFileName(StyleSet.AccentPath));
                FileSystemEventHandler handler=delegate {
                    overlay.Dispatcher.BeginInvoke(new Action(delegate{themeDelay.Stop();themeDelay.Start();}));
                };
                paletteWatcher.Changed+=handler;paletteWatcher.Created+=handler;paletteWatcher.Deleted+=handler;
                paletteWatcher.Renamed+=delegate(object s,RenamedEventArgs e){handler(s,e);};
                paletteWatcher.EnableRaisingEvents=true;
            }
        }
        async void LoadPhoto(){
            try {prefs.Photo=await Task.Run(()=>PhotoStore.Load(Preferences.Folder));}
            catch(Exception){prefs.Photo=null;}
            finally{prefs.LoadingPhoto=false;}
            if(settings!=null)settings.RefreshPhoto();
        }
        void RefreshPalette() {
            string c=StyleSet.ReadAccent();
            if(accent==c)return;
            accent=c;themes[0]=StyleSet.Styles(accent,prefs)[0];
            if(settings!=null)settings.RefreshStyles();
        }
        void Save(){
            pause.Checked=prefs.Enabled;
            try {prefs.Save();} catch(Exception ex){
                Program.Fault(ex);
                if(settings!=null)settings.Report("Could not save changes to this account.");
            }
        }
        internal void OpenSettings() {
            if(active)Finish(false);
            if(settings==null){
                RefreshPalette();
                settings=new SettingsPanel(prefs,themes,Save);
                settings.Closed+=delegate {settings=null;};
                settings.Show();
            }
            if(settings.WindowState==WindowState.Minimized)settings.WindowState=WindowState.Normal;
            settings.Activate();
        }
        async void WarmIcons(List<AppWindow> windows,int generation) {
            if(windows.Count==0)return;
            var jobs=windows.ToArray();
            try {
                // Load the first page before the rest. Never message another app from the UI thread.
                for(int start=0;start<jobs.Length;start+=8) {
                    var batch=jobs.Skip(start).Take(8).ToArray();
                    var loaded=await Task.Run(()=>batch.Select(w=>WindowSource.Icon(w)).ToArray());
                    if(generation!=epoch)return;
                    bool changed=false;
                    for(int j=0;j<batch.Length;j++) {
                        ImageSource previous;
                        if(!icons.TryGetValue(batch[j].Handle,out previous) || previous!=loaded[j]) {
                            icons[batch[j].Handle]=loaded[j];
                            changed=true;
                        }
                    }
                    if(visible && changed) {
                        overlay.Canvas.DrawRows();
                        if(overlay.Canvas.Thumb.IsEmpty)overlay.Canvas.DrawStage(Rect.Empty,overlay.Canvas.ScreenText);
                    }
                }
            } catch(Exception e){Program.Fault(e);}
        }
        internal void Input(string key) {
            if(key=="cancel"){Finish(false);return;}
            if(key=="commit" || key=="enter"){Finish(true);return;}
            if(!active) {
                if(key!="previous" && key!="next")return;
                IntPtr foreground=Overlay.GetForegroundWindow();
                all=WindowSource.Snapshot();
                if(all.Count==0){keys.Reset();return;}
                int current=all.FindIndex(w=>w.Handle==foreground);
                if(current>0) {var w=all[current];all.RemoveAt(current);all.Insert(0,w);}
                filtered=all;query="";
                index=key=="previous"?all.Count-1 : current<0?0:1%all.Count;
                screen=prefs.PointerScreen?Forms.Screen.FromPoint(Forms.Cursor.Position):Forms.Screen.FromHandle(foreground);
                active=true;
                ++epoch;
                foreach(var h in icons.Keys.Where(h=>!all.Any(w=>w.Handle==h)).ToArray())icons.Remove(h);
                WarmIcons(all,epoch);
                // Fast taps commit immediately, without flashing an overlay.
                show.Interval=TimeSpan.FromMilliseconds(prefs.HoldMilliseconds);
                show.Start();
                return;
            }
            if(key=="backspace" || key.StartsWith("text:",StringComparison.Ordinal)) {
                if(key=="backspace"){if(query.Length>0)query=query.Substring(0,query.Length-1);}
                else if(query.Length<48)query+=key.Substring(5).ToLowerInvariant();
                filtered=query.Length==0?all:all.Where(w=>Matches(w,query)).ToList();
                index=filtered.Count==0?-1:0;
                Redraw();
            } else if((key=="up" || key=="down") && prefs.Layout=="Grid" && !SystemParameters.HighContrast) {
                if(filtered.Count==0)return;
                int columns=visible?overlay.Canvas.Columns:Deck.GridColumns(all.Count);
                index=GridStep(index,filtered.Count,columns,key=="down");
                Redraw();
            } else Cycle(key=="left"||key=="up"||key=="previous"?-1:1);
        }
        internal static int GridStep(int index,int count,int columns,bool down) {
            if(count==0)return -1;
            int col=index%columns;
            if(down)return index+columns<count?index+columns:col;
            return index>=columns?index-columns:col+((count-1-col)/columns)*columns;
        }
        internal static bool Matches(AppWindow w,string query) {
            string data=w.AppName+" "+w.Title+" "+w.ProcessName;
            return query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(q=>data.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
        }
        void Cycle(int by) {
            if(!active || filtered.Count==0)return;
            index=(index+filtered.Count+by)%filtered.Count;
            Redraw();
        }
        void Redraw() {
            show.Stop();
            if(!visible)Present();
            else {overlay.Canvas.UpdateList(filtered,index,query,true);overlay.Preview();}
        }
        void Present() {
            var chosen=themes.FirstOrDefault(t=>t.Name==prefs.Theme)??themes[0];
            var appearance=prefs;
            if(SystemParameters.HighContrast){
                chosen=themes.First(t=>t.Name=="Graphite");
                appearance=prefs.Copy();appearance.Layout="Compact";appearance.Highlight="Outline";appearance.PhotoEnabled=false;
            }
            overlay.SetGlass(chosen,appearance);
            overlay.Canvas.Init(chosen,appearance,appearance.Duration,all.Count);
            overlay.Canvas.UpdateList(filtered,index,query,false);
            overlay.Present(screen);visible=true;
        }
        internal void Finish(bool commit) {
            show.Stop();if(!active)return;
            active=false;keys.Reset();
            var chosen=commit && index>=0 && index<filtered.Count?filtered[index]:null;
            if(visible)overlay.Dismiss();
            visible=false;all=filtered=null;query="";
            if(chosen!=null)WindowSource.Activate(chosen);
        }
        public void Dispose(){
            show.Stop();themeDelay.Stop();overlay.AccentChanged=null;++epoch;
            if(paletteWatcher!=null)paletteWatcher.Dispose();
            keys.Dispose();
            tray.Visible=false;tray.Icon.Dispose();tray.ContextMenu.Dispose();tray.Dispose();
        }
    }

    internal static class Program {
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        internal static void Fault(Exception e){
            try {
                Directory.CreateDirectory(Preferences.Folder);
                File.WriteAllText(Path.Combine(Preferences.Folder,"last-error.txt"),DateTime.UtcNow.ToString("s")+" "+e.GetType().Name+Environment.NewLine+e.StackTrace);
            } catch {}
        }
        [STAThread] static void Main(string[] args) {
            const string name=@"Local\Prism.AltTab.";
            try {
                bool owner;
                using(var instance=new Mutex(true,name+"Owner",out owner))
                using(var configure=new EventWaitHandle(false,EventResetMode.AutoReset,name+"Configure"))
                using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset,name+"Exit")) {
                    if(args.Contains("--exit")){if(!owner)exit.Set();return;}
                    if(!owner){if(!args.Contains("--startup"))configure.Set();return;}
                    SetProcessDpiAwarenessContext(new IntPtr(-4));
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    app.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e) {
                        Fault(e.Exception);e.Handled=true;app.Shutdown(1);
                    };
                    using(var controller=new Controller()){
                        var openWait=ThreadPool.RegisterWaitForSingleObject(configure,delegate{app.Dispatcher.BeginInvoke(new Action(controller.OpenSettings));},null,-1,false);
                        var quitWait=ThreadPool.RegisterWaitForSingleObject(exit,delegate{app.Dispatcher.BeginInvoke(new Action(app.Shutdown));},null,-1,true);
                        if(!args.Contains("--startup"))app.Dispatcher.BeginInvoke(new Action(controller.OpenSettings));
                        app.Run();
                        openWait.Unregister(null);quitWait.Unregister(null);
                    }
                }
            } catch(Exception ex){Fault(ex);Environment.ExitCode=1;}
        }
    }
}
