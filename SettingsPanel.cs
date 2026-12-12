using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Prism {
    internal sealed partial class SettingsPanel : Window {
        readonly Preferences settings;
        readonly StyleSet[] styles;
        readonly Action changed;
        readonly List<Option> options=new List<Option>();
        readonly List<Action> redraw=new List<Action>();
        readonly Dictionary<string,StackPanel> pages=new Dictionary<string,StackPanel>();
        readonly SettingsPreview preview=new SettingsPreview();
        readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch,Focusable=false};
        readonly Grid work=new Grid { MaxWidth=1190 };
        readonly StackPanel left=new StackPanel(), right=new StackPanel();
        readonly StackPanel sampleBody=new StackPanel();
        readonly StackPanel swatches=Horizontal();
        CommandButton compactToggle;
        bool expanded;
        readonly string[] sections={"Themes","Custom","Photo","Layout","Style"};
        readonly Stack<Preferences> history=new Stack<Preferences>();
        StyleSet palette;
        Dictionary<string,StyleSet> patterns;
        TextBox hex;
        TextBlock status,positionText;
        CommandButton undo;
        bool keyboard,refreshing;
        string section="Themes",patternKey;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int length);
        static int WinColor(Color c){return c.R|(c.G<<8)|(c.B<<16);}
        internal SettingsPanel(Preferences prefs,StyleSet[] styles,Action changed,string localFolder=null){
            this.settings=prefs;this.styles=styles;this.changed=changed;
            photoFolder=localFolder??Preferences.Folder;
            palette=styles.FirstOrDefault(s=>s.Name==settings.Theme)??styles[0];
            Title="Prism Alt+Tab";
            FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize=13;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var area=SystemParameters.WorkArea;
            Width=Math.Min(area.Width,1088);Height=Math.Min(area.Height,728);
            MinWidth=Math.Min(Width,570);MinHeight=Math.Min(Height,410);
            UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
            var shell=new DockPanel();
            Content=shell;
            var header=new Grid{Height=60,Margin=new Thickness(16,0,24,0)};
            var nav=Horizontal();
            foreach(var name in sections){
                var tab=new Option(this,"Section",name,1,()=>section==name,()=>OpenSection(name)){Width=84,Height=60};
                nav.Children.Add(tab);
            }
            header.Children.Add(nav);
            var commands=Horizontal();
            commands.HorizontalAlignment=HorizontalAlignment.Right;
            commands.Children.Add(new CommandButton(this,"Import",77,Import));
            commands.Children.Add(new CommandButton(this,"Export",77,Export){Margin=new Thickness(8,0,0,0)});
            header.Children.Add(commands);
            DockTop(shell,header);DockTop(shell,Rule());
            var footer=new Grid{Height=60,Margin=new Thickness(24,0,24,0)};
            status=Label("",13,false,true);
            status.Margin=new Thickness(0,0,220,0);
            footer.Children.Add(status);
            var buttons=Horizontal();
            buttons.HorizontalAlignment=HorizontalAlignment.Right;
            undo=new CommandButton(this,"Undo",69,Undo);
            buttons.Children.Add(undo);
            buttons.Children.Add(new CommandButton(this,"Reset defaults",122,()=>Edit(()=>settings.Apply(new Preferences(),true))){Margin=new Thickness(8,0,0,0)});
            footer.Children.Add(buttons);
            DockPanel.SetDock(footer,Dock.Bottom);shell.Children.Add(footer);
            var divider=Rule();DockPanel.SetDock(divider,Dock.Bottom);shell.Children.Add(divider);
            ConfigureScrollbar();
            shell.Children.Add(scroll);scroll.Content=work;
            work.ColumnDefinitions.Add(new ColumnDefinition());
            work.ColumnDefinitions.Add(new ColumnDefinition());
            work.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
            work.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
            left.Margin=new Thickness(28,22,24,20);
            right.Margin=new Thickness(14,22,28,20);
            work.Children.Add(left);work.Children.Add(right);
            PreviewPane();
            work.SizeChanged+=delegate{AdjustWidth(work.ActualWidth);};
            AdjustWidth(Width);
            foreach(var name in sections){
                var p=new StackPanel();pages.Add(name,p);right.Children.Add(p);
            }
            ThemePane(pages["Themes"]);
            CustomPane(pages["Custom"]);
            PhotoPane(pages["Photo"]);
            LayoutPane(pages["Layout"]);
            StylePane(pages["Style"]);
            SourceInitialized+=delegate{Chrome();};
            PreviewMouseDown+=delegate{SetKeyboard(false);};
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){
                    if(hex.IsKeyboardFocused && hex.Text!=settings.CustomAccent){
                        hex.Text=settings.CustomAccent;Report("");
                    }else Close();
                    e.Handled=true;return;
                }
                SetKeyboard(true);
                if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.Z && !hex.IsKeyboardFocused){
                    Undo();e.Handled=true;
                }
                if((Keyboard.Modifiers&ModifierKeys.Control)!=0 && e.Key==Key.Tab){
                    int delta=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?-1:1;
                    OpenSection(sections[(Array.IndexOf(sections,section)+sections.Length+delta)%sections.Length]);
                    options.First(o=>o.GroupName=="Section" && o.IsChecked==true).Focus();
                    e.Handled=true;
                }
            };
            OpenSection(settings.Theme=="Custom"?"Custom":"Themes");
            Report("");
        }
        void SetKeyboard(bool value){
            if(keyboard==value)return;
            keyboard=value;
            var item=Keyboard.FocusedElement as UIElement;
            if(item!=null)item.InvalidateVisual();
        }
        void AdjustWidth(double width){
            bool slim=width<930;
            foreach(var tab in options.Where(o=>o.GroupName=="Section"))tab.Width=width<650?66:84;
            work.ColumnDefinitions[0].Width=new GridLength(slim?1:46,GridUnitType.Star);
            work.ColumnDefinitions[1].Width=new GridLength(slim?0:54,GridUnitType.Star);
            Grid.SetColumn(right,slim?0:1);Grid.SetRow(right,slim?1:0);
            left.Margin=slim?new Thickness(24,14,24,0):new Thickness(28,26,21,16);
            right.Margin=slim?new Thickness(24,12,24,18):new Thickness(13,22,28,18);
            preview.Height=slim?234:308;
            compactToggle.Visibility=slim?Visibility.Visible:Visibility.Collapsed;
            swatches.Visibility=slim?Visibility.Collapsed:Visibility.Visible;
            sampleBody.Visibility=!slim || expanded?Visibility.Visible:Visibility.Collapsed;
        }
        internal void OpenSection(string name){
            section=name;
            foreach(var pair in pages)pair.Value.Visibility=pair.Key==name?Visibility.Visible:Visibility.Collapsed;
            scroll.ScrollToTop();
            RefreshStyles();
        }
        static void DockTop(DockPanel parent,UIElement element){
            DockPanel.SetDock(element,Dock.Top);parent.Children.Add(element);
        }
        static StackPanel Horizontal(){return new StackPanel{Orientation=Orientation.Horizontal};}
        TextBlock Label(string text,double size,bool strong=false,bool muted=false){
            var b=new TextBlock{Text=text,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
            redraw.Add(()=>b.Foreground=StyleSet.Paint(muted?palette.Muted:palette.Ink));
            return b;
        }
        Border Rule(){
            var edge=new Border{Height=1};
            redraw.Add(()=>edge.Background=StyleSet.Paint(palette.Rule));
            return edge;
        }
        void PreviewPane(){
            var header=new Grid();
            var title=Label("",28,true);
            title.Margin=new Thickness(0,0,102,0);
            swatches.HorizontalAlignment=HorizontalAlignment.Right;
            foreach(var shade in new Func<StyleSet,Color>[] {p=>p.Deep,p=>p.Accent,p=>p.Glow}){
                var dot=new Border{Width=23,Height=23,CornerRadius=new CornerRadius(12),Margin=new Thickness(5,0,0,0),BorderThickness=new Thickness(1)};
                redraw.Add(delegate{
                    var color=shade(palette);dot.Background=StyleSet.Paint(color);dot.BorderBrush=StyleSet.Fade(palette.Ink,.18);
                    dot.ToolTip="#"+color.ToString().Substring(3);
                });
                swatches.Children.Add(dot);
            }
            compactToggle=new CommandButton(this,"Preview",86,delegate{
                expanded=!expanded;
                AdjustWidth(work.ActualWidth);
            }){HorizontalAlignment=HorizontalAlignment.Right};
            header.Children.Add(title);header.Children.Add(swatches);header.Children.Add(compactToggle);left.Children.Add(header);
            var summary=Label("",14,false,true);
            summary.Margin=new Thickness(0,2,0,21);left.Children.Add(summary);
            redraw.Add(delegate{
                title.Text=palette.Name;
                summary.Text=settings.Layout+"   ·   "+(settings.UsingPhoto?"Photo":settings.Material)+"   ·   "+settings.Scale+"%";
            });
            left.Children.Add(sampleBody);
            sampleBody.Children.Add(preview);
            var line=new Grid{Height=62};
            var hint=Label("Sample windows",13,true);
            line.Children.Add(hint);
            var nav=Horizontal();
            nav.HorizontalAlignment=HorizontalAlignment.Right;
            nav.Children.Add(new CommandButton(this,"Previous sample",36,()=>Step(-1),"\uE76B"));
            positionText=Label("",13,false,true);positionText.TextAlignment=TextAlignment.Center;positionText.Width=57;
            nav.Children.Add(positionText);
            nav.Children.Add(new CommandButton(this,"Next sample",36,()=>Step(1),"\uE76C"));
            line.Children.Add(nav);sampleBody.Children.Add(line);
            sampleBody.Children.Add(Rule());
            var desc=Label("",13,false,true);
            desc.Margin=new Thickness(0,14,0,0);
            sampleBody.Children.Add(desc);
            redraw.Add(delegate{desc.Text=settings.Enabled?"Hold Alt + Tab to try your changes with open windows.":"Switching is paused. Enable it from the tray menu.";});
        }
        void Step(int n){
            if(n!=0)preview.Scene.Advance(n);
            positionText.Text=(preview.Scene.Selected+1)+" / "+preview.Scene.Count;
        }
        void ThemePane(Panel page){
            var gallery=new UniformGrid{Columns=4,Margin=new Thickness(-5,0,-5,0)};
            page.Children.Add(gallery);
            for(int i=0;i<styles.Length;i++){
                if(styles[i].Name=="Custom")continue;
                int index=i;string name=styles[i].Name;
                var tile=new Option(this,"Theme",name,4,()=>settings.Theme==name,()=>Edit(()=>settings.Theme=name)){
                    Art=()=>styles[index],Height=76,Margin=new Thickness(5,0,5,6),
                    ToolTip=name=="Wallpaper"?"Follow your wallpaper picker or Windows accent color":name
                };
                gallery.Children.Add(tile);
            }
        }
        void CustomPane(Panel page){
            var line=new Grid{Height=39};
            line.Children.Add(Label("Custom theme",21,true));
            var use=new CommandButton(this,"Use custom",112,()=>Edit(()=>settings.Theme="Custom")){HorizontalAlignment=HorizontalAlignment.Right};
            redraw.Add(()=>use.Visibility=settings.Theme=="Custom"?Visibility.Collapsed:Visibility.Visible);
            line.Children.Add(use);page.Children.Add(line);
            var accent=new Grid {Margin=new Thickness(0,14,0,12)};
            accent.ColumnDefinitions.Add(new ColumnDefinition());
            accent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(143)});
            var colors=new UniformGrid {Rows=1,Margin=new Thickness(-4,0,10,0)};
            foreach(string c in new[]{"#EC6178","#F78B41","#EABB36","#79B84F","#12B49A","#42B7F4","#6276F7","#B18AFB","#E276D1"}){
                var o=new Option(this,"Swatch",c,1,()=>settings.CustomAccent==c,()=>Custom(()=>settings.CustomAccent=c)){Height=40,ToolTip=c};
                colors.Children.Add(o);
            }
            hex=new TextBox{FontFamily=new FontFamily("Cascadia Mono, Consolas"),FontSize=14,MaxLength=7,BorderThickness=new Thickness(0),
                Background=Brushes.Transparent,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(5,0,0,0)};
            AutomationProperties.SetName(hex,"Accent color in hexadecimal");
            hex.ToolTip="Enter a color such as #EC6178 and press Enter";
            hex.GotKeyboardFocus+=delegate{hex.SelectAll();};
            hex.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){ApplyHex();e.Handled=true;}};
            hex.LostKeyboardFocus+=delegate{if(!refreshing && !ApplyHex())hex.Text=settings.CustomAccent;};
            var entry=new DockPanel();
            var chip=new Border{Width=17,Height=17,CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(chip,Dock.Left);entry.Children.Add(chip);entry.Children.Add(hex);
            var box=new Border{BorderThickness=new Thickness(1),Padding=new Thickness(11,0,1,0),
                CornerRadius=new CornerRadius(7),Child=entry,Height=38};
            hex.IsKeyboardFocusedChanged+=delegate{box.BorderBrush=StyleSet.Paint(hex.IsKeyboardFocused?palette.Accent:palette.Rule);};
            redraw.Add(delegate{
                chip.Background=StyleSet.Paint(StyleSet.Hex(settings.CustomAccent));
                hex.Foreground=hex.CaretBrush=StyleSet.Paint(palette.Ink);
                hex.Text=settings.CustomAccent;
                box.Background=StyleSet.Fade(palette.Ink,.04);
                box.BorderBrush=StyleSet.Paint(hex.IsKeyboardFocused?palette.Accent:palette.Rule);
            });
            Grid.SetColumn(box,1);
            accent.Children.Add(colors);accent.Children.Add(box);page.Children.Add(accent);
            AddRow(page,"Base",new[]{"Dark","Light"},()=>settings.CustomLight?"Light":"Dark",v=>{settings.CustomLight=v=="Light";settings.Theme="Custom";},
                "Set the panel brightness.");
            var art=Label("Artwork",16,true);art.Margin=new Thickness(0,9,0,12);page.Children.Add(art);
            var gallery=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
            page.Children.Add(gallery);
            foreach(var name in StyleSet.Artworks){
                var opt=new Option(this,"Artwork",name,3,()=>settings.Artwork==name,()=>Custom(()=>settings.Artwork=name)){
                    Art=()=>patterns[name],Height=88,Margin=new Thickness(5,0,5,7)};
                gallery.Children.Add(opt);
            }
        }
        bool ApplyHex(){
            string c=hex.Text.Trim().ToUpperInvariant();
            if(c.Length==6)c="#"+c;
            if(!Preferences.ValidColor(c)){Report("Enter six hexadecimal digits, such as #EC6178.");return false;}
            if(c!=settings.CustomAccent)Custom(()=>settings.CustomAccent=c);
            else hex.Text=c;
            return true;
        }
        void Custom(Action change){Edit(()=>{change();settings.Theme="Custom";});}
        void LayoutPane(Panel page){
            var title=Label("Switcher layout",21,true);title.Margin=new Thickness(0,2,0,16);page.Children.Add(title);
            var views=new UniformGrid{Rows=1,Margin=new Thickness(-4,0,-4,0)};
            page.Children.Add(views);
            foreach(var name in Preferences.Layouts){
                views.Children.Add(new Option(this,"Layout",name,1,()=>settings.Layout==name,()=>Edit(()=>settings.Layout=name)){
                    Height=96,Margin=new Thickness(4,0,4,0)});
            }
            var hint=Label("",13,false,true);
            hint.Margin=new Thickness(0,8,0,20);
            redraw.Add(delegate{hint.Text=new[]{"Window list with a large preview alongside it.","A vertical list that fits the number of open windows.",
                "Move between rows with the up and down arrows.","One row of icons with details for the selection.","One large preview above a ribbon of icons."}[Array.IndexOf(Preferences.Layouts,settings.Layout)];});
            page.Children.Add(hint);
            AddRow(page,"Size",Preferences.Scales.Select(i=>i+"%").ToArray(),()=>settings.Scale+"%",
                s=>settings.Scale=Int32.Parse(s.TrimEnd('%')),"Fits within the display.");
            AddRow(page,"Position",Preferences.Positions,()=>settings.Position,s=>settings.Position=s,"Vertical placement.");
            AddRow(page,"Display",new[]{"Pointer","Active window"},()=>settings.PointerScreen?"Pointer":"Active window",
                s=>settings.PointerScreen=s=="Pointer","Choose a monitor.");
            AddRow(page,"Window titles",new[]{"Show","Hide"},()=>settings.ShowTitles?"Show":"Hide",
                s=>settings.ShowTitles=s=="Show","Keep app names visible.");
            AddRow(page,"Previews",new[]{"Live","Icon"},()=>settings.Preview?"Live":"Icon",
                s=>{settings.Preview=s=="Live";preview.Scene.Selected=1;},"Studio and Focus only.");
        }
        void StylePane(Panel page){
            var title=Label("Appearance",21,true);title.Margin=new Thickness(0,2,0,18);page.Children.Add(title);
            AddRow(page,"Selection",Preferences.Highlights,()=>settings.Highlight,s=>settings.Highlight=s,"Highlight the active item.");
            AddRow(page,"Corners",Preferences.Shapes,()=>settings.Corners,s=>settings.Corners=s,"Panel and selection.");
            AddRow(page,"Surface",Preferences.Materials,()=>settings.Material,s=>settings.Material=s,"Glass uses Windows effects.");
            AddRow(page,"Motion",Preferences.Motions,()=>settings.Motion,s=>settings.Motion=s,
                SystemParameters.ClientAreaAnimation?"Selection and transitions.":"Windows motion is off.");
            AddRow(page,"Backdrop",Preferences.Backdrops,()=>settings.Backdrop,s=>settings.Backdrop=s,"Studio and Focus only.");
            AddRow(page,"Hold delay",Preferences.Delays,()=>settings.Delay,s=>settings.Delay=s,"Time before showing the panel.");
        }
        void AddRow(Panel page,string name,string[] labels,Func<string> current,Action<string> select,string text){
            page.Children.Add(Rule());
            var row=new Grid{MinHeight=61};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(39,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(61,GridUnitType.Star)});
            var desc=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,7,8,7)};
            desc.Children.Add(Label(name,15,true));
            var detail=Label(text,12.5,false,true);
            detail.Margin=new Thickness(0,2,0,0);desc.Children.Add(detail);
            row.Children.Add(desc);
            var choices=new UniformGrid{Rows=1};
            var track=new Border{Child=choices,Padding=new Thickness(3),VerticalAlignment=VerticalAlignment.Center,
                CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1)};
            redraw.Add(delegate{track.Background=StyleSet.Fade(palette.Ink,.035);track.BorderBrush=StyleSet.Paint(palette.Rule);});
            foreach(var label in labels)
                choices.Children.Add(new Option(this,name,label,1,()=>current()==label,()=>Edit(()=>select(label))){Height=34});
            Grid.SetColumn(track,1);row.Children.Add(track);page.Children.Add(row);
        }
        void Edit(Action update){
            var before=settings.Copy();
            update();
            if(!before.SameValues(settings)){
                before.Photo=null; // history never retains a removed or replaced image
                if(history.Count>=40){
                    var recent=history.Take(39).Reverse().ToArray();
                    history.Clear();foreach(var entry in recent)history.Push(entry);
                }
                history.Push(before);
                Commit("");
            }
        }
        void Undo(){
            if(history.Count==0)return;
            settings.Apply(history.Pop(),true);
            Commit("Change undone.");
        }
        void Commit(string message){
            RefreshStyles();
            Report(message);
            changed();
        }
        internal void Report(string message){
            status.Text=message.Length>0?message:"Changes save automatically.";
        }
        internal void RefreshStyles(){
            refreshing=true;
            try{
                var key=settings.CustomAccent+settings.CustomLight;
                if(patternKey!=key){
                    patternKey=key;
                    patterns=StyleSet.Artworks.ToDictionary(a=>a,a=>StyleSet.Custom(settings.CustomAccent,settings.CustomLight,a));
                }
                styles[styles.Length-1]=patterns[settings.Artwork];
                palette=styles.First(t=>t.Name==settings.Theme);
                Background=StyleSet.Paint(palette.Surface);
                foreach(var render in redraw)render();
                foreach(var option in options)option.Sync();
                foreach(var name in new[]{"Theme","Swatch"}){
                    var group=options.Where(o=>o.GroupName==name);
                    if(!group.Any(o=>o.IsTabStop))group.First().IsTabStop=true;
                }
                undo.IsEnabled=history.Count>0;
                preview.Refresh(settings,palette);
                Step(0);Chrome();
            } finally {refreshing=false;}
        }
        void Chrome(){
            IntPtr hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd==IntPtr.Zero)return;
            int dark=palette.Paper?0:1,surface=WinColor(palette.Surface),ink=WinColor(palette.Ink);
            DwmSetWindowAttribute(hwnd,20,ref dark,4);
            DwmSetWindowAttribute(hwnd,35,ref surface,4);
            DwmSetWindowAttribute(hwnd,36,ref ink,4);
        }
        void Export(){
            var dialog=new Microsoft.Win32.SaveFileDialog{Title="Export Prism Alt+Tab profile",
                FileName=settings.Theme+" - "+settings.Layout+".json",Filter="Prism Alt+Tab profile (*.json)|*.json",DefaultExt=".json"};
            if(dialog.ShowDialog(this)!=true)return;
            try{File.WriteAllText(dialog.FileName,settings.Profile());Report("Profile exported.");}
            catch(Exception){Report("Could not write that file. Choose another location.");}
        }
        void Import(){
            var dialog=new Microsoft.Win32.OpenFileDialog{Title="Import Prism Alt+Tab profile",
                Filter="Prism Alt+Tab profile (*.json)|*.json",Multiselect=false};
            if(dialog.ShowDialog(this)!=true)return;
            Preferences p;
            try{p=Preferences.LoadFile(dialog.FileName,true);}
            catch(Exception){Report("Could not read a valid Prism Alt+Tab profile.");return;}
            if(p.Profile()==settings.Profile()){Report("This profile already matches your settings.");return;}
            Edit(()=>settings.Apply(p));
            OpenSection(settings.Theme=="Custom"?"Custom":"Themes");
        }
    }
}
