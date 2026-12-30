using System;
using System.Drawing;

namespace Lihua {
    // Meshes share a depth buffer. The renderer only keeps buffers for the
    // current pointer size, independent of the number of animation cycles.
    internal sealed partial class Naiwa : IDisposable {
        const double PI=Math.PI, Tau=Math.PI*2;
        static double Sin(double a){return Math.Sin(a);}
        static double Cos(double a){return Math.Cos(a);}
        static double Sat(double x){return Math.Max(0,Math.Min(1,x));}
        static double Ease(double a,double b,double x){double t=Sat((x-a)/(b-a));return t*t*(3-2*t);}
        static double Mix(double a,double b,double t){return a+(b-a)*t;}
        struct Vec {
            public double x,y,z;
            public Vec(double a,double b,double c){x=a;y=b;z=c;}
            public static Vec operator +(Vec a,Vec b){return new Vec(a.x+b.x,a.y+b.y,a.z+b.z);}
            public static Vec operator -(Vec a,Vec b){return new Vec(a.x-b.x,a.y-b.y,a.z-b.z);}
            public static Vec operator *(Vec a,double b){return new Vec(a.x*b,a.y*b,a.z*b);}
            public Vec Cross(Vec b){return new Vec(y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x);}
            public double Dot(Vec b){return x*b.x+y*b.y+z*b.z;}
            public Vec Unit(){return this*(1/Math.Sqrt(Math.Max(1e-12,x*x+y*y+z*z)));}
        }
        static Vec V(double x,double y,double z){return new Vec(x,y,z);}
        static Vec Mix(Vec a,Vec b,double t){return a+(b-a)*t;}
        static readonly Vec X=V(1,0,0),Y=V(0,1,0),Z=V(0,0,1);
        struct Vertex {
            internal float x,y,z,r,g,b,edge,u,v;
            internal bool face;
        }
        static class Expression {
            internal static readonly byte[] Ink=ReadMask();
            static byte[] ReadMask(){
                using(var s=typeof(Naiwa).Assembly.GetManifestResourceStream("NaiwaSad.mask"))
                using(var reader=new System.IO.BinaryReader(s)){
                    var data=reader.ReadBytes(180*116);
                    if(data.Length!=180*116)throw new System.IO.InvalidDataException("Naiwa face mask");
                    return data;
                }
            }
        }
        void ExpressionColor(float u,float v,ref float r,ref float g,ref float b){
            if(u<0||u>=179||v<0||v>=115)return;
            // A soft upper lid, a darker line under the lip, and a narrow
            // highlight on the bridge keep the eyes seated in the face.
            float xEye=u<56?(u-17)/23:(u-97)/39;
            float yEye=(v-34-xEye*(u<56?-6:4))/19;
            float xLip=(u-62)/37,yLip=(v-92)/12;
            float socket=Math.Max(0,1-xEye*xEye-yEye*yEye);
            float lip=Math.Max(0,1-xLip*xLip-yLip*yLip);
            float contrast=(float)Ease(.6,.98,sad);
            float shadow=1-contrast*(.28f*socket*socket+.20f*lip*lip);
            r*=shadow;g*=shadow;b*=shadow;
            float scale=(float)Ease(.42,.56,sad);
            if(v<64){
                float middle=u<56?39:36;
                float open=(float)(.28+.72*Ease(.45,.66,sad)*(1-lids));
                v=middle+(v-middle)/open;
                if(v<0||v>59)return;
            }
            int x=(int)u,y=(int)v,i=y*180+x;
            float fu=u-x,fv=v-y;
            byte[] ink=Expression.Ink;
            float top=ink[i]+fu*(ink[i+1]-ink[i]);
            float bottom=ink[i+180]+fu*(ink[i+181]-ink[i+180]);
            float a=scale*(top+(bottom-top)*fv)/255f;
            r+=(v<64?12-r:26-r)*a;
            g+=(7-g)*a;
            b+=(6-b)*a;
        }
        Tile tile;
        int ss,side,logical;
        float[] depth;
        int[] paint;
        Vec ax,ay,az,offset;
        double size;
        readonly Vertex[] grid=new Vertex[84*65];
        // Keep a small rim and shadow, including the lowest ground contact
        // during the transition from standing to rolling on the floor.
        void Begin(int h,double dx,double dy,double angle,double bank,double lift,double shift){
            if(h!=logical){
                logical=h;
                if(tile!=null)tile.Dispose();
                tile=Tile.Surface((int)Math.Ceiling(h*.62+4));
                ss=h<65?3:h<=268?2:1;
                side=tile.W*ss;
                paint=new int[side*side];depth=new float[side*side];
            }
            Array.Clear(depth,0,depth.Length);
            size=h*.009*ss;
            double ca=Cos(angle),sa=Sin(angle),cb=Cos(bank),sb=Sin(bank);
            const double cos=.99498743710662,sin=.10;
            Vec right=V(cb,-sb*cos,sb*sin),up=V(-sb,-cb*cos,sin*cb),front=V(0,sin,cos);
            ax=right*ca-front*sa;ay=up;az=right*sa+front*ca;
            double pitchOffset=0;
            if(curlRoll>0||rollAngle!=0){
                // Pitch about the local shoulder axis before yaw. Recenter
                // on the folded body, so the silhouette turns in depth.
                double cp=Cos(rollAngle),sp=Sin(rollAngle);
                Vec oldUp=ay;
                ay=oldUp*cp+az*sp;
                az=az*cp-oldUp*sp;
                Vec center=(az*7-ay*squat)*curlRoll;
                shift-=center.x;
                pitchOffset=-sin*center.z;
            }
            offset=V(side*.5+dx*ss+shift*size,side*.5+dy*ss+(45-lift*cos+pitchOffset)*size,180+lift*sin-ay.z*50)-V(ay.x*size,ay.y*size,0)*50;
        }
        Vec Project(Vec p){
            Vec q=ax*p.x+ay*p.y+az*p.z;
            // Ground contact is resolved on the rig. A single projection
            // preserves the thickness of a forearm and roundness of the face.
            return V(offset.x+q.x*size,offset.y+q.y*size,offset.z+q.z);
        }
        static readonly Vec gold=V(254,190,45),sun=V(255,235,93),ochre=V(192,101,26);
        static readonly Vec brown=V(48,31,22),tan=V(148,111,62),white=V(255,255,248);
        enum Mat { Skin,Glove,Iris,Pupil,Shine,Lip,Cavity,Tooth,Tongue,Dark,Tear,Crease }
        void Put(int i,Vec p,Vec normal,Mat mat,double mix=0,double patch=-10,double shade=1){
            Vec a=Project(p);
            Vec n=ax*normal.x+ay*normal.y+az*normal.z;
            double light=Sat(.39+(-n.x*.37-n.y*.77+n.z*.50)*.59);
            double rim=Sat(1-n.z);rim=rim*rim*Sat(.45-n.y*.45+n.x*.27);
            Vec c;
            switch(mat){
                case Mat.Iris:
                    c=Mix(V(55,84,32),V(174,216,83),light)+V(20,27,10)*rim;
                    c=Mix(c,V(50,39,26),squint);break;
                case Mat.Pupil:c=Mix(V(8,6,9),V(24,20,23),light);break;
                case Mat.Shine:c=white;break;
                case Mat.Lip:c=V(59,25,12);break;
                case Mat.Cavity:c=Mix(V(27,7,11),V(64,15,23),mix);break;
                case Mat.Tooth:c=Mix(V(221,189,146),white,light*.73+.27);break;
                case Mat.Tongue:c=Mix(V(165,44,46),V(255,139,116),light);break;
                case Mat.Tear:
                    double glint=Sat(-.3*n.x-.45*n.y+.82*n.z);
                    c=Mix(V(86,146,180),V(207,242,255),.14+light*.7+rim*.15);
                    c=Mix(c,white,Math.Pow(glint,9));
                    break;
                case Mat.Dark:c=V(42,24,15);break;
                case Mat.Crease:c=Mix(V(163,88,27),V(232,167,55),light);break;
                default:
                    // The lowered head changes the lighting, never the coat palette.
                    double coatLight=light;
                    if(sad>0){
                        double upper=Ease(49,72,p.y+squat);
                        double ambient=.66+.22*Ease(72,96,p.y+squat)-.06*Ease(55,68,p.y+squat);
                        double softLight=Mix(light,ambient,upper*.53);
                        // Blend the exposed shoulder with the nape. Keep
                        // directional shading below the armpit.
                        double join=Window(p.y+squat,46,61,71,83)*Ease(6,15,p.x);
                        double underChin=Window(p.y+squat,58,69,72,80)*Window(p.x,-13,-5,5,17)*Ease(8,16,p.z);
                        softLight-=.26*underChin;
                        double hollow=Window(p.y+squat,47,57,60,68)*Ease(12,18,Math.Abs(p.x))*Ease(5,17,p.z);
                        softLight=Mix(softLight,.60+.14*Ease(58,78,p.y+squat),join)-.12*hollow;
                        coatLight=Mix(light,Sat(softLight),(.87+.13*join)*sad);
                        rim*=1-join*sad;
                        shade=Mix(shade,1,join*sad);
                    }
                    c=coatLight<.52?Mix(ochre,gold,coatLight/.52):Mix(gold,sun,(coatLight-.52)/.48);
                    if(mat==Mat.Glove)c=Mix(c,Mix(brown,tan,light),mix);
                    c+=V(18,14,16)*rim;
                    break;
            }
            c=c*shade;
            grid[i]=new Vertex{x=(float)a.x,y=(float)a.y,z=(float)a.z,
                r=(float)Math.Min(255,c.x),g=(float)Math.Min(255,c.y),b=(float)Math.Min(255,c.z),edge=(float)patch};
        }
        void Strip(int row,int steps){
            int k=row*(steps+1);
            for(int i=k;i<k+steps;i++){
                int b=i+steps+1;
                Tri(ref grid[i],ref grid[i+1],ref grid[b]);
                Tri(ref grid[i+1],ref grid[b+1],ref grid[b]);
            }
        }
        void Tri(ref Vertex a,ref Vertex b,ref Vertex c){
            float bx=b.x-a.x,by=b.y-a.y,cx=c.x-a.x,cy=c.y-a.y;
            float det=bx*cy-by*cx;
            if(Math.Abs(det)<.0001f)return;
            int x0=Math.Max(0,(int)Math.Min(a.x,Math.Min(b.x,c.x)));
            int x1=Math.Min(side-1,(int)Math.Max(a.x,Math.Max(b.x,c.x)));
            int y0=Math.Max(0,(int)Math.Min(a.y,Math.Min(b.y,c.y)));
            int y1=Math.Min(side-1,(int)Math.Max(a.y,Math.Max(b.y,c.y)));
            float du=cy/det,dv=-by/det,ux=cx/det,vx=bx/det;
            float u0=(x0+.5f-a.x)*du,v0=(x0+.5f-a.x)*dv;
            float dz=b.z-a.z,ez=c.z-a.z;
            for(int y=y0;y<=y1;y++){
                float u=u0-(y+.5f-a.y)*ux,v=v0+(y+.5f-a.y)*vx;
                int i=y*side+x0;
                for(int x=x0;x<=x1;x++,i++,u+=du,v+=dv){
                    if(u<-.00008f||v<-.00008f||u+v>1.00008f)continue;
                    float z=a.z+u*dz+v*ez;
                    if(z<=depth[i])continue;
                    float w=1-u-v;
                    float r=a.r*w+b.r*u+c.r*v,g=a.g*w+b.g*u+c.g*v,h=a.b*w+b.b*u+c.b*v;
                    float edge=a.edge*w+b.edge*u+c.edge*v;
                    if(edge>0){
                        // Cream bib follows the stretched UV surface, with
                        // the same light and hand shadows as the yellow coat.
                        float strength=sad>0?1-(float)sad*(1-Math.Min(1,edge*3.4f)):1;
                        h+=(42+g*.655f+h*.21f-h)*strength;
                        g+=(81+g*.673f-g)*strength;
                        r+=(g-r)*.20f*strength;
                    }
                    if(a.face&&b.face&&c.face)ExpressionColor(a.u*w+b.u*u+c.u*v,a.v*w+b.v*u+c.v*v,ref r,ref g,ref h);
                    depth[i]=z;
                    paint[i]=((int)r<<16)|((int)g<<8)|(int)h;
                }
            }
        }
        static int Channel(int packed,int bits){return (packed>>bits)&255;}
        unsafe Tile Resolve(double lean){
            int n=tile.W,samples=ss*ss;
            int* dst=(int*)tile.pixels;
            int rim=(int)Math.Max(2,size*1.45+.5),vert=rim*side;
            int diag=Math.Max(1,(int)(rim*.73)),down=side*diag;
            double rx=1/(size*(32+lean*17)),ry=1/(size*5);
            for(int y=0;y<n;y++){
                double yy=((y+.5)*ss-side*.5-size*45.25)*ry;
                for(int x=0;x<n;x++){
                    int start=y*side*ss+x*ss;
                    int red=0,green=0,blue=0,alpha=0;
                    for(int j=0;j<ss;j++){
                        int i=start+j*side;
                        for(int k=0;k<ss;k++,i++){
                            float here=depth[i];
                            if(here>0){
                                int color=paint[i],ao=256;
                                if(i>=vert+rim&&i<depth.Length-vert-rim){
                                    if(depth[i-rim]>here+3)ao-=13;
                                    if(depth[i+rim]>here+3)ao-=13;
                                    if(depth[i-vert]>here+3)ao-=21;
                                    if(depth[i+vert]>here+3)ao-=8;
                                }
                                if(sad>0&&yy<-1.6&&ao<256)ao+=(int)((256-ao)*sad*.92);
                                red+=Channel(color,16)*ao>>8;green+=Channel(color,8)*ao>>8;blue+=(color&255)*ao>>8;alpha+=255;
                            }else if(i>=vert+rim&&i<depth.Length-vert-rim&&
                                (depth[i-rim]>0||depth[i+rim]>0||depth[i-vert]>0||depth[i+vert]>0||
                                 depth[i-down-diag]>0||depth[i-down+diag]>0||depth[i+down-diag]>0||depth[i+down+diag]>0)){
                                red+=255;green+=253;blue+=242;alpha+=255;
                            }
                        }
                    }
                    if(alpha<samples*255&&Math.Abs(yy)<1.7){
                        double xx=((x+.5)*ss-side*.5)*rx;
                        double q=xx*xx+yy*yy;
                        if(q<2.8){
                            int shadow=(int)((255*samples-alpha)*.27*Math.Exp(-1.65*q));
                            alpha+=shadow;red+=shadow/4;green+=shadow/6;blue+=shadow/10;
                        }
                    }
                    *dst++=((alpha/samples)<<24)|((red/samples)<<16)|((green/samples)<<8)|(blue/samples);
                }
            }
            // At cursor size the rim around two crossing limbs can enclose
            // one unpainted pixel. Reconstruct only fully enclosed samples
            // from the premultiplied rim, preserving open spaces and edges.
            int* buffer=(int*)tile.pixels;
            for(int y=1;y<n-1;y++){
                int end=(y+1)*n-1;
                for(int i=y*n+1;i<end;i++){
                    if((uint)buffer[i]>=0x40000000||buffer[i-1]>=0||buffer[i+1]>=0||
                       buffer[i-n]>=0||buffer[i+n]>=0||buffer[i-n-1]>=0||buffer[i+n-1]>=0||
                       buffer[i-n+1]>=0||buffer[i+n+1]>=0)continue;
                    int a=buffer[i-1],b=buffer[i+1],c=buffer[i-n],d=buffer[i+n];
                    buffer[i]=(int)((((uint)a&0xfcfcfcfc)>>2)+(((uint)b&0xfcfcfcfc)>>2)+
                                   (((uint)c&0xfcfcfcfc)>>2)+(((uint)d&0xfcfcfcfc)>>2));
                }
            }
            return tile;
        }
        public void Dispose(){
            if(tile!=null){tile.Dispose();tile=null;}logical=0;
            paint=null;depth=null;
        }
    }
}
