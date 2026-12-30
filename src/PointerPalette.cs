using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Lihua {
    // Shared in-place palette for the radial and classic tray menus.
    internal sealed class ColorBloom : IDisposable {
        internal const int Side=366, CX=183, CY=183, Count=19;
        internal const int Drop=19,Hex=20,Reset=21;
        const int Radius=116;
        static readonly int[] rgb={
            0x605860,0xFF674F,0xFFDF46,0xA4F843,0x27F56E,0x13EFC2,
            0x16EAF4,0x42ADFF,0x755CFA,0xD945F5,0xFA41B2,0xFF4164,
            0xDBE0E4,0xFFF7CA,0xD2FFDF,0xCFF7FB,0xDDD8FF,0xFFD6ED,0xFFFFFF
        };
        static Color Solid(int n){return Color.FromArgb(n|unchecked((int)0xff000000));}
        internal static Color At(int n){return n==0?Color.Empty:Solid(rgb[n]);}
        internal static string Code(Color c){return (c.ToArgb()&0xffffff).ToString("X6");}
        internal static Color Parse(string s){
            int v;
            return s!=null&&s.Length==6&&int.TryParse(s,NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,out v)?Solid(v):Color.Empty;
        }
        internal static PointF Center(int n){
            double a=(n<12?n*Math.PI/6:(n-12)*Math.PI/3)-Math.PI/2;
            double r=(n<12?67:n<18?38:0)*.93;
            return new PointF(CX+(float)(r*Math.Cos(a)),CY+(float)(r*Math.Sin(a)));
        }
        internal static int Hit(double x,double y){
            double dx=x-CX,dy=y-CY;
            if(Math.Abs(dx)<=80&&Math.Abs(dy-136)<=21)return Hex;
            if(Math.Abs(Math.Abs(dx)-84)<=20&&Math.Abs(dy+126)<=20)return dx<0?Drop:Reset;
            int closest=-1;
            double best=29*29;
            for(int i=0;i<Count;i++){
                PointF p=Center(i);
                double d=(x-p.X)*(x-p.X)+(y-p.Y)*(y-p.Y);
                if(d<best){best=d;closest=i;}
            }
            return closest;
        }
        // Layout is fixed in menu coordinates. Only the ink floats; the same
        // pointer position keeps selecting the same swatch throughout a cycle.
        internal int Hot=-1;
        internal Color Saved;
        internal static readonly Color PointerDefault=Solid(0x686664);
        readonly ImpactFan sample;
        Color DefaultInk {get{return sample==null?PointerDefault:ImpactFan.DefaultTint;}}
        Color PreviewInk {get{var c=Preview;return c.IsEmpty?DefaultInk:c;}}
        internal string Input;
        internal Action Back;
        internal Func<Color,Color> Apply;
        int down=-1;
        // Position and velocity are preserved when we cross a boundary or
        // reverse. All petals share the exact solution for a single time step.
        struct Response {
            readonly double xx,xv,vx,vv;
            internal Response(double dt){
                const double decay=30,turn=23;
                double e=Math.Exp(-decay*dt),c=e*Math.Cos(turn*dt),s=e*Math.Sin(turn*dt)/turn;
                xx=c+decay*s;xv=s;vx=-(decay*decay+turn*turn)*s;vv=c-decay*s;
            }
            internal void Step(ref float value,ref float velocity,float target){
                double x=value-target,v=velocity;
                value=(float)(target+xx*x+xv*v);velocity=(float)(vx*x+vv*v);
                if(Math.Abs(value-target)<.0004&&Math.Abs(velocity)<.015){value=target;velocity=0;}
            }
        }
        struct Motion {
            internal float lift,speed,x,dx,y,dy,press,pv;
        }
        readonly Motion[] petals=new Motion[Count];
        readonly PointF[] centers=new PointF[Count];
        static float Unit(float x){return Math.Min(1,Math.Max(0,x));}
        void Advance(double now){
            double dt=(now-last)*.001;
            if(dt<=0&&Animate)return;
            last=now;
            var step=new Response(Animate?dt:1);
            int hot=Input==null?Hot:-1;
            for(int i=0;i<Count;i++){
                bool hit=i==hot;
                if(!hit&&petals[i].lift==0&&petals[i].speed==0&&petals[i].press==0&&petals[i].pv==0){
                    petals[i]=new Motion();continue;
                }
                step.Step(ref petals[i].lift,ref petals[i].speed,hit?1:0);
                step.Step(ref petals[i].x,ref petals[i].dx,hit&&Animate?targetX:0);
                step.Step(ref petals[i].y,ref petals[i].dy,hit&&Animate?targetY:0);
                step.Step(ref petals[i].press,ref petals[i].pv,down==i?1:0);
            }
        }
        readonly Bitmap diskArt;
        readonly Font code=new Font("Consolas",17,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font title=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font tip=new Font("Microsoft YaHei UI",11,FontStyle.Regular,GraphicsUnit.Pixel);
        double last,pulse=-1000;
        float targetX,targetY;
        internal readonly bool Animate=SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast;
        internal ColorBloom(Color saved):this(saved,false){}
        internal ColorBloom(Color saved,bool feedback){
            Saved=saved;diskArt=MakeDisk();
            for(int i=0;i<Count;i++)centers[i]=Center(i);
            if(feedback){
                sample=new ImpactFan();
                sample.Choose(80,80,80,80,0,-70,70,true,false);
            }
        }
        internal Color Preview {get{
            if(Input!=null)return Input.Length==6?Parse(Input):Saved;
            return Hot>=0&&Hot<Count?At(Hot):Saved;
        }}
        internal string Caption {get{
            if(Hot==Drop&&Input==null)return "返回菜单";
            string name=sample==null?"指针":"反馈";
            if(Input!=null)return "输入"+name+"色值";
            if(Hot==Reset)return "重置"+name+"色";
            if(Hot==0)return "默认"+name+"色";
            return sample==null?"自绘指针颜色":"点击反馈颜色";
        }}
        internal string Value {get{return "#"+(Input!=null?Input.PadRight(6,'_'):Code(PreviewInk));}}
        internal void Hover(int index,double x,double y,double now){
            if(Hot!=index)Advance(now);
            targetX=targetY=0;
            if(index>=0&&index<Count){
                var c=centers[index];
                targetX=(float)((x-c.X)*.14);targetY=(float)((y-c.Y)*.14);
            }
            Hot=index;
        }
        internal void Press(double x,double y,double now){
            Advance(now);down=Hit(x,y);Hover(down,x,y,now);
        }
        internal void Release(double x,double y,double now){
            int first=down,hit=Hit(x,y);
            Advance(now);down=-1;Hover(hit,x,y,now);
            if(first>=0&&(hit==first||(first<Count&&hit>=0&&hit<Count)))Choose(hit,now);
        }
        internal void Choose(int hit,double now){
            if(hit==Drop){Back();return;}
            if(hit==Hex){if(Input!=null&&Input.Length==6)Commit(Parse(Input),now);else if(Input==null)Input="";return;}
            if(hit<0||hit>Reset)return;
            Commit(hit==Reset?Color.Empty:At(hit),now);
        }
        void Commit(Color color,double now){
            Input=null;Saved=Apply(color);pulse=now;
        }
        internal bool Key(Keys key,double now){
            if(key==Keys.Escape||key==Keys.Back&&Input==null){
                if(Input!=null)Input=null;else Back();
            }else if(key==Keys.Space||key==Keys.Enter){
                if(Input!=null){if(Input.Length==6)Commit(Parse(Input),now);}
                else if(Hot>=0)Choose(Hot,now);
            }else if(key==Keys.Back){
                if(Input.Length>0)Input=Input.Substring(0,Input.Length-1);
            }else if(key==Keys.Home){Choose(Reset,now);}
            else if(key==Keys.Right||key==Keys.Down||key==Keys.Left||key==Keys.Up||key==Keys.Tab||key==(Keys.Tab|Keys.Shift)){
                Input=null;
                int sign=key==Keys.Right||key==Keys.Down||key==Keys.Tab?1:-1;
                int n=key==Keys.Tab||key==(Keys.Tab|Keys.Shift)?Reset+1:Count;
                int i=Hot<0||Hot>=n?sign>0?0:n-1:(Hot+sign+n)%n;
                var p=Center(i);Hover(i,p.X,p.Y,now);
            }else return false;
            return true;
        }
        internal bool Character(char c){
            if(!Uri.IsHexDigit(c))return false;
            if(Input==null||Input.Length==6)Input="";
            Input+=char.ToUpperInvariant(c);return true;
        }
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            var path=new GraphicsPath();float d=2*r;
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();return path;
        }
        static Color Ring(double angle){
            double k=(angle*6/Math.PI+15)%12;
            int i=(int)k;
            Color a=Solid(i==0?0xff4268:rgb[i]),b=Solid(i==11?0xff4268:rgb[i+1]);
            double f=k-i;
            return Color.FromArgb((int)(a.R+(b.R-a.R)*f),(int)(a.G+(b.G-a.G)*f),(int)(a.B+(b.B-a.B)*f));
        }
        // Build the blurred spectrum once; the high-DPI rim is drawn separately.
        static Bitmap MakeHalo(){
            const int n=320;
            var map=new Bitmap(n,n,PixelFormat.Format32bppArgb);
            var data=map.LockBits(new Rectangle(0,0,n,n),ImageLockMode.WriteOnly,map.PixelFormat);
            try{
                var pixels=new int[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    double dx=x+.5-n/2,dy=y+.5-n/2;
                    double d=Math.Sqrt(dx*dx+dy*dy);
                    if(d>159||d<24)continue;
                    var c=Ring(Math.Atan2(dy,dx));
                    double fall=(d-104)/(d>104?27:50);
                    int alpha=(int)(65*Math.Exp(-fall*fall));
                    pixels[y*n+x]=(alpha<<24)|(c.ToArgb()&0xffffff);
                }
                Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
            }finally{map.UnlockBits(data);}
            return map;
        }
        // Cache the falloff at device scale. Recolour via a small premultiplied
        // lookup table instead of resampling an alpha bitmap on every frame.
        Bitmap light;
        byte[] falloff;
        int[] pixels;
        readonly int[] shades=new int[256];
        int lastGlow;
        void ResizeLight(int size){
            if(light!=null)light.Dispose();
            light=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
            falloff=new byte[size*size];pixels=new int[size*size];lastGlow=0;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                double dx=x+.5-size/2,dy=y+.5-size/2;
                falloff[y*size+x]=(byte)Math.Max(0,255-510*Math.Sqrt(dx*dx+dy*dy)/size);
            }
        }
        void Glow(Graphics g,Spot spot){
            int red=spot.color.R,gr=spot.color.G,blue=spot.color.B,a=(int)(145*spot.alpha);
            int tint=(a<<24)|(red<<16)|(gr<<8)|blue;
            float[] m;
            using(var matrix=g.Transform)m=matrix.Elements;
            int half=Math.Max(1,(int)Math.Round(84*m[0]));
            if(light==null||light.Width!=2*half)ResizeLight(2*half);
            if(lastGlow!=tint){
                for(int i=0;i<shades.Length;i++){
                    int u=(i*a+127)/255;
                    shades[i]=(u<<24)|((u*red/255)<<16)|((u*gr/255)<<8)|(u*blue/255);
                }
                for(int i=0;i<pixels.Length;i++)pixels[i]=shades[falloff[i]];
                var data=light.LockBits(new Rectangle(0,0,half*2,half*2),ImageLockMode.WriteOnly,light.PixelFormat);
                try{Marshal.Copy(pixels,0,data.Scan0,pixels.Length);}
                finally{light.UnlockBits(data);}
                lastGlow=tint;
            }
            var state=g.Save();
            g.ResetTransform();
            g.DrawImageUnscaled(light,(int)Math.Round(m[4]+m[0]*spot.x)-half,
                                      (int)Math.Round(m[5]+m[3]*spot.y)-half);
            g.Restore(state);
        }
        static Pen Soft(Color c,float w){
            var p=new Pen(c,w);p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;return p;
        }
        static void Fill(Graphics g,Color c,GraphicsPath path){
            using(path)using(var b=new SolidBrush(c))g.FillPath(b,path);
        }
        static void Circle(Graphics g,Color c,float x,float y,float r){
            using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);
        }
        static void Label(Graphics g,string text,Font f,float x,float y,Color c){
            using(var brush=new SolidBrush(c))
            using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(text,f,brush,x,y,sf);
        }
        static void ActionKey(Graphics g,float x,float y,bool active,bool reset){
            Circle(g,active?Solid(0x1B1C21):Solid(0xE8E9EC),x,y,17);
            using(var pen=Soft(active?Color.White:Solid(0x242429),1.85f)){
                if(reset){
                    g.DrawArc(pen,x-7,y-7,14,14,208,286);
                    g.DrawLines(pen,new[]{new PointF(x-7,y-8),new PointF(x-7,y-2),new PointF(x-1,y-2)});
                }else{
                    g.DrawLines(pen,new[]{new PointF(x,y-6),new PointF(x-6,y),new PointF(x,y+6)});
                    g.DrawLine(pen,x-5,y,x+7,y);
                }
            }
        }
        void Toolbar(Graphics g,double now){
            ActionKey(g,-84,-126,Hot==Drop,false);
            ActionKey(g, 84,-126,Hot==Reset,true);
            Label(g,Caption,title,0,-135,Solid(0x1B1C21));
            bool edit=Input!=null;
            var ink=PreviewInk;
            Fill(g,Solid(Hot==Hex||edit?0x303036:0x1B1C21),Round(-79,116,158,39,19.5f));
            if(sample==null){
                Circle(g,Tile.Outline(ink),-56,135.5f,9);
                Circle(g,ink,-56,135.5f,7.5f);
            }else{
                var state=g.Save();
                g.TranslateTransform(-56,130);
                g.ScaleTransform(.78f,.78f);
                double frame=Animate?.24-.14*Math.Cos((now-pulse)*Math.PI/420):.35;
                sample.Paint(g,Preview,frame);
                Circle(g,Tile.Outline(ink),0,0,6);
                Circle(g,ink,0,0,4.5f);
                g.Restore(state);
            }
            Label(g,Value,code,0,135.5f,Color.White);
            using(var p=Soft(Color.FromArgb(224,224,228),1.7f)){
                if(edit){
                    g.DrawLines(p,new[]{new PointF(48,135),new PointF(53,140),new PointF(61,130)});
                }else{
                    g.DrawPolygon(p,new[]{new PointF(49,142),new PointF(50,138),new PointF(59,129),new PointF(62,132),new PointF(53,141)});
                    g.DrawLine(p,57,131,60,134);
                }
            }
            if(edit)Label(g,"回车应用",tip,0,165,Solid(0x62626A));
        }
        // Composite the stationary rim and its spectral glow at 2x once.
        // Steady-state frames only need to animate the 19 petals and highlight.
        static Bitmap MakeDisk(){
            var disk=new Bitmap(640,640,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(disk))
            using(var halo=MakeHalo())
            using(var pen=new Pen(Color.White,1.65f)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(320,320);g.ScaleTransform(2,2);
                Circle(g,Solid(0x191B22),0,0,Radius);
                g.DrawImage(halo,-160,-160,320,320);
                for(int i=0;i<120;i++){
                    pen.Color=Ring((i+.5)*Math.PI/60);
                    g.DrawArc(pen,-112,-112,224,224,i*3,3.65f);
                }
            }
            return disk;
        }
        Bitmap cachedDisk;
        void Background(Graphics g,float zoom){
            if(zoom<1){
                // This high-resolution disk is still moving under the reveal
                // mask. Avoid an expensive filtered resize per transition frame.
                var saved=g.Save();
                g.InterpolationMode=InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(diskArt,-160,-160,320,320);
                g.Restore(saved);return;
            }
            // The host's transform includes monitor DPI and the opening zoom.
            // Once open the backing only needs a blit, not a 640px resample.
            float[] m;
            using(var matrix=g.Transform)m=matrix.Elements;
            int half=Math.Max(1,(int)Math.Round(160*m[0]));
            if(cachedDisk==null||cachedDisk.Width!=half*2){
                if(cachedDisk!=null)cachedDisk.Dispose();
                cachedDisk=new Bitmap(half*2,half*2,PixelFormat.Format32bppPArgb);
                using(var p=Graphics.FromImage(cachedDisk)){
                    p.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    p.PixelOffsetMode=PixelOffsetMode.Half;
                    p.DrawImage(diskArt,0,0,half*2,half*2);
                }
            }
            var state=g.Save();
            g.ResetTransform();
            g.DrawImageUnscaled(cachedDisk,(int)Math.Round(m[4])-half,(int)Math.Round(m[5])-half);
            g.Restore(state);
        }
        struct Spot {
            internal float x,y,r,alpha,check,vx,vy;
            internal Color color;
        }
        readonly Spot[] layout=new Spot[Count];
        Spot Petal(int i,float appear,double time){
            var motion=petals[i];
            float t=Unit(motion.lift);
            var p=centers[i];
            float x=(p.X-CX)*appear/.93f,y=(p.Y-CY)*appear/.93f;
            double phase=(i<12?i*Math.PI/6:(i-12)*Math.PI/3);
            double clock=time*.001;
            double wave=clock*(i<12?1.65:2.00)+phase;
            double swing=clock*1.37+phase*2;
            float life=Animate&&Input==null?(1-.78f*t)*appear:0;
            float cx=x+life*(float)(1.25*Math.Sin(clock*1.54)+1.3*Math.Sin(wave)-y*.025*Math.Sin(clock*1.3))+motion.x;
            float cy=y+life*(float)(1.45*Math.Cos(clock*1.85)+1.15*Math.Cos(swing)+x*.025*Math.Sin(clock*1.3))+motion.y;
            float r=24.8f+life*(float)(.62*Math.Cos(wave+1))-2.5f*motion.press;
            bool saved=At(i).ToArgb()==Saved.ToArgb();
            float click=(float)Math.Max(0,1-(time-pulse)/310);
            if(saved&&Animate)r+=(float)(4.2*click*Math.Sin(click*6.28));
            return new Spot{x=cx,y=cy,r=r,color=i==0?DefaultInk:At(i),check=saved?1:0,alpha=1};
        }
        // Keep the stack of nineteen stationary in depth. The one raised
        // swatch passes continuously from centre to centre, even on reversal.
        Spot Highlight(){
            Spot focus=new Spot();
            float sum=0,ink=0,red=0,green=0,blue=0;
            for(int i=0;i<Count;i++){
                var p=layout[i];float w=Unit(petals[i].lift);
                if(w==0)continue;
                focus.x+=p.x*w;focus.y+=p.y*w;focus.r+=p.r*w;
                // Settle the pigment slightly ahead of the shape so the
                // selected swatch is true to its hex value at the end of a flick.
                float pigment=Math.Max(w*.001f,w-.1f);
                ink+=pigment;red+=p.color.R*pigment;green+=p.color.G*pigment;blue+=p.color.B*pigment;
                focus.check+=p.check*w;sum+=w;
            }
            if(sum<.003f)return focus;
            focus.x/=sum;focus.y/=sum;
            for(int i=0;i<Count;i++){
                focus.vx+=petals[i].speed*(layout[i].x-focus.x);
                focus.vy+=petals[i].speed*(layout[i].y-focus.y);
            }
            focus.alpha=Unit(sum);
            focus.r=focus.r/sum+12*focus.alpha;
            focus.check/=sum;
            focus.color=Color.FromArgb((int)Math.Round(red/ink),(int)Math.Round(green/ink),(int)Math.Round(blue/ink));
            return focus;
        }
        static void PaintSpot(Graphics g,Spot p,bool raised){
            if(raised){
                // Stretch slightly along the instantaneous travel direction.
                float stretch=.115f*Unit((float)Math.Sqrt(p.vx*p.vx+p.vy*p.vy)/510);
                var state=g.Save();
                g.TranslateTransform(p.x,p.y);
                g.RotateTransform((float)(Math.Atan2(p.vy,p.vx)*180/Math.PI));
                g.ScaleTransform(1+stretch,1-.65f*stretch);
                Circle(g,Color.FromArgb((int)(255*p.alpha),p.color),0,0,p.r);
                using(var pen=new Pen(Color.FromArgb((int)(218*p.alpha),Color.White),1.5f))
                    g.DrawEllipse(pen,-p.r,-p.r,2*p.r,2*p.r);
                g.Restore(state);
            }else Circle(g,p.color,p.x,p.y,p.r);
            if(p.check>.001f){
                using(var pen=Soft(Color.FromArgb((int)(255*p.alpha*p.check),Tile.Outline(p.color)),2.3f))
                    g.DrawLines(pen,new[]{new PointF(p.x-5,p.y),new PointF(p.x-1,p.y+4),new PointF(p.x+6,p.y-4)});
            }
        }
        internal void Paint(Graphics g,float scale,double now,float open){
            Advance(now);
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(scale,scale);g.TranslateTransform(CX,CY);
            var disk=g.Save();
            float k=.93f*(.68f+.32f*open);
            g.ScaleTransform(k,k);
            Background(g,open);
            float appear=Animate?1-(float)Math.Pow(Math.Max(0,1-now/360),3):1;
            for(int i=0;i<Count;i++)layout[i]=Petal(i,appear,now);
            var focus=Highlight();
            if(focus.alpha>0)Glow(g,focus);
            for(int i=0;i<Count;i++)PaintSpot(g,layout[i],false);
            if(focus.alpha>0)PaintSpot(g,focus,true);
            g.Restore(disk);
            Toolbar(g,now);
            g.Restore(state);
        }
        public void Dispose(){
            code.Dispose();title.Dispose();tip.Dispose();diskArt.Dispose();
            if(light!=null)light.Dispose();
            if(cachedDisk!=null)cachedDisk.Dispose();
        }
    }

    // The classic (Shift+right click) and legacy menus host the very same
    // page as a menu item. No second activatable form or extra input hooks.
    internal sealed class PointerPalette : Control {
        readonly Timer timer=new Timer{Interval=15};
        readonly Stopwatch clock=new Stopwatch();
        readonly Func<ColorBloom> start;
        readonly Action close;
        ColorBloom bloom;
        float scale=1;
        double Now{get{return clock.Elapsed.TotalMilliseconds;}}
        internal PointerPalette(Func<ColorBloom> create,Action back){
            start=create;close=back;
            SetStyle(ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
            BackColor=Color.FromArgb(251,251,251);TabStop=true;
            AccessibleRole=AccessibleRole.Pane;
            Size=new Size(ColorBloom.Side,ColorBloom.Side);
            timer.Tick+=delegate{Invalidate();};
        }
        internal void Begin(){
            if(bloom!=null)bloom.Dispose();
            bloom=start();bloom.Back=close;
            clock.Restart();timer.Enabled=bloom.Animate;Invalidate();
        }
        internal void End(){timer.Stop();clock.Stop();}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(bloom!=null)bloom.Paint(e.Graphics,scale,Now,1);
        }
        protected override void OnResize(EventArgs e){
            base.OnResize(e);
            scale=Math.Max(.01f,Math.Min(Width,Height)/(float)ColorBloom.Side);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);if(bloom==null)return;
            double x=e.X/scale,y=e.Y/scale;
            bloom.Hover(ColorBloom.Hit(x,y),x,y,Now);Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);if(bloom!=null){bloom.Hover(-1,0,0,Now);Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(bloom==null||e.Button!=MouseButtons.Left)return;
            Focus();bloom.Press(e.X/scale,e.Y/scale,Now);Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);if(bloom==null||e.Button!=MouseButtons.Left)return;
            bloom.Release(e.X/scale,e.Y/scale,Now);Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(bloom!=null&&bloom.Key(key,Now)){Invalidate();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnKeyPress(KeyPressEventArgs e){
            if(bloom!=null&&bloom.Character(e.KeyChar)){e.Handled=true;Invalidate();}
            base.OnKeyPress(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();if(bloom!=null){bloom.Dispose();bloom=null;}}
            base.Dispose(disposing);
        }
    }
    sealed partial class Cat {
        Color pointerTint=Color.Empty,feedbackTint=Color.Empty;
        ToolStripMenuItem colorItem,feedbackColorItem;
        bool nativeDetail;
        // Keep the old optional pointer field. A feedback-only tint needs an
        // empty first slot, otherwise the two preferences could trade places.
        string ColorSuffix {get{
            if(pointerTint.IsEmpty&&feedbackTint.IsEmpty)return "";
            return ","+(pointerTint.IsEmpty?"":ColorBloom.Code(pointerTint))+
                   (feedbackTint.IsEmpty?"":","+ColorBloom.Code(feedbackTint));
        }}
        void ReadColors(string[] fields,int first){
            pointerTint=first<fields.Length?ColorBloom.Parse(fields[first]):Color.Empty;
            feedbackTint=first+1<fields.Length?ColorBloom.Parse(fields[first+1]):Color.Empty;
        }
        string TintLabel {get{return pointerTint.IsEmpty?"默认颜色":"#"+ColorBloom.Code(pointerTint);}}
        string FeedbackTintLabel {get{return feedbackTint.IsEmpty?"默认颜色":"#"+ColorBloom.Code(feedbackTint);}}
        bool SetTint(ref Color value,Color color,string name){
            if(value.ToArgb()==color.ToArgb())return false;
            Color previous=value;
            value=color;
            if(Save())return true;
            value=previous;RefreshMenu();
            tray.ShowBalloonTip(2400,name+"未保存","无法写入设置，已保留原颜色。",ToolTipIcon.Warning);
            return false;
        }
        Color PickPointerColor(Color color){
            if(!(showDot||hidePointer)||!SetTint(ref pointerTint,color,"指针颜色"))return pointerTint;
            if(marker!=null){dot.Hide();marker.Dispose();marker=null;}
            if(hidePointer&&!probe&&!paused){
                SetPointerMode();
                if(!hidePointer)Save();
            }
            return pointerTint;
        }
        Color PickFeedbackColor(Color color){
            if(clickFeedback)SetTint(ref feedbackTint,color,"反馈颜色");
            return feedbackTint;
        }
        ColorBloom MakeColors(){
            return new ColorBloom(pointerTint){Apply=PickPointerColor};
        }
        ColorBloom MakeFeedbackColors(){
            return new ColorBloom(feedbackTint,true){Apply=PickFeedbackColor};
        }
        void AddColors(ToolStripItemCollection items){
            dotItem=Item(items,"自绘指针",delegate{showDot=!showDot;Save();});
            colorItem=PaletteItem(items,"自绘指针颜色",MakeColors);
            clickFeedbackItem=Item(items,"点击反馈",delegate{
                clickFeedback=!clickFeedback;
                if(!clickFeedback)ClearClickFeedback();
                Save();
            });
            feedbackColorItem=PaletteItem(items,"点击反馈颜色",MakeFeedbackColors);
        }
        void RefreshColors(){
            dotItem.Enabled=!hidePointer;
            dotItem.Checked=colorItem.Enabled=hidePointer||showDot;
            clickFeedbackItem.Checked=feedbackColorItem.Enabled=clickFeedback;
        }
        ToolStripMenuItem PaletteItem(ToolStripItemCollection items,string label,Func<ColorBloom> create){
            var entry=Item(items,label,null);
            var page=new PointerPalette(create,delegate{entry.HideDropDown();}){AccessibleName=label};
            var host=new ToolStripControlHost(page){AutoSize=false,Margin=Padding.Empty,Padding=Padding.Empty,Size=page.Size};
            entry.DropDownItems.Add(host);
            entry.DropDownOpening+=delegate{
                var at=Cursor.Position;
                uint dx,dy;
                float scale=Native.GetDpiForMonitor(Native.MonitorFromPoint(at,2),0,out dx,out dy)==0?dx/96f:1;
                var area=Screen.FromPoint(at).WorkingArea;
                int side=Math.Max(1,Math.Min((int)Math.Round(ColorBloom.Side*scale),Math.Min(area.Width,area.Height)-48));
                host.Size=page.Size=new Size(side,side);
                page.Begin();
            };
            entry.DropDownOpened+=delegate{page.Focus();};
            entry.DropDownClosed+=delegate{page.End();};
            return entry;
        }
    }
}
