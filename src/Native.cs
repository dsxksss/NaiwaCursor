using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.ComponentModel;

namespace Lihua {
    static class Native {
        [StructLayout(LayoutKind.Sequential)] internal struct DibInfo {
            internal int Size,Width,Height;internal short Planes,Bits;
            internal int Compression,ImageSize,XPels,YPels,Used,Important,Color;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Blend {public byte Op,Flags,Alpha,PerPixel;}
        [StructLayout(LayoutKind.Sequential)] internal struct MouseDevice { public ushort Page,Usage;public uint Flags;public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential)] internal struct CursorInfo { public int Size,Flags;public IntPtr Cursor; public Point Point; }
        [DllImport("user32.dll",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr window,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,uint key,ref Blend blend,uint flags);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr w,int command);
        [DllImport("user32.dll")] internal static extern bool GetCursorInfo(ref CursorInfo data);
        [DllImport("user32.dll")] internal static extern IntPtr LoadCursor(IntPtr instance,IntPtr image);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point pt,int flags);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
        [DllImport("user32.dll")] internal static extern bool RegisterRawInputDevices([In] MouseDevice[] devices,uint count,int size);
        [DllImport("user32.dll")] internal static extern uint GetRawInputData(IntPtr raw,uint mode,IntPtr buffer,ref uint size,uint header);
        [DllImport("user32.dll")] internal static extern int GetMessagePos();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls,string caption);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [StructLayout(LayoutKind.Sequential)] struct GuiThreadInfo {
            internal int Size,Flags;
            internal IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;
            internal int Left,Top,Right,Bottom;
        }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiThreadInfo info);
        internal static IntPtr FocusedWindow(){
            var gui=new GuiThreadInfo {Size=Marshal.SizeOf(typeof(GuiThreadInfo))};
            return GetGUIThreadInfo(0,ref gui)&&gui.Active!=IntPtr.Zero&&gui.MenuOwner==IntPtr.Zero?gui.Focus:IntPtr.Zero;
        }
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref DibInfo bmi,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr CreateWaitableTimerEx(IntPtr security,string name,uint flags,uint access);
        [DllImport("kernel32.dll")] internal static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr state,bool resume);
        // DWM_TIMING_INFO is byte-packed. Only the refresh period and the
        // QPC timestamp of vertical blank are needed, but DWM checks cbSize.
        [StructLayout(LayoutKind.Explicit,Size=292)]
        internal struct Timing {
            [FieldOffset(0)] internal uint Size;
            [FieldOffset(12)] internal long Period;
            [FieldOffset(28)] internal long VBlank;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        internal struct MonitorInfo {
            internal int Size;
            internal Rectangle Monitor,Work;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Device;
        }
        [StructLayout(LayoutKind.Explicit,Size=220)]
        internal struct DisplayMode {
            [FieldOffset(68)] internal ushort Size;
            [FieldOffset(184)] internal uint Frequency;
        }
        [DllImport("dwmapi.dll")] internal static extern int DwmGetCompositionTimingInfo(IntPtr window,ref Timing info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern bool EnumDisplaySettings(string device,int mode,ref DisplayMode settings);
    }

    // Use the compositor's clock for active frames. When idle the same
    // interruptible timer slows down, and raw motion wakes it immediately.
    sealed class FrameClock : IDisposable {
        public const int DisplayRate=-1;
        readonly IntPtr hwnd;
        readonly Thread thread;
        readonly AutoResetEvent changed=new AutoResetEvent(false);
        static readonly long frequency=Stopwatch.Frequency;
        IntPtr monitor;
        volatile bool stop;
        int pending,rate=DisplayRate;
        volatile int hundredths=6000;
        volatile string source="timer";
        public double DisplayHz {get{return hundredths*.01;}}
        public string Source {get{return source;}}
        public int Rate {
            get{return Volatile.Read(ref rate);}
            set{if(!stop&&Interlocked.Exchange(ref rate,value)!=value)changed.Set();}
        }
        public FrameClock(IntPtr window) {
            hwnd=window;thread=new Thread(Run){Name="Lihua display clock",IsBackground=true};
            thread.Start();
        }
        public void Received(){Interlocked.Exchange(ref pending,0);}
        public void SetMonitor(IntPtr screen){
            if(!stop&&Interlocked.Exchange(ref monitor,screen)!=screen)changed.Set();
        }
        public void Motion(){
            int old=Rate;
            if(!stop&&old>12&&Interlocked.CompareExchange(ref rate,DisplayRate,old)==old)changed.Set();
        }
        static int MonitorHz(IntPtr screen){
            var info=new Native.MonitorInfo{Size=Marshal.SizeOf(typeof(Native.MonitorInfo))};
            if(screen==IntPtr.Zero||!Native.GetMonitorInfo(screen,ref info))return 0;
            var mode=new Native.DisplayMode{Size=(ushort)Marshal.SizeOf(typeof(Native.DisplayMode))};
            return Native.EnumDisplaySettings(info.Device,-1,ref mode)&&mode.Frequency>=20&&mode.Frequency<=1000
                ?(int)mode.Frequency:0;
        }
        long ReadPeriod(int hz,out long phase){
            // DWM timing is desktop-wide on Windows 8.1+. Do not apply a
            // primary display's clock to a differently paced secondary one.
            var t=new Native.Timing{Size=(uint)Marshal.SizeOf(typeof(Native.Timing))};
            phase=0;
            if(Native.DwmGetCompositionTimingInfo(IntPtr.Zero,ref t)==0&&
                t.Period>=frequency/1000&&t.Period<=frequency/20&&t.VBlank>0){
                double actual=frequency/(double)t.Period;
                if(hz==0||Math.Abs(actual-hz)<1.5){
                    phase=t.VBlank;
                    source="DWM";hundredths=(int)Math.Round(100*actual);
                    return t.Period;
                }
            }
            source=hz>0?"monitor":"timer";
            if(hz<=0)hz=60;
            hundredths=hz*100;
            return (long)Math.Round(frequency/(double)hz);
        }
        sealed class DisplayTimer : WaitHandle {
            public DisplayTimer(IntPtr handle){
                SafeWaitHandle=new Microsoft.Win32.SafeHandles.SafeWaitHandle(handle,true);
            }
        }
        void Run(){
            IntPtr timer=Native.CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);
            using(var signal=timer!=IntPtr.Zero?new DisplayTimer(timer):null){
                var waits=new WaitHandle[]{changed,signal};
                IntPtr screen=IntPtr.Zero;
                int lastRate=0,hz=0;
                long next=0,period=0,recheck=0,readMode=0;
                while(!stop){
                    int requested=Rate;
                    if(requested==0){lastRate=0;changed.WaitOne();continue;}
                    long now=Stopwatch.GetTimestamp();
                    if(requested==DisplayRate){
                        IntPtr active=Interlocked.CompareExchange(ref monitor,IntPtr.Zero,IntPtr.Zero);
                        bool switched=active!=screen||lastRate!=requested;
                        if(switched||now>=recheck){
                            if(active!=screen||now>=readMode){
                                screen=active;hz=MonitorHz(screen);readMode=now+frequency;
                            }
                            long phase;
                            period=ReadPeriod(hz,out phase);
                            now=Stopwatch.GetTimestamp();
                            recheck=now+frequency/4;
                            if(switched)next=now;
                            if(phase>0){
                                // Choose a refresh on the compositor's timeline.
                                // Re-anchor periodically without adding timer drift.
                                double cycles=(next-phase)/(double)period;
                                next=phase+(long)(switched?Math.Ceiling(cycles):Math.Round(cycles))*period;
                            }
                        }
                    }else{
                        period=frequency/Math.Max(1,requested);
                        if(lastRate!=requested)next=now+period;
                    }
                    lastRate=requested;
                    if(now<next){
                        long remaining=next-now;
                        long due=-Math.Max(1,remaining*10000000/frequency);
                        if(signal!=null&&Native.SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                            WaitHandle.WaitAny(waits,100);
                        else changed.WaitOne(Math.Max(1,(int)(remaining*1000/frequency)));
                        continue;
                    }
                    // The UI owns the drawing context. At most one tick can
                    // queue while it works. Skip expired slots after a stall.
                    if(!stop&&Interlocked.Exchange(ref pending,1)==0&&
                        !Native.PostMessage(hwnd,Layer.Tick,IntPtr.Zero,IntPtr.Zero))Received();
                    next+=period;
                    long late=now+period/3-next;
                    if(late>=0)next+=(1+late/period)*period;
                }
            }
        }
        public void Dispose(){
            if(stop)return;
            stop=true;changed.Set();
            if(thread.Join(150))changed.Dispose();
        }
    }

    sealed class Layer : NativeWindow, IDisposable {
        const int Styles=0x80000|0x8000000|0x80|0x20|8; // layered, no activate, tool, transparent, topmost
        public const int Tick=0x8000+317, Wake=Tick+1, Exit=Tick+2;
        public const string Caption="奶蛙指针.Desktop.9A8A13";
        public Action OnFrame,OnWake,OnExit,OnMotion;
        public Action<int,int> Mouse;
        public bool InputReady;
        readonly IntPtr dc=Native.CreateCompatibleDC(IntPtr.Zero);
        readonly IntPtr raw=Marshal.AllocHGlobal(128);
        Tile previous;
        Point lastOrigin;
        IntPtr after;
        bool visible,disposed;
        int lastAlpha;
        public Layer(bool probe,bool dot=false,string suffix=".Dot") {
            var p=new CreateParams{ Caption=Caption+(probe?".Probe":"")+(dot?suffix:""),ExStyle=Styles,Style=unchecked((int)0x80000000),Width=1,Height=1 };
            CreateHandle(p);
            if(dc==IntPtr.Zero) throw new Win32Exception();
            if(!dot&&!probe)Listen(true);
        }
        public void Listen(bool on) {
            if(InputReady==on)return;
            var d=new Native.MouseDevice {Page=1,Usage=2,Flags=on?0x100u:1u,Target=on?Handle:IntPtr.Zero};
            if(Native.RegisterRawInputDevices(new[]{d},1,Marshal.SizeOf(d))) InputReady=on;
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} // HTTRANSPARENT
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}   // MA_NOACTIVATE
            if(m.Msg==Tick){if(OnFrame!=null)OnFrame();return;}
            if(m.Msg==Wake){if(OnWake!=null)OnWake();return;}
            if(m.Msg==Exit||m.Msg==0x10){if(OnExit!=null)OnExit();return;}
            if(m.Msg==0xFF&&(Mouse!=null||OnMotion!=null)){
                // Mouse-only raw input; never request suppression of legacy events.
                uint bytes=128;uint header=(uint)(8+IntPtr.Size*2);
                uint got=Native.GetRawInputData(m.LParam,0x10000003,raw,ref bytes,header);
                if(got<=128&&got>=header+8&&Marshal.ReadInt32(raw)==0){
                    int flags=(ushort)Marshal.ReadInt16(raw,(int)header+4);
                    if(flags!=0&&Mouse!=null)Mouse(flags,Marshal.ReadInt16(raw,(int)header+6));
                    if(OnMotion!=null&&got>=header+20&&
                        (Marshal.ReadInt32(raw,(int)header+12)!=0||Marshal.ReadInt32(raw,(int)header+16)!=0))OnMotion();
                }
            }
            base.WndProc(ref m);
        }
        public void Hide(){
            if(visible) Native.ShowWindow(Handle,0);
            visible=false;previous=null;
        }
        public void Present(Tile t,int x,int y,byte alpha,Layer behind=null,bool changed=false) {
            var pos=new Point(x-t.X,y-t.Y);
            if(changed||!visible||previous!=t||lastAlpha!=alpha){
                Size size=new Size(t.W,t.H);Point zero=Point.Empty;
                var blend=new Native.Blend{Alpha=alpha,PerPixel=1};
                IntPtr old=Native.SelectObject(dc,t.Bitmap);
                try{
                    if(!Native.UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref zero,0,ref blend,2))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                }finally{Native.SelectObject(dc,old);}
                previous=t;lastAlpha=alpha;
            }else if(lastOrigin!=pos) Native.SetWindowPos(Handle,IntPtr.Zero,pos.X,pos.Y,0,0,0x15);
            IntPtr order=behind!=null&&behind.visible?behind.Handle:new IntPtr(-1);
            if(!visible||after!=order){Native.SetWindowPos(Handle,order,0,0,0,0,0x53);visible=true;after=order;}
            lastOrigin=pos;
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            Mouse=null;OnFrame=OnMotion=OnWake=OnExit=null;
            Hide();Listen(false);
            try{DestroyHandle();}
            finally{Marshal.FreeHGlobal(raw);Native.DeleteDC(dc);}
        }
    }
}
