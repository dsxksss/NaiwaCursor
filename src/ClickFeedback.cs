using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Lihua {
    // Angles are in screen space. Only score a fan on button-down, never
    // during the animation: movement after contact must not turn the marks.
    internal sealed class ImpactFan {
        const int Steps=120;
        static readonly double[] X=new double[Steps],Y=new double[Steps];
        static readonly double[] Weights={1,.80,1.02,.75,.94,.78,1};
        static readonly int[,] Patterns={{7,9},{7,8},{7,7},{5,8},{5,7},{3,8},{3,6}};
        readonly double[] cost=new double[Steps];
        internal readonly double[,] Rays=new double[7,3];
        internal int Count;
        static ImpactFan(){
            for(int i=0;i<Steps;i++){
                double a=i*Math.PI/60;X[i]=Math.Cos(a);Y[i]=Math.Sin(a);
            }
        }
        internal void Choose(double left,double top,double right,double bottom,
                             double petDX,double petDY,double height,bool dot,bool hand){
            double len=Math.Sqrt(petDX*petDX+petDY*petDY),h=Math.Max(1,height);
            // A distant companion still gives the effect a sense of travel.
            double near=Math.Min(1,Math.Min(len/(.16*h),Math.Max(.36,(1.6-len/h)/.65)));
            double ax=dot||hand?0:-.5,ay=dot?1:hand?-1:-.8660254037844386;
            double bias=dot?Math.Max(0,1-len/(.16*h)):.42,away=near/Math.Max(.001,len);
            double bx=bias*ax-petDX*away,by=bias*ay-petDY*away;
            for(int i=0;i<Steps;i++){
                // Include the rounded stroke ends in the screen clearance.
                bool blocked=20*X[i]<2.25-left||20*X[i]>right-2.25||
                             20*Y[i]<2.25-top||20*Y[i]>bottom-2.25;
                double into=-(X[i]*ax+Y[i]*ay);
                cost[i]=blocked?double.PositiveInfinity:dot?0:Math.Max(0,into-(hand ? .72 : .82))*8;
            }
            double best=double.NegativeInfinity,limit=Math.Sqrt(bx*bx+by*by)-.12;
            int start=0,step=9;Count=7;
            for(int p=0;p<Patterns.GetLength(0);p++){
                int n=Patterns[p,0],s=Patterns[p,1];
                for(int i=0;i<Steps;i++){
                    int mid=(i+s*(n-1)/2)%Steps;
                    double score=X[mid]*bx+Y[mid]*by+(n-7)*.45+(s-9)*.12;
                    if(score<=best)continue;
                    for(int j=0;j<n;j++)score-=cost[(i+j*s)%Steps];
                    if(score>best){best=score;start=i;step=s;Count=n;}
                }
                if(best>=limit)break;
            }
            for(int j=0;j<Count;j++){
                int index=(start+j*step)%Steps;
                Rays[j,0]=X[index];Rays[j,1]=Y[index];
                Rays[j,2]=Weights[(int)Math.Floor(6.0*j/(Count-1)+.5)];
            }
        }
        // The palette and desktop animation use the very same strokes.
        internal static readonly Color DefaultTint=Color.FromArgb(88,78,71);
        internal void Paint(Graphics g,Color tint,double u){
            double outward=1-(1-u)*(1-u)*(1-u),fade=Math.Max(0,(u-.36)/.64);
            double strength=1-fade*fade*(3-2*fade);
            double radius=5+9*outward;
            double length=(1+4.5*Math.Sin(Math.Min(1,u/.29)*Math.PI*.5))*strength;
            using(var lines=new GraphicsPath())
            using(var rim=new Pen(Color.FromArgb((int)Math.Round(230*strength),Tile.Outline(tint)),4.2f))
            using(var ink=new Pen(Color.FromArgb((int)Math.Round(242*strength),tint.IsEmpty?DefaultTint:tint),2.35f)){
                rim.StartCap=rim.EndCap=ink.StartCap=ink.EndCap=LineCap.Round;
                var rays=Rays;
                for(int i=0;i<Count;i++){
                    double x=rays[i,0],y=rays[i,1],w=rays[i,2];
                    double a=radius+(1-w)*3,b=a+length*w;
                    lines.StartFigure();
                    lines.AddLine((float)(a*x),(float)(a*y),(float)(b*x),(float)(b*y));
                }
                g.DrawPath(rim,lines);g.DrawPath(ink,lines);
            }
        }
    }

    sealed partial class Cat {
        // A click has its own screen position, DPI and clock. Neither the
        // following rig nor the next pointer sample moves this small layer.
        bool clickFeedback=true,impactActive;
        ToolStripMenuItem clickFeedbackItem;
        Point impactOrigin;
        double impactAt,impactScale;
        Layer impactLayer;
        Tile impactTile;
        readonly ImpactFan impactFan=new ImpactFan();
        Point impactPet;
        int impactPetHeight;
        void ClearClickFeedback(){
            impactActive=false;
            if(impactLayer!=null)impactLayer.Hide();
        }
        void DisposeClickFeedback(){
            ClearClickFeedback();
            if(impactLayer!=null){impactLayer.Dispose();impactLayer=null;}
            if(impactTile!=null){impactTile.Dispose();impactTile=null;}
        }
        void MarkClick(Point pt,double now){
            if(!clickFeedback||paused||closing||selection.Active||selecting||drag||
               editing||overText||scene=="resize"||scene=="blocked"){
                ClearClickFeedback();return;
            }
            uint dx,dy;
            impactScale=dpi;
            if(!probe&&Native.GetDpiForMonitor(Native.MonitorFromPoint(pt,2),0,out dx,out dy)==0)
                impactScale=Math.Max(1,Math.Min(3,dx/96.0));
            // Use the last rendered, edge-clamped position. The pursuit
            // target may already have moved to another monitor.
            Rectangle area=Screen.FromPoint(pt).Bounds;
            double k=1/impactScale;
            bool seen=!initial&&impactPetHeight>0;
            impactFan.Choose((pt.X-area.Left)*k,(pt.Y-area.Top)*k,
                (area.Right-1-pt.X)*k,(area.Bottom-1-pt.Y)*k,
                seen?(impactPet.X-pt.X)*k:0,seen?(impactPet.Y-pt.Y)*k:0,
                impactPetHeight*k,hidePointer,scene=="link");
            impactOrigin=pt;impactAt=now;impactActive=true;
        }
        void AuxiliaryPress(Point pt,double now,bool right){
            if(right&&selection.Context(pt,now,dpi)){
                ClearClickFeedback();action="";return;
            }
            MarkClick(pt,now);
            if(right)RequestTap(pt,now,true);
            else Play("both",false);
        }
        void DrawClickFeedback(double now){
            if(!impactActive)return;
            double u=Math.Max(0,(now-impactAt)/260.0);
            if(u>=1||!clickFeedback||paused||closing||drag||selecting||selection.Active||editing||hiddenPointer){
                ClearClickFeedback();return;
            }
            int half=(int)Math.Ceiling(26*impactScale);
            if(impactTile==null||impactTile.X!=half){
                if(impactTile!=null)impactTile.Dispose();
                impactTile=Tile.Surface(half);
            }
            using(var g=Graphics.FromImage(impactTile.View)){
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(half,half);
                g.ScaleTransform((float)impactScale,(float)impactScale);
                impactFan.Paint(g,feedbackTint,u);
            }
            if(probe)return;
            // The secondary layer is click-through and never registers raw input.
            if(impactLayer==null)impactLayer=new Layer(false,true,".Impact");
            impactLayer.Present(impactTile,impactOrigin.X,impactOrigin.Y,255,null,true);
        }
    }
}
