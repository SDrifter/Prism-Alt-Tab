using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace Prism {
    // Only appearance and placement travel with a profile. The switcher's enabled
    // state always belongs to the local user.
    internal sealed class Preferences {
        public string Theme="Wallpaper";
        public string Layout="Studio";
        public string Motion="Smooth";
        public bool PointerScreen=true;
        public bool Enabled=true;
        public string Highlight="Fill";
        public string Corners="Round";
        public string Material="Glass";
        public string Backdrop="Artwork";
        public string Delay="Auto";
        public string Position="Center";
        public int Scale=100;
        public bool ShowTitles=true;
        public bool Preview=true;
        public string CustomAccent="#EC6178";
        public bool CustomLight=false;
        public string Artwork="Peaks";
        // The image is decoded once, never on an Alt+Tab gesture. Only these
        // presentation choices go into the local settings file.
        public bool PhotoEnabled=false;
        public string PhotoFit="Fill";
        public string PhotoStrength="Balanced";
        public int PhotoX=50,PhotoY=50;
        internal BitmapSource Photo;
        internal bool LoadingPhoto;
        internal bool UsingPhoto {get{return PhotoEnabled && Photo!=null;}}
        internal static readonly string[] PhotoFits={"Fill","Fit","Tile"};
        internal static readonly string[] PhotoStrengths={"Subtle","Balanced","Bold"};

        internal static readonly string[] Layouts={"Studio","Compact","Grid","Strip","Focus"};
        internal static readonly string[] Motions={"Smooth","Snappy","Off"};
        internal static readonly string[] Highlights={"Fill","Outline","Bar"};
        internal static readonly string[] Shapes={"Round","Soft","Square"};
        internal static readonly string[] Materials={"Glass","Solid"};
        internal static readonly string[] Backdrops={"Artwork","Tint","Plain"};
        internal static readonly string[] Delays={"32 ms","Auto","120 ms"};
        internal static readonly string[] Positions={"Top","Center","Bottom"};
        internal static readonly int[] Scales={80,90,100,110,125};
        static readonly FieldInfo[] fields=typeof(Preferences).GetFields(BindingFlags.Instance|BindingFlags.Public);
        internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismAltTab");
        static string FileName {get{return Path.Combine(Folder,"settings.json");}}
        internal const int MaxProfileSize=16384;
        const string Format="PrismAltTab/1";
        internal Preferences Copy(){return (Preferences)MemberwiseClone();}
        internal int HoldMilliseconds {
            get {return Delay=="120 ms"?120:Delay=="32 ms" || Motion=="Snappy"?32:55;}
        }
        static bool Local(FieldInfo f){return f.Name=="Enabled" || f.Name.StartsWith("Photo",StringComparison.Ordinal);}
        internal bool SameValues(Preferences other){
            return fields.All(f=>Object.Equals(f.GetValue(this),f.GetValue(other)));
        }
        internal void Apply(Preferences other,bool includePhotoOptions=false){
            foreach(var field in fields)
                if(!Local(field) || (includePhotoOptions && field.Name!="Enabled"))field.SetValue(this,field.GetValue(other));
        }
        internal double Duration {
            get {return !System.Windows.SystemParameters.ClientAreaAnimation || Motion=="Off" ||
                System.Windows.SystemParameters.HighContrast?0:Motion=="Snappy"?68:116;}
        }
        internal static bool ValidColor(string color) {
            return color!=null && color.Length==7 && color[0]=='#' && color.Skip(1).All(Uri.IsHexDigit);
        }
        static JavaScriptSerializer Json() {
            return new JavaScriptSerializer {MaxJsonLength=MaxProfileSize,RecursionLimit=4};
        }
        internal string Profile(){
            var values=new Dictionary<string,object>{{"Format",Format}};
            foreach(var field in fields)if(!Local(field))values[field.Name]=field.GetValue(this);
            return Json().Serialize(values);
        }
        internal static Preferences Parse(string text,bool shared) {
            if(String.IsNullOrWhiteSpace(text) || text.Length>MaxProfileSize)throw new InvalidDataException();
            var data=Json().DeserializeObject(text) as Dictionary<string,object>;
            if(data==null)throw new InvalidDataException();
            object format;
            if(shared && (!data.TryGetValue("Format",out format) || !(format is string) ||
                 ((string)format!=Format && (string)format!="CrimsonSwitch/1") || !data.ContainsKey("Theme")))throw new InvalidDataException();
            var p=new Preferences();
            foreach(var entry in data) {
                if(shared && entry.Key=="Format")continue;
                var f=fields.FirstOrDefault(v=>v.Name==entry.Key);
                if(f==null || (shared && Local(f)) || entry.Value==null || f.FieldType!=entry.Value.GetType())
                    throw new InvalidDataException();
                f.SetValue(p,entry.Value);
            }
            if(!Layouts.Contains(p.Layout) || !Motions.Contains(p.Motion) || !Highlights.Contains(p.Highlight) ||
               !Shapes.Contains(p.Corners) || !Materials.Contains(p.Material) || !Positions.Contains(p.Position) ||
               !Scales.Contains(p.Scale) || !Backdrops.Contains(p.Backdrop) || !Delays.Contains(p.Delay) ||
               !PhotoFits.Contains(p.PhotoFit) || !PhotoStrengths.Contains(p.PhotoStrength) ||
               p.PhotoX<0 || p.PhotoX>100 || p.PhotoY<0 || p.PhotoY>100 ||
               !ValidColor(p.CustomAccent) || !StyleSet.Artworks.Contains(p.Artwork) ||
               !StyleSet.Styles("#FF5867",p).Any(t=>t.Name==p.Theme))throw new InvalidDataException();
            p.CustomAccent=p.CustomAccent.ToUpperInvariant();
            return p;
        }
        internal static Preferences LoadFile(string path,bool shared){
            using(var stream=File.OpenRead(path)){
                if(stream.Length>MaxProfileSize)throw new InvalidDataException();
                using(var reader=new StreamReader(stream))return Parse(reader.ReadToEnd(),shared);
            }
        }
        public static Preferences Read() {
            foreach(string path in new[]{FileName,FileName+".bak"}){
                try {return LoadFile(path,false);} catch(Exception) {}
            }
            return new Preferences();
        }
        public void Save() {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FileName+".new",Json().Serialize(this));
            if(File.Exists(FileName))File.Replace(FileName+".new",FileName,FileName+".bak");
            else File.Move(FileName+".new",FileName);
        }
    }
}
