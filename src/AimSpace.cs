using System;
using System.Drawing;
using System.Windows.Forms;

namespace Lihua {
    // Keep the mouse hotspot and the camera projection independent. The rig
    // can stop with its feet short of an icon, or take a few steps back when
    // the pointer arrives underneath it. This runs before gait/IK sampling.
    internal sealed class AimSpace {
        Rectangle screen;
        V cursor,anchor,landing;
        double scale,lift,radius,dpi,left,right,top,bottom;
        bool enabled,fresh,stepping,backstep;
        // Only the active backstep counts. Ordinary pursuit also ends parked.
        internal bool Sidestep {get{return enabled&&stepping&&backstep;}}
        internal bool Parked {get;private set;}
        internal double TapReach {get{return enabled?4:26;}}
        internal double Clearance {get{return enabled?radius:0;}}
        internal bool Spawn {get{return fresh&&enabled;}}
        internal void Reset(){
            enabled=Parked=stepping=false;
            fresh=true;screen=Rectangle.Empty;
        }
        internal void Prepare(Point at,int height,double zoom,bool water,bool ordinary){
            if(!ordinary){enabled=Parked=stepping=fresh=false;return;}
            if(!screen.Contains(at)){
                screen=Screen.FromPoint(at).Bounds;
                stepping=Parked=false;
            }
            cursor=new V(at.X,at.Y);
            dpi=zoom;scale=height*Skeleton.Unit/180;lift=height*59.0/180;
            // Include the projected ears, tail, or flippers as well as a
            // button-sized free patch. These limits match the final draw.
            radius=height*(water ? .70 : .65)+24*zoom;
            left=screen.Left+.58*height;right=screen.Right-.58*height;
            top=screen.Top+.68*height;bottom=screen.Bottom-.50*height;
            if(!enabled||(cursor-anchor).Len>4*zoom)stepping=Parked=false;
            enabled=true;
        }
        V Project(P3 root){
            return new V(root.X*scale,root.Z*scale*FollowRig.Sin-lift);
        }
        P3 Ground(V center){
            return new P3(center.X/scale,0,(center.Y+lift)/(scale*FollowRig.Sin));
        }
        V Clamp(V p){
            return new V(Math.Max(left,Math.Min(right,p.X)),Math.Max(top,Math.Min(bottom,p.Y)));
        }
        V FreeSide(V here){
            V normal=here-cursor;
            double d=normal.Len;
            if(d<3*dpi)normal=new V(.8,-.6);
            else normal*=1/d;
            V straight=cursor+normal*radius;
            if(straight.X>=left&&straight.X<=right&&straight.Y>=top&&straight.Y<=bottom)
                return straight;
            // Near a corner, clamping the normal can put the face back over
            // the hotspot. Choose the nearest feasible arc on this display.
            V best=Clamp(straight);
            double high=double.NegativeInfinity;
            for(int i=0;i<48;i++){
                double a=i*Math.PI/24;
                V candidate=Clamp(cursor+new V(Math.Cos(a),Math.Sin(a))*radius);
                double score=5*Math.Min(radius,(candidate-cursor).Len)-(candidate-here).Len;
                if(score>high){high=score;best=candidate;}
            }
            return best;
        }
        internal P3 Step(P3 start,P3 proposed,double dt){
            if(!enabled)return proposed;
            if(Parked)return start;
            V a=Project(start),b=Project(proposed);
            // An actor crossing a monitor seam must follow the normal chase
            // until it is actually close to the new pointer.
            if(!stepping&&!fresh&&(a-cursor).Len>radius+scale*96&&(b-cursor).Len>radius+scale*96)
                return proposed;
            V here=Clamp(a);
            double distance=(here-cursor).Len;
            if(fresh){
                fresh=false;
                if(distance<radius){
                    anchor=cursor;Parked=true;
                    return Ground(FreeSide(here));
                }
            }
            if(!stepping&&distance>radius){
                double gap=distance-radius;
                double approach=distance-(Clamp(b)-cursor).Len;
                if(approach<=0||gap>scale*60)return proposed;
                // Brake as the visible outline approaches the protected area.
                double allowed=gap<.4*dpi?gap:gap*(1-Math.Exp(-dt/.026));
                if(approach<=allowed)return proposed;
                if(gap<.4*dpi){Parked=true;anchor=cursor;}
                return P3.Lerp(start,proposed,allowed/approach);
            }
            if(!stepping){backstep=distance<radius-12*dpi;anchor=cursor;landing=FreeSide(here);stepping=true;}
            V delta=landing-here;
            double len=delta.Len;
            if(len<.35*dpi){stepping=false;Parked=true;return Ground(landing);}
            double step=Math.Min(len*(1-Math.Exp(-dt/.032)),dt*590*dpi);
            return Ground(here+delta*(step/len));
        }
    }
}
