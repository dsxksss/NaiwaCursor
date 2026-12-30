using System;

namespace Lihua {
    internal sealed partial class Naiwa {
        internal bool Bones;
        internal string Name {get;private set;}
        double time,phase,idle,heading,walk,gestureTime,travel;
        double bend,squat,breath,puff,joy,sway,hand,spread,mouth,lids,hold,down,reach;
        readonly double[] wave=new double[2],waveArc=new double[2];
        string gesture="";
        bool started,looped,hovering,joinedRoll,queuedRoll;
        double release,previous;
        double stride,run,ground,hips,bodyTurn,armSwing,stopAge,handPose;
        Random moodRandom=new Random(Guid.NewGuid().GetHashCode());
        string idleMood="",previousMood="",forcedIdle="";
        double sad,sigh,avoidBlend,asideTime,tearTime,stepX,stepZ;
        double rollAngle,curlRoll,rollClock,rollAge,rollSide,rollLanding;
        int rollSign,nextSign;
        const double RollStart=.17,RollPeriod=.78,RollFinish=.22;
        double spinTime=10,spinYaw;
        double shakeHead,typing,waiting,pointing,stretchOut,waking,doze,twist,stretch;
        double Bound(double from,double to,double gap){
            return from+Math.Max(-gap,Math.Min(gap,to-from));
        }
        static double Smooth(double value,double target,double dt,double duration){
            return Mix(value,target,1-Math.Exp(-dt/duration));
        }
        // Keep all the existing laugh beats, including the fall, on their
        // own clock. The preparatory breath only delays this clock.
        internal const double LaughLead=1.32;
        const double Cycle=18.45+LaughLead,SadCycle=7.85;
        double cheekAir,lipSeal,squint,laughTime;
        static double Window(double t,double a,double b,double c,double d){return Ease(a,b,t)*(1-Ease(c,d,t));}
        static double Turn(double a){return Math.Atan2(Sin(a),Cos(a));}
        internal void Reset(double yaw){
            ResetSlap();
            ResetPerformance();
            cheekAir=lipSeal=squint=laughTime=0;
            time=phase=idle=walk=gestureTime=travel=release=previous=reach=0;
            spinTime=10;spinYaw=0;
            idleMood=previousMood=forcedIdle="";sad=sigh=avoidBlend=asideTime=tearTime=0;
            stepX=0;stepZ=1;
            rollAge=10;rollAngle=rollClock=curlRoll=rollLanding=0;
            rollSign=nextSign=0;
            hovering=joinedRoll=queuedRoll=false;
            shakeHead=typing=waiting=pointing=stretchOut=waking=doze=twist=stretch=0;
            hold=handPose=armUp[0]=armUp[1]=wave[0]=wave[1]=waveArc[0]=waveArc[1]=run=stopAge=0;
            looped=false;heading=yaw;down=0;gesture="";started=true;Name="idle";
        }
        internal void Scroll(double amount){
            if(amount==0)return;
            rollAge=0;
            nextSign=amount>0?1:-1;
            if(rollSign!=0){
                if(rollClock>=RollPeriod)queuedRoll=true;
                return;
            }
            // Start from a balanced stance. Finish rising if the wheel
            // interrupts the last part of the laughing animation.
            heading+=spinYaw;spinTime=10;spinYaw=0;
            joinedRoll=queuedRoll=false;
            rollSide=Sin(heading)>0?1:-1;
            rollSign=nextSign;
            rollClock=-RollStart-Math.Max(.32*down,.12*Math.Max(joy,sad));
            gesture="";
        }
        internal void Hover(string key){
            if(hovering){gesture="";hovering=false;}
            if(String.IsNullOrEmpty(key)||gesture!=""||rollSign!=0||Slapping||idleMood!="")return;
            Trigger(key);hovering=true;
        }
        internal void Trigger(string key){
            if(String.IsNullOrEmpty(key))return;
            hovering=false;
            if(key=="roll"){Scroll(120);return;}
            if(key=="laugh"||key=="sad"){
                forcedIdle=key;
                if(rollSign==0){
                    idle=1.07;idleMood=key;forcedIdle="";release=0;
                }
                gesture="";return;
            }
            if(key==gesture&&gestureTime<Duration(key)-.1)return;
            gesture=key;gestureTime=0;
        }
        // A stride is measured in the same units as the mesh. While the
        // planted leg sweeps back its travel cancels the actor's displacement.
        // The other leg clears the ground and swings past the supporting one.
        void StepCycle(double distance,double dt,double suppress){
            // Measure the stop threshold in body lengths per second, not
            // pixels per frame. A slow walk must work at 144 Hz too.
            stopAge=distance>dt*.014?0:stopAge+dt;
            double cruising=Ease(.10,1.08,travel);
            run=Smooth(run,Ease(.85,2.55,travel),dt,.065);
            double target=Ease(.009,.20,travel)*(1-Ease(.01,.10,stopAge));
            walk=Smooth(walk,target*(1-suppress),dt,target>walk?.04:.045);
            // At low speed shorten the step instead of leaving a foot
            // hovering for a whole second. At sprint speed shorten stance
            // time to keep the same leg span as cadence approaches its cap.
            double normal=12.3+11.5*cruising+19.4*run;
            double cadence=4.98+1.23*run+1.05*Ease(2.7,5.6,travel);
            stride=Mix(7.2,normal,Ease(.08,.56,travel));
            stride=Math.Max(stride,Math.Min(81,travel/(.009*cadence)));
            ground=(1.035-.385*run)*Math.Min(1,normal/stride);
            double stepLength=Math.Max(.22,walk)*stride;
            double steps=Math.Min(dt*cadence,distance/(.009*stepLength));
            phase=(phase+PI*steps*(1-suppress))%Tau;
            double weight=walk*(1-suppress);
            hips=-Sin(phase)*weight*(1.45-.55*run);
            armSwing=Cos(phase-.24)*weight;
            bodyTurn=armSwing*(.07+.046*run);
        }
        // Each notch starts a complete somersault. A stream sustains the
        // tuck, with direction changes accepted only on crossing upright.
        bool UpdateWheel(double dt,bool drag){
            if(rollSign==0)return false;
            rollAge+=dt;
            rollClock+=dt;
            if(drag){rollAge=10;nextSign=rollSign;queuedRoll=false;}
            // Once the feet start to extend, finish the landing. A fresh
            // wheel event here queues a tuck instead of rewinding the clock.
            if(rollClock>=RollPeriod&&rollClock-dt<RollPeriod&&(rollAge<.21||nextSign!=rollSign)){
                rollClock-=RollPeriod;
                rollSign=nextSign;
                joinedRoll=true;
            }
            if(rollClock>=RollPeriod+RollFinish){
                rollSign=0;rollAngle=curlRoll=rollLanding=0;
                if(queuedRoll){Scroll(nextSign);return true;}
                return false;
            }
            double t=Sat(rollClock/RollPeriod);
            double turn=t-.57*Sin(Tau*t)/Tau;
            rollAngle=rollSign*Tau*turn;
            double target=(joinedRoll?1:Ease(-RollStart,.14,rollClock))*(1-Ease(RollPeriod,RollPeriod+RollFinish-.045,rollClock));
            curlRoll=Bound(curlRoll,target,dt*6.6);
            rollLanding=Window(rollClock-RollPeriod,0,.068,.092,RollFinish);
            return true;
        }
        internal Tile Draw(int h,double subX,double subY,double dt,double yaw,double dx,double dy,bool active,bool drag,string clip){
            if(!started)Reset(yaw);
            dt=Math.Max(.00001,Math.Min(.08,dt));time+=dt;gestureTime+=dt;
            double distance=Math.Sqrt(dx*dx+dy*dy)/Math.Max(1,h);
            double rate=distance/dt;
            travel=Mix(travel,Math.Min(12,rate),1-Math.Exp(-dt/.055));
            bool moving=travel>.13||distance>.007;
            bool busy=clip=="load";
            bool rolling=UpdateWheel(dt,drag);
            if(rolling||drag||busy||clip=="avoid")CancelSlap();
            AdvanceSlap(dt);
            // A quick backstep lasts only a few frames. Give it time to read,
            // but do not latch the expression on an ordinary parked cursor.
            if(clip=="aside"&&!active&&gesture==""&&idleMood=="")asideTime=.66;
            else asideTime=Math.Max(0,asideTime-dt);
            if(active||drag||busy||rolling||clip=="avoid"||gesture!=""||idleMood!="")asideTime=0;
            bool avoiding=(clip=="avoid"||asideTime>0)&&!drag&&!rolling;
            if(avoiding){
                gesture="";forcedIdle="";
                if(idle>0&&idle<=1.07){idle=0;idleMood="";}
            }
            bool playing=gesture!=""&&gestureTime<Duration(gesture);
            if(!playing||drag||rolling||busy||
               (moving&&(gesture=="sleep"||gesture=="type"||gesture=="wake"||gesture=="stretch"))){
                gesture="";playing=hovering=false;
            }
            bool interrupt=avoiding||active||drag||busy||playing||moving||rolling||Slapping;
            if(interrupt){
                if(idle>.86&&idleMood!=""){previous=idle;previousMood=idleMood;release=1;}
                idle=0;looped=false;idleMood="";
            }else{
                idle+=dt;
                double duration=idleMood=="sad"?SadCycle:Cycle;
                if(idle>=duration){looped=true;idle-=duration;idleMood="";}
                if(idleMood==""&&idle>=.86){
                    idleMood=forcedIdle!=""?forcedIdle:moodRandom.Next(2)==0?"laugh":"sad";
                    forcedIdle="";
                }
            }
            if(release>0)release=Math.Max(0,release-dt/(previous>12.33+LaughLead&&previous<18.22+LaughLead?.43:.245));
            double elapsed=release>0?previous:idle;
            double weight=release>0?Ease(0,1,release):1;
            string mood=release>0?previousMood:idleMood;
            double fade=mood=="laugh"?weight:0;
            laughTime=elapsed-LaughLead;
            double t=mood=="laugh"?laughTime:elapsed;
            // Seal the lips, fill the cheeks, catch twice, then let go.
            // The little shoulder catches are irregular and die out before
            // the first open-mouth beat. A click fades the whole pose.
            double catchBreath=Window(elapsed,1.60,1.70,1.71,1.84)
                +.72*Window(elapsed,1.96,2.035,2.05,2.14);
            lipSeal=Window(elapsed,1.07,1.40,2.20,2.41)*fade;
            cheekAir=Window(elapsed,1.14,1.54,2.24,2.64)*fade*(1-.057*catchBreath);
            squint=Window(elapsed,1.10,1.51,2.36,2.61)*fade;
            // Reading has no idle timeout. Keep the face on while walking
            // aside, through focus refreshes and the post-selection grace.
            double idleSad=mood=="sad"?Window(t,1.035,1.86,6.73,7.62)*weight:0;
            if(avoiding)avoidBlend=Math.Max(avoidBlend,idleSad);
            avoidBlend=Bound(avoidBlend,avoiding?1:0,dt/(avoiding?.315:.225));
            double shy=Ease(0,1,avoidBlend)*(1-Ease(.06,.65,fade));
            sad=Math.Max(idleSad,shy);
            tearTime=sad>0?tearTime+dt:0;
            double breathTime=1.035+tearTime;
            double cycleTime=1.035+tearTime%5.64;
            sigh=sad*(.26*Sin(3.7*breathTime)+.74*Window(cycleTime,2.55,3.35,3.6,4.45)+.52*Window(cycleTime,5.18,5.9,6.03,6.52));
            double face=looped?1:Ease(.04,.66,idle);
            double still=idleMood=="sad"?Mix(-.96,-.46,Ease(.88,1.65,idle))+.012*Sin(1.6*t)*sad:
                -.56-.40*(1-Window(idle,.92,1.64,17.46+LaughLead,18.32+LaughLead));
            if(idleMood=="laugh")still=Mix(still,-.20,Window(idle,.86,1.10,2.20,2.95));
            if(idleMood=="sad")still=Mix(still,-.96,Ease(6.78,7.68,idle));
            double toward=Mix(yaw,yaw+Turn(still-yaw),face);
            // Turn into the greeting at the normal bounded turning rate.
            // A wave should not hide behind the face at a side-on angle.
            bool greeting=(gesture=="left"||gesture=="right"||gesture=="both")&&!moving&&!drag&&!busy;
            if(greeting)toward=-.10;
            // Rise from a fall before making a large turn toward the pointer.
            double turn=1-Math.Exp(-dt/(moving?.068:.135));
            if(avoiding){
                if(distance>.0005){
                    double len=Math.Sqrt(dx*dx+dy*dy);
                    stepX=Smooth(stepX,dx/len,dt,.047);
                    stepZ=Smooth(stepZ,dy/len,dt,.047);
                }
                toward=-.46+.012*Sin(1.6*time);
            }
            if(rolling)toward=1.10*rollSide;
            AdvanceTurn(playing);
            double error=Turn(toward-heading);
            // Lead a running turn with the eyes and chest, then settle the
            // hips. Ignore the idle camera turn and the text sidestep.
            bool steer=moving&&!avoiding&&!Slapping&&!rolling&&spinTime>=1.32;
            lookAhead=Smooth(lookAhead,steer?Bound(0,error*1.7,1)*walk:0,dt,.069);
            heading+=Bound(0,error*(rolling?1-Math.Exp(-dt/.095):turn),dt*10.4)*(1-Ease(.08,.81,down)*.98);
            double head=Window(t,6.25,6.96,7.88,8.53)*fade;
            double fold1=Window(t,3.25,3.88,4.21,4.69);
            double fold2=Window(t,8.72,9.35,9.82,10.31);
            double fold=(fold1+fold2)*fade;
            double arch=(Window(t,1.13,1.7,3.15,3.78)+Window(t,9.88,10.43,11.36,12.14))*fade;
            double grin=Window(t,11.45,11.84,12.25,12.65)*fade;
            double fall=Window(t,12.16,12.52,12.58,13.06)*fade;
            double falling=Window(t,12.42,13.26,17.39,18.21)*fade;
            down=falling;
            double tuck=Math.Max(Ease(0,.55,down),curlRoll);
            StepCycle(distance,dt,tuck);
            double gait=walk*(1-tuck);
            joy=(Window(t,1.04,1.48,11.58,12.12)+Window(t,12.29,12.64,17.56,18.18))*fade;
            double beat=Sin(21.2*t+.61*Sin(t*4.4)),pulse=Sin(t*5.85);
            double shake=joy*(.65*beat+.35*pulse);
            double bank=-down*(1.866+.023*beat*joy)+.022*shake*(1-tuck)-.024*sad;
            double angle=heading+spinYaw+.095*joy*Sin(t*3.2)+.02*fold+.18*arch+.13*head;
            // Turn to a readable three-quarter view before the shoulder
            // reaches the floor. Unwrap across +/- pi once, not every frame.
            double sideYaw=-.34+.09*joy*Sin(t*3.2);
            angle+=Turn(sideYaw-angle)*Ease(.001,.77,down);
            double hop=gait*Cos(2*phase-.52);
            bend=.032*Sin(time*2.6)+(.062+.136*run)*gait-.115*joy-.436*arch+.632*fold+.036*shake+.11*head+.245*down;
            squat=1.4+9.5*fold+4.9*head+6.5*fall+joy*(1.7-1.15*shake)+gait*(.5+1.55*run)+hop*(1.18+1.01*run)+down*3;
            breath=.47*Sin(time*2.6)+1.45*shake;
            puff=.23*Sin(time*2.6)+joy*(.55+.32*beat)+.35*arch;
            double hitch=catchBreath*cheekAir;
            bend+=-.135*cheekAir+.033*hitch;
            squat+=1.3*hitch+2.1*Window(elapsed,2.11,2.28,2.32,2.59)*fade;
            breath+=1.52*cheekAir+.28*hitch;
            puff+=.44*cheekAir;
            sway=joy*(.7*beat+1.05*pulse)+hips*.57;
            hand=4.65*arch-7.3*fold+2.2*shake+Sin(time*2.6)*.5+4*down;
            spread=.12+joy*(.27+.50*beat)+1.24*arch-1.47*fold+1.61*down;
            mouth=Sat(joy*(.88+.095*beat+.048*pulse-.035*fold)+.20*grin);
            double blink=Window(time%4.35,.29,.36,.40,.50);
            // The pauses between bursts, the fall and the kicks are part
            // of the same closed-eye performance. Blink again once upright.
            double laughing=Window(t,.82,1.025,18.22,18.41)*Ease(.01,.36,fade);
            // Close the last sliver directly from the squint. Taking the
            // larger of two envelopes would reopen the eyes at the crossover.
            lids=Mix(Math.Max(blink*(1-squint),.68*squint+.065*hitch),1,laughing);
            // Raise both arms together for the salute. Only a one-handed
            // greeting swings at the elbow; the wrist follows the same beat.
            double facing=greeting?Ease(-.57,.72,Cos(heading)):1;
            double greet=Window(gestureTime,0,.225,.77,1.02)*(1-tuck)*facing;
            double beatAngle=Sin((gestureTime-.23)*Tau*3.16);
            for(int i=0;i<2;i++){
                bool waving=gesture==(i==0?"left":"right");
                double lift=gesture=="both"?Window(gestureTime,0,.22,.68,1.02)*(1-tuck)*facing:0;
                if(gesture=="wake")lift=Window(gestureTime-i*.10,.26,.78,.95,1.50)*(1-tuck)*(1-.16*i);
                wave[i]=Smooth(wave[i],waving?greet:lift,dt,.046);
                if(wave[i]<.0001)wave[i]=0;
                waveArc[i]=Smooth(waveArc[i],waving?beatAngle*greet:0,dt,.022);
            }
            Perform(dt,1-tuck,busy,drag,head);
            // Only a laugh calls for a belly hold. A roll has its own arm targets.
            handPose=Smooth(handPose,Math.Max(Ease(0,.55,down),Window(t,.32,1.30,17.75,18.33)*fade*(1-Ease(.01,.5,gait))),dt,moving?.038:.062);
            hold=handPose*(1-reach)*(1-curlRoll);
            bend+=.407*sad+.025*sigh;
            squat+=2.1*sad+.8*sigh;
            breath-=1.1*sigh;
            puff+=.27*sad;
            // Round the back, then compress the knees once more on landing.
            squat+=curlRoll*9.8+rollLanding*2.9;
            bend=Mix(bend,1.06,curlRoll);
            mouth=Mix(mouth,.032,curlRoll);
            SlapPose(ref angle,ref bank);
            Name=drag?"drag":busy?"load":rolling?"roll":Slapping&&!TapAborted?"slap":playing?gesture:moving?(travel>1.65?"run":"walk"):
                 avoiding?"sad":idle>=1.03&&idle<(idleMood=="sad"?7.62:18.22+LaughLead)?idleMood:"idle";
            return Render(h,subX,subY,angle,bank);
        }
    }
}
