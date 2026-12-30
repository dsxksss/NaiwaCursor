using System;
namespace Lihua {
    // Desktop-only steering. The pointer is the destination, never the
    // character's translation. Feed this path to the unmodified gait clock.
    internal sealed class Pursuit {
        public V Position,Velocity;
        public bool Running;
        public void Reset(V here){
            Position=here;Velocity=new V();Running=false;
        }
        static V Limit(V v,double max){
            double n=v.Len;return n<=max?v:v*(max/n);
        }
        public void Advance(V pointer,double dt,double dpi,bool grab,bool sidestep=false,bool selection=false){
            if(!Running&&(pointer-Position).Len<(grab?1:4)*dpi)return;
            Running=true;
            // Critically damped arrival. Limit acceleration and top speed
            // to keep a fling from transferring a large distance in one tick.
            double omega=grab?16:10.4,limit=(grab?1850:1460)*dpi;
            // Ease into a short detour, retaining momentum from the chase.
            // A far pointer on another screen should still be caught promptly.
            bool nearby=sidestep&&!grab&&(pointer-Position).Len<440*dpi;
            if(nearby&&selection){omega=15;limit=Math.Max(760*dpi,Velocity.Len-4800*dpi*dt);}
            else if(nearby){omega=8.6;limit=Math.Max(275*dpi,Velocity.Len-1450*dpi*dt);}
            int steps=Math.Max(1,(int)Math.Ceiling(dt*240));
            double h=dt/steps;
            for(int i=0;i<steps;i++){
                V gap=pointer-Position;
                double distance=gap.Len;
                if(distance<.16*dpi&&Velocity.Len<3*dpi){
                    Position=pointer;Velocity=new V();Running=false;break;
                }
                double accel=(grab?16500:nearby?(selection?5800:1750):9700)*dpi;
                V force=gap*(omega*omega)-Velocity*(2*omega);
                V next=Limit(Velocity+Limit(force,accel)*h,limit);
                V step=(Velocity+next)*(.5*h);
                if(step.Len>=distance&&step.X*gap.X+step.Y*gap.Y>0){
                    Position=pointer;Velocity=new V();Running=false;break;
                }
                Position+=step;Velocity=next;
            }
        }
    }
}
