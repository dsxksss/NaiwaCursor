using System;
using System.Drawing;

namespace Lihua {
    // The release position can be very different from the button-down point.
    // Queue just the most recent tap while the companion catches up.
    sealed partial class Cat {
        Point tapPoint,contactPoint;
        bool tapQueued,tapRight;
        double tapDeadline;
        V lunge,fromLunge,recoil;
        void ResetTap(){
            tapQueued=false;lunge=fromLunge=new V();
            naiwa.ResetSlap();
        }
        void RequestTap(Point pt,double now,bool right){
            if(editing||overText||selection.Active||selecting||drag||reading.Active||
               scene=="resize"||scene=="blocked"||scene=="load")return;
            tapQueued=true;tapPoint=pt;tapRight=right;tapDeadline=now+580;
            action="";
            clock.Rate=FrameClock.DisplayRate;
        }
        void PrepareTap(Point pt,double now,double cx,double cy,int h,bool blocked){
            if(blocked||selecting||editing||overText||hiddenPointer||scene=="resize"||scene=="blocked"){
                tapQueued=false;naiwa.CancelSlap();return;
            }
            if(naiwa.Slapping&&Length(pt.X-contactPoint.X,pt.Y-contactPoint.Y)>.54*h+8*dpi)
                naiwa.CancelSlap();
            if(!tapQueued)return;
            if(now>tapDeadline||Length(pt.X-tapPoint.X,pt.Y-tapPoint.Y)>.40*h+6*dpi){
                tapQueued=false;return;
            }
            double x=tapPoint.X-cx,y=tapPoint.Y-cy;
            if(Length(x,y)>.88*h+26*dpi||!naiwa.ReadyToSlap)return;
            // Pick the arm that faces the hit, even when its mouse button
            // has the opposite name. A vertical target allows either side.
            int side=Math.Abs(x)>.12*h?Math.Sign(x):tapRight?1:-1;
            if(tapPoint.X<bounds.Left+.73*h)side=-1;
            else if(tapPoint.X>bounds.Right-.73*h)side=1;
            contactPoint=tapPoint;tapQueued=false;
            recoil=fromLunge=lunge;
            naiwa.Slap(side,y/Math.Max(.22*h,Math.Abs(x)),tapRight);
        }
        void PlaceTap(ref int px,ref int py,double dt){
            if(!naiwa.Slapping){lunge=fromLunge=new V();return;}
            // Match the projected pad, including the tilt, breathing and
            // subpixel origin. Move the body in a short hop, never lengthen
            // the arm or feed the temporary displacement back into pursuit.
            double p=naiwa.TapApproach,q=naiwa.TapRelease;
            V delta=new V(contactPoint.X-px,contactPoint.Y-py);
            // Do not chase the raised hand during wind-up or retraction.
            V aim=delta-V.Lerp(naiwa.EstimatedPalm,new V(naiwa.PalmX,naiwa.PalmY),Math.Max(0,(p-.5)*2));
            V wanted=V.Lerp(fromLunge,aim,p);
            if(q==0)recoil=wanted;
            else wanted=recoil*(1-q);
            if(naiwa.TapAborted)wanted=lunge*Math.Exp(-dt/.033);
            else wanted.Y-=(Math.Sin(p*Math.PI)+.65*Math.Sin(q*Math.PI))*naiwa.TapHeight;
            lunge=wanted;
            px+=(int)Math.Round(lunge.X);py+=(int)Math.Round(lunge.Y);
        }
    }

    internal sealed partial class Naiwa {
        int striking;
        bool firm;
        double slapAge,slapSlope,slapAbort,slapForce,slapLift;
        internal double PalmX {get;private set;}
        internal double PalmY {get;private set;}
        internal bool Slapping {get{return striking!=0;}}
        internal bool ReadyToSlap {get{return !Slapping&&rollSign==0&&down<.02&&spinTime>=1;}}
        internal bool TapAborted {get{return slapAbort>0;}}
        internal double TapApproach {get{return Ease(.014,.19,slapAge);}}
        internal double TapRelease {get{return Ease(.258,.50,slapAge);}}
        internal double TapHeight {get{return (firm?.072:.052)*logical;}}
        internal V EstimatedPalm {get{
            double phi=TapAngle;
            return new V(striking*(.129+.284*Cos(phi)),.287*Sin(phi)-.065)*logical;
        }}
        double TapAngle {get{return Math.Max(-1.08,Math.Min(1.11,slapSlope*1.1+.49));}}
        internal void ResetSlap(){striking=0;slapAge=slapAbort=slapForce=slapLift=0;}
        internal void CancelSlap(){if(Slapping&&!TapAborted)slapAbort=.0001;}
        internal void Slap(int side,double slope,bool rightClick){
            striking=side;firm=rightClick;slapAge=slapAbort=0;
            slapSlope=Math.Atan(slope);
            gesture=forcedIdle="";heading+=Turn(spinYaw);spinTime=10;spinYaw=0;
        }
        void AdvanceSlap(double dt){
            if(!Slapping)return;
            slapAge+=dt;
            if(TapAborted)slapAbort+=dt;
            if(slapAge>=.51||slapAbort>.15){ResetSlap();return;}
            double weight=1-Ease(0,.14,slapAbort);
            slapForce=Window(slapAge,.015,.17,.274,.49)*weight;
            slapLift=Window(slapAge,0,.084,.094,.186)*weight;
        }
        void StrikeArm(int s,Vec sh,ref Vec handAt,ref Vec mid){
            if(s!=striking)return;
            double swing=slapForce;
            double phi=TapAngle;
            double reachX=32*Cos(phi);
            Vec hit=sh+V(s*.73*reachX,-32*Sin(phi),.68*reachX+2);
            Vec elbowAt=Mix(sh,hit,.51)+V(s*5,-4,-4);
            // Wind up outside the cheek, then drive the forearm through.
            Vec wind=sh+V(s*18,firm?22:15,10);
            handAt=Mix(Mix(handAt,wind,slapLift),hit,swing);
            mid=Mix(Mix(mid,sh+V(s*15,0,1),slapLift),elbowAt,swing);
        }
        void SlapPose(ref double angle,ref double bank){
            if(!Slapping)return;
            double a=slapForce;
            angle+=Turn(striking*.53-angle)*a;
            bank+=striking*(.075*slapLift-.135*a);
            squat+=(firm?6:4)*Window(slapAge,.13,.205,.22,.326)*a;
            bend+=.11*a;
        }
        void StepIntoTap(int s,ref Vec ankle,ref Vec joint){
            if(!Slapping)return;
            double q=TapRelease,p=TapApproach;
            double lift=(Math.Sin(PI*p)+.68*Math.Sin(PI*q))*(1-Ease(0,.14,slapAbort));
            bool leading=s==striking;
            double f=(leading?1:-1)*slapForce;
            ankle+=V(s*2.2*slapForce,(leading?3.5:5.3)*lift,6*f);
            joint+=V(s*1.8*slapForce,2.1*lift,4*f+3*lift);
        }
        void LocatePalm(){
            if(!Slapping)return;
            Vec point=Project(palm[striking<0?0:1]);
            PalmX=(point.x-side*.5)/ss;
            PalmY=(point.y-side*.5)/ss;
        }
    }
}
