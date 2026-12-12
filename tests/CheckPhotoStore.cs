using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prism;

// Produces fixtures and a cache in a fresh temporary directory only.
internal static class CheckPhotoStore {
    static void Check(bool value,string name){
        if(!value)throw new InvalidOperationException(name);
    }
    static void Refuses(Action action,string name){
        try{action();}catch(Exception){return;}
        throw new InvalidOperationException("Accepted "+name);
    }
    static BitmapSource Source(int width,int height){
        var pixels=new byte[width*height*4];
        for(int i=0;i<width*height;i++){
            pixels[4*i]=(byte)(i%width<width/2?30:225);
            pixels[4*i+1]=(byte)(i/width<height/2?32:226);
            pixels[4*i+2]=121;
            pixels[4*i+3]=255;
        }
        var source=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
        source.Freeze();
        return source;
    }
    static void Write(string file,BitmapSource source,BitmapEncoder encoder,int orientation=0){
        BitmapMetadata metadata=null;
        if(orientation!=0){
            bool tiff=encoder is TiffBitmapEncoder;
            metadata=new BitmapMetadata(tiff?"tiff":"jpg");
            metadata.SetQuery((tiff?"":"/app1")+"/ifd/{ushort=274}",(ushort)orientation);
            metadata.Title="Test-only caption";
        }
        encoder.Frames.Add(BitmapFrame.Create(source,null,metadata,null));
        if(encoder is GifBitmapEncoder)encoder.Frames.Add(BitmapFrame.Create(Source(10,10)));
        using(var output=File.Create(file))encoder.Save(output);
    }
    static byte[] Pixels(BitmapSource image){
        byte[] result=new byte[image.PixelWidth*image.PixelHeight*4];
        image.CopyPixels(result,image.PixelWidth*4,0);
        return result;
    }
    [STAThread] static void Main(){
        string folder=Path.Combine(Path.GetTempPath(),"PrismPhoto-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string input=Path.Combine(folder,"fixture"),cache=Path.Combine(folder,"background.png");
        try{
            Check(PhotoStore.Load(folder)==null,"empty cache");
            foreach(var encoder in new BitmapEncoder[]{new BmpBitmapEncoder(),new PngBitmapEncoder(),new GifBitmapEncoder(),
                new TiffBitmapEncoder(),new JpegBitmapEncoder()}){
                Write(input,Source(72,38),encoder);
                var photo=Task.Run(()=>PhotoStore.Decode(input)).GetAwaiter().GetResult();
                File.Delete(input);
                Check(photo.PixelWidth==72 && photo.PixelHeight==38 && photo.IsFrozen,"format "+encoder);
                Task.Run(()=>PhotoStore.Save(photo,folder)).GetAwaiter().GetResult();
                var back=Task.Run(()=>PhotoStore.Load(folder)).GetAwaiter().GetResult();
                Check(back!=null && back.IsFrozen && Pixels(photo).SequenceEqual(Pixels(back)),"cached pixels "+encoder);
            }
            foreach(bool tiff in new[]{false,true}){
                for(int i=1;i<=8;i++){
                    Write(input,Source(92,44),tiff?(BitmapEncoder)new TiffBitmapEncoder():new JpegBitmapEncoder(),i);
                    var photo=PhotoStore.Decode(input);
                    Check(photo.PixelWidth==(i<5?92:44) && photo.PixelHeight==(i<5?44:92),"EXIF dimensions "+tiff+"/"+i);
                    var bytes=Pixels(photo);
                    bool right=i==2||i==3||i==7||i==8,bottom=i==3||i==4||i==6||i==7;
                    Check((bytes[0]>128)==right && (bytes[1]>128)==bottom,"EXIF origin "+tiff+"/"+i);
                    PhotoStore.Save(photo,folder);
                    Check(!System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(cache)).Contains("Test-only caption"),"source metadata");
                }
            }
            byte[] translucent={32,64,128,128,8,16,32,255};
            Write(input,BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,translucent,8),new PngBitmapEncoder());
            PhotoStore.Save(PhotoStore.Decode(input),folder);
            Check(Pixels(PhotoStore.Load(folder)).SequenceEqual(translucent),"PNG transparency");
            Write(input,Source(4096,128),new JpegBitmapEncoder(),6);
            var rotated=PhotoStore.Decode(input);
            Check(rotated.PixelWidth==64 && rotated.PixelHeight==2048,"oriented downsample");
            Write(input,Source(128,4096),new PngBitmapEncoder());
            Check(PhotoStore.Decode(input).PixelHeight==2048,"portrait downsample");
            Write(input,Source(32769,2),new PngBitmapEncoder());
            Refuses(()=>PhotoStore.Decode(input),"oversized edge");
            File.WriteAllText(input,"Not an image");
            Refuses(()=>PhotoStore.Decode(input),"corrupt image");
            using(var file=File.Create(input))file.SetLength(64L*1024*1024+1);
            Refuses(()=>PhotoStore.Decode(input),"oversized file");
            File.WriteAllText(input,"original");
            Check(PhotoStore.Load(folder)!=null,"old image retained");
            PhotoStore.Remove(folder);PhotoStore.Remove(folder);
            Check(!File.Exists(cache) && File.Exists(input),"only cache removed");
            Write(cache,Source(82,48),new PngBitmapEncoder());
            var before=File.ReadAllBytes(cache);
            Check(PhotoStore.Load(folder)==null,"unknown image ignored");
            Refuses(()=>PhotoStore.Remove(folder),"unrelated deletion");
            Refuses(()=>PhotoStore.Save(rotated,folder),"unrelated overwrite");
            Check(File.ReadAllBytes(cache).SequenceEqual(before),"unknown file unmodified");
            File.WriteAllText(cache,"damaged");
            Check(PhotoStore.Load(folder)==null,"cache fallback");
            Check(Directory.GetFiles(folder).Length==2,"no staging files retained");
            Console.WriteLine("Photo formats, EXIF rotation, downsampling, private cache, replacement and removal passed.");
        }finally{
            File.Delete(input);File.Delete(cache);
            Directory.Delete(folder);
        }
    }
}
