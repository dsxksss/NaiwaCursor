using System;

namespace Lihua {
    internal sealed partial class Naiwa {
        // Each gesture owns its rhythm. Sample the gesture clock rather than
        // the global breathing clock so an action never starts mid-stroke.
        internal static double Duration(string key){
            switch(key){
                case "stretch":return 1.9;
                case "sleep":return 3.3;
                case "wake":return 1.65;
                case "spin":return 1.32;
                case "purr":case "load":return 1.6;
                case "type":return 1.48;
                case "resize":return 1.34;
                case "blocked":return 1.18;
                default:return 1.02;
            }
        }

        // The tray owns a separate rig. Finish a somersault or rise from
        // the floor before handing it the next gesture, without a pose reset.
        internal double PrepareStage(){
            bool switching=gesture!="";
            gesture=forcedIdle="";
            heading+=Turn(spinYaw);spinYaw=0;spinTime=10;
            if(rollSign!=0){
                nextSign=rollSign;queuedRoll=false;rollAge=10;
                return RollPeriod+RollFinish-rollClock+.025;
            }
            if(down>.001)return .48;
            if(idleMood!=""||release>.001)return .28;
            return switching&&doze<.1?.11:0;
        }

        double headTurn,rock,shrug,nod,drawBack,press,scan,loadAge,weightShift,dragDrive;
        double pivot,pivotLead,coil,brake,lookAhead;
        readonly double[] keyStroke=new double[2],stepArc=new double[2],stepLift=new double[2],overhead=new double[2];

        void ResetPerformance(){
            headTurn=rock=shrug=nod=drawBack=press=scan=loadAge=weightShift=dragDrive=0;
            pivot=pivotLead=coil=brake=lookAhead=0;
            for(int i=0;i<2;i++)keyStroke[i]=stepArc[i]=stepLift[i]=overhead[i]=0;
        }

        void AdvanceTurn(bool playing){
            if(!playing||gesture!="spin"){
                // Keep the orientation reached on the interruption frame.
                heading+=Turn(spinYaw);spinYaw=0;spinTime=10;
                return;
            }
            spinTime=gestureTime;
            spinYaw=Tau*Ease(.15,1.07,spinTime)-.28*Window(spinTime,0,.15,.15,.48)
                +.12*Window(spinTime,.79,1.075,1.075,1.32);
        }
        void TurnSteps(double dt,double free){
            bool spinning=gesture=="spin";
            double turn=Ease(.15,1.07,spinTime);
            double amplitude=Window(spinTime,.05,.29,.94,1.24)*free;
            pivot=Smooth(pivot,amplitude,dt,.044);
            coil=Smooth(coil,Window(spinTime,0,.13,.155,.37)*free,dt,.037);
            brake=Smooth(brake,Window(spinTime,.87,1.04,1.09,1.30)*free,dt,.035);
            pivotLead=Smooth(pivotLead,amplitude*Sin(turn*3*Tau),dt,.026);
            // Six weight transfers per revolution. The planted sole turns
            // against the pelvis. Lift the opposite foot to pass it.
            for(int i=0;i<2;i++){
                double q=(turn*6+i)%2;
                double swing=q<=1?0:Sin(PI*(q-1));
                double blend=amplitude*(1-walk);
                if(spinning){
                    stepArc[i]=(.5-q+2*Ease(1,2,q))*Tau/6*blend;
                    stepLift[i]=swing*swing*blend;
                }else{
                    stepArc[i]=Smooth(stepArc[i],0,dt,.06);
                    stepLift[i]=Smooth(stepLift[i],0,dt,.055);
                }
            }
        }
        void PivotStep(int i,int s,ref Vec ankle,ref Vec joint,ref Vec f){
            double q=stepArc[i],lift=stepLift[i];
            if(Math.Abs(q)+lift<.0001)return;
            double x=ankle.x;
            Vec shift=V(x*(Cos(q)-1)-s*1.55*lift,5.8*lift,-x*Sin(q));
            ankle+=shift;
            joint+=shift*.55+V(0,.6,3.2)*lift;
            f=V(f.x*Cos(q)+f.z*Sin(q),f.y-.14*lift,f.z*Cos(q)-f.x*Sin(q)).Unit();
        }

        // Swing both links on arcs. Linear interpolation of shoulder-height
        // and overhead poses brings the wrist back through the elbow.
        void RaiseArm(int s,double q,Vec sh,ref Vec at,ref Vec mid){
            double arc=Sin(PI*q);
            double upper=Mix(-.97,1.20,q),lower=Mix(-1.51,2.10,q+.08*arc);
            Vec arm=V(s*Cos(upper),Sin(upper),.09-.19*q+.10*arc).Unit()*(17.8+.6*q);
            Vec fore=V(s*Cos(lower),Sin(lower),.20-.33*q+.60*arc).Unit()*(14.7+2.1*q);
            Vec elbowBias=mid-sh-V(s*10,-14.6,1.6);
            Vec palmBias=at-mid-V(s*.9,-14.4,2.9);
            mid=sh+arm+elbowBias*(1-q);
            at=mid+fore+palmBias*(1-q);
        }
        // Keep the wrist on its prescribed path and solve for the elbow.
        // A sideward pole guides it around the belly as the palm passes by.
        void GuideElbow(int s,double weight,double temple,Vec sh,ref Vec at,ref Vec mid){
            if(weight<.001)return;
            at=Outside(at,2.73);
            Vec line=at-sh,axis=line.Unit();
            Vec pole=V(s,-.76,.05+.69*temple);
            Vec outward=(pole-axis*axis.Dot(pole)).Unit();
            double length=Math.Sqrt(line.Dot(line));
            double forward=length*.5+28/Math.Max(2,length);
            double offset=Math.Sqrt(Math.Max(2,17*17-forward*forward));
            mid=Mix(mid,sh+axis*forward+outward*offset,Ease(0,.33,weight));
        }

        void Perform(double dt,double free,bool busy,bool drag,double head){
            double a=gestureTime;
            TurnSteps(dt,free);
            bool rising=gesture=="wake",sleeping=gesture=="sleep";
            double sleepy=sleeping?Window(a,0,.63,2.73,3.30):
                rising?1-Ease(.21,.81,a):0;
            doze=Smooth(doze,sleepy*free,dt,rising?.096:.055);
            nod=Smooth(nod,sleeping?free*(Window(a,.42,.8,.84,1.23)+.61*Window(a,1.7,2.15,2.18,2.69)):0,dt,.07);
            waking=Smooth(waking,rising?Window(a,.23,.69,.93,1.44)*free:0,dt,.072);
            stretch=Smooth(stretch,gesture=="stretch"?Window(a,.11,.73,1.14,1.79)*free:0,dt,.064);
            drawBack=Smooth(drawBack,gesture=="stretch"?Window(a,0,.16,.17,.49)*free:0,dt,.045);
            // The second arm catches up after the shoulders have risen.
            for(int i=0;i<2;i++){
                double lift=gesture=="stretch"?Window(a-.093*i,.11,.70,1.12,1.72)*free:0;
                armUp[i]=head*free;
                overhead[i]=Smooth(overhead[i],lift,dt,.045);
            }
            twist=Smooth(twist,gesture=="purr"?Window(a,0,.23,1.16,1.57)*free:0,dt,.055);
            double swayBeat=Sin((a-.09)*8.95+.25*Sin(a*4.5));
            rock=Smooth(rock,gesture=="purr"?twist*swayBeat:0,dt,.072);
            weightShift=Smooth(weightShift,rock,dt,.10);
            shakeHead=Smooth(shakeHead,gesture=="blocked"?Window(a,0,.18,.77,1.13)*free:0,dt,.045);
            double no=gesture=="blocked"?shakeHead*Sin((a-.07)*14.4)*(1-.58*Ease(.37,1.09,a)):0;
            shrug=Smooth(shrug,no,dt,.09);

            pointing=Smooth(pointing,gesture=="link"?Window(a,0,.275,.60,.97)*free:0,dt,.05);
            press=Smooth(press,gesture=="link"?Window(a,.26,.42,.48,.69)*free:0,dt,.033);
            stretchOut=Smooth(stretchOut,gesture=="resize"?Window(a,0,.29,.83,1.3)*free:0,dt,.055);
            typing=Smooth(typing,gesture=="type"?Window(a,0,.29,1.10,1.46)*free:0,dt,.056);
            // Three uneven pairs of keystrokes, with a short thinking pause.
            for(int i=0;i<2;i++){
                double k=a-.122*i;
                double hit=Window(k,.23,.31,.328,.412)+.81*Window(k,.488,.56,.57,.67)
                    +Window(k,.817,.913,.938,1.045);
                keyStroke[i]=Smooth(keyStroke[i],gesture=="type"?hit*typing:0,dt,.021);
            }
            if(busy)loadAge+=dt;else if(gesture=="load")loadAge=a;else loadAge=0;
            double checking=busy?Ease(0,.36,loadAge):gesture=="load"?Window(a,.02,.41,1.09,1.55):0;
            waiting=Smooth(waiting,checking*free,dt,.075);
            scan=Smooth(scan,checking*free*Sin(7.8*loadAge-.8),dt,.08);
            reach=Smooth(reach,drag?free:0,dt,.073);
            dragDrive=Smooth(dragDrive,reach*Ease(.05,1.9,travel),dt,.105);

            hips+=2.65*weightShift-1.65*pivotLead;
            sway+=5.45*rock+1.6*shrug-1.9*press+1.75*waiting-1.1*pivotLead+1.68*lookAhead;
            bodyTurn+=.19*weightShift+.11*shrug-.16*coil+.17*brake+.095*pivot-.10*pointing+.071*lookAhead;
            headTurn=Smooth(headTurn,.47*no+.16*rock+.115*scan-.14*waiting-.10*pointing+.11*pivot+.175*lookAhead,dt,.03);
            bend+=.29*doze+.15*nod-.17*waking+.128*drawBack-.185*stretch
                +.12*typing+.052*press+.077*reach+.067*dragDrive+.084*coil+.11*brake-.049*twist;
            squat+=6.7*doze+1.85*nod-1.63*waking+3.2*drawBack-1.55*stretch
                +1.05*typing+.74*press+1.35*dragDrive+.94*rock*rock+3.9*coil-1.2*pivot+3.9*brake;
            breath+=.84*doze*Sin(time*3.15)+.8*stretch+.68*waking-.39*(keyStroke[0]+keyStroke[1]);
            puff+=.19*stretch+.23*waking+.10*doze*Sin(time*3.15);
            lids=Math.Max(lids,Math.Max(Math.Max(twist,Ease(.19,.73,doze+waking)),.94*stretch));
            mouth=Math.Max(mouth,.45*waking+.065*stretch);
        }
    }
}
