using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Lihua {
    // A shortcut is the sole source of truth. Saving app preferences never
    // creates a login entry or re-enables one removed outside the app.
    internal sealed class StartupShortcut {
        internal const string Argument="--autostart";
        const string Description="奶蛙指针 · 登录 Windows 时启动";
        internal enum Status { Off, On, Moved, Conflict, Unavailable }
        readonly string executable;
        internal readonly string PathName;

        internal StartupShortcut(string folder,string application){
            executable=Path.GetFullPath(application);
            if(!string.IsNullOrWhiteSpace(folder)&&Path.IsPathRooted(folder))
                PathName=Path.Combine(folder,"奶蛙指针.lnk");
        }
        internal Status Read(){
            if(PathName==null)return Status.Unavailable;
            if(!File.Exists(PathName))return Status.Off;
            try{return Inspect(PathName);}
            catch(COMException){return Status.Conflict;}
            catch(IOException){return Status.Unavailable;}
            catch(UnauthorizedAccessException){return Status.Unavailable;}
            catch(System.Security.SecurityException){return Status.Unavailable;}
        }
        Status Inspect(string file){
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return Status.Conflict;
            var link=(IShellLinkW)new ShellLink();
            try{
                ((IPersistFile)link).Load(file,0);
                var s=new StringBuilder(32768);
                link.GetDescription(s,s.Capacity);
                if(s.ToString()!=Description)return Status.Conflict;
                s.Clear();link.GetArguments(s,s.Capacity);
                if(s.ToString()!=Argument)return Status.Conflict;
                s.Clear();link.GetPath(s,s.Capacity,IntPtr.Zero,0);
                return string.Equals(executable,s.ToString(),StringComparison.OrdinalIgnoreCase)?Status.On:Status.Moved;
            }finally{Marshal.FinalReleaseComObject(link);}
        }
        internal void SetEnabled(bool enabled){
            Status prior=Read();
            if(prior==Status.Unavailable)throw new IOException("无法访问当前用户的启动文件夹。");
            if(prior==Status.Conflict)throw new IOException("启动文件夹中已有其他同名快捷方式，已保留原文件。");
            if(enabled){
                if(prior==Status.On)return;
                string folder=Path.GetDirectoryName(PathName);
                Directory.CreateDirectory(folder);
                string temp=Path.Combine(folder,"奶蛙指针-"+Guid.NewGuid().ToString("N")+".lnk");
                try{
                    var link=(IShellLinkW)new ShellLink();
                    try{
                        link.SetPath(executable);
                        link.SetArguments(Argument);
                        link.SetWorkingDirectory(Path.GetDirectoryName(executable));
                        link.SetDescription(Description);
                        ((IPersistFile)link).Save(temp,true);
                    }finally{Marshal.FinalReleaseComObject(link);}
                    if(Inspect(temp)!=Status.On)throw new IOException("快捷方式校验失败。");
                    if(prior==Status.Moved&&Read()==Status.Moved)File.Replace(temp,PathName,null);
                    else File.Move(temp,PathName);
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }else if(prior==Status.On||prior==Status.Moved){
                File.Delete(PathName);
            }
            if(Read()!=(enabled?Status.On:Status.Off))throw new IOException("无法确认启动设置，请检查启动文件夹权限。");
        }

        [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink {}
        // The native vtable order is fixed. Unused slots are never invoked.
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int size,IntPtr data,uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short value);
            void SetHotkey(short value);
            void GetShowCmd(out int value);
            void SetShowCmd(int value);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int size,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
            void Resolve(IntPtr window,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
    }
}
