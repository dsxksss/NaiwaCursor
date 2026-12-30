using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Lihua {
    // The store lives on the same transparent surface as the dial.
    // Showing the built-in character never changes the desktop cursor.
    internal sealed partial class TrayDial {
        double storeAt=-1,storeBack=-1,storeLength,storeFrom;
        bool storePress;
        internal System.Windows.Forms.ToolStripMenuItem ShopCommand;
        bool shopPress;

        void ResetStore(){
            storeAt=storeBack=-1;
            storePress=shopPress=false;
        }
        internal void OpenStore(double now){
            if(storeAt>=0||colors!=null||View.Closing)return;
            View.Select(-1,-1,now);
            View.StoreHover(false);
            waiting=null;confirmed=null;pending=null;
            pressed=storePress=false;Capture=false;
            storeAt=now;storeBack=-1;
            storeLength=StartAct==null?260:StartAct("left");
            wake();
        }
        internal void BackStore(double now){
            if(storeAt<0||storeBack>=0)return;
            pressed=storePress=false;Capture=false;
            View.StoreHover(false);
            storeFrom=StoreCoverage(now);storeBack=now;
            wake();
        }
        double StoreCoverage(double now){
            double t=Math.Max(0,Math.Min(1,storeBack<0?(now-storeAt)/235:(now-storeBack)/185));
            t=t*t*(3-2*t);
            return storeBack<0?t:storeFrom*(1-t);
        }
        void PaintStore(Graphics g,float zoom,PointF origin,double now){
            double k=StoreCoverage(now);
            View.ColorCover=(float)k;
            View.Paint(g,zoom,origin,now);
            if(k<=0){
                if(storeBack>=0){
                    ResetStore();
                    if(ReleaseAct!=null)ReleaseAct();
                }
                return;
            }
            double elapsed=Math.Max(0,Math.Min(storeLength,now-storeAt));
            var pose=Perform==null?null:Perform("left",elapsed,zoom);
            View.StorePage(g,zoom,origin,k,pose);
        }
    }

    internal sealed partial class DialView {
        internal bool OverDownloads {get;private set;}
        internal bool DownloadsHover(bool hot){
            if(hot==OverDownloads)return false;
            OverDownloads=hot;dirty=true;return true;
        }
        internal static bool DownloadsHit(double x,double y){
            double dx=Math.Max(0,Math.Abs(x)-58),dy=y-84;
            return dx*dx+dy*dy<=14*14;
        }
        internal bool OverStore {get;private set;}
        internal bool StoreHover(bool hot){
            if(hot==OverStore)return false;
            OverStore=hot;dirty=true;
            return true;
        }
        internal static bool StoreHit(double x,double y,bool back){
            double dx=Math.Max(0,Math.Abs(x)-(back?49:41)),dy=y-(back?120:44);
            return dx*dx+dy*dy<=(back?19*19:16*16);
        }
        static readonly Color sun=Color.FromArgb(255,215,83);
        void StoreButton(Graphics g,bool back,double alpha){
            var s=g.Save();
            g.TranslateTransform(0,back?120:44);
            Color background=Alpha(back?(OverStore?Grey(61):ink):(OverStore?ink:sun),alpha);
            Color foreground=Alpha(back||OverStore?paper:ink,alpha);
            using(var shape=Pill(back?136:114,back?38:32))
            using(var brush=new SolidBrush(background))g.FillPath(brush,shape);
            using(var pen=new Pen(foreground,1.7f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                pen.LineJoin=LineJoin.Round;
                if(back){
                    g.DrawLines(pen,new[]{new Point(-34,-5),new Point(-39,0),new Point(-34,5)});
                    g.DrawLine(pen,-39,0,-26,0);
                }else{
                    g.DrawPolygon(pen,new[]{new Point(-38,-3),new Point(-27,-3),new Point(-26,7),new Point(-39,7)});
                    g.DrawArc(pen,-35.5f,-7,6,8,180,180);
                }
            }
            Type(g,back?"返回菜单":"角色商店",label,foreground,10,0,79);
            g.Restore(s);
        }
        internal void StorePage(Graphics g,float scale,PointF at,double k,Bitmap picture){
            var state=g.Save();
            g.TranslateTransform(at.X,at.Y);g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TextRenderingHint=TextRenderingHint.AntiAlias;
            // Expand out of the hub button, retaining the dial's shadow.
            float radius=(float)(183*k);
            g.TranslateTransform(0,(float)(44*(1-k)));
            Disk(g,paper,radius);
            if(k<1){
                using(var clip=new GraphicsPath()){
                    clip.AddEllipse(-radius,-radius,radius*2,radius*2);
                    g.SetClip(clip,CombineMode.Intersect);
                }
            }
            using(var heading=new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel))
                Type(g,"角色商店",heading,ink,0,-134,151);
            var portrait=g.Save();g.TranslateTransform(0,-40);
            Disk(g,Color.FromArgb(255,243,199),66);
            if(picture!=null){
                float w=picture.Width/scale,h=picture.Height/scale;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(picture,new RectangleF(-w/2,-h/2,w,h),
                    new RectangleF(0,0,picture.Width,picture.Height),GraphicsUnit.Pixel);
            }else Symbol(g,8,ink,0,0,3.4);
            g.Restore(portrait);
            using(var name=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel))
                Type(g,"奶蛙",name,ink,-63,51,55);
            Type(g,"内置",small,Grey(76),-16,52,40);
            var badge=g.Save();g.TranslateTransform(53,52);
            using(var shape=Pill(84,28))
            using(var fill=new SolidBrush(Color.FromArgb(214,246,232)))g.FillPath(fill,shape);
            var green=Color.FromArgb(0,101,70);
            Symbol(g,9,green,-25,0,.60);
            Type(g,"使用中",label,green,9,0,52);
            g.Restore(badge);
            var shop=g.Save();g.TranslateTransform(0,84);
            using(var shape=Pill(144,28))
            using(var fill=new SolidBrush(OverDownloads?ink:sun))g.FillPath(fill,shape);
            Type(g,"浏览下载站 ↗",label,OverDownloads?paper:ink,0,0,127);
            g.Restore(shop);
            StoreButton(g,true,1);
            g.Restore(state);
        }
    }
}
