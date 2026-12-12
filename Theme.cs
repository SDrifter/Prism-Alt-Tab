using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace Prism {
    internal sealed partial class StyleSet {
        internal static readonly string AccentPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @".glzr\komorebi-trial\widgets\sakura-dock\native\wallpaper-accent.json");

        [DllImport("dwmapi.dll")]
        static extern int DwmGetColorizationColor(out uint color,out bool opaque);

        internal static string ReadAccent() {
            // The wallpaper picker is optional. A standalone copy follows Windows.
            try {
                var file=new FileInfo(AccentPath);
                if(file.Exists && file.Length<=1024) {
                    string value=File.ReadAllText(AccentPath).Trim(' ','\t','\r','\n','"');
                    if(Preferences.ValidColor(value))return value;
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            uint color;
            bool opaque;
            if(DwmGetColorizationColor(out color,out opaque)==0)
                return "#"+(color&0xFFFFFF).ToString("X6");
            return "#FF5867";
        }

        internal static readonly string[] Artworks={
            "Waves","Orbit","Dusk","Peaks","Aurora","Fold","Mist","Contour","Horizon"
        };

        internal static StyleSet Custom(string hex,bool light,string artwork) {
            Color c=Hex(Preferences.ValidColor(hex)?hex:"#FF5867");
            Color surface=Mix(Hex(light?"#FCFBF9":"#111215"),c,light?.035:.05);
            Color deep=Mix(Hex(light?"#E1E3EA":"#181A25"),c,light?.19:.27);
            Color glow=Mix(c,Hex("#FFFCF2"),light?.83:.60);
            return new StyleSet("Custom",surface,deep,c,glow,artwork,light);
        }

        internal static StyleSet[] Styles(string wallpaper) {
            return Styles(wallpaper,new Preferences());
        }

        internal static StyleSet[] Styles(string wallpaper,Preferences preferences) {
            Color c=Hex(Preferences.ValidColor(wallpaper)?wallpaper:"#FF5867");
            return new[] {
                new StyleSet("Wallpaper",Mix(Hex("#101115"),c,.045),Mix(Hex("#1A1B22"),c,.16),c,Mix(c,Hex("#FFF5EF"),.57),"Waves",false),
                Make("Crimson",    "#170F14","#3F101E","#FF5867","#FFB07F","Orbit"),
                Make("Sakura",     "#FBF4F6","#F0C5D4","#CF497A","#FFF6DE","Dusk",true),
                Make("Fjord",      "#0E1D29","#113952","#74D2F5","#B1F4DA","Peaks"),
                Make("Orchid",     "#19162A","#3B246A","#B79BFF","#FFAEE9","Aurora"),
                Make("Graphite",   "#161719","#282B30","#DEE1E7","#FAFDFF","Fold"),
                Make("Citrus",     "#172012","#344622","#CEEB61","#FFF5B7","Contour"),
                Make("Glacier",    "#F4F8FC","#B6D6F4","#3464B7","#AEF8FA","Mist",true),
                Make("Ember",      "#211813","#583020","#FF9852","#FFDF8A","Horizon"),
                Make("Lagoon",     "#101F21","#104248","#42DCC7","#BEF2EC","Waves"),
                Make("Porcelain",  "#F9F7F1","#E5DCCE","#945534","#FFF2DC","Orbit",true),
                Make("Ultraviolet","#131429","#1F2F7E","#718AFF","#ED76FF","Aurora"),
                Make("Obsidian",   "#0D0E11","#24232E","#B9BBCE","#F0EBFF","Contour"),
                Make("Solstice",   "#FFF7EE","#FAB893","#B63624","#FFFCD6","Horizon",true),
                Make("Matcha",     "#F6F7EB","#C6CF9D","#446025","#FFEDB4","Peaks",true),
                Make("Cobalt",     "#10152B","#0C2290","#5EAFFF","#CAF8FF","Fold"),
                Make("Lilac",      "#FAF6FF","#DAC4FC","#7342A1","#FFE8C5","Mist",true),
                Make("Copper",     "#211917","#663C2C","#FFAF7E","#FFE1B6","Contour"),
                Make("Monsoon",    "#141F26","#374B58","#9DC7CC","#FFEBC4","Peaks"),
                Make("Flamingo",   "#FFF4F0","#EEAFC6","#AE1E62","#FFCD77","Fold",true),
                Make("Pearl",      "#F6FAF7","#B9D6D6","#246863","#FFF7E3","Waves",true),
                Make("Evergreen",  "#0F201C","#0B4938","#6DE4A3","#D6FF76","Aurora"),
                Make("Nocturne",   "#141528","#2B2453","#9A9EF9","#FFB8A0","Dusk"),
                Make("Butter",     "#FFFBEF","#F8D487","#935109","#FEFFCC","Orbit",true),
                Custom(preferences.CustomAccent,preferences.CustomLight,preferences.Artwork)
            };
        }

        static StyleSet Make(string name,string surface,string deep,string accent,string light,string artwork,bool paper=false) {
            return new StyleSet(name,Hex(surface),Hex(deep),Hex(accent),Hex(light),artwork,paper);
        }

        public readonly string Name;
        public readonly Color Surface,Deep,Accent,Glow,Ink,Muted,Selection,Rule;
        public readonly int Pattern;
        public readonly bool Paper;
        // Low-contrast colors need extra tonal range to keep the artwork visible.
        readonly Color pigment;

        StyleSet(string name,Color surface,Color deep,Color accent,Color glow,string artwork,bool paper) {
            Name=name;Surface=surface;Deep=deep;Glow=glow;Paper=paper;
            Pattern=Math.Max(0,Array.IndexOf(Artworks,artwork));
            Ink=paper?Hex("#171821"):Hex("#FBFAFC");
            pigment=accent;
            for(int i=0;i<12 && Contrast(surface,pigment)<1.85;i++)pigment=Mix(pigment,Ink,.08);
            Selection=Mix(surface,pigment,paper?.145:.18);
            Accent=Readable(accent,3.15);
            Muted=Readable(Mix(surface,Ink,.66),4.55);
            Rule=Mix(surface,Ink,.13);
        }

        internal static Color Hex(string h){return (Color)ColorConverter.ConvertFromString(h);}
        internal static Color Mix(Color a,Color b,double f){
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*f+.5),(byte)(a.G+(b.G-a.G)*f+.5),(byte)(a.B+(b.B-a.B)*f+.5));
        }
        static double Linear(byte channel) {
            double v=channel/255.0;
            return v<=.04045 ? v/12.92 : Math.Pow((v+.055)/1.055,2.4);
        }
        static double Lum(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
        internal static double Contrast(Color a, Color b) {
            double x=Lum(a)+.05,y=Lum(b)+.05;return Math.Max(x,y)/Math.Min(x,y);
        }
        Color Readable(Color color,double target) {
            for(int i=0;i<20;i++) {
                if(Contrast(color,Selection)>=target && Contrast(color,Surface)>=target)return color;
                color=Mix(color,Ink,.09);
            }
            return Ink;
        }
        public static SolidColorBrush Paint(Color c) {var b=new SolidColorBrush(c);b.Freeze();return b;}
        public static SolidColorBrush Fade(Color c,double f){c.A=(byte)(255*f+.5);return Paint(c);}
        public static LinearGradientBrush Ramp(Color a,Color b,double angle){var g=new LinearGradientBrush(a,b,angle);g.Freeze();return g;}
    }
}
