using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lihua {
    // The dial supplies the translation, scale and colour. Keep the contours
    // in one path so the cutouts also work during a translucent transition.
    internal static class DialGlyph {
        static readonly GraphicsPath[] shapes=Build();
        internal static void Draw(Graphics g,int id,Color ink){
            if((uint)id>=shapes.Length||ink.A==0)return;
            using(var brush=new SolidBrush(ink))g.FillPath(brush,shapes[id]);
        }

        static void Oval(GraphicsPath path,float x,float y,float rx,float ry,float tilt){
            using(var oval=new GraphicsPath())
            using(var m=new Matrix()){
                oval.AddEllipse(x-rx,y-ry,2*rx,2*ry);
                m.RotateAt(tilt,new PointF(x,y));
                oval.Transform(m);path.AddPath(oval,false);
            }
        }
        static PointF Towards(PointF from,PointF to,float amount){
            float dx=to.X-from.X,dy=to.Y-from.Y;
            float t=Math.Min(.5f,amount/(float)Math.Sqrt(dx*dx+dy*dy));
            return new PointF(from.X+dx*t,from.Y+dy*t);
        }
        static void Round(GraphicsPath path,float radius,params float[] xy){
            int n=xy.Length/2;
            var pts=new PointF[n];
            for(int i=0;i<n;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);
            path.StartFigure();
            for(int i=0;i<n;i++){
                PointF p=pts[i],a=Towards(p,pts[(i+n-1)%n],radius),b=Towards(p,pts[(i+1)%n],radius);
                path.AddBezier(a,p,p,b);
            }
            path.CloseFigure();
        }
        static void Star(GraphicsPath path,float x,float y,float r){
            float b=r*.22f,h=r*.64f,c=r*.08f;
            path.StartFigure();
            path.AddBezier(x-c,y-r,x-b,y-b,x-h,y-b,x-r,y-c);
            path.AddBezier(x-r,y-c,x-r-c,y,x-r-c,y,x-r,y+c);
            path.AddBezier(x-r,y+c,x-h,y+b,x-b,y+b,x-c,y+r);
            path.AddBezier(x-c,y+r,x,y+r+c,x,y+r+c,x+c,y+r);
            path.AddBezier(x+c,y+r,x+b,y+b,x+h,y+b,x+r,y+c);
            path.AddBezier(x+r,y+c,x+r+c,y,x+r+c,y,x+r,y-c);
            path.AddBezier(x+r,y-c,x+h,y-b,x+b,y-b,x+c,y-r);
            path.AddBezier(x+c,y-r,x,y-r-c,x,y-r-c,x-c,y-r);
            path.CloseFigure();
        }
        static void Bar(GraphicsPath path,float x1,float y1,float x2,float y2,float radius){
            float a=(float)(Math.Atan2(y2-y1,x2-x1)*180/Math.PI);
            float d=radius*2;
            path.StartFigure();
            path.AddArc(x1-radius,y1-radius,d,d,a+90,180);
            path.AddArc(x2-radius,y2-radius,d,d,a-90,180);
            path.CloseFigure();
        }
        static GraphicsPath[] Build(){
            var p=new GraphicsPath[10];
            for(int i=0;i<p.Length;i++)p[i]=new GraphicsPath(FillMode.Alternate);

            // A laughing face with arched eyes and a smiling open mouth.
            p[0].AddEllipse(-11,-11,22,22);
            for(int side=-1;side<=1;side+=2){
                float x=side*4.2f;
                p[0].StartFigure();
                p[0].AddBezier(x-2.7f,-2,x-2.1f,-6,x+2.1f,-6,x+2.7f,-2);
                p[0].AddBezier(x+2.7f,-2,x+2,-3.1f,x-2,-3.1f,x-2.7f,-2);
                p[0].CloseFigure();
            }
            p[0].StartFigure();
            p[0].AddBezier(-6,1,-4,2,4,2,6,1);
            p[0].AddBezier(6,1,4,9,-4,9,-6,1);
            p[0].CloseFigure();

            // Resize
            for(int sign=-1;sign<=1;sign+=2){
                float s=sign;
                Round(p[1],1.1f,0,-10*s,10*s,-10*s,10*s,0,6.7f*s,0,
                    6.7f*s,-4.3f*s,2*s,.4f*s,-.4f*s,-2*s,4.3f*s,-6.7f*s,0,-6.7f*s);
            }

            // Speedometer
            p[2].AddArc(-11,-9,22,22,158,22);
            p[2].AddArc(-11,-9,22,22,180,180);
            p[2].AddArc(-11,-9,22,22,0,22);
            p[2].AddArc(7.115f,3.92f,3.2f,3.2f,22,180);
            p[2].AddArc(-7.8f,-5.8f,15.6f,15.6f,22,-224);
            p[2].AddArc(-10.315f,3.92f,3.2f,3.2f,-22,180);
            p[2].CloseFigure();
            p[2].AddBezier(-2.2f,2.5f,-1,1,3.9f,-2,4.8f,-1.5f);
            p[2].AddBezier(4.8f,-1.5f,5.4f,-.8f,3.2f,4.6f,2.2f,5.9f);
            p[2].AddArc(-2.8f,1.4f,5.6f,5.6f,38,180);
            p[2].CloseFigure();

            // Pointer and interactions
            Round(p[3],1.8f,-10,-11.4f,11.5f,-2.7f,4,0,10.1f,6.4f,
                6.2f,10.2f,.1f,3.7f,-3.4f,11.4f);
            Star(p[4],-2.75f,1.8f,8.5f);
            Star(p[4],6.1f,-6.45f,4.55f);
            Star(p[4],7.6f,7.2f,3.1f);

            // Play
            p[5].AddArc(-10,-10,9,9,180,90);
            p[5].AddArc(1,-10,9,9,270,90);
            p[5].AddArc(1,1,9,9,0,90);
            p[5].AddArc(-10,1,9,9,90,90);
            p[5].CloseFigure();
            Round(p[5],1.8f,-3.2f,-5.9f,6.2f,0,-3.2f,5.9f);

            // Sunrise
            p[6].AddArc(-6.55f,-3.45f,13.1f,13.1f,180,180);
            p[6].CloseFigure();
            for(int i=0;i<=4;i++){
                double a=i*Math.PI/4;
                float x=(float)Math.Cos(a),y=-(float)Math.Sin(a);
                Bar(p[6],8.8f*x,3.1f+8.8f*y,10.6f*x,3.1f+10.6f*y,1.25f);
            }
            Bar(p[6],-9.5f,7,9.5f,7,1.5f);

            // Two opposing controls
            for(int side=-1;side<=1;side+=2){
                float y=side*5;
                Bar(p[7],-9.6f*side,y,-1.7f*side,y,1.55f);
                p[7].AddEllipse(5.5f*side-4.25f,y-4.25f,8.5f,8.5f);
                p[7].AddEllipse(5.5f*side-1.65f,y-1.65f,3.3f,3.3f);
            }

            // Rounded head, two wide eyes and a plump belly.
            var badge=p[8];
            badge.StartFigure();
            badge.AddBezier(-5,-7,-4,-13,4,-13,5,-7);
            badge.AddBezier(5,-7,6,-3,10,0,10,5);
            badge.AddBezier(10,5,10,13,-10,13,-10,5);
            badge.AddBezier(-10,5,-10,0,-6,-3,-5,-7);
            badge.CloseFigure();
            badge.AddEllipse(-4.1f,-7.7f,2.9f,3.1f);
            badge.AddEllipse(1.2f,-7.7f,2.9f,3.1f);
            badge.AddEllipse(-5.5f,.2f,11,8);
            Round(p[9],1.5f,-11,.2f,-8.3f,-2.6f,-3.1f,2.8f,
                8.3f,-8.5f,11,-5.8f,-3.1f,8.4f);
            return p;
        }
    }
}
