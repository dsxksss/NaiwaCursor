using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Lihua {
    // Activatable popup. Only this window handles clicks. The desktop
    // companion's three transparent windows remain click-through.
    internal sealed partial class TrayDial : Form {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
        readonly Action wake;
        readonly Action<ToolStripMenuItem> finished;
        readonly Action<DialEntry> switched;
        readonly Stopwatch watch=new Stopwatch();
        readonly IntPtr dc=Native.CreateCompatibleDC(IntPtr.Zero);
        internal DialView View;
        internal Func<string,double,float,Bitmap> Perform;
        internal Func<string,double> StartAct;
        internal Action ReleaseAct;
        Tile surface;
        ColorBloom colors;
        double activeUntil;
        void ColorChanged(){
            activeUntil=Now+360;wake();
        }
        double colorStart,returnAt=-1;
        float returnFrom;

        void ForgetColors(){
            if(colors!=null){colors.Dispose();colors=null;}
            returnAt=-1;
        }
        internal void OpenColors(DialEntry item,double now){
            if(!item.Enabled||item.Palette==null)return;
            ForgetColors();
            colors=item.Palette();
            colors.Back=delegate{BackColors(Now);};
            colorStart=now;
            confirmed=null;waiting=null;
            ColorChanged();
        }
        void BackColors(double now){
            if(returnAt>=0||colors==null)return;
            returnFrom=Coverage(now);returnAt=now;
            pressed=false;Capture=false;waiting=null;
            View.Select(View.Hot,-1,now);
            wake();
        }
        float Coverage(double now){
            if(!colors.Animate)return returnAt<0?1:0;
            double t=returnAt<0?(now-colorStart)/225:(now-returnAt)/175;
            t=Math.Min(1,Math.Max(0,t));
            float k=(float)(t*t*(3-2*t));
            return returnAt<0?k:returnFrom*(1-k);
        }
        PointF Local(Point p){
            return new PointF(ColorBloom.CX+(p.X-surface.X)/scale,ColorBloom.CY+(p.Y-surface.Y)/scale);
        }
        void MoveColor(Point p){
            if(returnAt>=0)return;
            var q=Local(p);
            colors.Hover(ColorBloom.Hit(q.X,q.Y),q.X,q.Y,Now-colorStart);
            ColorChanged();
        }
        // Use the original dial's surface, shadow, input capture and focus
        // throughout both transitions. Never move the tray popup on selection.
        internal void PaintMenu(Graphics g,float zoom,PointF origin,double now){
            if(storeAt>=0){PaintStore(g,zoom,origin,now);return;}
            float k=colors==null?0:Coverage(now);
            if(returnAt>=0&&k<=0)ForgetColors();
            View.ColorCover=k;
            View.Paint(g,zoom,origin,now);
            if(colors==null||k<=0)return;
            var saved=g.Save();
            g.TranslateTransform(origin.X,origin.Y);
            g.ScaleTransform(zoom,zoom);
            if(k<1){
                float radius=185*k;
                using(var circle=new System.Drawing.Drawing2D.GraphicsPath()){
                    circle.AddEllipse(-radius,-radius,2*radius,2*radius);
                    g.SetClip(circle,System.Drawing.Drawing2D.CombineMode.Intersect);
                }
                using(var b=new SolidBrush(Color.FromArgb(251,251,251)))g.FillRectangle(b,-183,-183,366,366);
            }
            g.TranslateTransform(-ColorBloom.CX,-ColorBloom.CY);
            colors.Paint(g,1,now-colorStart,k);
            g.Restore(saved);
        }
        Point topLeft;
        float scale;
        bool pressed,entered,dismissing,disposed;
        Point? waiting;
        ToolStripMenuItem pending;
        DialEntry confirmed;
        double Now {get{return watch.Elapsed.TotalMilliseconds;}}
        protected override CreateParams CreateParams {
            get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x80;return cp;}
        }
        internal TrayDial(Action request,Action<ToolStripMenuItem> done,Action<DialEntry> feedback){
            wake=request;finished=done;switched=feedback;
            Text="奶蛙指针 · 圆盘菜单";
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;KeyPreview=true;AccessibleRole=AccessibleRole.MenuPopup;
        }
        internal static Rectangle Fit(Point pt,Rectangle area,float dpi,out float scale){
            int radius=Math.Min((int)Math.Round(DialView.Margin*dpi),Math.Min(area.Width,area.Height)/2);
            scale=radius/(float)DialView.Margin;
            int x=Math.Max(area.Left,Math.Min(area.Right-radius*2,pt.X-radius));
            int y=Math.Max(area.Top,Math.Min(area.Bottom-radius*2,pt.Y-radius));
            return new Rectangle(x,y,2*radius,2*radius);
        }
        internal void Open(Point pt,DialEntry[] entries,string summary){
            if(Visible)return;
            ResetStore();
            ForgetColors();
            entered=pressed=dismissing=false;pending=null;waiting=null;confirmed=null;
            uint dx,dy;
            float dpi=Native.GetDpiForMonitor(Native.MonitorFromPoint(pt,2),0,out dx,out dy)==0?dx/96f:1;
            Rectangle r=Fit(pt,Screen.FromPoint(pt).WorkingArea,dpi,out scale);
            topLeft=r.Location;Bounds=r;
            if(surface==null||surface.W!=r.Width){
                if(surface!=null)surface.Dispose();
                surface=Tile.Surface(r.Width/2);
            }
            if(View!=null)View.Dispose();
            View=new DialView(entries,summary);
            watch.Restart();Render(0);
            Show();SetForegroundWindow(Handle);Activate();
            wake();
        }
        void Render(double now){
            using(var g=Graphics.FromImage(surface.View)){
                g.Clear(Color.Transparent);
                PaintMenu(g,scale,new PointF(surface.X,surface.Y),now);
            }
            var size=new Size(surface.W,surface.H);var zero=Point.Empty;
            var blend=new Native.Blend{Alpha=View.Opacity(now),PerPixel=1};
            IntPtr old=Native.SelectObject(dc,surface.Bitmap);
            try{
                if(!Native.UpdateLayeredWindow(Handle,IntPtr.Zero,ref topLeft,ref size,dc,ref zero,0,ref blend,2))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }finally{Native.SelectObject(dc,old);}
            string description=storeAt>=0?"角色商店，奶蛙，内置，使用中，按 D 浏览下载站，按 Esc 返回":
                colors==null?View.Description:colors.Caption+" "+colors.Value;
            if(AccessibleName!=description)AccessibleName=description;
        }
        internal bool Frame(){
            double now=Now;
            if(View.Done(now)){Dismiss(pending);return false;}
            if(storeAt>=0&&storeBack<0&&now>storeAt+storeLength&&!View.NeedsDraw(now))return false;
            if(storeAt<0&&colors==null&&!View.AnimatingAct&&!View.NeedsDraw(now))return false;
            // FrameClock already follows this monitor. A second time gate
            // drops uneven numbers of v-blanks as hover motion settles.
            if(colors!=null&&!colors.Animate&&returnAt<0&&now>activeUntil)return false;
            Render(now);
            if(waiting.HasValue)Hover(waiting.Value);
            return true;
        }
        void Dismiss(ToolStripMenuItem command){
            if(dismissing||disposed||!Visible)return;
            dismissing=true;
            Capture=false;Hide();watch.Stop();ForgetColors();
            if(ReleaseAct!=null)ReleaseAct();
            finished(command);
        }
        internal void Cancel(){Dismiss(null);}
        protected override void OnDeactivate(EventArgs e){
            base.OnDeactivate(e);
            Dismiss(pending);
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Cancel();return;}
            base.OnFormClosing(e);
        }
        void Accept(){
            waiting=null;
            var entry=View.Target;
            var command=View.Choose(Now);
            if(command!=null&&entry.Performance!=null&&Perform!=null){
                // This is a local performance. No pending desktop action,
                // pause change or second playback when the dial closes.
                pending=null;confirmed=entry;
                View.PlayAct(entry,Now,StartAct(entry.Performance),Perform);
                wake();return;
            }
            if(command!=null&&entry.Palette!=null){
                OpenColors(entry,Now);return;
            }
            if(command!=null&&entry.IsToggle){
                // Only deferred commands reach Dismiss. A toggle runs here
                // once, even if it causes focus loss or a slow shell call.
                bool before=entry.Checked;
                command.PerformClick();
                if(dismissing||disposed)return;
                confirmed=entry;
                View.SyncToggles(Now);
                if(before!=entry.Checked)switched(entry);
            }else if(command!=null){
                pending=command;View.Finish(Now);
            }
            wake();
        }
        void Hover(Point pt){
            if(View==null||View.Closing||dismissing)return;
            if(colors!=null){MoveColor(pt);return;}
            double x=(pt.X-surface.X)/scale,y=(pt.Y-surface.Y)/scale;
            if(storeAt>=0){
                if(View.StoreHover(storeBack<0&&DialView.StoreHit(x,y,true)))wake();
                if(View.DownloadsHover(storeBack<0&&DialView.DownloadsHit(x,y)))wake();
                return;
            }
            if(!entered&&View.Hot<0&&x*x+y*y>168*168)return;
            entered=true;
            waiting=x*x+y*y>170*170?(Point?)pt:null;
            double now=Now;
            View.Move(x,y,now);
            View.StoreHover(View.Hot<0&&DialView.StoreHit(x,y,false));
            if(View.Target!=confirmed)confirmed=null;
            if(pressed)View.Reveal(now);
            if(View.NeedsDraw(now))wake();
        }
        bool CenterHit(Point pt){
            int x=pt.X-surface.X,y=pt.Y-surface.Y;
            return x*x+y*y<81*81*scale*scale;
        }
        bool Outside(Point pt){
            int x=pt.X-surface.X,y=pt.Y-surface.Y;
            return x*x+y*y>227*227*scale*scale;
        }
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);Hover(e.Location);}
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);
            if(!pressed)waiting=null;
            if(View!=null&&(View.StoreHover(false)|View.DownloadsHover(false)))wake();
            if(storeAt>=0)return;
            if(colors!=null){if(!pressed){colors.Hover(-1,0,0,Now-colorStart);ColorChanged();}return;}
            // Capture release can send a leave before the next real move.
            // Keep the confirmation in the hub until another choice is made.
            if(Visible&&!pressed&&View!=null&&!View.Closing&&View.Choice>=0&&View.Target!=confirmed){
                View.Select(View.Hot,-1,Now);wake();
            }
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(dismissing||View.Closing)return;
            if(storeAt>=0){
                if(e.Button==MouseButtons.Right){BackStore(Now);return;}
                if(e.Button!=MouseButtons.Left||storeBack>=0)return;
                Hover(e.Location);storePress=View.OverStore;shopPress=View.OverDownloads;
                pressed=true;Capture=true;return;
            }
            if(colors!=null){
                if(e.Button==MouseButtons.Right){BackColors(Now);return;}
                if(e.Button!=MouseButtons.Left||returnAt>=0)return;
                var q=Local(e.Location);
                if((q.X-183)*(q.X-183)+(q.Y-183)*(q.Y-183)>183*183){BackColors(Now);return;}
                pressed=true;Capture=true;colors.Press(q.X,q.Y,Now-colorStart);ColorChanged();return;
            }
            if(e.Button==MouseButtons.Right){Cancel();return;}
            if(e.Button!=MouseButtons.Left)return;
            Hover(e.Location);
            storePress=View.OverStore;
            if(View.Hot>=0){View.Reveal(Now);wake();}
            pressed=true;Capture=true;
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(!pressed||e.Button!=MouseButtons.Left||dismissing||View.Closing)return;
            pressed=false;Capture=false;
            if(colors!=null){
                var q=Local(e.Location);
                if(returnAt<0)colors.Release(q.X,q.Y,Now-colorStart);
                ColorChanged();return;
            }
            Hover(e.Location);
            if(storeAt>=0){
                if(shopPress&&View.OverDownloads)Dismiss(ShopCommand);
                else if(storePress&&View.OverStore)BackStore(Now);
                return;
            }
            if(storePress&&View.OverStore){OpenStore(Now);return;}
            if(View.Choice>=0)Accept();
            else if(CenterHit(e.Location)&&(View.Nested||View.ShowingAct)){View.Back(Now);wake();}
            else if(View.Hot<0||Outside(e.Location)){View.Finish(Now);wake();}
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(View==null||View.Closing)return true;
            waiting=null;
            if(colors!=null){
                if(returnAt>=0)return true;
                if((keyData==Keys.Enter||keyData==Keys.Space)&&(msg.LParam.ToInt64()&0x40000000L)!=0)return true;
                if(colors.Key(keyData,Now-colorStart)){ColorChanged();return true;}
                return base.ProcessCmdKey(ref msg,keyData);
            }
            Keys key=keyData&Keys.KeyCode;
            if(storeAt>=0){
                if(key==Keys.D){Dismiss(ShopCommand);return true;}
                if(key==Keys.Escape||key==Keys.Back||key==Keys.Enter||key==Keys.Space)BackStore(Now);
                return true;
            }
            if(keyData==Keys.S){OpenStore(Now);return true;}
            View.StoreHover(false);
            int i=View.Hot,j=View.Choice;
            int n=View.Parent.Children.Length;
            if(key==Keys.Escape)Cancel();
            else if(key==Keys.Back){View.Back(Now);wake();}
            else if(key==Keys.Enter||key==Keys.Space){
                if((msg.LParam.ToInt64()&0x40000000L)!=0)return true;
                if(i<0)View.Select(0,-1,Now);
                else if(j<0)View.Select(i,0,Now);
                else Accept();
                wake();
            }else if(key==Keys.Right||key==Keys.Left||key==Keys.Up||key==Keys.Down||key==Keys.Tab){
                bool prev=key==Keys.Left||key==Keys.Up||(keyData&Keys.Shift)!=0;
                if(j>=0)View.Select(i,(j+(prev?n-1:1))%n,Now);
                else View.Select(i<0?(prev?7:0):(i+(prev?7:1))%8,-1,Now);
                wake();
            }else if(key>=Keys.D1&&key<=Keys.D8){
                View.Select(key-Keys.D1,-1,Now);wake();
            }else return base.ProcessCmdKey(ref msg,keyData);
            if(View.Target!=confirmed)confirmed=null;
            if(Visible)View.Reveal(Now);
            return true;
        }
        protected override void OnKeyPress(KeyPressEventArgs e){
            if(colors!=null&&returnAt<0&&colors.Character(e.KeyChar)){e.Handled=true;ColorChanged();}
            base.OnKeyPress(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!disposed){
                disposed=true;ForgetColors();
                if(ReleaseAct!=null)ReleaseAct();
                if(View!=null)View.Dispose();
                if(surface!=null)surface.Dispose();
                if(dc!=IntPtr.Zero)Native.DeleteDC(dc);
            }
            base.Dispose(disposing);
        }
    }
}
