using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lihua {
    internal sealed partial class Naiwa {
        // Coordinates in model units (height 100); +Y up, +Z forward.
        // Elliptical sections sweep from the pelvis to the crown. Bending
        // the upper spine also moves the face, bib and hand contacts.
        struct Ring {
            internal Vec c,z;
            internal double width;
            internal Vec At(double sn,double cs){return c+X*(width*sn)+z*cs;}
        }
        readonly Ring[] rings=new Ring[76];
        static readonly double[] heights={25,26,29,34,41,49,56,63,68,73,78,83,88,91,94,97,99,100};
        static readonly double[] widths={.4,7.2,13.2,17.9,20.9,22.7,21.35,19.7,17.8,15.2,12.52,10.7,10.2,9.9,9.0,6.7,4.0,.1};
        static readonly double[] depths={.6,7.4,13.9,18.9,23.3,24.75,23.6,21.1,18.7,15.5,12.36,10.9,10.5,10.2,9.2,6.9,4.1,.1};
        static readonly double[] forward={0,0,.4,1.2,2.2,3,3,1.9,1,.1,0,1,2.2,2.6,3,3,3,3};
        static double Curve(double[] v,int i,double t){
            double a=v[i],b=v[i+1],da=i==0?b-a:(b-v[i-1])*.5,db=i+2==v.Length?b-a:(v[i+2]-a)*.5;
            return a+t*(da+t*(3*(b-a)-2*da-db+t*(2*(a-b)+da+db)));
        }
        Vec Skin(double y,double angle,double raise){
            angle+=Ease(66,76,y)*headTurn+bodyTurn*Ease(50,65,y);
            double u=Math.Max(0,Math.Min(75,y-25));int k=Math.Min(74,(int)u);
            double s=Sin(angle),c=Cos(angle);
            Vec p=Mix(rings[k].At(s,c),rings[k+1].At(s,c),u-k);
            return p+(X*s+rings[k].z.Unit()*c)*raise;
        }
        void Shape(){
            int j=0;
            for(int k=0;k<=75;k++){
                double y=k+25;
                while(y>heights[j+1])j++;
                double t=(y-heights[j])/(heights[j+1]-heights[j]);
                double waist=1-Ease(51,76,y),upper=Ease(48,91,y);
                double slope=bend*Ease(56,85,y);
                double sn=Sin(slope),cs=Cos(slope);
                double depth=Curve(depths,j,t)*(1+puff*.055*waist);
                double centerZ=Curve(forward,j,t);
                double rise=y-squat+breath*upper+(y-57)*(cs-1)*upper;
                double advance=sn*(y-54)*upper+centerZ+3.2*puff*waist;
                // Bend the spine on an arc as the knees draw up. The neck
                // keeps its length and the chin folds toward the chest.
                if(curlRoll>0){
                    double arc=Math.Max(0,y-60)/23.5;
                    double back=Math.Min(y,60)+23.5*Sin(arc)-squat;
                    rise=Mix(rise,back,curlRoll);
                    advance=Mix(advance,(y<60?centerZ:2.65)+23.5*(1-Cos(arc)),curlRoll);
                    double tilt=Mix(slope,arc,curlRoll);
                    sn=Sin(tilt);cs=Cos(tilt);
                }
                Ring baseRing=new Ring{
                    c=V(sway*upper+hips*(1-upper),rise,advance),width=Curve(widths,j,t)*(1+.033*puff*waist),
                    z=V(0,-sn*depth,cs*depth)};
                if(cheekAir>0&&y>=71&&y<99){
                    // Inflate the face mesh itself. The eyes and lips sample
                    // these same sections, so they stay on the raised cheeks.
                    double d=(y-83.85)/4.02;
                    double air=cheekAir*Math.Exp(-.5*d*d)*Window(y,71,76,95,99);
                    baseRing.width+=3.56*air;
                    double chin=cheekAir*Window(y,71,81.7,82,97);
                    baseRing.c+=Z*(1.25*air+2.75*chin);
                    baseRing.z+=V(0,-sn,cs)*(1.65*air+1.76*chin);
                }
                if(sad>0&&y>49){
                    // A single continuous shoulder-to-crown sweep. Its back
                    // edge follows one curve instead of stacked neck bulges.
                    double f=sad*Ease(52,68,y);
                    double d=100-y,root=Math.Sqrt(d);
                    double rear=-9+6.5*root-.97*d+.022*d*d+.68*Window(d,14,23,25,33);
                    double chin=-9-6.5*root+.92*d+3.2*Ease(12,22,d)-6*Ease(24,36,d);
                    double half=Math.Max(.1,(rear-chin)*.5);
                    double front=16.3-14.7*Ease(0,42,d);
                    double center=(rear+chin)*.5;
                    Vec section=V(.896*center+.444*front,95.5-squat-.915*d+breath*upper,
                                  -.444*center+.896*front);
                    double radius=half*(.88+.15*Ease(13,39,d));
                    double width=Math.Sqrt(half*half-.197*radius*radius)/.896;
                    baseRing.c=Mix(baseRing.c,section,f);
                    baseRing.width=Mix(baseRing.width,width,f);
                    baseRing.z=Mix(baseRing.z,Z*radius,f);
                }
                rings[k]=baseRing;
            }
        }
        int segments;
        const int Sides=48;
        static readonly double[] arcX=new double[Sides+1],arcZ=new double[Sides+1];
        static readonly double[] smallX=new double[33],smallZ=new double[33];
        static Naiwa(){
            for(int i=0;i<=32;i++){double a=Tau*i/32-PI;smallX[i]=Sin(a);smallZ[i]=Cos(a);}
            for(int i=0;i<=Sides;i++){double a=Tau*i/Sides-PI;arcX[i]=Sin(a);arcZ[i]=Cos(a);}
        }
        // At close range a single strip between the last two rings makes
        // the crown a cone. Follow the tangent of a rounded cap instead.
        void Crown(ref int row,int n){
            Ring baseRing=rings[74],tip=rings[75];
            for(int part=1;part<5;part++){
                double radius=1-part*.2,h=1-radius*radius;
                Vec centre=Mix(baseRing.c,tip.c,h);
                for(int j=0;j<=n;j++){
                    Vec spoke=X*(baseRing.width*arcX[j])+baseRing.z*arcZ[j];
                    Vec tangent=X*(baseRing.width*arcZ[j])-baseRing.z*arcX[j];
                    Vec normal=tangent.Cross((tip.c-baseRing.c)*(2*radius)-spoke).Unit();
                    Put(row*(n+1)+j,centre+spoke*radius,normal,Mat.Skin);
                }
                Strip(row-1,n);
                row++;
            }
        }
        void Torso(){
            int n=segments==8?32:48;
            int row=0;
            for(int k=0;k<=75;k++){
                if(k>5&&k<53&&(k&1)==0&&sad<=0)continue;
                if(k==75&&logical>268&&sad==0)Crown(ref row,n);
                var r=rings[k];double y=k+25;
                Ring lo=rings[Math.Max(0,k-1)],hi=rings[Math.Min(75,k+1)];
                double v=(y-54+sad*2.65)/(y<54?14.6:17.25-sad*2.2);
                for(int j=0;j<=n;j++){
                    double s=n==48?arcX[j]:smallX[j],c=n==48?arcZ[j]:smallZ[j];
                    Vec p=r.At(s,c);
                    Vec normal=(X*(r.width*c)-r.z*s).Cross(hi.At(s,c)-lo.At(s,c)).Unit();
                    if(sad>0&&y>53){
                        Vec slope=rings[Math.Min(75,k+7)].At(s,c)-rings[Math.Max(0,k-7)].At(s,c);
                        Vec smoothed=(X*(r.width*c)-r.z*s).Cross(slope).Unit();
                        normal=Mix(normal,smoothed,sad*.86*Window(y,53,66,97,100)).Unit();
                    }
                    if(k==0)normal=Y*(-1);if(k==75)normal=Y;
                    double u=(Tau*j/n-PI)/1.36;
                    double mask=1-u*u-v*v;
                    double ao=1;
                    if(c>0&&y<77&&y>33){
                        Vec delta=p-palm[s<0?0:1];ao-=.24*Sat(1-delta.Dot(delta)/132);
                        ao-=.10*Ease(.50,.78,Math.Abs(s))*Ease(77,65,y)*Ease(38,52,y);
                    }
                    if(y>78&&c>0)ao-=.09*Sat(1-Math.Abs(y-91)*.12)*Sat(1-Math.Abs(Math.Abs(s)-.59)*2);
                    if(cheekAir>0&&y>65&&c>0)
                        ao-=.19*cheekAir*c*Window(y,66,74,76,81);
                    int index=row*(n+1)+j;
                    Put(index,p,normal,Mat.Skin,0,mask,ao);
                    if(cheekAir>0&&y>77&&y<95&&c>-.25){
                        // Warm the tops of the cheeks in local coordinates.
                        // Preserve the light and shade across each side.
                        double x=(Math.Abs(Tau*j/n-PI)-.89)/.50;
                        double dy=(y-86.6)/3.18;
                        float blush=(float)(cheekAir*Math.Exp(-x*x-dy*dy));
                        grid[index].r+=(255-grid[index].r)*blush*.68f;
                        grid[index].g*=1-.51f*blush;
                        grid[index].b+=(77-grid[index].b)*blush*.84f;
                    }
                    if(sad>.40&&y>=69&&.444*s+.896*c>-.12){
                        // Project the supplied expression onto the moving face
                        // in head coordinates. Yaw, pitch and camera scale are
                        // applied later, along with the rest of the mesh.
                        Vec d=p-rings[75].c;
                        double headU=.896*d.x-.444*d.z;
                        double headV=-.995*d.y+.1*(.444*d.x+.896*d.z);
                        // Start at the closing lids and lip line, then slide
                        // with the cheek surface as the neck bends.
                        double align=Ease(.52,.995,sad),a=Tau*j/n-PI;
                        double oldU=58+60*a+4*Ease(91,85,y);
                        double oldV=37.5+(90.7-y)*9.4-3*a;
                        grid[index].u=(float)Mix(oldU,80+6.21*headU,align);
                        grid[index].v=(float)Mix(oldV,-36.5+6.21*headV,align);
                        grid[index].face=true;
                    }
                }
                if(row>0)Strip(row-1,n);
                row++;
            }
        }
        // Thin curved tubes, tapered limbs and ellipsoids all use the same
        // strip rasterization and illumination as the torso.
        readonly Vec[] nodes=new Vec[26];
        readonly double[] radius=new double[26],ink=new double[26];
        void Node(int i,Vec p,double r,double dark=0){nodes[i]=p;radius[i]=r;ink[i]=dark;}
        void Tube(int count,Mat mat,int n){
            Vec u=X,v=Y;
            for(int i=0;i<count;i++){
                int prev=Math.Max(i-1,0),next=Math.Min(count-1,i+1);
                Vec d=nodes[next]-nodes[prev];double length=Math.Sqrt(d.Dot(d));
                if(length<.00001)length=.00001;
                d=d*(1/length);
                if(i==0)u=Math.Abs(d.z)>.88?X:Z;
                v=d.Cross(u).Unit();u=v.Cross(d);
                double tilt=(radius[prev]-radius[next])/length;
                for(int j=0;j<=n;j++){
                    int a=j*Sides/n;
                    Vec rad=u*arcX[a]+v*arcZ[a];
                    Put(i*(n+1)+j,nodes[i]+rad*radius[i],(rad+d*tilt).Unit(),mat,ink[i]);
                }
                if(i>0)Strip(i-1,n);
            }
        }
        void Oval(Vec p,Vec u,Vec v,Vec w,Mat mat,double tone=0,int n=12){
            int rows=n/2;
            Vec a=u*(1/u.Dot(u)),b=v*(1/v.Dot(v)),c=w*(1/w.Dot(w));
            for(int i=0;i<=rows;i++){
                double s=Sin(i*PI/rows-PI*.5),t=Cos(i*PI/rows-PI*.5);
                for(int j=0;j<=n;j++){
                    int k=j*Sides/n;
                    double dx=arcX[k]*t,dz=arcZ[k]*t;
                    Put(i*(n+1)+j,p+u*dx+v*s+w*dz,(a*dx+b*s+c*dz).Unit(),mat,tone);
                }
                if(i>0)Strip(i-1,n);
            }
        }
        void Blob(Vec p,double x,double y,double z,Mat mat,double tone=0,int n=12){
            Oval(p,X*x,Y*y,Z*z,mat,tone,n);
        }
        void Eyes(){
            for(int side=-1;side<=1;side+=2){
                double a=side*(.675-.047*squint);
                double turn=bodyTurn+headTurn;
                Vec look=(rings[66].z.Unit()*Cos(turn)+X*(Sin(turn)+.31*side)+Y*.08).Unit();
                Vec u=Y.Cross(look).Unit(),v=look.Cross(u);
                // Sloping lids cover the top of a downcast eye. A blink
                // follows this same angle instead of becoming a happy arc.
                u=(u-v*(side*.29*sad)).Unit();
                v=look.Cross(u);
                double open=(1-lids)*(1-Ease(.18,.53,sad))*(1-Ease(.52,.91,squint));
                if(open>.085){
                    // Tuck the coloured iris below the curved upper lid
                    // instead of leaving a green stripe during a blink.
                    double cover=(1-Ease(.10,.59,open))*(1-sad);
                    Vec p=Skin(91.15+.55*sad+.34*squint+.79*cover,a,.06)-v*(.62*sad);
                    double r=3.16*(1+.04*joy-.035*sad)*(1-.86*cover);
                    double aperture=open*(1-.37*sad);
                    Oval(p,u*r,v*(r*aperture),look*(1.64*open),Mat.Iris,0,16);
                    p+=look*(1.37*open)-X*(side*.27)-v*(.12+.26*sad);
                    Oval(p,u*(r*(.65+.14*sad+.21*squint)),v*(r*(.72+.08*sad+.13*squint)*aperture),look*(.93*open),Mat.Pupil,0,16);
                    if(open>.35&&sad<.6){
                        double glint=Ease(.35,.62,open);
                        Blob(p+look*(.87*open)+u*(-.66)+v*(.85*open),.42*glint,.46*glint,.37*glint,Mat.Shine,0,8);
                    }
                }
                if(open<.7&&sad<.56){
                    for(int j=0;j<=8;j++){
                        double t=j*.25-1;
                        double y=Mix(90.9+(1-t*t)*1.51,90.27-.86*t*side+.52*t*t,sad);
                        // The lower lid pushes into the aperture, leaving
                        // a small dark crescent at the centre of each eye.
                        double centre=Math.Max(0,1-3.4*t*t);
                        y=Mix(y,90.97+.81*(1-t*t)-.18*t*side-.23*centre,squint);
                        double edge=.16+(.77-.4*open)*Math.Sqrt(1-t*t)*(1-Ease(.4,.56,sad));
                        Node(j,Skin(y,a+(.32-.025*squint)*t,.47),Mix(edge,.1+.61*(1-t*t)+.29*centre,squint));
                    }
                    Tube(9,Mat.Dark,8);
                    if(squint>.55&&logical>160){
                        for(int j=0;j<=8;j++){
                            double t=.25*j-1;
                            Node(j,Skin(90.24+.26*t*t-.12*t*side,a+.218*t,.11),
                                 .16*Ease(.55,.95,squint)*(1-.95*t*t));
                        }
                        Tube(9,Mat.Crease,8);
                    }
                }
            }
        }
        // Locate the tear meniscus on the animated cheek. Invert each
        // elliptical section along the same axes as the facial projection.
        Vec TearRoot(double u,double v){
            Vec crown=rings[75].c,point=crown;
            double y=100-(v-7)/11.4;
            for(int k=0;k<4;k++){
                int i=Math.Max(0,Math.Min(74,(int)y-25));
                double f=Sat(y-25-i);
                Vec center=Mix(rings[i].c,rings[i+1].c,f);
                Vec z=Mix(rings[i].z,rings[i+1].z,f);
                double w=Mix(rings[i].width,rings[i+1].width,f);
                Vec d=center-crown;
                double a=.896*w,b=.444*z.z;
                double x=(u-500)/12.42-(.896*d.x-.444*d.z);
                double angle=Math.Atan2(b,a)+Math.Asin(Math.Max(-.996,Math.Min(.996,x/Math.Sqrt(a*a+b*b))));
                point=center+X*(w*Sin(angle))+z*Cos(angle);
                d=point-crown;
                y+=(-.995*d.y+.1*(.444*d.x+.896*d.z)-(v-7)/12.42)/.91;
            }
            return point+V(.444,0,.896)*.38;
        }
        void Tears(){
            double show=Ease(.91,1,sad)*Ease(.13,.47,tearTime);
            if(show<.03)return;
            double detail=Math.Max(1,Math.Min(1.85,122.0/logical));
            for(int i=0;i<2;i++){
                double x=i==0?360:498,length=i==0?34:76;
                for(int j=0;j<=8;j++){
                    double t=j*.125,q=t*(1-t);
                    double y=i==0?165+45*q+8*t:162+30*q+3*t;
                    Node(j,TearRoot(x+t*length,y-6*lids),show*detail*(.07+q*1.02));
                }
                Tube(9,Mat.Tear,8);
            }
            FallingTear(377,181,5.35,.58,0,show,detail);
            FallingTear(564,170,7.1,.62,.68,show,detail);
            FallingTear(511,171,3.14,.44,1.26,show,detail);
        }
        void FallingTear(double x,double y,double length,double radius,double delay,double show,double detail){
            // Each tear stretches under its own weight, out of phase with
            // the others, while the meniscus stays on the blink line.
            Vec root=TearRoot(x,y-6*lids);
            double cycle=(tearTime+delay)%2.36/2.36;
            double grow=.42+.58*Ease(0,.72,cycle)-.58*Ease(.90,1,cycle);
            double drop=length*grow*show;
            double r=radius*detail*show*(.72+.28*grow);
            Vec axis=V(.045*Sin(tearTime*4+delay),-1,.075);
            for(int j=0;j<=6;j++){
                double f=j/6.0;
                double thick=.36+.16*(1-Ease(0,.4,f))+.64*Ease(.62,1,f);
                Node(j,root+axis*(drop*f),r*thick);
            }
            Node(7,root+axis*(drop+r*.68),r*.69);
            Node(8,root+axis*(drop+r),.02);
            Tube(9,Mat.Tear,12);
            Vec glint=root+axis*drop+V(.09,.27,.92)*r;
            Blob(glint,r*.3,r*.39,r*.24,Mat.Shine,0,8);
        }
        // Draw the smile, teeth and tongue directly on the deformed facial
        // surface. The aperture changes its width as well as its depth.
        double Lips(double t,double f){
            double arch=Math.Sqrt(Math.Max(0,1-t*t));
            double top=85.6+.85*t*t+mouth*(2.72-3.17*t*t)+sad*(.42-2.12*t*t+.15*t)-curlRoll*.84*t*t;
            top=Mix(top,83.4+arch*3.7,waking);
            double lip=top-arch*(.99+.53*sad+mouth*(13.2-2.25*t*t))*f*(1-Ease(.3,.55,sad));
            // A flattened, taut upper lip with tucked corners. Never expose
            // the teeth before the seal breaks.
            double line=Mix(1.08,.49,Ease(80,260,logical));
            return Mix(lip,87.43-.39*t*t-1.23*t*t*t*t-arch*line*f,lipSeal);
        }
        Vec Lip(double t,double v,double dist){
            return Skin(Lips(t,v),t*(.52+.248*mouth-.055*sad-.32*curlRoll-.36*waking-.037*lipSeal),dist);
        }
        void Smile(){
            const int n=24;
            for(int i=0;i<=10;i++){
                double f=i*.1;
                for(int j=0;j<=n;j++){
                    double t=j*2.0/n-1;
                    Put(i*(n+1)+j,Lip(t,f,.34),Z,Mat.Cavity,f*f);
                }
                if(i>0)Strip(i-1,n);
            }
            if(mouth<.12||waking>.2)return;
            double show=Ease(.12,.52,mouth);
            for(int i=0;i<=4;i++){
                double a=i*.25;
                for(int j=0;j<=n;j++){
                    double t=(j*2.0/n-1)*.88;
                    double f=.057+a*show*(.132+.05*(.5-.5*Cos(Tau*j/3)));
                    Vec p=Lip(t,f,.55);
                    Put(i*(n+1)+j,p,rings[60].z.Unit()+Y*(.55-a),Mat.Tooth,0,-1,1-(j%3==0?.14:0));
                }
                if(i>0)Strip(i-1,n);
            }
            for(int i=0;i<=4;i++){
                double a=i*.25;
                for(int j=0;j<=n;j++){
                    double t=j*2.0/n-1;
                    double f=.90-(.135+.02*Sin(t*5))*show*(1-t*t)*a;
                    Put(i*(n+1)+j,Lip(t*.54,f,.60),Y,Mat.Tongue);
                }
                if(i>0)Strip(i-1,n);
            }
        }

        readonly Vec[] palm=new Vec[2],elbow=new Vec[2],heel=new Vec[2],knee=new Vec[2];
        readonly double[] armUp=new double[2];
        Vec Shoulder(int s){
            Vec basePoint=Skin(65+4.8*overhead[s<0?0:1]+1.48*cheekAir,s*1.32,-2.5);
            return Mix(basePoint,V(s*18.1,68-squat,s>0?.8:4.8),sad);
        }
        readonly Vec[] hip=new Vec[2],sole=new Vec[2],toe=new Vec[2],outer=new Vec[2];
        // Keep the last kick phase while blending out of a laugh.
        double KickPhase(int i){
            double t=laughTime-13.14;
            return 10.55*t+.46*Sin(5.85*t)+(i==1?PI-.32:0);
        }
        Vec KickKnee(int i,Vec ankle){
            // Two fixed links keep the folded shin from telescoping into the
            // thigh. The pole aims forward and slightly out from each hip.
            const double length=17;
            Vec line=ankle-hip[i],dir=line.Unit(),guide=V(i==0?-.23:.23,0,1);
            Vec outward=(guide-dir*guide.Dot(dir)).Unit();
            return Mix(hip[i],ankle,.5)+outward*Math.Sqrt(Math.Max(0,length*length-line.Dot(line)*.25));
        }
        void Footfall(int i,int s){
            // t=0 heel strike, t=ground toe-off, t=2 next heel strike.
            // A cubic return keeps forward velocity continuous across both.
            double t=(phase/PI+i)%2,q=Sat((t-ground)/(2-ground));
            double curl=Ease(.18,1,down),gait=walk*(1-Ease(0,.55,down));
            // Brake the ankle sooner on takeoff and bring it back over
            // the heel before contact. Position and velocity match at both ends.
            double arc=q*(1-q);
            double swing=Ease(0,1,q)+(1.2+1.8*run+1.5*Ease(46,81,stride))*arc*arc*(1-2*q);
            double slide=stride*(.5*ground-t+2*swing);
            double flex=Sin(PI*q);
            double lift=Mix(.55,1,Ease(7,19,stride));
            double high=flex*flex*(4.9+run*4.15)*(1+.24*Cos(PI*q))*lift;
            double pitch=flex*flex*(-.56*Cos(PI*q)-.057)*(1+run*.31)*gait*lift;
            // Narrow stance while striding, with just enough toe-out to
            // distinguish the near foot from the far foot on a small cursor.
            double width=10.6-gait*(3.7+.65*run)+.125*(squat-1.4)*(1-gait);
            double yaw=s*(.275-.15*gait);
            Vec f=V(Sin(yaw)*Cos(pitch),Sin(pitch),Cos(yaw)*Cos(pitch));
            double lateral=0,forwardStep=1;
            if(avoidBlend>0){
                // Keep the face visible when stepping aside. Plant the feet
                // along the real travel direction, including a backward step.
                double shift=Ease(0,.75,avoidBlend);
                lateral=shift*(Cos(heading)*stepX-Sin(heading)*stepZ);
                forwardStep=Mix(1,Sin(heading)*stepX+Cos(heading)*stepZ,shift);
                width+=2.25*Math.Abs(lateral);
            }
            double crossStep=Math.Max(-width*.76,Math.Min(width*.76,lateral*slide*gait));
            // A short closing step releases the planted foot on a sudden
            // stop. Avoid sliding both feet flat along the floor.
            double settle=Window(stopAge,.005,.065,.07,.155)*(1-flex)*gait;
            double height=4.06+high*gait+Math.Max(0,-f.y)*8.2
                +settle*Math.Min(3.7,Math.Abs(slide)*.38);
            Vec ankle=V(s*width+crossStep,height,slide*gait*forwardStep);
            hip[i]=V(s*8.4+hips,34.5-squat,-s*bodyTurn*10);
            // Two equal links bend forward in the sagittal plane. Softly
            // limit the knee instead of folding the shin through the thigh.
            Vec link=ankle-hip[i];
            Vec axis=V(s*.13*link.y*-1,link.z,-link.y).Unit();
            double bendKnee=Math.Sqrt(Math.Max(1.4,249-link.Dot(link)*.25));
            bendKnee=Mix(3.45+squat*.58,Math.Min(13,bendKnee),.19+.81*gait);
            Vec joint=Mix(hip[i],ankle,.505)+axis*bendKnee;
            PivotStep(i,s,ref ankle,ref joint,ref f);
            StepIntoTap(s,ref ankle,ref joint);
            if(curl>0){
                // Alternate kicks. The knee starts the tuck; the ankle comes
                // through a little later, followed by the flex of the toes.
                double cycle=KickPhase(i);
                double draw=.5+.5*Sin(cycle);
                double lag=.5+.5*Sin(cycle-.76);
                double tip=.5+.5*Sin(cycle-1.22);
                Vec flat=s>0?V(29.6-9*draw,7+8*lag,8.5+5*draw):V(-9-8*draw,4+9*lag,6+5*draw);
                ankle=Mix(ankle,flat,curl);
                joint=Mix(joint,KickKnee(i,flat),curl);
                f=Mix(f,s>0?V(-.50-.22*tip,-.6+.44*tip,.81):V(-.70-.18*tip,-.68+.50*tip,.50),curl).Unit();
            }
            if(curlRoll>0){
                double tuck=1-Cos(rollAngle);
                joint=Mix(joint,V(s*13.5,23.8-squat+tuck*2.2,18.2+tuck*1.5),curlRoll);
                ankle=Mix(ankle,V(s*11.9,13.9-squat+tuck*1.35,5.2+2.6*tuck),curlRoll);
                f=Mix(f,V(s*.12,-.41,.9),curlRoll).Unit();
            }
            toe[i]=f;
            outer[i]=Y.Cross(f).Unit();
            sole[i]=f.Cross(outer[i]).Unit();
            heel[i]=ankle;knee[i]=joint;
        }
        // Resolve a hand against the actual elliptical section of the skin.
        // Sliding around the outside of the belly keeps the wrist visible
        // when a walking arm moves forward into a hug or a drag.
        Vec Outside(Vec p,double pad){
            double y=p.y+squat;
            if(y<29||y>97)return p;
            for(int pass=0;pass<2;pass++){
                Ring ring=rings[Math.Max(0,Math.Min(75,(int)Math.Round(y)-25))];
                y=p.y+squat-ring.z.y*((p.z-ring.c.z)/Math.Max(1,ring.z.z));
            }
            double k=Math.Max(0,Math.Min(74.99,y-25));int j=(int)k;
            var r=rings[j];var next=rings[j+1];
            double rx=Mix(r.width,next.width,k-j)+pad;
            double rz=Mix(r.z.z,next.z.z,k-j)+pad;
            Vec center=Mix(r.c,next.c,k-j);
            double x=p.x-center.x,z=p.z-center.z;
            double len=Math.Sqrt(x*x/(rx*rx)+z*z/(rz*rz));
            if(len<1&&len>.05)return V(center.x+x/len,p.y,center.z+z/len);
            return p;
        }
        // A hand on the belly follows the two tangents of the animated
        // skin. The fingertips travel up the dome towards its midline.
        readonly Vec[] fingerAxis=new Vec[2],handRise=new Vec[2];
        Vec HandContact(int i,int s,double height,double angle){
            Vec p=Skin(height,angle,0);
            Vec around=(Skin(height,angle+.012,0)-Skin(height,angle-.012,0)).Unit();
            Vec along=Skin(height+.25,angle,0)-Skin(height-.25,angle,0);
            Vec normal=around.Cross(along).Unit();
            fingerAxis[i]=around*(-s);
            handRise[i]=normal.Cross(around).Unit();
            return p+normal*2.85;
        }
        void Limbs(){
            for(int i=0;i<2;i++){
                int s=2*i-1;
                Footfall(i,s);
                Vec sh=Shoulder(s);
                double top=armUp[i],height=52+hand+Sin(time*11+s)*joy*1.24;
                double sweep=.36+.107*spread+.044*s*Sin(time*10)*joy;
                sweep=Mix(Math.Max(.372,sweep),.415+.035*s+.021*Sin(time*8)*joy,down);
                Vec hug=HandContact(i,s,height,s*sweep);
                double swing=s*armSwing,drive=run*walk;
                Vec rest=sh+V(s*(10.9+1.5*drive),-29+4*drive+3.5*swing*swing,4.5+swing*(12+5*drive)+6*drive);
                // The hands trail the hips. Open the arms as the turn
                // accelerates, then let the forearms swing past the torso.
                double drift=weightShift-rock;
                rest+=V(4*drift+s*(13*pivot+3*shakeHead),12*pivot+4*shakeHead+2.4*s*weightShift,
                    s*(10*pivot-7*coil-9*brake+6*weightShift)+6*shakeHead-3*drawBack);
                Vec at=Mix(rest,hug,hold)+V(s*5,0,7)*Sin(PI*hold);
                Vec mid=Mix(sh+V(s*10,-14.6,1.6+swing*(6+2*run)-3*drive),
                            V(s*24.35,53.5-squat+hand*.63,16.6+4*puff),hold);
                mid+=V(1.8*drift+s*4*pivot,4.4*pivot+2*shakeHead,s*(4*pivot-4*coil-5*brake+2.8*weightShift));
                // Bring the supporting arm around the flank before rolling
                // onto it, with the elbow below the palm on the body.
                mid=Mix(mid,Skin(48+hand*.45,s*(s>0?.80:.91),6.4),down*hold);
                Vec crown=rings[75].c+V(s*(6.8+6*stretch),1.75+2.1*stretch,3);
                at=Mix(at,crown,top)+V(s*7,0,12)*Sin(PI*top);
                mid=Mix(mid,sh+V(s*11,18,9+Sin(bend)*16),top)+V(s*6,0,5)*Sin(PI*top);
                if(overhead[i]>.0001)RaiseArm(s,overhead[i],sh,ref at,ref mid);
                if(wave[i]>0){
                    // Swing each segment on its own arc. Interpolating the
                    // end points directly collapses the wrist into the elbow
                    // halfway through a lift.
                    double q=wave[i],arc=waveArc[i],lead=Sin(PI*q);
                    double upper=Mix(-.97,.46+.066*arc,q-.015*lead);
                    double lower=Mix(-1.51,1.47-.47*arc,q+.16*lead);
                    Vec arm=V(s*17*Cos(upper),17*Sin(upper),1.6+2.9*q);
                    double turn=.63*lead,side=15*Cos(lower),forward=2.9+2*q;
                    Vec fore=V(s*(side*Cos(turn)-forward*Sin(turn)),15*Sin(lower),
                               side*Sin(turn)+forward*Cos(turn));
                    Vec bias=mid-sh-V(s*17*Cos(-.97),17*Sin(-.97),1.6);
                    Vec wrist=at-mid-V(s*15*Cos(-1.51),15*Sin(-1.51),2.9);
                    mid=sh+arm+bias*(1-q);
                    at=mid+fore+wrist*(1-q);
                }
                if(stretchOut>0){
                    double q=stretchOut;
                    double open=Mix(-1.23,.17,q);
                    at=Mix(at,sh+V(s*31*Cos(open),31*Sin(open),5+8*Sin(PI*q)),q);
                    mid=Mix(mid,sh+V(s*16*Cos(open-.18),16*Sin(open-.18),4),q);
                }
                if(pointing>0&&i==0){
                    at=Mix(at,V(-14,69-squat-3.6*press,28+6*press),pointing)+V(-5,0,4)*Sin(PI*pointing);
                    mid=Mix(mid,sh+V(-6,-9+3*press,15+2*press),pointing);
                }
                if(waiting>0&&i==1){
                    at=Mix(at,Skin(84+1.25*scan,1.25+.095*scan,3.7),waiting)+V(7,1,11)*Sin(PI*waiting);
                    mid=Mix(mid,sh+V(12,4+1.7*scan,10),waiting)+V(4,0,2)*Sin(PI*waiting);
                }
                double tap=typing*(1-reach);
                double hit=keyStroke[i];
                at=Mix(at,V(s*(13.4-hit),59-squat-6.4*hit,35+hit),tap)+V(s*5,0,5)*Sin(PI*tap);
                mid=Mix(mid,sh+V(s*6,-12-1.75*hit,15),tap);
                if(reach>0){
                    double strideBeat=s*walk*Sin(phase-.38);
                    Vec goal=V(s*12+hips,63-squat+1.15*strideBeat+2*dragDrive,32+3*dragDrive-.85*strideBeat);
                    at=Mix(at,goal,reach)+V(5*s,0,5)*Sin(PI*reach);
                    mid=Mix(mid,sh+V(s*6,-10+2*dragDrive+1.9*strideBeat,16+dragDrive),reach);
                }
                GuideElbow(s,Math.Max(Math.Max(reach,tap),i==0?pointing:waiting),i==1?waiting:0,sh,ref at,ref mid);
                if(sad>0){
                    at=Mix(at,V(s*25.05+.2,31.6-squat+.42*sigh+2*swing*swing,(s>0?6.9:4.1)+sigh+6.4*swing),sad);
                    mid=Mix(mid,V(s*26.1,50-squat,(s>0?6:4)+2.5*swing),sad);
                }
                if(curlRoll>0){
                    // Arms reach past the outside of the knees; the palms
                    // stay away from the belly throughout the somersault.
                    mid=Mix(mid,V(s*25,49-squat,14),curlRoll);
                    at=Mix(at,V(s*19,32.7-squat+1.6*(1-Cos(rollAngle)),21),curlRoll);
                }
                StrikeArm(s,sh,ref at,ref mid);
                palm[i]=Outside(at,2.73);elbow[i]=Outside(mid,5.45);
            }
        }
        void ArmPath(int i){
            int s=2*i-1;
            Vec a=Shoulder(s),b=elbow[i],c=palm[i];
            Vec dir=(c-b).Unit();
            Vec w=c-dir*3;
            Node(0,a+V(-s*4,3,-1),4.5);
            Node(1,a,6.45);
            Node(2,Mix(a,b,.30),6.23);
            Node(3,Mix(a,b,.66),5.33);
            Node(4,b*.84+(a+w)*.08,5.15);
            Node(5,Mix(b,w,.25),5.0);
            Node(6,Mix(b,w,.56),4.66);
            Node(7,Mix(b,w,.82),4.18,.16);
            Node(8,w,3.58,.76);
            Node(9,c,2.66,1);
            // The elbow and wrist may both clear the torso while the
            // straight tube between them cuts through it. Wrap each ring
            // with clearance for its own radius, tapering into the shoulder.
            for(int j=2;j<=8;j++){
                double clearance=(radius[j]+.44+.57*Ease(4,6,j))*Ease(1,4,j);
                nodes[j]=Outside(nodes[j],clearance);
            }
            if(sad>0){
                // Set the shoulder under the mantle instead of placing an
                // additional spherical cap on the top edge of the back.
                Vec start=V(s>0?8.85:-8.1,s>0?66.4-squat:65.1-squat,s>0?-1.5:3.4);
                Vec guide=V(s>0?24.9:-21.6,59-squat,s>0?2:6.5);
                for(int j=0;j<=8;j++){
                    double q=j*.125;
                    Vec target;
                    if(q<=.50){
                        double u=q*2;
                        target=Mix(Mix(start,guide,u),Mix(guide,b,u),u);
                    }else{
                        double u=(q-.50)*2;
                        Vec control=b+(b-guide)*(s>0?.54:.37);
                        target=Mix(Mix(b,control,u),Mix(control,w,u),u);
                    }
                    nodes[j]=Mix(nodes[j],target,sad);
                    double rad=6.92-1.38*Ease(.18,.57,q)-2.26*Ease(.62,1,q);
                    radius[j]=Mix(radius[j],rad,sad);
                }
            }
        }
        void Arm(int i){
            int s=2*i-1;
            Vec c=palm[i],dir=(c-elbow[i]).Unit();
            ArmPath(i);
            if(sad>0){
                // Round the shoulder and elbow without shifting either end.
                for(int j=9;j>0;j--)Node(2*j,nodes[j],radius[j],ink[j]);
                for(int j=1;j<18;j+=2)
                    Node(j,(nodes[j-1]+nodes[j+1])*.5,(radius[j-1]+radius[j+1])*.5,(ink[j-1]+ink[j+1])*.5);
                for(int j=2;j<18;j+=2){
                    nodes[j]=Mix(nodes[j],(nodes[j-1]+nodes[j+1])*.5,sad*.56);
                    radius[j]=Mix(radius[j],(radius[j-1]+radius[j+1])*.5,sad*.56);
                }
            }
            Tube(sad>0?19:10,Mat.Glove,segments*2);
            double top=Math.Max(armUp[i],Ease(.69,1,overhead[i])),resting=hold*(1-reach)*(1-wave[i]);
            Vec across=Mix(dir,fingerAxis[i],resting*(1-top)).Unit();
            across=Mix(across,V(-s,-.21,-.5).Unit(),top).Unit();
            Vec up=Mix(Z,Y,Math.Max(reach,i==0?pointing:0));
            up=Mix(Mix(up,handRise[i],resting),V(0,.18,1),top);
            double keys=typing*(1-sad)*(1-reach)*(1-curlRoll);
            if(keys>.0001){
                // Pronate each wrist. The fingers fan across the keys,
                // with the tips just below the palm on the downstroke.
                across=Mix(across,V(-s*.23,-.38-.49*keyStroke[i],1).Unit(),keys).Unit();
                up=Mix(up,V(-s,.08,-.13),keys);
            }
            if(wave[i]>0){
                // Rotate the palm outwards near the crest. Keep the thumb
                // toward the face and the fingers fanned in the image plane.
                double open=Ease(.63,.96,wave[i])*(1-reach)*(1-curlRoll)*(1-sad);
                across=Mix(across,V(s*(.075+.65*waveArc[i]),1,.08).Unit(),open).Unit();
                up=Mix(up,V(-s,0,.03),open);
            }
            if(s==striking){
                // Present the palm to the screen on contact.
                double open=Ease(.3,.96,slapForce);
                across=Mix(across,V(s*.56,.82,0),open).Unit();
                up=Mix(up,V(-s*.82,.56,.40),open).Unit();
            }
            Vec outwards=across.Cross(up);
            if(outwards.Dot(outwards)<.055)outwards=across.Cross(Math.Abs(across.x)<.8?X:Y);
            outwards=outwards.Unit();up=outwards.Cross(across);
            Oval(c,across*3.76,up*3.82,outwards*2.36,Mat.Glove,1,12);
            for(int j=-1;j<=1;j++){
                Vec f=c+across*2+up*(j*1.95);
                Vec tip=f+across*(3.55-.75*Math.Abs(j)+(i==0&&j==0?pointing*2.6:0))+up*(j*.55);
                Node(0,f,1.26,1);Node(1,Mix(f,tip,.64),1.15,1);
                Node(2,tip,.84,1);Node(3,tip+across*.56,.28,1);
                Tube(4,Mat.Glove,8);
            }
            Vec thumb=c+up*2.16-across*.7;
            Node(0,thumb,1.66,1);Node(1,thumb+up*2.8+across*1.1,1.32,1);
            Node(2,thumb+up*3.8+across*2.55,.61,1);Tube(3,Mat.Glove,8);
        }
        void LegPath(int i){
            Vec a=hip[i],b=knee[i],c=heel[i],n=sole[i];
            // Round the knee over several sections so the bent shin keeps a
            // continuous silhouette on both the camera side and the far side.
            Node(0,a,7.27);Node(1,Mix(a,b,.27),7.38);
            Node(2,Mix(a,b,.59),7.02);Node(3,Mix(a,b,.81),6.76);
            Node(4,b*.88+(a+c)*.06,6.37);Node(5,Mix(b,c,.23),5.80);
            Node(6,Mix(b,c,.55),4.55);Node(7,Mix(b,c,.82),3.12,.25);
            Node(8,c,2.92,.78);Node(9,c-n*1.5,2.62,1);
        }
        void Leg(int i){
            LegPath(i);
            Tube(10,Mat.Glove,16);
            Foot(i,Y,true);
        }
        // Use the same ellipsoids when drawing and measuring support.
        double FootLobe(Vec p,Vec u,Vec v,Vec w,double tone,int n,Vec vertical,bool draw){
            if(draw){Oval(p,u,v,w,Mat.Glove,tone,n);return 0;}
            double x=u.Dot(vertical),y=v.Dot(vertical),z=w.Dot(vertical);
            return p.Dot(vertical)-Math.Sqrt(x*x+y*y+z*z);
        }
        double Foot(int i,Vec vertical,bool draw){
            Vec c=heel[i],n=sole[i],r=outer[i],f=toe[i];
            // A solid heel and broad forefoot connect three rounded toes.
            // Use one ankle basis for the entire foot, including floor poses.
            double low=FootLobe(c-n*1.02+f*1.42,r*4.05,n*2.94,f*5.96,.91,16,vertical,draw);
            low=Math.Min(low,FootLobe(c-n*1.86+f*5.35,r*5.19,n*2.16,f*5.57,.99,16,vertical,draw));
            for(int j=-1;j<=1;j++){
                Vec d=(f+r*(.245*j)).Unit();
                Vec side=n.Cross(d);
                low=Math.Min(low,FootLobe(c+f*8.26-n*2.21+r*(j*3.18),side*1.92,n*1.84,d*(4.03-.64*Math.Abs(j)),1,12,vertical,draw));
            }
            return low-50*vertical.y;
        }
        // Each tube section is a disk perpendicular to its tangent.
        // Resolve the lowest point of its rim, not just the joint centre.
        double LimbFloor(Vec vertical){
            double low=100;
            for(int i=0;i<10;i++){
                Vec tangent=(nodes[Math.Min(9,i+1)]-nodes[Math.Max(0,i-1)]).Unit();
                double d=vertical.Dot(tangent);
                low=Math.Min(low,nodes[i].Dot(vertical)-radius[i]*Math.Sqrt(Math.Max(0,1-d*d)));
            }
            return low-50*vertical.y;
        }
        void SkeletonOverlay(){
            using(var g=Graphics.FromImage(tile.View))
            using(var p=new Pen(Color.FromArgb(205,116,49,98),1.5f)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int i=0;i<2;i++){
                    int s=i*2-1;
                    var joints=new[]{palm[i],elbow[i],Shoulder(s),rings[37].c,rings[10].c,knee[i],heel[i]};
                    var prev=new PointF();
                    for(int j=0;j<joints.Length;j++){
                        var q=Project(joints[j]);var pt=new PointF((float)(q.x/ss),(float)(q.y/ss));
                        if(j>0)g.DrawLine(p,prev,pt);prev=pt;
                        g.FillEllipse(Brushes.White,pt.X-1.15f,pt.Y-1.15f,2.3f,2.3f);
                    }
                }
            }
        }
        Tile Render(int h,double dx,double dy,double angle,double bank){
            segments=h<=96?8:12;
            Shape();Limbs();
            // Compute the lower support of the articulated body on the floor.
            // On a roll the load moves through the hip, flank and shoulders.
            double sb=Sin(bank),cb=Cos(bank),ca=Cos(angle),sa=Sin(angle);
            // Use the very same pitch basis as the camera. During the
            // inversion the back and the shoulders define ground clearance.
            double cp=Cos(rollAngle),sp=Sin(rollAngle);
            Vec vertical=V(ca*sb,cb*cp+sa*sb*sp,sa*sb*cp-cb*sp);
            double floor=100;
            for(int k=0;k<=75;k++){
                Ring r=rings[k];
                double extent=r.width*vertical.x,q=r.z.Dot(vertical);
                floor=Math.Min(floor,r.c.Dot(vertical)-50*vertical.y-Math.Sqrt(extent*extent+q*q));
            }
            if(down>0||curlRoll>0){
                for(int i=0;i<2;i++){
                    ArmPath(i);floor=Math.Min(floor,LimbFloor(vertical));
                    LegPath(i);floor=Math.Min(floor,LimbFloor(vertical));
                    floor=Math.Min(floor,Foot(i,vertical,false));
                }
                // Load the outside foot only at extension. The arm and hip
                // carry the weight as this foot lifts into its next kick.
                if(down>.78){
                    double gap=Foot(1,vertical,false)-floor;
                    double plant=Math.Min(4.5,gap)*Ease(.78,1,down)*Ease(.08,.94,-Sin(KickPhase(1)));
                    if(plant>0){
                        Vec before=KickKnee(1,heel[1]);
                        heel[1]-=vertical*plant;
                        knee[1]+=KickKnee(1,heel[1])-before;
                    }
                }
            }else floor=-50;
            // Preserve the airborne interval of a run rather than pulling
            // the entire body down whenever both feet are in the air.
            floor=Mix(Math.Min(-50,floor),floor,Ease(0,.12,Math.Max(down,curlRoll)));
            floor-=curlRoll*(3.4*sp*sp+1.45*(1-cp));
            Begin(h,dx,dy,angle,bank,-floor,-.40*down);
            LocatePalm();
            Torso();
            for(int i=0;i<2;i++){Leg(i);Arm(i);}
            if(sad<.55){Smile();Eyes();}
            if(sad>.91)Tears();
            Resolve(Math.Abs(sb));
            if(Bones)SkeletonOverlay();
            return tile;
        }
    }
}
