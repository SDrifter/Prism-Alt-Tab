using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Prism {
    // All disk access and decoding can run on a worker thread. Only the detached
    // frozen pixels cross to WPF. No source path is kept in the UI or on disk.
    internal static class PhotoStore {
        const int Edge=2048;
        const long MaxBytes=64L*1024*1024;
        const string Marker="/tEXt/{str=Software}";
        const string Owner="Prism Alt+Tab background v1";

        static FileStream Open(string path){
            var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length>0 && file.Length<=MaxBytes)return file;
            file.Dispose();
            throw new InvalidDataException("Select an image up to 64 MiB.");
        }

        static int Orientation(BitmapFrame frame){
            try{
                var metadata=frame.Metadata as BitmapMetadata;
                if(metadata==null)return 1;
                foreach(var key in new[]{"/app1/ifd/{ushort=274}","/ifd/{ushort=274}","/eXIf/ifd/{ushort=274}"}){
                    object value=metadata.GetQuery(key);
                    if(value is ushort)return (ushort)value;
                }
            }catch(Exception){ /* Optional EXIF may be absent or unsupported. */ }
            return 1;
        }

        static BitmapSource Pixels(BitmapSource source,int orientation){
            if(source.PixelWidth<1 || source.PixelHeight<1 || source.PixelWidth>Edge || source.PixelHeight>Edge)
                throw new InvalidDataException("Photo exceeds the cache dimensions.");
            Matrix m;
            switch(orientation){
                case 2:m=new Matrix(-1,0,0,1,0,0);break;
                case 3:m=new Matrix(-1,0,0,-1,0,0);break;
                case 4:m=new Matrix(1,0,0,-1,0,0);break;
                case 5:m=new Matrix(0,1,1,0,0,0);break;
                case 6:m=new Matrix(0,1,-1,0,0,0);break;
                case 7:m=new Matrix(0,-1,-1,0,0,0);break;
                case 8:m=new Matrix(0,-1,1,0,0,0);break;
                default:m=Matrix.Identity;break;
            }
            if(!m.IsIdentity)source=new TransformedBitmap(source,new MatrixTransform(m));
            if(source.Format!=PixelFormats.Bgra32)
                source=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int width=source.PixelWidth,height=source.PixelHeight;
            int stride=width*4;
            var pixels=new byte[height*stride];
            source.CopyPixels(pixels,stride,0);
            var result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,stride);
            result.Freeze();
            return result;
        }

        internal static BitmapSource Decode(string selectedPath){
            using(var input=Open(selectedPath)){
                var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder || decoder is BmpBitmapDecoder ||
                     decoder is GifBitmapDecoder || decoder is TiffBitmapDecoder))
                    throw new InvalidDataException("Choose a JPEG, PNG, BMP, GIF or TIFF.");
                BitmapFrame first=decoder.Frames[0];
                int width=first.PixelWidth,height=first.PixelHeight;
                if(width<1 || height<1 || width>32768 || height>32768 || (long)width*height>64000000)
                    throw new InvalidDataException("Select a photo no larger than 64 megapixels or 32,768 pixels on either side.");
                int orientation=Orientation(first);
                if(width<=Edge && height<=Edge)return Pixels(first,orientation);

                // Ask WIC to scale before copying pixels into managed memory.
                double ratio=Edge/(double)Math.Max(width,height);
                input.Position=0;
                var scaled=new BitmapImage();
                scaled.BeginInit();
                scaled.CacheOption=BitmapCacheOption.OnLoad;
                scaled.StreamSource=input;
                scaled.DecodePixelWidth=Math.Max(1,(int)Math.Round(width*ratio));
                scaled.DecodePixelHeight=Math.Max(1,(int)Math.Round(height*ratio));
                scaled.EndInit();
                return Pixels(scaled,orientation);
            }
        }

        static string PathFor(string folder){
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("The background folder is redirected.");
            return Path.Combine(folder,"background.png");
        }
        static bool Exists(string path){
            FileAttributes attributes;
            try{attributes=File.GetAttributes(path);}
            catch(FileNotFoundException){return false;}
            if((attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new IOException("The background location is reserved for a regular file.");
            return true;
        }
        static BitmapSource ReadCache(string path,bool decode){
            using(var file=Open(path)){
                var frame=new PngBitmapDecoder(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                var metadata=frame.Metadata as BitmapMetadata;
                string creator=metadata==null?null:metadata.GetQuery(Marker) as string;
                if(creator!=Owner && creator!="Crimson Switch background v1")
                    throw new InvalidDataException("The existing file is not a Prism Alt+Tab background.");
                return decode?Pixels(frame,1):null;
            }
        }
        internal static BitmapSource Load(string folder){
            try{
                string path=PathFor(folder);
                if(Exists(path))return ReadCache(path,true);
            }catch(Exception){ /* Missing or damaged local cache falls back to the theme. */ }
            return null;
        }
        internal static void Save(BitmapSource image,string folder){
            if(image==null || image.PixelWidth>Edge || image.PixelHeight>Edge)
                throw new InvalidDataException("Expected a decoded photo.");
            Directory.CreateDirectory(folder);
            string path=PathFor(folder);
            var tag=new BitmapMetadata("png");
            tag.SetQuery(Marker,Owner);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image,null,tag,null));
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            bool created=false;
            try{
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    encoder.Save(output);
                }
                if(Exists(path)){
                    ReadCache(path,false);
                    File.Replace(temporary,path,null);
                }else File.Move(temporary,path);
                created=false;
            }finally{
                if(created)File.Delete(temporary);
            }
        }
        internal static void Remove(string folder){
            if(!Directory.Exists(folder))return;
            string path=PathFor(folder);
            if(!Exists(path))return;
            ReadCache(path,false);
            File.Delete(path);
        }
    }
}
