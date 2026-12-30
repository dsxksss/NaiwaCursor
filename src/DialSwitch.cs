using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lihua {
    internal sealed partial class DialView {
        // The outer marker and the copy in the hub share one spring. Moving
        // away from a setting never resets a toggle in mid-flight.
        sealed class ToggleMotion {
            internal Spring knob;
            internal bool on;
            internal double changed=double.NegativeInfinity;
            internal ToggleMotion(bool value){on=value;knob.Snap(on?1:0);}
            internal bool Step(double dt,double now){
                return knob.Step(on?1:0,dt,30,.66)&&now-changed>=365;
            }
        }
        readonly Dictionary<DialEntry,ToggleMotion> toggles=new Dictionary<DialEntry,ToggleMotion>();
        internal void SyncToggles(double now){
            Advance(now);
            // Commands may fail or change a second setting, e.g. switching
            // to the native dot also locks the optional overlay indicator.
            foreach(var pair in toggles){
                var state=pair.Value;
                if(pair.Key.Checked==state.on)continue;
                state.on=pair.Key.Checked;state.changed=now;
            }
            dirty=true;settled=false;
        }
        static Color Blend(Color a,Color b,double t){
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        static readonly Color mint=Color.FromArgb(24,162,111),pine=Color.FromArgb(12,104,75);
        void ToggleTrack(Graphics g,DialEntry item,double x,double y,bool mini,bool dark,double alpha){
            var state=toggles[item];
            double k=Clamp(state.knob.x),speed=Math.Abs(Limit(state.knob.v/14,1));
            double age=Clamp((last-state.changed)/365);
            double pulse=1-Ease(.1,1,age);
            double w=mini?22:54,h=mini?11:28;
            double radius=h*.5-(mini?1.55:3),travel=(w-h)*.5;
            Color off=dark?Grey(122):Grey(115);
            bool locked=item.JoinedEnd&&!item.Enabled&&state.on;
            Color tint=item.Enabled?Blend(off,dark?Color.FromArgb(41,193,137):mint,k):
                locked?Color.FromArgb(69,132,113):Grey(172);
            var saved=g.Save();
            g.TranslateTransform((float)x,(float)y);
            float pop=(float)(1+speed*(mini?.10:.045));
            g.ScaleTransform(pop,pop);
            if(pulse>0&&!mini){
                double offset=14*Ease(.04,.98,age)+3;
                using(var glow=Pill(w+offset,h+offset))
                using(var pen=new Pen(Alpha(state.on?mint:Grey(95),alpha*pulse*.46),1.9f))
                    g.DrawPath(pen,glow);
            }
            using(var track=Pill(w,h))
            using(var b=new SolidBrush(Alpha(tint,alpha)))g.FillPath(b,track);
            if(locked&&mini&&k>.8){
                // The system cursor is hidden. The overlay must stay on.
                using(var p=new Pen(Alpha(Color.White,alpha),1.1f))
                using(var b=new SolidBrush(Alpha(Color.White,alpha))){
                    g.DrawArc(p,-6.5f,-3,3.5f,4,180,180);
                    g.FillRectangle(b,-7.5f,-1.1f,5.5f,4);
                }
            }
            double center=travel*(2*state.knob.x-1);
            double stretch=speed*(mini?1.25:3.8);
            g.TranslateTransform((float)center,0);
            using(var cap=Pill(radius*2+stretch,radius*2-speed*(mini?.6:1.4))){
                using(var b=new SolidBrush(Alpha(Color.White,alpha)))g.FillPath(b,cap);
            }
            if(!mini){
                // Morph a horizontal dash into a check. The two end states
                // can be told apart even without colour or sound.
                double tick=Ease(.20,.9,k);
                using(var pen=new Pen(Alpha(Blend(Grey(84),pine,tick),alpha),2.35f){
                    StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                    g.DrawLines(pen,new[]{new PointF(-5,0),new PointF((float)(-1.5*tick),(float)(3.3*tick)),new PointF(5,(float)(-3.6*tick))});
            }
            g.Restore(saved);
        }
        void ToggleCaption(Graphics g,DialEntry item,double alpha){
            string hint=item.Hint;
            Type(g,item.Title,title,Alpha(ink,alpha),0,-17,134);
            if(hint!=null){
                Type(g,hint,small,Alpha(Grey(84),alpha),0,21,142);
                return;
            }
            var state=toggles[item];
            ToggleTrack(g,item,-29,21,false,false,alpha);
            // A single caption changes immediately; only its baseline
            // springs into place so two states never print over each other.
            double shift=(state.on?1:0)-state.knob.x;
            Type(g,item.Detail,label,Alpha(state.on?pine:Grey(75),alpha),32,21+5*shift,58);
        }
    }
}
