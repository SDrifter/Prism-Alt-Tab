using System;
using System.Windows;

namespace Prism {
    // All coordinates are in DIPs. Compute the frame once per gesture so typing
    // never moves the switcher or changes where the live thumbnail belongs.
    internal sealed class DeckLayout {
        internal readonly string Name;
        internal readonly double Width, Height, HeaderWidth;
        internal readonly Rect Art, Preview, Viewport;
        internal readonly double CellWidth, CellHeight;
        internal readonly int Capacity, Columns=1;
        internal readonly bool Horizontal;
        internal bool List {get{return Name=="Studio" || Name=="Compact";}}

        internal DeckLayout(string name,int count,bool titles) {
            count=Math.Max(1,count);
            Name=name;
            Preview=Art=Rect.Empty;
            switch(name) {
                case "Grid":
                    Columns=Deck.GridColumns(count);
                    int rowCount=Math.Min(3,(count+Columns-1)/Columns);
                    Capacity=Columns*rowCount;
                    CellWidth=172; CellHeight=titles?124:104;
                    Width=HeaderWidth=Math.Max(Deck.Rail,Columns*CellWidth+24);
                    Height=Deck.Top+rowCount*CellHeight+16;
                    Viewport=new Rect((Width-Columns*CellWidth)/2,Deck.Top,CellWidth*Columns,rowCount*CellHeight);
                    break;
                case "Strip":
                    Horizontal=true;
                    Capacity=Math.Min(8,count);
                    CellWidth=82; CellHeight=80;
                    Width=HeaderWidth=Math.Max(Deck.Rail,Capacity*CellWidth+32);
                    Height=Deck.Top+CellHeight+(titles?64:46);
                    Viewport=new Rect((Width-Capacity*CellWidth)/2,Deck.Top+4,CellWidth*Capacity,CellHeight);
                    break;
                case "Focus":
                    Horizontal=true;
                    Capacity=Math.Min(10,count);
                    CellWidth=56; CellHeight=54;
                    Width=HeaderWidth=592; Height=492;
                    Art=new Rect(0,50,Width,366);
                    Preview=new Rect(24,66,Width-48,306);
                    Viewport=new Rect((Width-Capacity*CellWidth)/2,427,CellWidth*Capacity,CellHeight);
                    break;
                default:
                    Name=name=="Compact"?"Compact":"Studio";
                    bool compact=Name=="Compact";
                    Capacity=compact?Math.Min(Deck.Page,count):Deck.Page;
                    CellWidth=HeaderWidth=Deck.Rail; CellHeight=Deck.Row;
                    Width=compact?Deck.Rail:Deck.Wide;
                    Height=compact?Deck.Top+Capacity*CellHeight+14:Deck.Tall;
                    if(!compact) {
                        Art=new Rect(Deck.Rail,0,Width-Deck.Rail,Height);
                        Preview=Deck.BoundsPreview;
                    }
                    Viewport=new Rect(0,Deck.Top,CellWidth,CellHeight*Capacity);
                    break;
            }
        }

        // The grid scrolls by whole rows. Only the icon ribbons scroll sideways.
        internal int FirstVisible(int index,int count,int previous,bool reset) {
            if(index<0 || count<=Capacity)return 0;
            int row=index/Columns, start=previous/Columns;
            int visible=Capacity/Columns, total=(count+Columns-1)/Columns;
            if(reset)start=row-(visible-1)/2;
            else start=Math.Max(row-visible+1,Math.Min(start,row));
            return Math.Max(0,Math.Min(total-visible,start))*Columns;
        }
        internal Vector ScrollOffset(int first) {
            return Horizontal?new Vector(-first*CellWidth,0):new Vector(0,-(first/Columns)*CellHeight);
        }
        internal Point Cell(int index,int count) {
            if(Horizontal) {
                double left=(Width-Math.Min(Capacity,count)*CellWidth)/2;
                return new Point(left+index*CellWidth,Viewport.Y);
            }
            // Center short search results inside the original grid dimensions.
            double x=Viewport.X,y=Viewport.Y;
            if(!List && count<Capacity) {
                x+=(Columns-Math.Min(count,Columns))*CellWidth/2;
                y+=(Viewport.Height-((count+Columns-1)/Columns)*CellHeight)/2;
            }
            return new Point(x+(index%Columns)*CellWidth,y+(index/Columns)*CellHeight);
        }
        internal Rect Marker(int index,int count) {
            var pos=Cell(index,count);
            double x=List?10:3, y=List?2:3;
            return new Rect(pos.X+x,pos.Y+y,CellWidth-2*x-(List?1:0),CellHeight-2*y);
        }
        internal int Hit(Point point,int count,Vector offset) {
            if(!Viewport.Contains(point) || point.X>=Viewport.Right || point.Y>=Viewport.Bottom)return -1;
            var relative=point-offset-Cell(0,count);
            int column=(int)Math.Floor(relative.X/CellWidth);
            int row=(int)Math.Floor(relative.Y/CellHeight);
            if(column<0 || row<0 || (Horizontal?row!=0:column>=Columns))return -1;
            int candidate=row*Columns+column;
            return candidate<count?candidate:-1;
        }
    }
}
