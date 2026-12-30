using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Lihua {
    // Use the OS cursor role only. No window text, keyboard, or clipboard access.
    internal sealed class PointerMode : IDisposable {
        static readonly int[] roles={32512,32513,32514,32515,32516,32642,32643,32644,32645,32646,32648,32649,32650,32651,32671,32672,32631};
        // Additional IDs are exposed only by some Windows versions. A
        // missing or read-only slot must not disable the core pointer set.
        static bool Optional(int role){return role==32651||role==32671||role==32672||role==32631;}
        readonly Dictionary<IntPtr,int> cursors=new Dictionary<IntPtr,int>();
        Process guard;
        EventWaitHandle stop,repaint,ready;
        MemoryMappedFile palette;
        MemoryMappedViewAccessor color;
        int installed=-1;
        public bool Active {get{return guard!=null&&!guard.HasExited;}}
        public PointerMode(){Refresh();}
        void Refresh(){
            cursors.Clear();
            foreach(int role in roles){
                IntPtr h=Native.LoadCursor(IntPtr.Zero,new IntPtr(role));
                if(h!=IntPtr.Zero&&!cursors.ContainsKey(h))cursors[h]=role;
            }
            // Windows autoscroll resources have no writable cursor slots.
            // Preserve them and avoid covering their directional cues.
            for(int i=32652;i<=32662;i++){
                IntPtr h=Native.LoadCursor(IntPtr.Zero,new IntPtr(i));
                if(h!=IntPtr.Zero&&!cursors.ContainsKey(h))cursors[h]=i;
            }
        }
        internal int Role(IntPtr cursor){
            int i;return cursors.TryGetValue(cursor,out i)?i:0;
        }
        internal static bool NeedsNativeSpace(int role){return role!=0&&role!=32512&&role!=32513&&role!=32649;}
        internal static string Scene(int i){
            if(i==32513)return "text";
            if(i==32649)return "link";
            if(i>=32642&&i<=32646)return "resize";
            if(i==32648)return "blocked";
            if(i==32514||i==32650)return "load";
            return "";
        }
        [StructLayout(LayoutKind.Sequential)] struct IconInfo {
            public int Icon,X,Y;
            public IntPtr Mask,Color;
        }
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref IconInfo i);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr cursor,out IconInfo info);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr h,uint id);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int w,int h,uint step,IntPtr brush,uint flags);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        // Some Windows builds flatten .ani images even with CopyImage.
        // Only request a theme reload on exit if a changed slot lost motion.
        internal static bool HasMotion(IntPtr h){
            const int size=32;
            using(var tile=Tile.Surface(size/2)){
                IntPtr dc=Native.CreateCompatibleDC(IntPtr.Zero);
                if(dc==IntPtr.Zero)return false;
                IntPtr old=Native.SelectObject(dc,tile.Bitmap);
                try{
                    var first=new int[size*size];
                    var next=new int[first.Length];
                    if(!DrawIconEx(dc,0,0,h,size,size,0,IntPtr.Zero,3))return false;
                    GdiFlush();
                    Marshal.Copy(tile.pixels,first,0,first.Length);
                    foreach(uint frame in new uint[]{1,2,3}){
                        Marshal.Copy(next,0,tile.pixels,next.Length);
                        if(!DrawIconEx(dc,0,0,h,size,size,frame,IntPtr.Zero,3))return false;
                        GdiFlush();
                        Marshal.Copy(tile.pixels,next,0,next.Length);
                        for(int i=0;i<next.Length;i++)if(first[i]!=next[i])return true;
                        Array.Clear(next,0,next.Length);
                    }
                    return false;
                }finally{Native.SelectObject(dc,old);Native.DeleteDC(dc);}
            }
        }
        [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr h,uint type,int width,int height,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SystemParametersInfo(uint action,uint param,IntPtr ptr,uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w,int h,uint planes,uint bits,IntPtr data);
        static bool Reload(){return SystemParametersInfo(0x57,0,IntPtr.Zero,0);}
        // All artwork uses a 32-unit square with the hotspot at its centre.
        // Stroke the complete hull first so arrow junctions stay connected.
        static void Dot(Graphics g,Color color,float x,float y,float radius){
            using(var b=new SolidBrush(color))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
        }
        static void Arrows(Graphics g,Pen pen,int role){
            var state=g.Save();
            g.RotateTransform(role==32642?45:role==32643?-45:role==32645?90:0);
            float reach=role==32642||role==32643?12:role==32646?11.5f:10;
            float wing=role==32646?3.1f:3.8f;
            for(int axis=0;axis<(role==32646?2:1);axis++){
                g.DrawLine(pen,-reach,0,reach,0);
                foreach(int s in new[]{-1,1}){
                    float tip=reach*s,baseX=(reach-wing)*s;
                    g.DrawLines(pen,new[]{new PointF(baseX,-wing),new PointF(tip,0),new PointF(baseX,wing)});
                }
                g.RotateTransform(90);
            }
            g.Restore(state);
        }
        static void PaintMarker(Tile tile,int role,Color tint,int frame){
            int r=tile.X;
            using(var g=Graphics.FromImage(tile.View)){
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(r+.5f,r+.5f);g.ScaleTransform(r/16f,r/16f);
                Color outline=Tile.Outline(tint);
                Color ink=tint.IsEmpty?Color.FromArgb(82,79,77):Color.FromArgb(255,tint);
                Color fill=tint.IsEmpty?(role==32649?Color.FromArgb(223,149,34):Color.FromArgb(104,102,100)):ink;
                foreach(bool rim in new[]{true,false}){
                    Color line=rim?outline:ink;
                    using(var pen=new Pen(line,rim?4.7f:2.15f)){
                        pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                        switch(role){
                            case 32513:  // I beam
                                g.DrawLine(pen,0,-8,0,8);g.DrawLine(pen,-3,-8,3,-8);g.DrawLine(pen,-3,8,3,8);
                                break;
                            case 32514:  // Busy. Keep the target visible inside the moving ring.
                            case 32650:  // Background task. The dot is still usable.
                                bool bg=role==32650;
                                float x=bg?8.5f:0,y=-x,rad=bg?4.4f:8;
                                Dot(g,rim?outline:fill,0,0,bg?(rim?6:4.4f):(rim?3.4f:2.1f));
                                pen.Width=bg?(rim?4.15f:2f):(rim?5.3f:2.8f);
                                g.DrawArc(pen,x-rad,y-rad,rad*2,rad*2,-90+360f*frame/Frames,bg?245:258);
                                break;
                            case 32515:  // Precision
                                g.DrawLine(pen,-10,0,-4,0);g.DrawLine(pen,4,0,10,0);
                                g.DrawLine(pen,0,-10,0,-4);g.DrawLine(pen,0,4,0,10);
                                Dot(g,line,0,0,rim?2.4f:1.1f);
                                break;
                            case 32516:  // Alternate select
                                g.DrawLine(pen,0,0,0,11);
                                g.DrawLines(pen,new[]{new PointF(-5,5),new PointF(0,0),new PointF(5,5)});
                                break;
                            case 32631:  // Pen tip at the hotspot
                                g.DrawPolygon(pen,new[]{new PointF(0,0),new PointF(1.5f,-5),new PointF(9,-12.5f),
                                    new PointF(12.5f,-9),new PointF(5,-1.5f)});
                                g.DrawLine(pen,7,-10.5f,10.5f,-7);
                                break;
                            case 32642:case 32643:case 32644:case 32645:case 32646:
                                Arrows(g,pen,role);
                                break;
                            case 32648:  // Unavailable
                                g.DrawEllipse(pen,-8,-8,16,16);g.DrawLine(pen,-5.65f,-5.65f,5.65f,5.65f);
                                break;
                            case 32651:  // Help
                                Dot(g,rim?outline:fill,0,0,rim?5.6f:4.1f);
                                g.DrawArc(pen,5.7f,-12.7f,6,5.6f,190,250);
                                g.DrawLine(pen,9.2f,-7.2f,8.7f,-5.7f);
                                Dot(g,line,8.7f,-2.5f,rim?2.45f:1.3f);
                                break;
                            case 32671:  // Location
                                g.DrawBezier(pen,0,0,-3,-3,-7,-6,-5,-10);
                                g.DrawBezier(pen,-5,-10,-3,-14,3,-14,5,-10);
                                g.DrawBezier(pen,5,-10,7,-6,3,-3,0,0);
                                Dot(g,line,0,-7.8f,rim?2.5f:1.35f);
                                break;
                            case 32672:  // Person
                                Dot(g,rim?outline:fill,0,0,rim?5.5f:4.1f);
                                g.DrawEllipse(pen,6,-12.5f,5.4f,5.4f);
                                g.DrawBezier(pen,4.4f,-1.8f,4.4f,-6.3f,13,-6.3f,13,-1.8f);
                                break;
                            default:
                                Dot(g,rim?outline:fill,0,0,rim?6f:4.4f);
                                if(role==32649){
                                    pen.Color=rim?outline:fill;
                                    g.DrawEllipse(pen,-8,-8,16,16);
                                }
                                break;
                        }
                    }
                }
            }
        }
        // Package both busy states as native Windows animated cursors. Once
        // installed the OS drives the ring; no per-frame system cursor writes.
        const int Frames=24;
        [DllImport("user32.dll")] static extern IntPtr CreateIconFromResourceEx(byte[] bits,uint size,bool icon,uint version,int width,int height,uint flags);
        static IntPtr Spinner(int role,Color tint,int r){
            int size=2*r,pitch=4*size,maskPitch=((size+31)/32)*4;
            int bytes=(pitch+maskPitch)*size,cur=22+40+bytes;
            int list=4+Frames*(8+cur),total=12+44+8+list;
            var data=new byte[total];
            var row=new byte[pitch];
            var mask=new byte[maskPitch*size];
            using(var tile=Tile.Surface(r))
            using(var writer=new System.IO.BinaryWriter(new System.IO.MemoryStream(data))){
                writer.Write(0x46464952);writer.Write(total-8);writer.Write(0x4e4f4341); // RIFF ACON
                writer.Write(0x68696e61);writer.Write(36);writer.Write(36); // anih
                writer.Write(Frames);writer.Write(Frames);
                writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
                writer.Write(2);writer.Write(1); // 2/60 s per frame, AF_ICON
                writer.Write(0x5453494c);writer.Write(list);writer.Write(0x6d617266); // LIST fram
                for(int frame=0;frame<Frames;frame++){
                    PaintMarker(tile,role,tint,frame);
                    writer.Write(0x6e6f6369);writer.Write(cur); // icon chunk, one CUR image
                    writer.Write((short)0);writer.Write((short)2);writer.Write((short)1);
                    writer.Write((byte)size);writer.Write((byte)size);writer.Write((short)0);
                    writer.Write((short)r);writer.Write((short)r);writer.Write(cur-22);writer.Write(22);
                    writer.Write(40);writer.Write(size);writer.Write(size*2);
                    writer.Write((short)1);writer.Write((short)32);writer.Write(0);writer.Write(bytes);
                    writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
                    Array.Clear(mask,0,mask.Length);
                    var src=tile.View.LockBits(new Rectangle(0,0,size,size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                    try{
                        for(int j=0;j<size;j++){
                            Marshal.Copy(IntPtr.Add(src.Scan0,(size-1-j)*src.Stride),row,0,pitch);
                            writer.Write(row);
                            for(int x=0;x<size;x++)if(row[x*4+3]==0)
                                mask[j*maskPitch+x/8]|=(byte)(128>>(x%8));
                        }
                    }finally{tile.View.UnlockBits(src);}
                    writer.Write(mask);
                }
            }
            return CreateIconFromResourceEx(data,(uint)total,false,0x30000,size,size,0);
        }
        static IntPtr Marker(int role){return Marker(role,Color.Empty);}
        static IntPtr Marker(int role,Color tint){
            int r=Math.Max(16,Math.Min(128,SystemInformation.CursorSize.Width/2));
            if(role==32514||role==32650){
                IntPtr spinner=Spinner(role,tint,r);
                if(spinner!=IntPtr.Zero)return spinner;
            }
            using(var tile=Tile.Surface(r)){
                PaintMarker(tile,role,tint,0);
                var info=new IconInfo{X=r,Y=r,Mask=CreateBitmap(r*2,r*2,1,1,IntPtr.Zero),Color=tile.Bitmap};
                if(info.Mask==IntPtr.Zero)throw new InvalidOperationException("cursor mask");
                try{
                    IntPtr h=CreateIconIndirect(ref info);
                    if(h==IntPtr.Zero)throw new InvalidOperationException("cursor image");
                    return h;
                }finally{Native.DeleteObject(info.Mask);}
            }
        }
        // A helper owns the original handles. It restores them if the GUI
        // closes unexpectedly. Never write the user's cursor scheme to disk.
        internal static int Guard(string pid,string token){
            int id;Guid uid;
            if(!int.TryParse(pid,out id)||!Guid.TryParseExact(token,"N",out uid))return 2;
            string name=@"Local\NaiwaPointer."+token;
            try{
                using(var owner=Process.GetProcessById(id))
                using(var quit=EventWaitHandle.OpenExisting(name+".stop"))
                using(var ready=EventWaitHandle.OpenExisting(name+".ready"))
                using(var update=EventWaitHandle.OpenExisting(name+".repaint"))
                using(var map=MemoryMappedFile.OpenExisting(name+".rgb",MemoryMappedFileRights.Read))
                using(var rgb=map.CreateViewAccessor(0,4,MemoryMappedFileAccess.Read)){
                    if(!string.Equals(owner.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return 2;
                    var originals=new Dictionary<int,IntPtr>();
                    var custom=new Dictionary<int,IntPtr>();
                    var changed=new List<int>();
                    var flattened=new List<int>();
                    bool ok=true;
                    try{
                        foreach(int role in roles){
                            IntPtr source=Native.LoadCursor(IntPtr.Zero,new IntPtr(role));
                            IntPtr copy=source==IntPtr.Zero?IntPtr.Zero:CopyImage(source,2,0,0,0);
                            if(copy==IntPtr.Zero){if(Optional(role))continue;return 3;}
                            originals.Add(role,copy);
                            if(HasMotion(source)&&!HasMotion(copy))flattened.Add(role);
                        }
                        // One owner keeps the initial set of originals across
                        // all palette changes. Prepare the complete replacement
                        // before touching any role, including on the first pass.
                        var signals=new WaitHandle[]{quit,update};
                        for(;;){
                            int value=rgb.ReadInt32(0);
                            Color tint=value==-1?Color.Empty:Color.FromArgb(255,(value>>16)&255,(value>>8)&255,value&255);
                            foreach(int role in roles)if(originals.ContainsKey(role))custom.Add(role,Marker(role,tint));
                            if(owner.HasExited||quit.WaitOne(0))return 4;
                            foreach(int role in roles){
                                IntPtr image;
                                if(!custom.TryGetValue(role,out image))continue;
                                custom.Remove(role);
                                if(!SetSystemCursor(image,(uint)role)){
                                    if(!Optional(role)||changed.Contains(role))return 5;
                                    DestroyCursor(originals[role]);originals.Remove(role);
                                    continue;
                                }
                                if(!changed.Contains(role))changed.Add(role);
                            }
                            ready.Set();
                            int signal;
                            do{signal=WaitHandle.WaitAny(signals,180);}
                            while(signal==WaitHandle.WaitTimeout&&!owner.HasExited);
                            if(signal!=1||owner.HasExited)break;
                        }
                    }finally{
                        foreach(int role in changed){
                            IntPtr original=originals[role];originals.Remove(role);
                            if(!SetSystemCursor(original,(uint)role)||flattened.Contains(role))ok=false;
                        }
                        foreach(IntPtr h in originals.Values)DestroyCursor(h);
                        foreach(IntPtr h in custom.Values)DestroyCursor(h);
                        if(!ok)ok=Reload();
                    }
                    return ok?0:6;
                }
            }catch(Exception){return 7;}
        }
        public bool Enable(){return Enable(Color.Empty);}
        public bool Enable(Color tint){
            // RGB 0..FFFFFF uses the full range, including black and white.
            // The sentinel -1 selects the original role-specific colors.
            int value=tint.IsEmpty?-1:(tint.ToArgb()&0xffffff);
            try{
                if(Active){
                    if(value==installed)return true;
                    color.Write(0,value);
                    repaint.Set();
                }else{
                    Dispose();
                    string key=Guid.NewGuid().ToString("N"),name=@"Local\NaiwaPointer."+key;
                    stop=new EventWaitHandle(false,EventResetMode.ManualReset,name+".stop");
                    repaint=new EventWaitHandle(false,EventResetMode.AutoReset,name+".repaint");
                    ready=new EventWaitHandle(false,EventResetMode.AutoReset,name+".ready");
                    palette=MemoryMappedFile.CreateNew(name+".rgb",4);
                    color=palette.CreateViewAccessor(0,4,MemoryMappedFileAccess.ReadWrite);
                    color.Write(0,value);
                    using(var me=Process.GetCurrentProcess()){
                        var info=new ProcessStartInfo(Application.ExecutablePath,"--pointer-owner "+me.Id+" "+key){
                            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                        guard=Process.Start(info);
                    }
                }
                for(int i=0;i<60&&Active;i++)if(ready.WaitOne(50)){installed=value;Refresh();return true;}
            }catch(Exception){}
            Dispose();return false;
        }
        public void Dispose(){
            if(stop!=null){stop.Set();stop.Dispose();stop=null;}
            if(guard!=null){
                if(!guard.WaitForExit(3000)||guard.ExitCode==6||guard.ExitCode==7||guard.ExitCode<0)Reload();
                guard.Dispose();guard=null;Refresh();
            }
            if(ready!=null){ready.Dispose();ready=null;}
            if(repaint!=null){repaint.Dispose();repaint=null;}
            if(color!=null){color.Dispose();color=null;}
            if(palette!=null){palette.Dispose();palette=null;}
            installed=-1;
        }
    }
}
