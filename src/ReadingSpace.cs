using System;
using System.Drawing;
using System.Windows.Forms;
namespace Lihua {
    // This steers the existing walking rig. Edit focus is resolved separately.
    internal sealed class ReadingSpace {
        V destination;
        Point anchor;
        Rectangle area;
        bool parked;
        int direction;
        double until;
        public bool Active {get; private set;}
        public bool Returning {get; private set;}
        public void Reset(){Active=Returning=parked=false;until=0;direction=0;}
        // The input to the walk rig is a ground target. The body trails it
        // by up to .43h horizontally and most of the plume lies above it.
        // Park beyond the selected rows, so extending a line in either
        // direction leaves the cat in the same place.
        internal V Park(Point pt,int height,double dpi,V from,Rectangle selection,Rectangle screen){
            double h=height,pad=38*dpi;
            Rectangle block=Rectangle.Intersect(selection,screen);
            if(block.IsEmpty)block=new Rectangle(pt.X,pt.Y,1,1);
            double up=block.Top-.70*h-pad,down=block.Bottom+1.53*h+pad;
            double left=block.Left-1.39*h-pad,right=block.Right+1.39*h+pad;
            bool same=Active&&area==screen;
            if(same&&(destination.Y<=up+8*dpi||destination.Y>=down-8*dpi||
               destination.X<=left+8*dpi||destination.X>=right-8*dpi)){
                parked=true;Returning=false;until=0;return destination;
            }
            area=screen;anchor=pt;
            double minX=area.Left+Math.Min(1.1*h,area.Width*.48);
            double maxX=area.Right-Math.Min(1.1*h,area.Width*.48);
            double minY=area.Top+Math.Min(1.31*h,area.Height*.60);
            double maxY=area.Bottom-Math.Min(.55*h,area.Height*.36);
            double x=Math.Max(minX,Math.Min(maxX,pt.X));
            double y=Math.Max(minY,Math.Min(maxY,pt.Y));
            // For a multi-line drag favour the side opposite the advancing
            // endpoint. At the screen edge use the remaining free axis.
            bool above=block.Height>14*dpi?pt.Y>block.Top+block.Height*.5:from.Y<=pt.Y+18*dpi;
            // Extending towards a parked cat should move it further out,
            // not send it back through the newly selected rows.
            if(same&&parked&&destination.Y<block.Top&&up>=minY){above=true;x=destination.X;}
            else if(same&&parked&&destination.Y>block.Bottom&&down<=maxY){above=false;x=destination.X;}
            if(up>=minY&&(above||down>maxY))y=up;
            else if(down<=maxY)y=down;
            else if(left>=minX&&(from.X<pt.X||right>maxX))x=left;
            else if(right<=maxX)x=right;
            else{
                // For a full-page selection keep the active end readable.
                x=pt.X-area.Left>area.Right-pt.X?minX:maxX;
                y=pt.Y-area.Top>area.Bottom-pt.Y?minY:maxY;
            }
            direction=x<pt.X?-1:1;
            destination=new V(x,y);Active=parked=true;Returning=false;until=0;
            return destination;
        }
        public V Update(Point pt,int height,double dpi,double now,bool focused,bool dragging,V from,Rectangle selection){
            V pointer=new V(pt.X,pt.Y);
            if(dragging){Reset();return pointer;}
            if(!selection.IsEmpty){
                Rectangle screen=Active&&area.Contains(pt)?area:Screen.FromPoint(pt).WorkingArea;
                return Park(pt,height,dpi,from,selection,screen);
            }
            if(parked){
                // If focus remains in an editor, stay on the safe side
                // instead of crossing the line to resume typing mode.
                if(focused&&area.Contains(pt)&&Math.Abs(pt.Y-anchor.Y)<23*dpi&&
                   Math.Abs(pt.X-anchor.X)<186*dpi)return destination;
                parked=false;
            }
            if(!focused){
                // Bridge one missed focus sample during an editor refresh.
                if(Active&&now<until&&(pointer-destination).Len<520*dpi)return destination;
                if(Active){Active=false;Returning=true;}
                return pointer;
            }
            until=now+160;
            Returning=false;
            // Keep a stable side through edits and short selections. Do not
            // follow every character or cross the line to swap sides.
            bool sameMonitor=Active&&area.Contains(pt);
            if(sameMonitor&&Math.Abs(pt.Y-anchor.Y)<42*dpi&&
               Math.Abs(pt.X-anchor.X)<186*dpi&&Math.Abs(pt.X-destination.X)>1.24*height+98*dpi)
                return destination;
            if(!sameMonitor)area=Screen.FromPoint(pt).WorkingArea;
            double h=height,margin=1.18*h;
            double offset=1.42*h+165*dpi;
            double right=area.Right-pt.X,left=pt.X-area.Left;
            if(!sameMonitor){
                direction=from.X<pt.X-18*dpi?-1:1;
            }
            double room=direction>0?right:left;
            if(room<offset+margin&&(direction>0?left:right)>room)direction=-direction;
            double x=Math.Max(area.Left+margin,Math.Min(area.Right-margin,pt.X+direction*offset));
            double below=pt.Y+.72*h+42*dpi;
            // In a narrow work area there may not be room on either side.
            // Prefer parking entirely below the line in that case.
            if(Math.Abs(x-pt.X)<1.24*h+100*dpi)below=pt.Y+1.29*h+69*dpi;
            double y=below>area.Bottom-.54*h?Math.Max(area.Top+1.28*h,pt.Y-48*dpi):below;
            destination=new V(x,Math.Min(area.Bottom-.54*h,y));
            anchor=pt;Active=true;
            return destination;
        }
        public void Arrived(){Returning=false;}
    }
}
