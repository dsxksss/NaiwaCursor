using System;
using System.Drawing;
namespace Lihua {
    internal struct V {
        public double X,Y;
        public V(double x,double y){X=x;Y=y;}
        public static V operator +(V a,V b){return new V(a.X+b.X,a.Y+b.Y);}
        public static V operator -(V a,V b){return new V(a.X-b.X,a.Y-b.Y);}
        public static V operator *(V a,double f){return new V(a.X*f,a.Y*f);}
        public static V Lerp(V a,V b,double t){return a+(b-a)*t;}
        public double Len {get{return Math.Sqrt(X*X+Y*Y);}}
        public PointF Pt {get{return new PointF((float)X,(float)Y);}}
    }
    // The projection constant is shared with AimSpace and the main edition.
    internal static class Skeleton { internal const double Unit=1.84; }
    internal struct P3 {
        public double X,Y,Z;
        public P3(double x,double y,double z){X=x;Y=y;Z=z;}
        public static readonly P3 Up=new P3(0,1,0);
        public static P3 Forward(double yaw){return new P3(Math.Sin(yaw),0,Math.Cos(yaw));}
        public static P3 Right(double yaw){return new P3(Math.Cos(yaw),0,-Math.Sin(yaw));}
        public static P3 operator +(P3 a,P3 b){return new P3(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
        public static P3 operator -(P3 a,P3 b){return new P3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);}
        public static P3 operator *(P3 a,double f){return new P3(a.X*f,a.Y*f,a.Z*f);}
        public static P3 Lerp(P3 a,P3 b,double t){return a+(b-a)*t;}
        public double Dot(P3 b){return X*b.X+Y*b.Y+Z*b.Z;}
        public P3 Cross(P3 b){return new P3(Y*b.Z-Z*b.Y,Z*b.X-X*b.Z,X*b.Y-Y*b.X);}
        public double Len {get{return Math.Sqrt(Dot(this));}}
        public P3 Unit {get{return this*(1/Math.Max(.00001,Len));}}
        public P3 Rotate(P3 axis,double radians){
            double c=Math.Cos(radians);
            return this*c+axis.Cross(this)*Math.Sin(radians)+axis*(axis.Dot(this)*(1-c));
        }
        public static P3 Cubic(P3 a,P3 b,P3 c,P3 d,double t){
            double u=1-t;
            return a*(u*u*u)+b*(3*u*u*t)+c*(3*t*t*u)+d*(t*t*t);
        }
        const double Sin=FollowRig.Sin;
        static readonly double Cos=Math.Sqrt(1-Sin*Sin);
        public double Depth {get{return Z*Cos+Y*Sin;}}
        public V Screen {get{return new V(X,59+Z*Sin-Y*Cos);}}
        public static P3 Unproject(V pixel,double depth){
            double v=pixel.Y-59;
            return new P3(pixel.X,depth*Sin-v*Cos,depth*Cos+v*Sin);
        }
    }
}
