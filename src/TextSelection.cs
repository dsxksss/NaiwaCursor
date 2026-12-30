using System;
using System.Drawing;
using System.Windows.Forms;

namespace Lihua {
    // Two different ranges can occupy the same outer box when wrapping. Keep
    // the first and last visible fragments, without fetching any text.
    internal struct TextHighlight {
        internal Rectangle Bounds,First,Last,Run;
        internal bool CaretOnly;
        internal void Include(Rectangle part){
            if(Bounds.IsEmpty)First=Bounds=part;
            else Bounds=Rectangle.Union(Bounds,part);
            Last=part;
            CaretOnly=false;
        }
    }

    // Track a text gesture separately from resize/forbidden gestures, which
    // also suppress yarn. No keyboard listener or clipboard access is needed.
    internal sealed class TextSelection {
        Point start,lastTap,release,menuPoint;
        // Keep a bounded polyline. A selection can be reported several
        // frames after the pointer has turned a corner or reversed.
        readonly Point[] path=new Point[48];
        int pathCount;
        Rectangle extent,confirmed;
        TextHighlight observed,atPress;
        bool down,text,excluded,travelled;
        double tapUntil,until,menuUntil,pressAt,lateUntil,beamAt,releasedAt;
        internal Rectangle Bounds {get;private set;}
        internal bool Active {get{return !Bounds.IsEmpty;}}
        internal bool TextPress {get{return down&&text;}}
        static bool Close(Rectangle r,Point pt,double pad){
            if(r.IsEmpty)return false;
            r.Inflate((int)Math.Ceiling(pad),(int)Math.Ceiling(pad));
            return r.Contains(pt);
        }
        static Rectangle Span(Point a,Point b){
            return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),
                Math.Max(a.X,b.X)+1,Math.Max(a.Y,b.Y)+1);
        }
        internal void Reset(){
            down=text=excluded=travelled=false;pathCount=0;
            tapUntil=until=menuUntil=lateUntil=0;beamAt=-1;
            atPress=observed=new TextHighlight();
            confirmed=extent=Bounds=Rectangle.Empty;
        }
        internal void Begin(Point pt,double now,double dpi,bool onText,bool blocked){
            bool repeated=now<tapUntil&&onText&&!blocked;
            if(repeated){
                Size distance=SystemInformation.DoubleClickSize;
                repeated=Math.Abs(pt.X-lastTap.X)<=Math.Max(2*dpi,distance.Width*.5)&&
                         Math.Abs(pt.Y-lastTap.Y)<=Math.Max(2*dpi,distance.Height*.5);
            }
            tapUntil=until=menuUntil=lateUntil=0;
            pressAt=now;beamAt=-1;travelled=false;
            atPress=observed;confirmed=Rectangle.Empty;
            start=pt;down=true;excluded=blocked;text=onText&&!blocked;
            path[0]=pt;pathCount=1;
            extent=Bounds=repeated?Span(pt,pt):Rectangle.Empty;
        }
        // Keep sampling even after the drag animation has started. Require
        // a stable early I-beam, not one fleeting crossing late in a drag.
        internal void ObservePointer(Point pt,double now,double dpi,bool beam,bool editor){
            if(!down||excluded)return;
            double dx=pt.X-start.X,dy=pt.Y-start.Y;
            double dist2=(dx*dx+dy*dy)/(dpi*dpi);
            if(!travelled)pressAt=now;
            if(!beam)beamAt=-1;
            else if(beamAt<0&&now-pressAt<=90&&dist2<=80*80)beamAt=now;
            if(editor||(beamAt>=0&&now-beamAt>=42))text=true;
            Move(pt,dpi,beam);
        }
        internal void Move(Point pt,double dpi,bool onText){
            if(!down||excluded)return;
            double dx=pt.X-start.X,dy=pt.Y-start.Y;
            // Reconcile a cursor role delivered one sample after the press.
            if(onText&&!travelled&&dx*dx+dy*dy<=64*dpi*dpi)text=true;
            if(dx*dx+dy*dy>=9*dpi*dpi||(text&&Math.Abs(dx)>=Math.Max(2,1.5*dpi)))travelled=true;
            if(travelled&&!Active){
                var prev=path[pathCount-1];
                if(Math.Abs(pt.X-prev.X)+Math.Abs(pt.Y-prev.Y)>=6*dpi){
                    if(pathCount==path.Length){
                        for(int i=1;i<path.Length/2;i++)path[i]=path[2*i];
                        pathCount=path.Length/2;
                    }
                    path[pathCount++]=pt;
                }
            }
            if(!text||(!Active&&!travelled))return;
            extent=Span(start,pt);
            Bounds=confirmed.IsEmpty?extent:Rectangle.Union(extent,confirmed);
        }
        internal void Release(Point pt,double now,double dpi){
            if(!down)return;
            Move(pt,dpi,false);
            release=pt;releasedAt=now;
            // Crossing a glyph midpoint can select a character in one or two
            // physical pixels. Accept an actual range even below drag slop.
            if(!excluded&&(travelled||pt!=start))lateUntil=now+900;
            if(Active)until=now+2100;
            else if(text){lastTap=pt;tapUntil=now+SystemInformation.DoubleClickTime;}
            down=text=excluded=false;
        }
        internal bool Context(Point pt,double now,double dpi){
            Rectangle span=Active?Bounds:now<lateUntil?Span(start,release):Rectangle.Empty;
            if(!Close(span,pt,52*dpi))return false;
            menuPoint=pt;menuUntil=now+3400;
            if(Active)until=menuUntil;
            return Active;
        }
        static bool Crosses(Rectangle r,Point a,Point b,double dpi){
            if(r.IsEmpty)return false;
            int pad=(int)Math.Ceiling(20*dpi);
            r.Inflate(pad,pad);
            if(r.Contains(a)||r.Contains(b))return true;
            if(!r.IntersectsWith(Span(a,b)))return false;
            // Segment vs. rectangle, including the diagonal separating axis.
            double dx=b.X-a.X,dy=b.Y-a.Y;
            double cross=dx*(r.Top+r.Bottom-2*a.Y)-dy*(r.Left+r.Right-2*a.X);
            return Math.Abs(cross)<=Math.Abs(dx)*r.Height+Math.Abs(dy)*r.Width;
        }
        bool OnDragPath(Rectangle r,Point end,double dpi){
            if(pathCount==0||r.IsEmpty)return false;
            if(Crosses(r,path[pathCount-1],end,dpi))return true;
            for(int i=1;i<pathCount;i++)if(Crosses(r,path[i-1],path[i],dpi))return true;
            return false;
        }
        static bool SameRect(Rectangle a,Rectangle b){
            if(a.IsEmpty||b.IsEmpty)return a==b;
            return Math.Abs(a.Left-b.Left)<=2&&Math.Abs(a.Top-b.Top)<=2&&
                   Math.Abs(a.Right-b.Right)<=2&&Math.Abs(a.Bottom-b.Bottom)<=2;
        }
        static bool SameRange(TextHighlight a,TextHighlight b){
            return SameRect(a.Bounds,b.Bounds)&&SameRect(a.First,b.First)&&SameRect(a.Last,b.Last);
        }
        // Electron sometimes exposes only a static text run, or updates the
        // I-beam on button-up. Require both ends on the same text line.
        internal void InlineDrag(Point pt,double now,double dpi,bool beam,Rectangle run){
            if(Active||excluded||(!down&&now>=lateUntil))return;
            Point end=down?pt:release;
            double dx=Math.Abs(end.X-start.X)/dpi,dy=Math.Abs(end.Y-start.Y)/dpi;
            if(dx<2||dy>9||dy>dx*.6+1)return;
            bool onRun=Close(run,start,2*dpi)&&Close(run,end,4*dpi);
            bool quickBeam=beam&&!down&&now-releasedAt<=110&&dx<=96&&
                Math.Abs(pt.X-end.X)<=4*dpi&&Math.Abs(pt.Y-end.Y)<=4*dpi;
            if(!onRun&&!quickBeam)return;
            if(down)text=true;
            else until=Math.Max(menuUntil,now+2100);
            extent=Bounds=Span(start,end);
        }
        internal void Update(Point pt,double now,double dpi,Rectangle highlight){
            var shape=new TextHighlight();
            if(!highlight.IsEmpty)shape.Include(highlight);
            UpdateFromDocument(pt,now,dpi,shape);
        }
        internal void UpdateFromDocument(Point pt,double now,double dpi,TextHighlight shape){
            // A new, nonempty UIA range covers keyboard extensions, read-only
            // documents and apps using their own cursors. A lingering selection
            // elsewhere in the document must not turn a new drag into text.
            Rectangle highlight=shape.Bounds;
            bool changed=!SameRange(shape,observed);
            observed=shape;
            bool near=Close(highlight,pt,18*dpi);
            bool menu=now<menuUntil&&Math.Abs(pt.X-menuPoint.X)<360*dpi&&Math.Abs(pt.Y-menuPoint.Y)<420*dpi;
            bool recent=now<lateUntil;
            // An explicit collapse (unlike a missed UIA poll) means that
            // selecting the same span a second time is a new user action.
            if((down||recent)&&shape.CaretOnly)atPress=new TextHighlight();
            Point end=down?pt:release;
            bool fresh=changed&&(!(down||recent)||!SameRange(shape,atPress));
            bool matches=changed&&(down||recent)&&OnDragPath(highlight,end,dpi);
            if(!excluded&&(near||matches)&&(Active||fresh)){
                if(down)text=true;
                if(down||recent)extent=Span(start,end);
                if(!down&&!Active)until=Math.Max(menuUntil,now+(recent?2100:1100));
                confirmed=highlight;
                Bounds=extent.IsEmpty?confirmed:Rectangle.Union(extent,confirmed);
            }
            if(highlight.IsEmpty&&!shape.CaretOnly&&!shape.Run.IsEmpty)InlineDrag(pt,now,dpi,false,shape.Run);
            if(down||!Active)return;
            if(menu||near||(highlight==confirmed&&!confirmed.IsEmpty&&Close(Bounds,pt,28*dpi)))return;
            if(now>=until||!Close(Bounds,pt,48*dpi)){
                extent=confirmed=Bounds=Rectangle.Empty;
                until=menuUntil=lateUntil=0;
            }
        }
    }
}
