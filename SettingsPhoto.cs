using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Prism {
    internal sealed partial class SettingsPanel {
        readonly string photoFolder;
        bool changingPhoto,closeAfterPhoto;

        void PhotoPane(Panel page){
            var title=new Grid{Height=38,Margin=new Thickness(0,0,0,13)};
            title.Children.Add(Label("Photo background",21,true));
            var actions=Horizontal();
            actions.HorizontalAlignment=HorizontalAlignment.Right;
            var remove=new CommandButton(this,"Remove",82,async delegate{await ChangePhoto(null);});
            remove.ToolTip="Remove the saved copy and keep the original file";
            var pick=new CommandButton(this,"Choose photo",122,BrowsePhoto){Margin=new Thickness(8,0,0,0)};
            actions.Children.Add(remove);actions.Children.Add(pick);
            title.Children.Add(actions);page.Children.Add(title);
            var frame=new PhotoTarget(this){Height=182};
            page.Children.Add(frame);
            var line=new Grid{Height=52};
            var help=Label("",13,false,true);
            var center=new CommandButton(this,"Recenter",92,()=>PlaceSubject(50,50)){HorizontalAlignment=HorizontalAlignment.Right};
            line.Children.Add(help);line.Children.Add(center);page.Children.Add(line);
            var settingsArea=new StackPanel();page.Children.Add(settingsArea);
            var enable=new StackPanel();settingsArea.Children.Add(enable);
            AddRow(enable,"Background",new[]{"Theme","Photo"},()=>settings.PhotoEnabled?"Photo":"Theme",
                s=>settings.PhotoEnabled=s=="Photo","Keep the photo for later.");
            AddRow(settingsArea,"Framing",Preferences.PhotoFits,()=>settings.PhotoFit,s=>settings.PhotoFit=s,
                "How the photo fits.");
            AddRow(settingsArea,"Visibility",Preferences.PhotoStrengths,()=>settings.PhotoStrength,s=>settings.PhotoStrength=s,
                "Photo behind the controls.");
            var note=Label("A resized copy stays on this PC. Shared profiles never include your photo or its location.",12.5,false,true);
            note.Margin=new Thickness(0,12,0,0);page.Children.Add(note);
            redraw.Add(delegate{
                bool loaded=settings.Photo!=null, fill=loaded && settings.PhotoFit=="Fill";
                bool busy=changingPhoto || settings.LoadingPhoto;
                enable.Visibility=remove.Visibility=loaded?Visibility.Visible:Visibility.Collapsed;
                center.Visibility=fill?Visibility.Visible:Visibility.Collapsed;
                center.IsEnabled=settings.PhotoX!=50 || settings.PhotoY!=50;
                settingsArea.IsEnabled=actions.IsEnabled=frame.IsEnabled=!busy;
                help.Margin=new Thickness(0,0,fill?106:0,0);
                help.Text=busy?"Loading photo…":!loaded?"Choose a file or drop it in the frame above.":
                    fill?"Click the photo or use arrow keys to set the focal point.":
                    settings.PhotoFit=="Fit"?"Fit shows the whole photo without cropping.":"Tile repeats the image across the switcher.";
                frame.Refresh();
            });
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args){
                if(changingPhoto){closeAfterPhoto=true;args.Cancel=true;}
            };
        }

        internal void RefreshPhoto(){
            RefreshStyles();
            if(settings.PhotoEnabled && settings.Photo==null)Report("Photo unavailable. Choose another photo to replace it.");
        }
        void PlaceSubject(int x,int y){
            Edit(delegate{
                settings.PhotoX=Math.Max(0,Math.Min(100,x));
                settings.PhotoY=Math.Max(0,Math.Min(100,y));
            });
        }
        async void BrowsePhoto(){
            if(changingPhoto || settings.LoadingPhoto)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{
                Title="Choose a switcher background",CheckFileExists=true,Multiselect=false,
                Filter="Photos|*.jpg;*.jpeg;*.jpe;*.png;*.bmp;*.gif;*.tif;*.tiff"
            };
            if(dialog.ShowDialog(this)==true)await ChangePhoto(dialog.FileName);
        }

        // Decode, strip source metadata and atomically write a single app-owned
        // copy. A failed replacement leaves both the current frame and file alone.
        internal async Task<bool> ChangePhoto(string source){
            if(changingPhoto || settings.LoadingPhoto)return false;
            changingPhoto=true;
            RefreshStyles();
            bool saved=false;
            try {
                BitmapSource next=await Task.Run(delegate{
                    if(source==null){PhotoStore.Remove(photoFolder);return (BitmapSource)null;}
                    var loaded=PhotoStore.Decode(source);
                    PhotoStore.Save(loaded,photoFolder);
                    return loaded;
                });
                settings.Photo=next;settings.PhotoEnabled=next!=null;
                settings.PhotoX=settings.PhotoY=50;
                // Undo can change presentation, never resurrect or exchange files.
                foreach(var old in history){
                    old.PhotoEnabled=settings.PhotoEnabled;
                    old.PhotoX=old.PhotoY=50;
                }
                saved=true;
            } catch(InvalidDataException ex) {
                Report(ex.Message);
            } catch(Exception) {
                Report(source==null?"Could not remove the local copy.":"Could not load this photo. Check the file and try again.");
            } finally {
                changingPhoto=false;
                if(saved)Commit(source==null?"Local copy removed. Your original is unchanged.":"Photo applied.");
                else RefreshStyles();
                if(closeAfterPhoto)Close();
            }
            return saved;
        }

        sealed class PhotoTarget : FrameworkElement {
            readonly SettingsPanel owner;
            Rect imageArea=Rect.Empty;
            bool hovering;
            internal PhotoTarget(SettingsPanel window){
                owner=window;AllowDrop=true;
                RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
                MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                    Focus();
                    var p=owner.settings;
                    if(p.Photo==null){owner.BrowsePhoto();return;}
                    Point point=e.GetPosition(this);
                    if(p.PhotoFit=="Fill" && imageArea.Contains(point)){
                        owner.PlaceSubject((int)Math.Round(100*(point.X-imageArea.Left)/imageArea.Width),
                            (int)Math.Round(100*(point.Y-imageArea.Top)/imageArea.Height));
                    }
                };
                KeyDown+=delegate(object sender,KeyEventArgs e){
                    var p=owner.settings;
                    if(e.Key==Key.Enter || e.Key==Key.Space){owner.BrowsePhoto();e.Handled=true;return;}
                    if(p.Photo==null || p.PhotoFit!="Fill")return;
                    int step=Keyboard.Modifiers==ModifierKeys.Shift?1:5;
                    switch(e.Key){
                        case Key.Left:owner.PlaceSubject(p.PhotoX-step,p.PhotoY);break;
                        case Key.Right:owner.PlaceSubject(p.PhotoX+step,p.PhotoY);break;
                        case Key.Up:owner.PlaceSubject(p.PhotoX,p.PhotoY-step);break;
                        case Key.Down:owner.PlaceSubject(p.PhotoX,p.PhotoY+step);break;
                        case Key.Home:owner.PlaceSubject(50,50);break;
                        default:return;
                    }
                    e.Handled=true;
                };
                IsKeyboardFocusedChanged+=delegate{InvalidateVisual();};
                DragOver+=delegate(object sender,DragEventArgs e){
                    var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                    hovering=paths!=null && paths.Length==1 && (e.AllowedEffects & DragDropEffects.Copy)!=0;
                    e.Effects=hovering?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;InvalidateVisual();
                };
                DragLeave+=delegate{hovering=false;InvalidateVisual();};
                Drop+=async delegate(object sender,DragEventArgs e){
                    hovering=false;InvalidateVisual();
                    var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                    e.Handled=true;e.Effects=DragDropEffects.None;
                    if(paths==null || paths.Length!=1 || (e.AllowedEffects & DragDropEffects.Copy)==0)return;
                    e.Effects=DragDropEffects.Copy;
                    await owner.ChangePhoto(paths[0]);
                };
            }
            internal void Refresh(){
                var p=owner.settings;
                bool focus=p.Photo!=null && p.PhotoFit=="Fill";
                Cursor=p.Photo==null?Cursors.Hand:focus?Cursors.Cross:Cursors.Arrow;
                Focusable=p.Photo==null || focus;
                AutomationProperties.SetName(this,focus?"Photo focal point. "+p.PhotoX+" percent across, "+p.PhotoY+
                    " percent down. Use arrows to move, Home to recenter.":"Photo drop area");
                InvalidateVisual();
            }
            protected override void OnRender(DrawingContext d){
                double w=ActualWidth,h=ActualHeight;
                if(w<24 || h<24)return;
                var p=owner.settings;var s=owner.palette;
                var full=new Rect(0,0,w,h);
                d.PushClip(new RectangleGeometry(full,11,11));
                d.DrawRectangle(StyleSet.Paint(StyleSet.Mix(s.Surface,s.Ink,.045)),null,full);
                if(p.Photo==null){
                    imageArea=Rect.Empty;
                    Draw.Symbol(d,"\uEB9F",w*.5,h*.5-29,32,s.Accent);
                    Draw.Text(d,"Drop a photo here",10,h*.5+11,16,s.Ink,w-20,true,TextAlignment.Center);
                    Draw.Text(d,"JPEG, PNG, BMP, GIF or TIFF   ·   Up to 64 MiB",10,h*.5+37,13,s.Muted,w-20,false,TextAlignment.Center);
                } else {
                    imageArea=PhotoFrame.Place(full,p.Photo.PixelWidth,p.Photo.PixelHeight,false,50,50);
                    d.PushOpacity(.12);
                    d.DrawImage(p.Photo,PhotoFrame.Place(full,p.Photo.PixelWidth,p.Photo.PixelHeight,true,50,50));
                    d.Pop();
                    d.DrawRectangle(StyleSet.Paint(s.Surface),null,imageArea);
                    d.DrawImage(p.Photo,imageArea);
                    if(p.PhotoFit=="Fill"){
                        var target=new Point(imageArea.X+imageArea.Width*p.PhotoX/100,imageArea.Y+imageArea.Height*p.PhotoY/100);
                        d.DrawEllipse(StyleSet.Fade(Colors.Black,.22),new Pen(StyleSet.Fade(Colors.Black,.55),4),target,9,9);
                        d.DrawEllipse(null,new Pen(Brushes.White,2),target,9,9);
                        d.DrawEllipse(Brushes.White,null,target,2.25,2.25);
                    }
                }
                if(hovering)d.DrawRectangle(StyleSet.Fade(s.Accent,.20),null,full);
                d.Pop();
                bool highlight=hovering || (owner.keyboard && IsKeyboardFocused);
                var outline=new Pen(StyleSet.Paint(highlight?s.Accent:s.Rule),highlight?2:1);
                if(!highlight && p.Photo==null)outline.DashStyle=new DashStyle(new[]{6.0,4.0},0);
                d.DrawRoundedRectangle(null,outline,new Rect(1,1,w-2,h-2),10,10);
            }
        }
    }
}
