using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lihua {
    internal sealed partial class DialView {
        // Exact solution of a damped spring for a piecewise constant target.
        // Retargeting preserves both position and velocity, even on reversal.
        struct Spring {
            internal double x,v;
            internal void Snap(double value){x=value;v=0;}
            internal bool Step(double target,double dt,double frequency,double damping){
                double z=x-target;
                if(z==0&&v==0)return true;
                double a=frequency*damping,b=frequency*Math.Sqrt(1-damping*damping);
                double decay=Math.Exp(-a*dt),c=Math.Cos(b*dt),s=Math.Sin(b*dt)/b;
                x=target+decay*(z*c+(v+a*z)*s);
                v=decay*(v*c-(a*v+frequency*frequency*z)*s);
                if(Math.Abs(x-target)<.00055&&Math.Abs(v)<.022){Snap(target);return true;}
                return false;
            }
        }
        readonly Spring[] widths=new Spring[8],lifts=new Spring[8];
        Spring leader,tail,strength,outerCursor,outerFill;
        double aim,lean,inkAngle,inkHalf,flow,reach,inkGoal;
        double last,closeAt=-1,paintedFan,steeredAt;
        bool settled,dirty=true;
        // An interrupted caption keeps sliding from its current position.
        // Reversing onto an outgoing label brings that same label back.
        sealed class Slide {
            internal DialEntry item;
            internal Spring position;
            internal double destination;
        }
        readonly Slide[] slides={new Slide(),new Slide(),new Slide(),new Slide()};
        void Retitle(double direction){
            if(Target==caption)return;
            Slide next=null,spare=null;
            foreach(var s in slides){
                if(s.item==Target)next=s;
                if(s.item==caption)s.destination=-direction;
                if(s.item==null||spare==null||spare.item!=null&&Math.Abs(s.position.x)>Math.Abs(spare.position.x))spare=s;
            }
            if(next==null){
                next=spare;next.position.Snap(direction);next.item=Target;
            }
            next.destination=0;caption=Target;
        }
        // Retiring petals are visible but never clickable. A quick brush
        // through the inner ring need not open eight different submenus.
        DialEntry departing;
        int departingId;
        double leaveAt,leaveHeight,showAt=double.MaxValue;
        void ExchangeFan(double now,bool urgent){
            if(Hot>=0&&paintedFan>.001){
                departing=Parent;departingId=Hot;leaveAt=now;leaveHeight=paintedFan;
            }
            showAt=now+(urgent?0:185);
            paintedFan=0;
            outerCursor.Snap(0);outerFill.Snap(0);
        }
        internal void Reveal(double now){
            if(Hot>=0&&showAt>now){showAt=now;dirty=true;}
        }
        double OpenFan(double now){
            if(Hot<0)return 0;
            double t=now-showAt;
            return Ease(0,135,t)+.026*Ease(100,138,t)*(1-Ease(138,205,t));
        }
        static double Limit(double x,double max){return Math.Max(-max,Math.Min(x,max));}
        void Steer(double diff,double r,double now){
            // Anticipate the neighbouring slice before crossing. Lock the
            // heading as the pointer leaves the inner ring for an action.
            double target=Limit(diff,25)*(1-Ease(131,163,r));
            if(Math.Abs(lean-target)<.12&&Math.Abs(r-reach)<.7)return;
            Advance(now);
            // In the inner ring, wait until the hand pauses before revealing
            // the options. An outward gesture bypasses this delay entirely.
            if(r<136&&showAt>now)showAt=now+185;
            lean=target;reach=r;steeredAt=now;dirty=true;settled=false;
        }
        void Advance(double now){
            double dt=(now-last)*.001;
            if(dt<=0)return;
            last=now;
            // A stationary pointer must let the ink settle into the exact
            // outline of its petal even if it stopped near an edge.
            double bias=lean*(1-Ease(steeredAt+38,steeredAt+124,now));
            double share=.35*Ease(2,24,Math.Abs(bias));
            int adjacent=(Hot+(lean>=0?1:7))%8;
            settled=true;
            foreach(var toggle in toggles.Values)settled&=toggle.Step(dt,now);
            for(int i=0;i<8;i++){
                double amount=Hot<0?0:i==Hot?1-share:i==adjacent?share:0;
                settled&=widths[i].Step(amount,dt,30,.74);
                settled&=lifts[i].Step(i==Hot?1:0,dt,30,.60);
                weights[i]=Math.Max(-.06,Math.Min(1.06,widths[i].x));
            }
            if(Hot>=0)inkGoal=aim+bias*.58;
            settled&=leader.Step(inkGoal,dt,34,.77);
            settled&=tail.Step(inkGoal,dt,23,.79);
            settled&=strength.Step(Hot>=0?1:0,dt,37,.73);
            // The front moves first. Resistance at the back stretches the
            // ink in the direction of travel and relaxes on the return.
            double strain=Limit(leader.x-tail.x,23);
            flow=Limit(strain/12+leader.v/1500,1);
            inkAngle=leader.x-.36*strain;
            inkHalf=Math.Max(0,strength.x)*(46+Math.Abs(strain)*.51-8*share);
            if(Choice>=0)settled&=outerCursor.Step(Choice,dt,40,.8);
            settled&=outerFill.Step(Choice>=0?1:0,dt,41,.77);
            foreach(var s in slides)if(s.item!=null){
                bool done=s.position.Step(s.destination,dt,30,.79);
                if(done&&s.destination!=0)s.item=null;
                settled&=done;
            }
        }
        internal bool NeedsDraw(double now){
            return dirty||!settled||Closing||now<330||departing!=null||Hot>=0&&now-showAt<210;
        }
        // Each end of the sweep is bowed. It rounds out while travelling
        // and runs exactly into the radial gutter when the spring settles.
        static GraphicsPath LiquidMask(double mid,double half,double bow,double inside,double outside){
            var p=new GraphicsPath();
            double a=mid-half+bow,b=mid+half-bow,depth=(outside-inside)*.32;
            p.AddArc((float)-outside,(float)-outside,(float)(2*outside),(float)(2*outside),(float)(a-90),(float)(b-a));
            p.AddBezier(PointAt(b,outside),PointAt(b+1.72*bow,outside-depth),
                        PointAt(b+1.72*bow,inside+depth),PointAt(b,inside));
            p.AddArc((float)-inside,(float)-inside,(float)(2*inside),(float)(2*inside),(float)(b-90),(float)(a-b));
            p.AddBezier(PointAt(a,inside),PointAt(a-1.72*bow,inside+depth),
                        PointAt(a-1.72*bow,outside-depth),PointAt(a,outside));
            p.CloseFigure();return p;
        }
        internal void Select(int i,int sub,double now){
            if(Hot==i&&Choice==sub)return;
            Advance(now);
            double direction=Choice<=sub?1:-1;
            if(Hot!=i){
                direction=Hot<0||i<0||Delta(Mid(i),Mid(Hot))>=0?1:-1;
                StopAct();
                ExchangeFan(now,false);
                if(i>=0){
                    aim+=Delta(Mid(i),aim);
                    if(Hot<0&&strength.x<.01){leader.Snap(aim);tail.Snap(aim);}
                }
                lean=reach=0;
                branch=null;Hot=i;
            }
            if(sub>=0&&outerFill.x<.012)outerCursor.Snap(sub);
            Choice=sub;Retitle(direction);dirty=true;settled=false;
        }
        internal void Back(double now){
            StopAct();
            if(branch!=null){
                Advance(now);ExchangeFan(now,true);branch=null;Choice=-1;Retitle(-1);dirty=true;
            }else if(Choice>=0)Select(Hot,-1,now);
            else Select(-1,-1,now);
        }
    }
}
