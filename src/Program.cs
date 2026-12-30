using System;
using System.Threading;
using System.Windows.Forms;

namespace Lihua {
    internal static class Program {
        [STAThread] static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            if(args.Length==3&&args[0]=="--pointer-owner")return PointerMode.Guard(args[1],args[2]);
            if(PortableUpdate.HandleArguments(args))return 0;
            try{
                // Keep one owner of Windows cursor roles across upgrades.
                using(var mutex=new Mutex(false,@"Local\LihuaCursor.5E1F2B")){
                    bool owner;
                    try{owner=mutex.WaitOne(0);}catch(AbandonedMutexException){owner=true;}
                    bool quit=args.Length==1&&args[0]=="--exit";
                    bool atLogin=args.Length==1&&args[0]==StartupShortcut.Argument;
                    if(!owner){
                        // A delayed login shortcut should not disturb a
                        // manually opened or paused instance.
                        if(atLogin)return 0;
                        IntPtr handle=Native.FindWindow(null,Layer.Caption);
                        if(handle!=IntPtr.Zero)Native.PostMessage(handle,quit?Layer.Exit:Layer.Wake,IntPtr.Zero,IntPtr.Zero);
                        else if(!quit)MessageBox.Show("已有其他桌面指针程序正在运行。请先在系统托盘退出原程序，再启动奶蛙指针。","奶蛙指针",MessageBoxButtons.OK,MessageBoxIcon.Information);
                        return 0;
                    }
                    try{
                        if(!quit)using(var app=new Cat()){
                            EventHandler ready=null;
                            ready=delegate{Application.Idle-=ready;PortableUpdate.ConfirmStartup();};
                            Application.Idle+=ready;
                            Application.Run(app);
                        }
                    }
                    finally{mutex.ReleaseMutex();}
                }
                return 0;
            }catch(Exception e){
                if(PortableUpdate.AwaitingStartup)return 1;
                MessageBox.Show("奶蛙指针已停止。\n"+e.Message,"奶蛙指针",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
