using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Lihua {
    // All angles increase clockwise from twelve o'clock.  The focus expands
    // its two boundaries symmetrically, so it does not run away from the mouse.
    internal sealed partial class DialView : IDisposable {
        const double D=Math.PI/180;
        internal const int Margin=250;
        const double Center=86,Inside=92,Outside=155,Focus=167,FanStart=173,FanEnd=223;
        static readonly double[] stretch={-23.5,23.5,25.5,16.5,5.5,-5.5,-16.5,-25.5};
        readonly double[] weights=new double[8];
        readonly DialEntry[] groups;
        readonly DialEntry home;
        Bitmap plate;
        float plateScale;
        DialEntry branch,caption;
        readonly Font fanText=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font small=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Font label=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font title=new Font("Microsoft YaHei UI",32,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font number=new Font("Segoe UI",41,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly StringFormat align=new StringFormat(StringFormat.GenericTypographic){
            Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip};
        internal int Hot=-1,Choice=-1;
        internal float ColorCover;
        internal bool Nested {get{return branch!=null;}}
        internal DialEntry Parent {get{return branch??(Hot<0?home:groups[Hot]);}}
        internal DialEntry Target {get{return Choice<0?Parent:Parent.Children[Choice];}}
        internal string Description {get{return performing!=null?performing.Title+(AnimatingAct?"，播放中":"，已播放"):caption.Title+"，"+caption.Detail+(caption==home?"，角色商店，快捷键 S":"");}}
        internal bool Closing {get{return closeAt>=0;}}
        internal bool Done(double now){return Closing&&now>=closeAt+146;}
        internal byte Opacity(double now){
            return (byte)Math.Round(255*Ease(-14,46,Closing?closeAt:now)*(Closing?1-Ease(closeAt+78,closeAt+146,now):1));
        }
        internal DialView(DialEntry[] items,string text){
            groups=items;
            home=new DialEntry("奶蛙指针","奶蛙",text,null);
            slides[0].item=caption=home;
            foreach(var group in groups)foreach(var item in group.Children)
                if(item.IsToggle)toggles.Add(item,new ToggleMotion(item.Checked));
        }
        public void Dispose(){
            if(plate!=null)plate.Dispose();
            fanText.Dispose();small.Dispose();label.Dispose();title.Dispose();number.Dispose();align.Dispose();
        }
        static double Clamp(double t){return Math.Min(1,Math.Max(0,t));}
        static double Ease(double a,double b,double x){double t=Clamp((x-a)/(b-a));return t*t*(3-2*t);}
        static double Delta(double a,double b){return ((a-b)%360+540)%360-180;}
        static double Mid(int i){return 22.5+i*45;}
        double Edge(int i){
            double r=i*45;
            for(int j=0;j<8;j++)r+=stretch[(i+8-j)%8]*weights[j];
            return r;
        }
        internal void Finish(double now){closeAt=now;dirty=true;}
        internal ToolStripMenuItem Choose(double now){
            if(Choice<0||!Target.Enabled)return null;
            if(Target.Children.Length==0)return Target.Command;
            StopAct();
            Advance(now);ExchangeFan(now,true);branch=Target;Choice=-1;Retitle(1);dirty=true;
            return null;
        }
        // A fixed command axis and a small dead band prevent the expanding
        // petal from capturing its neighbour. Keep the visible edges for
        // outward movement to the outer row.
        internal void Move(double x,double y,double now){
            if(Closing)return;
            double r=Math.Sqrt(x*x+y*y),a=Math.Atan2(x,-y)/D;
            if(a<0)a+=360;
            if(r<(Hot<0?Center:Center-7)){Select(branch==null&&!ShowingAct?-1:Hot,-1,now);return;}
            if(r>FanEnd){Select(Hot,-1,now);return;}
            if(r<Focus+3){
                int i=(int)(a/45)%8;
                if(Hot>=0){
                    // A wider fan needs a wider outward path to its end items.
                    // Keep the original hysteresis around the inner icons.
                    double limit=Parent.FanSpan>100
                        ?25+(Parent.FanSpan*.5-25)*Ease(104,160,r)
                        :25+20*Ease(134,160,r);
                    if(Math.Abs(Delta(a,Mid(Hot)))<limit)i=Hot;
                }
                Select(i,-1,now);
                Steer(Delta(a,Mid(i)),r,now);
                if(r>139)Reveal(now);
                return;
            }
            if(Hot<0)return;
            Steer(0,170,now);Reveal(now);
            if(paintedFan<.72||r<FanStart||r>FanStart+(FanEnd-FanStart)*paintedFan){
                Select(Hot,-1,now);return;
            }
            double offset=Delta(a,Mid(Hot));
            double[] edges=Parent.FanEdges;
            int n=Parent.Children.Length,j=0;
            while(j+1<n&&offset>edges[j+1])j++;
            var item=Parent.Children[j];
            double l=(offset-edges[j])*D*r,rr=(edges[j+1]-offset)*D*r;
            double inset=Math.Min(r-FanStart,FanStart+(FanEnd-FanStart)*paintedFan-r);
            double curve=Math.Max(0,8-inset);
            double edge=2.1+8-Math.Sqrt(Math.Max(0,64-curve*curve));
            bool gap=l<(item.JoinedStart?.7:edge)||rr<(item.JoinedEnd?.7:edge);
            Select(Hot,gap?-1:j,now);
        }
        static readonly Color ink=Color.FromArgb(21,21,23),paper=Color.FromArgb(251,251,251);
        static Color Grey(double v){int n=(int)Math.Round(v);return Color.FromArgb(n,n,n);}
        static Color Alpha(Color c,double a){return Color.FromArgb((int)(255*Clamp(a)),c);}
        static PointF PointAt(double a,double r){return new PointF((float)(Math.Sin(a*D)*r),(float)(-Math.Cos(a*D)*r));}
        static void Disk(Graphics g,Color c,double r){
            using(var b=new SolidBrush(c))g.FillEllipse(b,(float)-r,(float)-r,(float)(2*r),(float)(2*r));
        }
        static GraphicsPath Pill(double w,double h){
            var path=new GraphicsPath();float r=(float)h/2,x=(float)Math.Max(0,(w-h)/2);
            path.AddArc(-x-r,-r,2*r,2*r,90,180);path.AddArc(x-r,-r,2*r,2*r,270,180);
            path.CloseFigure();return path;
        }
        // Trim both arcs by different angles to keep the channels a constant
        // width. The four quadratic fillets meet the radial lines tangentially.
        static GraphicsPath Sector(double a,double b,double ri,double ro,double gap,double k,
                                   bool joinLeft=false,bool joinRight=false){
            var p=new GraphicsPath();
            double l=joinLeft?.7:gap,r=joinRight?.7:gap;
            double li=Math.Asin(l/ri)/D,lo=Math.Asin(l/ro)/D;
            double riGap=Math.Asin(r/ri)/D,roGap=Math.Asin(r/ro)/D;
            k=Math.Max(.01,Math.Min(k,Math.Min((ro-ri)*.48,((b-a)*D*ri-2*gap)*.45)));
            double kl=joinLeft?.01:k,kr=joinRight?.01:k;
            double i=li+kl/ri/D,o=lo+kl/ro/D,ii=riGap+kr/ri/D,oo=roGap+kr/ro/D;
            PointF ai=PointAt(a+li,ri),bi=PointAt(b-riGap,ri),ao=PointAt(a+lo,ro),bo=PointAt(b-roGap,ro);
            p.AddArc((float)-ro,(float)-ro,(float)(2*ro),(float)(2*ro),(float)(a+o-90),(float)(b-a-o-oo));
            p.AddBezier(PointAt(b-oo,ro),bo,bo,PointAt(b-roGap,ro-kr));
            p.AddBezier(PointAt(b-riGap,ri+kr),bi,bi,PointAt(b-ii,ri));
            p.AddArc((float)-ri,(float)-ri,(float)(2*ri),(float)(2*ri),(float)(b-ii-90),(float)(a-b+i+ii));
            p.AddBezier(PointAt(a+i,ri),ai,ai,PointAt(a+li,ri+kl));
            p.AddBezier(PointAt(a+lo,ro-kl),ao,ao,PointAt(a+o,ro));
            p.CloseFigure();return p;
        }
        static void Slice(Graphics g,Color color,double a,double b,double ri,double ro,double gap,double corner){
            if((b-a)*D*ri<2*gap+1||ro-ri<1)return;
            using(var p=Sector(a,b,ri,ro,gap,corner))
            using(var fill=new SolidBrush(color))g.FillPath(fill,p);
        }
        void Type(Graphics g,string text,Font font,Color color,double x,double y,float maxWidth){
            var save=g.Save();
            g.TranslateTransform((float)x,(float)y);
            float w=g.MeasureString(text,font,PointF.Empty,align).Width;
            if(w>maxWidth)g.ScaleTransform(maxWidth/w,maxWidth/w);
            using(var brush=new SolidBrush(color))g.DrawString(text,font,brush,PointF.Empty,align);
            g.Restore(save);
        }
        static void Symbol(Graphics g,int index,Color color,double x,double y,double factor){
            var state=g.Save();g.TranslateTransform((float)x,(float)y);g.ScaleTransform((float)factor,(float)factor);
            DialGlyph.Draw(g,index,color);g.Restore(state);
        }
        void Caption(Graphics g,DialEntry item,double slide,double alpha){
            if(alpha<.005||item==null)return;
            var state=g.Save();
            g.TranslateTransform((float)(slide*147),0);g.RotateTransform((float)(slide*22));
            bool num=char.IsDigit(item.Title[0]);
            if(item.IsToggle)ToggleCaption(g,item,alpha);
            else if(item==home){
                Symbol(g,8,Alpha(ink,alpha),0,-53,1);
                Type(g,item.Title,title,Alpha(ink,alpha),0,-20,134);
                Type(g,item.Detail,small,Alpha(Grey(72),alpha),0,9,143);
                StoreButton(g,false,alpha);
            }else{
                Type(g,item.Title,num?number:title,Alpha(ink,alpha),0,-10,134);
                Type(g,item.Detail,small,Alpha(Grey(84),alpha),0,25,143);
            }
            g.Restore(state);
        }
        void Hub(Graphics g,double progress,double now,float scale){
            double morph=Ease(0,.56,progress);
            using(var shape=Pill(172,48+(2*Center-48)*morph)){
                using(var fill=new SolidBrush(Grey(226)))g.FillPath(fill,shape);
                var s=g.Save();g.SetClip(shape,CombineMode.Intersect);
                if(morph<.99){
                    double fade=1-Ease(0,.7,morph);
                    g.TranslateTransform((float)(-126*morph),0);g.RotateTransform((float)(-20*morph));
                    Symbol(g,8,Alpha(ink,fade),-59,0,.89);
                    Type(g,"奶蛙指针",label,Alpha(ink,fade),-10,0,81);
                    Type(g,"Esc",small,Alpha(Grey(82),fade),55,0,30);
                    g.TranslateTransform(55,0);
                    using(var outline=Pill(39,23))using(var pen=new Pen(Alpha(Grey(160),fade)))g.DrawPath(pen,outline);
                }
                g.Restore(s);
                s=g.Save();g.SetClip(shape,CombineMode.Intersect);
                if(performing!=null)DrawAct(g,now,scale);
                else foreach(var slide in slides)if(slide.item!=null){
                    double x=slide.position.x;
                    Caption(g,slide.item,x+(1-morph),Ease(.23,.95,morph)*(1-Ease(.28,.87,Math.Abs(x))));
                }
                g.Restore(s);
            }
        }
        void Wedge(Graphics g,int id,double a,double b,double appear){
            // Sweep a single band across adjacent petals. Draw the glyphs in
            // both polarities so their contrast survives the moving boundary.
            double m=(a+b)/2,d=Math.Abs(Delta(inkAngle,m)),half=(b-a)/2;
            double bow=Math.Min(inkHalf*.6,Math.Abs(flow)*10+Math.Abs(strength.v)*.34);
            if(d+half<=inkHalf-bow+.01){Piece(g,id,a,b,appear,true);return;}
            Piece(g,id,a,b,appear,false);
            if(inkHalf<.1||d>=half+inkHalf+bow)return;
            var state=g.Save();
            using(var band=LiquidMask(inkAngle,inkHalf,bow,83,183)){
                g.SetClip(band,CombineMode.Intersect);
            }
            Piece(g,id,a,b,appear,true);
            g.Restore(state);
        }
        void Piece(Graphics g,int id,double a,double b,double appear,bool dark){
            double lift=lifts[id].x;
            double pulse=Limit(lifts[id].v/14,1);
            double ri=Inside-2.3*pulse,ro=ri+(Outside-ri+12*lift+5*pulse)*appear;
            if(ro-ri<1.5)return;
            Slice(g,dark?ink:Grey(226),a,b,ri,ro,3,12+4*Math.Abs(pulse));
            double show=Ease(.32,.88,lift),angle=(a+b)/2;
            double rotation=Delta(angle,0);
            if(rotation>90)rotation-=180;
            if(rotation< -90)rotation+=180;
            var state=g.Save();
            PointF pt=PointAt(angle,(ri+ro)/2);
            g.TranslateTransform(pt.X,pt.Y);
            double iconX=-23*show,iconY=0,labelX=17,labelY=0;
            bool vertical=id==1||id==2||id==5||id==6;
            if(vertical){
                iconX=labelX=0;iconY=-22*show;labelY=14;
            }else g.RotateTransform((float)(rotation*show));
            var color=Alpha(dark?Color.White:ink,appear);
            var inner=g.Save();g.TranslateTransform((float)iconX,(float)iconY);
            if(!vertical)g.RotateTransform((float)(-rotation*show));
            Symbol(g,id,color,0,0,appear*(1+.083*pulse));g.Restore(inner);
            if(show>.01)Type(g,groups[id].Label,label,Alpha(color,show*appear),labelX,labelY,52);
            g.Restore(state);
        }
        // The chip shows the saved colour even when the hover mask is
        // moving. A pencil distinguishes it from an on/off indicator.
        static void PaintChip(Graphics g,DialEntry item,bool hover,double alpha){
            if(alpha<=0)return;
            bool on=item.Enabled;
            Color color=on?item.Swatch():Grey(218);
            double r=hover?13:12;
            Disk(g,Alpha(hover?Color.White:Grey(on?178:195),alpha),r+1.4);
            Disk(g,Alpha(on?Color.White:Grey(225),alpha),r+.7);
            Disk(g,Alpha(color,alpha),r);
            Color mark=on?Tile.Outline(color):Grey(130);
            using(var b=new SolidBrush(Alpha(mark,alpha))){
                if(!on){
                    using(var pen=new Pen(b,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                        g.DrawLine(pen,-5,5,5,-5);
                    return;
                }
                var state=g.Save();g.RotateTransform(-45);
                g.FillPolygon(b,new[]{new PointF(-7,0),new PointF(-4.2f,-2),new PointF(3.7f,-2),
                    new PointF(3.7f,2),new PointF(-4.2f,2)});
                g.FillRectangle(b,4.9f,-2,2.1f,4);
                g.Restore(state);
            }
        }
        void Petal(Graphics g,DialEntry item,double a,double b,double expand,bool hover){
            double ro=FanStart+(FanEnd-FanStart)*expand;
            if(ro-FanStart<1)return;
            using(var path=Sector(a,b,FanStart,ro,2.1,8,item.JoinedStart,item.JoinedEnd))
            using(var fill=new SolidBrush(hover?ink:Grey(item.Enabled||item.JoinedStart||item.JoinedEnd?228:238)))
                g.FillPath(fill,path);
            if(expand<.68)return;
            Color text=Alpha(hover?Color.White:item.Enabled?ink:Grey(104),Ease(.68,.96,expand));
            double angle=(a+b)/2,tilt=Delta(angle,0);
            if(tilt>90)tilt-=180;
            if(tilt< -90)tilt+=180;
            // Keep Chinese and numbers upright on the sides of the dial.
            double rotation=Math.Abs(tilt)>48?0:tilt;
            PointF at=PointAt(angle,(FanStart+ro)/2);
            var saved=g.Save();
            g.TranslateTransform(at.X,at.Y);g.RotateTransform((float)rotation);
            if(item.Swatch!=null){
                g.RotateTransform((float)-rotation);
                PaintChip(g,item,hover,Ease(.68,.96,expand));
                g.Restore(saved);return;
            }
            string name=item.Label;
            bool stack=rotation==0&&Math.Abs(tilt)>48&&name.Length>=4&&!Char.IsDigit(name[0]);
            if(item.IsToggle){
                double alpha=Ease(.7,.97,expand);
                if(stack){
                    Type(g,name.Substring(0,2),fanText,text,0,-15,32);
                    Type(g,name.Substring(2),fanText,text,0,0,32);
                }else Type(g,name,fanText,text,0,-8,Math.Abs(tilt)>48?38:58);
                if(alpha>0)ToggleTrack(g,item,0,stack?16:11,true,hover,alpha);
            }else if(stack){
                Type(g,name.Substring(0,2),fanText,text,0,-9,35);
                Type(g,name.Substring(2),fanText,text,0,8,35);
            }else{
                Type(g,name,fanText,text,0,item.Checked?-3:0,Math.Abs(tilt)>48?37:57);
            }
            if(!item.IsToggle&&item.Checked){
                using(var brush=new SolidBrush(text))g.FillEllipse(brush,-2.4f,stack?18:9,4.8f,4.8f);
            }
            g.Restore(saved);
        }
        void DrawFan(Graphics g,DialEntry owner,int id,double expand,bool live){
            if(expand<.01||owner==null)return;
            int n=owner.Children.Length;
            double start=Mid(id);
            double from=owner.FanAngle(outerCursor.x),to=owner.FanAngle(outerCursor.x+1);
            double pos=start+(from+to)/2;
            double half=live?Math.Max(0,outerFill.x)*(to-from)*.5:0;
            for(int j=0;j<n;j++){
                double a=start+owner.FanEdges[j],b=start+owner.FanEdges[j+1];
                var entry=owner.Children[j];
                if(entry.Enabled&&half>0&&pos-half<=a+.3&&pos+half>=b-.3){
                    Petal(g,entry,a,b,expand,true);continue;
                }
                Petal(g,entry,a,b,expand,false);
                if(!entry.Enabled||half<.1||pos+half<a||pos-half>b)continue;
                var state=g.Save();
                using(var p=LiquidMask(pos,half,Math.Min(.55*half,Math.Abs(outerCursor.v)*.24),167,FanEnd+12))
                    g.SetClip(p,CombineMode.Intersect);
                Petal(g,entry,a,b,expand,true);g.Restore(state);
            }
        }
        void Backing(Graphics g,DialEntry owner,int id,double fan){
            if(fan<.01||owner==null)return;
            double m=Mid(id),span=owner.FanSpan,a=m-span/2-2.2,b=m+span/2+2.2;
            double outR=166+(FanEnd+10-166)*fan;
            for(int i=4;i>=1;i--)
                Slice(g,Color.FromArgb(9,0,0,0),a-.55*i,b+.55*i,145,outR+i*2.5,0,14);
            Slice(g,paper,a,b,145,outR,0,14);
        }
        static void Shadow(Graphics g,double r){
            var state=g.Save();g.TranslateTransform(0,3);
            for(int i=8;i>=1;i--)Disk(g,Color.FromArgb(9-i,0,0,0),r+i*1.86);
            g.Restore(state);
        }
        void Face(Graphics g,double reveal,double fan,double oldFan,float scale,PointF at){
            if(reveal<.01)return;
            double r=89+94*reveal;
            // The large concentric shadow is constant after opening. Paint
            // it once at device resolution instead of blending 8 disks/tick.
            if(reveal==1){
                int half=(int)Math.Ceiling(204*scale);
                if(plate==null||scale!=plateScale){
                    if(plate!=null)plate.Dispose();
                    plateScale=scale;
                    plate=new Bitmap(half*2,half*2,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var p=Graphics.FromImage(plate)){
                        p.SmoothingMode=SmoothingMode.AntiAlias;p.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        p.TranslateTransform(half,half);p.ScaleTransform(scale,scale);
                        Shadow(p,r);Disk(p,paper,r);
                    }
                }
                var saved=g.Save();g.ResetTransform();
                g.DrawImageUnscaled(plate,(int)at.X-half,(int)at.Y-half);
                g.Restore(saved);
                if(fan<.01&&oldFan<.01)return;
            }else Shadow(g,r);
            Backing(g,departing,departingId,oldFan);
            Backing(g,Parent,Hot,fan);
            Disk(g,paper,r);
        }
        internal void Paint(Graphics g,float scale,PointF at,double now){
            Advance(now);dirty=false;
            double progress=Closing?Clamp(closeAt/295)*(1-Clamp((now-closeAt)/146)):Clamp(now/295);
            double open=Ease(.63,.99,progress);
            double fan=OpenFan(now)*open;
            double oldFan=departing==null?0:leaveHeight*(1-Ease(leaveAt,leaveAt+126,now))*open;
            if(oldFan<.005)departing=null;
            paintedFan=fan;
            double reveal=Ease(.05,.67,progress);
            var origin=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TextRenderingHint=TextRenderingHint.AntiAlias;
            g.TranslateTransform(at.X,at.Y);g.ScaleTransform(scale,scale);
            fan*=1-ColorCover;oldFan*=1-ColorCover;
            Face(g,reveal,fan,oldFan,scale,at);
            if(ColorCover>=1){g.Restore(origin);return;}
            if(progress>.09){
                using(var pen=new Pen(Grey(144),1.05f)){
                    for(int i=0;i<8;i++){
                        double a=Edge(i),b=Edge(i+1);
                        double appear=Ease(.10+i*.071,.49+i*.071,progress);
                        if(appear<.02)continue;
                        Wedge(g,i,a,b,appear);
                        for(int j=0;j<10;j++){
                            double t=a+(b-a)*j/10;
                            double r=161+11*lifts[i].x+4*Limit(lifts[i].v/14,1);
                            double cover=fan>.01&&Math.Abs(Delta(t,Mid(Hot)))<Parent.FanSpan/2+2.3?fan:0;
                            if(departing!=null&&Math.Abs(Delta(t,Mid(departingId)))<departing.FanSpan/2+2.3)
                                cover=Math.Max(cover,oldFan);
                            if(cover>.54)continue;
                            if(reveal<1||appear<.82)continue;
                            g.DrawLine(pen,PointAt(t,r),PointAt(t,r+(j%5==0?7:3.4)*(1-Ease(0,.54,cover))));
                        }
                    }
                }
            }
            DrawFan(g,departing,departingId,oldFan,false);
            DrawFan(g,Parent,Hot,fan,true);
            Hub(g,progress,now,scale);
            g.Restore(origin);
        }
    }
}
