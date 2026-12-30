using System;

namespace Lihua {
    // Ground-plane controller. Positions and velocities are in model units
    // and model units/second. Only the discontinuity test uses pixel distance.
    internal sealed class FollowRig {
        public const double Reach=41.8, Sin=.374606593415912;
        public static readonly double J=Math.Pow(Sin,.62);
        public P3 Root,Velocity,PointerVelocity,Target,TargetOffset;
        public double Yaw,TurnRate,FaceSpeed=95;
        public bool Dash,Turning;
        internal readonly AimSpace Aim=new AimSpace();
        internal double Pace=1;

        struct SamplePoint {
            public double time;
            public P3 position;
        }
        readonly SamplePoint[] history=new SamplePoint[401];
        int used,turnSign,stepSide;
        P3 previous;
        double desired,reverseTravel,dashSpeed,dashLimit;
        bool turningBack,advanced;

        static double Limit(double x,double min,double max){return Math.Max(min,Math.Min(x,max));}
        static double Smooth(double min,double max,double x){
            double t=Limit((x-min)/(max-min),0,1);
            return t*t*(3-2*t);
        }
        static double Wrap(double a){return Math.Atan2(Math.Sin(a),Math.Cos(a));}
        static double GroundLength(P3 v){return Math.Sqrt(v.X*v.X+(v.Z*J)*(v.Z*J));}

        public void Reset(P3 target,double yaw,double nowMs){
            Aim.Reset();
            // Construction establishes a reference position, not a pointer
            // event. The first event contributes no velocity by itself.
            used=turnSign=stepSide=0;
            history[0].time=nowMs;
            Dash=Turning=turningBack=advanced=false;
            reverseTravel=dashSpeed=dashLimit=TurnRate=0;
            TargetOffset=Velocity=PointerVelocity=new P3();
            Yaw=desired=yaw;
            Target=previous=target;
            Root=target-P3.Forward(yaw)*Reach;
        }
        public void Sample(P3 target,double nowMs,double scale){
            if(double.IsNaN(target.X)||double.IsNaN(target.Z)||double.IsInfinity(target.X)||double.IsInfinity(target.Z))return;
            P3 delta=target-Target;
            bool gap=used==0||nowMs-history[used-1].time>70;
            if(used>0)nowMs=Math.Max(nowMs,history[used-1].time);
            Target=target;
            if(gap&&scale*Math.Sqrt(delta.X*delta.X+delta.Z*delta.Z*Sin*Sin)>150){
                used=0;
                Dash=true;
                dashSpeed=0;
                dashLimit=Limit(((target-Root).Len-Reach)/.30,500,9000);
            }
            history[used++]=new SamplePoint{time=nowMs,position=target};
            if(used==history.Length){
                Array.Copy(history,200,history,0,used-200);
                used-=200;
            }
        }
        internal void ReleaseFromRest(){
            // Samples kept arriving while the paws supported the rising
            // body. Treat the accumulated gap like a dash, even when each
            // sample was small. The normal 34-unit clamp would teleport.
            double excess=(Target+TargetOffset-Root).Len-Reach;
            previous=Target+TargetOffset;
            reverseTravel=0;turningBack=false;stepSide=0;
            Dash=excess>4;
            dashSpeed=0;dashLimit=Limit(excess/.28,135,9000);
        }
        P3 EstimateVelocity(double nowMs){
            if(used<2)return new P3();
            SamplePoint recent=history[used-1];
            double start=Math.Max(nowMs,recent.time)-50;
            int i=used-1;
            while(i>0&&history[i].time>start)i--;
            SamplePoint earlier=history[i];
            P3 origin=earlier.position;
            if(earlier.time<start&&i+1<used){
                SamplePoint next=history[i+1];
                double span=next.time-earlier.time;
                double fraction=Limit((start-earlier.time)/Math.Max(1,span),0,1);
                origin=span>120?next.position:P3.Lerp(origin,next.position,fraction);
            }
            // The denominator stays fixed during startup and after pauses.
            return (recent.position-origin)*20;
        }
        public void Advance(double dt,double nowMs,bool freeze,bool hold,double? faceTo){
            if(dt<.0001&&advanced)return;
            dt=Limit(dt,.0001,.05);
            advanced=true;
            PointerVelocity=EstimateVelocity(nowMs);
            P3 goal=Target+TargetOffset;
            Turning=!hold&&faceTo.HasValue&&Math.Abs(Wrap(faceTo.Value-Yaw))>=.03;
            Velocity=new P3();
            if(Aim.Spawn)Root=Aim.Step(Root,Root,0);
            bool planted=Aim.Parked&&!Turning&&PointerVelocity.Len<4;
            if(planted){desired=Yaw;TurnRate=0;Dash=false;}
            if(freeze||planted)TurnRate*=Math.Exp(-dt/.05);
            else {
                int steps=(int)Math.Ceiling(dt/.006);
                double h=dt/steps;
                for(int i=1;i<=steps;i++){
                    P3 point=P3.Lerp(previous,goal,(double)i/steps);
                    P3 start=Root;
                    Integrate(point,h,faceTo.GetValueOrDefault());
                    Root=Aim.Step(start,Root,h);
                    if(Aim.Parked)Dash=false;
                    Velocity+=(Root-start)*(1/h/steps);
                }
            }
            previous=goal;
        }
        void Integrate(P3 point,double h,double faceTo){
            P3 offset=point-Root;
            double speed=GroundLength(PointerVelocity);
            if(!turningBack&&reverseTravel>7&&speed>110&&!Turning)turningBack=true;
            if(speed<70||offset.Dot(PointerVelocity)>.3*Reach*PointerVelocity.Len)turningBack=false;
            if(Turning){
                double step=FaceSpeed/Reach*h;
                desired=Wrap(desired+Limit(Wrap(faceTo-desired),-step,step));
            }else if(turningBack){
                desired=Math.Atan2(PointerVelocity.X,PointerVelocity.Z);
            }else{
                double fast=Smooth(150,420,speed);
                P3 lead=PointerVelocity*(.045+.070*fast);
                double d=lead.Len;
                if(d>1.6*Reach)lead*=1.6*Reach/d;
                P3 look=offset+lead;
                if(look.Len>(.45-.25*fast)*Reach)desired=Math.Atan2(look.X,look.Z);
            }
            // Commit to one side of a near-180 degree reversal, even when
            // noise crosses the branch cut several times during the turn.
            double error=Wrap(desired-Yaw);
            if(Math.Abs(error)>2.6&&turnSign==0)turnSign=Math.Sin(Yaw)>0?-1:1;
            if(Math.Abs(error)>2.4&&turnSign!=0&&Math.Sign(error)!=turnSign)error+=2*Math.PI*turnSign;
            else turnSign=Math.Abs(error)>.6?Math.Sign(error):0;
            TurnRate=Limit(TurnRate+(441*error-42*TurnRate)*h,-17,17);
            Yaw=Wrap(Yaw+TurnRate*h);
            P3 forward=P3.Forward(Yaw);
            if(Turning){
                P3 move=offset-forward*Reach;
                Root+=move*Math.Min(1,700*h/Math.Max(move.Len,1e-9));
                return;
            }
            // Scale translation only. Measure velocity against real dt so
            // foot placement responds to the distance actually traveled.
            double travelTime=h*Pace;
            double distance=offset.Len;
            // Pivot on the planted paws before accelerating into a reversal.
            // Do not pay out the missing distance as a single catch-up step.
            double alignment=distance<.1?1:offset.Dot(forward)/distance;
            double approach=Smooth(.08,.89,alignment);
            if(distance>Reach){
                double excess=distance-Reach;
                double remaining;
                if(Dash){
                    dashLimit=Math.Max(dashLimit,excess/.35);
                    dashSpeed=Math.Min(dashSpeed+dashLimit/.07*travelTime,Math.Min(dashLimit,excess/.055+40));
                    remaining=Math.Max(0,excess-dashSpeed*travelTime);
                    if(remaining<5)Dash=false;
                }else remaining=Math.Min(34,excess*Math.Exp(-travelTime/.026));
                double travel=Math.Min(excess-remaining,travelTime*Math.Max(1100,excess*4.4));
                Root+=offset*(approach*travel/distance);
            }else Dash=false;
            if(!Dash&&(distance<Reach||approach>.5))AdjustFeet(point-Root,forward,speed,h);
        }
        void AdjustFeet(P3 offset,P3 forward,double speed,double h){
            double distance=offset.Len;
            double alignment=distance<.45*Reach?1:Smooth(-.1,.7,offset.Dot(forward)/distance);
            P3 correction=offset-forward*Reach;
            double error=correction.Len;
            double reverse=Smooth(4,13,reverseTravel)*(1-Smooth(95,125,speed));
            double along=PointerVelocity.Dot(forward);
            if(error>1e-6){
                double limit=200*(error/GroundLength(correction))*alignment*(1-.92*Smooth(260,700,speed));
                if(distance>=Reach+.5)limit*=.4;
                if(turningBack)limit*=.15;
                double step=Math.Min(error*(1-Math.Exp(-h*Pace/.06)),limit*h*Pace);
                step*=1-.85*reverse*Smooth(4,25,-along);
                Root+=correction*(step/error);
            }
            if(along < -4){
                reverseTravel=Math.Min(60,reverseTravel-along*h*GroundLength(forward));
                P3 lateral=new P3(forward.Z,0,-forward.X);
                double across=PointerVelocity.Dot(lateral);
                if(Math.Abs(across)>.3*speed){
                    if(reverseTravel<10)stepSide=across>0?-1:1;
                }else if(stepSide==0)stepSide=forward.X>0?1:-1;
                Root+=lateral*(stepSide*h*Math.Min(430,-5.5*reverse*along));
            }else{
                reverseTravel=Math.Max(0,reverseTravel-40*h-Math.Max(0,along)*h);
                if(reverseTravel==0)stepSide=0;
            }
        }
    }
}
