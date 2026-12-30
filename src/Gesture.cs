using System;

namespace Lihua {
    // Alternating straight strokes, measured in display pixels at 100% DPI.
    // Apply the same scale to both axes. Timestamps are in milliseconds.
    internal sealed class Gesture {
        struct Stroke {
            public double start,end,seconds,length,path,dx,dy,cx,cy;
        }
        readonly Stroke[] recent=new Stroke[24];
        int head,used;
        bool seen,tracking,armed,softUsed;
        double rawX,rawY,rawTime,acceptedX,acceptedY;
        double beginX,beginY,beginTime,tipX,tipY,tipTime,path,tipPath;
        double lastChain,hardUntil,softUntil;
        string previous;
        public int Count {get;private set;}
        public double CenterX {get;private set;}
        public double CenterY {get;private set;}
        public double Length {get;private set;}

        public Gesture(){Reset();}
        public void Reset(){
            seen=tracking=softUsed=false;
            armed=true;
            previous="";
            head=used=Count=0;
            CenterX=CenterY=Length=0;
            lastChain=hardUntil=softUntil=double.NegativeInfinity;
        }
        static double Norm(double x,double y){return Math.Sqrt(x*x+y*y);}
        Stroke At(int age){return recent[(head+recent.Length-1-age)%recent.Length];}

        // A reversal only completes a stroke after moving back beyond the
        // noise band. Measure the completed stroke to its extremum.
        bool Add(double x,double y,double now){
            if(!tracking){
                tracking=true;
                beginX=tipX=acceptedX=x;beginY=tipY=acceptedY=y;
                beginTime=tipTime=now;
                path=tipPath=0;
                return false;
            }
            double move=Norm(x-acceptedX,y-acceptedY);
            double dx=tipX-beginX,dy=tipY-beginY,len=Norm(dx,dy);
            if(move<2.5){
                if(len<4)beginTime=now;
                return false;
            }
            path+=move;
            acceptedX=x;acceptedY=y;
            double back=len<4?0:((tipX-x)*dx+(tipY-y)*dy)/len;
            if(back<=0){
                tipX=x;tipY=y;tipTime=now;tipPath=path;
                return false;
            }
            if(back<Math.Max(5,len*.1))return false;
            recent[head]=new Stroke{
                start=beginTime,end=tipTime,seconds=Math.Max(.004,(tipTime-beginTime)*.001),
                length=len,path=tipPath,dx=dx/len,dy=dy/len,
                cx=(beginX+tipX)*.5,cy=(beginY+tipY)*.5
            };
            head=(head+1)%recent.Length;
            used=Math.Min(used+1,recent.Length);
            beginX=tipX;beginY=tipY;beginTime=tipTime;
            tipX=x;tipY=y;tipTime=now;path=tipPath=Norm(x-beginX,y-beginY);
            return true;
        }
        int Chain(double now){
            if(used==0||now-At(0).end>=420)return 0;
            int n=0;
            while(n<used){
                Stroke s=At(n);
                if(s.length<7||s.seconds>.6||s.path>1.27*s.length+(s.length<32?4.5:1.5))break;
                if(n>0){
                    Stroke next=At(n-1);
                    if(s.dx*next.dx+s.dy*next.dy>-.78||next.start-s.end>60)break;
                }
                n++;
            }
            return n;
        }
        bool Fast(){
            if(Count<4)return false;
            double len=0,duration=0,low=double.MaxValue,high=0;
            for(int i=0;i<4;i++){
                Stroke s=At(i);
                if(s.length/s.seconds<420)return false;
                len+=s.length;duration+=s.seconds;
                low=Math.Min(low,s.length);high=Math.Max(high,s.length);
            }
            return duration<=1&&len>=220&&len/duration>=1100&&low>=high*.25;
        }
        bool Gentle(double now){
            double length=0,duration=0,firstPair=0,pairTime=0,low=double.MaxValue,high=0;
            int n=0;
            for(int i=0;i<Count;i++){
                Stroke s=At(i);
                if(now-s.start>=2600||s.length>200||s.seconds<.06)continue;
                // Reject a broken sequence, even if older valid strokes exist.
                if(i!=n)return false;
                n++;
                length+=s.length;duration+=s.seconds;
                if(i<2){firstPair=length;pairTime=duration;}
                if(i<3){low=Math.Min(low,s.length);high=Math.Max(high,s.length);}
            }
            if(n<3||now-At(n-1).start<450||duration/n>.36||low<high*.3)return false;
            double speed=length/duration,pairSpeed=firstPair/pairTime;
            if(speed<40||speed>=1100||pairSpeed>=1100)return false;
            if(Norm(At(0).cx-At(2).cx,At(0).cy-At(2).cy)>=1.1*length/n)return false;
            // Let an accelerating sequence mature into a hard shake.
            if(pairSpeed>1.5*(length-firstPair)/(duration-pairTime))return false;
            double current=Norm(tipX-beginX,tipY-beginY);
            return current<=.6*At(0).length||current/Math.Max(.03,(tipTime-beginTime)*.001)<=1.875*speed;
        }
        // Call once per tick, also while stationary, to update quiet periods
        // and cooldowns. Only changed coordinates become motion samples.
        public string Sample(double x,double y,double nowMs,bool blocked,string state){
            if(previous=="spin"&&state!="spin"){hardUntil=nowMs+1200;armed=false;}
            if(previous=="purr"&&state!="purr")softUntil=nowMs+1200;
            previous=state;
            if(nowMs-lastChain>350){
                Count=0;
                if(nowMs>hardUntil&&state!="spin"&&state!="purr"){
                    armed=true;softUsed=false;
                }
            }
            if(seen&&x==rawX&&y==rawY)return "";
            bool jump=seen&&nowMs-rawTime>70&&Norm(x-rawX,y-rawY)>150;
            rawTime=seen?Math.Max(rawTime,nowMs):nowMs;
            rawX=x;rawY=y;seen=true;
            if(jump){tracking=false;used=head=Count=0;return "";}
            if(!Add(x,y,rawTime))return "";
            Count=Chain(rawTime);
            if(Count==0)return "";
            Stroke a=At(0),b=At(Math.Min(Count-1,1));
            CenterX=(a.cx+b.cx)*.5;
            CenterY=(a.cy+b.cy)*.5;
            Length=Math.Max(a.length,b.length);
            if(Count>=2)lastChain=rawTime;
            if(blocked||!armed||rawTime<hardUntil||state=="spin")return "";
            if(Fast()){
                armed=false;softUsed=true;
                return "spin";
            }
            if(!softUsed&&state!="purr"&&rawTime>=softUntil&&Gentle(rawTime)){
                softUsed=true;
                return "purr";
            }
            return "";
        }
    }
}
