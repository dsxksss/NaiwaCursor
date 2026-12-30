using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace Lihua {
    // The caller authenticates the release and its hash. Only the running app
    // can nominate its own path: no destination path is accepted on the CLI.
    internal static class PortableUpdate {
        const string Apply="--naiwa-update-helper", Restart="--naiwa-updated";
        static string startup;
        static int busy;
        internal static bool AwaitingStartup {get{return startup!=null;}}

        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint id);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);

        static void Require(bool ok){
            if(!ok)throw new InvalidDataException("更新文件或进程校验失败，请重新下载。");
        }
        static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        static string Hash(Stream stream){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
        static string Hash(string file){using(var f=File.OpenRead(file))return Hash(f);}
        static void Clean(string path){try{File.Delete(path);}catch{}}
        static Version VersionOf(string file){
            var stamp=FileVersionInfo.GetVersionInfo(file);
            Require(stamp.ProductName=="奶蛙指针");
            return new Version(stamp.FileMajorPart,stamp.FileMinorPart,stamp.FileBuildPart,stamp.FilePrivatePart);
        }
        static string Helper(string target,string token){
            return Path.Combine(Path.GetDirectoryName(target),"NaiwaUpdate."+token+".exe");
        }
        static void CheckTarget(string target){
            var root=Path.GetPathRoot(target);
            Require(root.Length==3&&root[1]==':'&&target.IndexOf(':',2)<0&&Same(Path.GetExtension(target),".exe"));
            var type=new DriveInfo(root).DriveType;
            Require(type==DriveType.Fixed||type==DriveType.Removable);
            if((File.GetAttributes(target)&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0 ||
               (File.GetAttributes(Path.GetDirectoryName(target))&FileAttributes.ReparsePoint)!=0)
                throw new IOException("请将程序放在可写的本地文件夹后再更新。");
        }
        static Process Launch(string file,string hash,string args){
            // Prevent writes or renames between verification and CreateProcess.
            using(var f=File.OpenRead(file)){
                Require(Same(Hash(f),hash));
                return Process.Start(new ProcessStartInfo(file,args){
                    WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false,CreateNoWindow=true
                });
            }
        }
        static NamedPipeServerStream Listen(string token){
            return new NamedPipeServerStream("Naiwa.Update."+token,PipeDirection.InOut,1,
                PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
        }
        static NamedPipeClientStream Connect(string token){
            var pipe=new NamedPipeClientStream(".","Naiwa.Update."+token,PipeDirection.InOut,
                PipeOptions.None,TokenImpersonationLevel.Identification);
            try{pipe.Connect(2500);return pipe;}catch{pipe.Dispose();throw;}
        }
        static Process Server(NamedPipeClientStream pipe){
            uint id;
            Require(GetNamedPipeServerProcessId(pipe.SafePipeHandle,out id));
            return Process.GetProcessById((int)id);
        }
        static void Await(IAsyncResult ar,Process child,Stopwatch timer,int limit){
            while(!ar.AsyncWaitHandle.WaitOne(70)){
                if(child.HasExited||timer.ElapsedMilliseconds>limit)
                    throw new IOException("未收到程序的启动确认。");
            }
        }
        static void Receive(NamedPipeServerStream pipe,Process child,int limit){
            var timer=Stopwatch.StartNew();
            var ar=pipe.BeginWaitForConnection(null,null);
            Await(ar,child,timer,limit);
            pipe.EndWaitForConnection(ar);
            uint id;Require(GetNamedPipeClientProcessId(pipe.SafePipeHandle,out id)&&id==child.Id);
            byte[] ready=new byte[1];
            ar=pipe.BeginRead(ready,0,1,null,null);
            Await(ar,child,timer,limit);
            Require(pipe.EndRead(ar)==1&&ready[0]==1);
        }

        internal static void Begin(string verifiedExe,string sha256Hex){
            if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("正在准备更新。");
            string target=Application.ExecutablePath,token=Guid.NewGuid().ToString("N"),helper=Helper(target,token);
            try{
                CheckTarget(target);
                using(var source=File.OpenRead(verifiedExe)){
                    Require(Same(Hash(source),sha256Hex)&&VersionOf(verifiedExe)>VersionOf(target));
                    source.Position=0;
                    using(var dest=new FileStream(helper,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        source.CopyTo(dest);dest.Flush(true);
                    }
                }
                using(var pipe=Listen(token))
                using(var child=Launch(helper,sha256Hex,Apply+" "+token+" "+Hash(target)+" "+sha256Hex)){
                    Receive(pipe,child,10000);
                    pipe.WriteByte(1); // Authorize handoff before the caller exits.
                }
            }catch{
                Clean(helper);
                Interlocked.Exchange(ref busy,0);
                throw;
            }
        }
        internal static bool HandleArguments(string[] args){
            if(args==null||args.Length==0||(args[0]!=Apply&&args[0]!=Restart))return false;
            Guid nonce;
            if(args.Length<2||!Guid.TryParseExact(args[1],"N",out nonce))return true;
            string token=nonce.ToString("N");
            if(args[0]==Restart){
                if(args.Length!=2)return true;
                startup=token;return false;
            }
            if(args.Length!=4)return true;
            try{RunHelper(token,args[2],args[3]);}
            catch(Exception error){
#if PORTABLE_TEST
                File.AppendAllText("trace.txt",error.ToString()+"\n");
#else
                Debug.WriteLine(error);
#endif
            }
            return true;
        }
        internal static void ConfirmStartup(){
            string token=Interlocked.Exchange(ref startup,null);
            if(token==null)return;
            try{
                using(var pipe=Connect(token)){
                    var owner=Server(pipe);
                    var helper=Helper(Application.ExecutablePath,token);
                    try{
                        Require(Same(owner.MainModule.FileName,helper));
                        pipe.WriteByte(1);
                    }catch{owner.Dispose();throw;}
                    ThreadPool.QueueUserWorkItem(delegate{
                        using(owner){
                            try{if(owner.WaitForExit(120000))Clean(helper);}catch{}
                        }
                    });
                }
            }catch{/* Normal startup is still usable if the helper was closed. */}
        }

        static void Inform(string detail){
#if PORTABLE_TEST
            Console.Error.WriteLine(detail);
#else
            MessageBox.Show(detail,"奶蛙指针更新",MessageBoxButtons.OK,MessageBoxIcon.Warning);
#endif
        }
        static void StartVersion(string target,string expected,string token){
            using(var pipe=Listen(token))
            using(var child=Launch(target,expected,Restart+" "+token)){
                try{Receive(pipe,child,30000);}
                catch{
                    // Only the process we just launched, never an existing app.
                    if(!child.WaitForExit(1000)){
                        child.CloseMainWindow();
                        if(!child.WaitForExit(2000)){child.Kill();child.WaitForExit(4000);}
                    }
                    throw;
                }
            }
        }
        static void Swap(string stage,string target,string backup,string expected){
            for(int i=0;;i++){
                try{
                    Require(Same(Hash(target),expected));
                    File.Replace(stage,target,backup);
                    return;
                }catch(IOException){
                    if(i>=30||!File.Exists(stage)||!File.Exists(target))throw;
                    Thread.Sleep(120);
                }catch(UnauthorizedAccessException){
                    if(i>=30)throw;
                    Thread.Sleep(120);
                }
            }
        }
        static void RunHelper(string token,string oldHash,string newHash){
            string helper=Application.ExecutablePath;
            string stage=helper+".new",backup=helper+".bak";
            string target;
            bool made=false;
            try{
                using(var pipe=Connect(token))
                using(var old=Server(pipe)){
                    target=old.MainModule.FileName;
                    Require(Same(helper,Helper(target,token))&&!Same(helper,target));
                    CheckTarget(target);
                    Require(Same(Hash(target),oldHash)&&VersionOf(helper)>VersionOf(target));
                    using(var dest=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        made=true;
                        using(var source=File.OpenRead(helper))source.CopyTo(dest);
                        dest.Flush(true);
                    }
                    Require(Same(Hash(stage),newHash)&&!File.Exists(backup));
                    pipe.WriteByte(1);
                    if(pipe.ReadByte()!=1)return;
                    if(!old.WaitForExit(20000)){
                        Inform("旧版尚未退出，未替换程序。请退出奶蛙指针后重试。");
                        return;
                    }
                }
                try{
                    Require(Same(Hash(stage),newHash));
                    Swap(stage,target,backup,oldHash);
                    StartVersion(target,newHash,token);
                    Clean(backup);
                }catch(Exception updateError){
                    try{
                        if(File.Exists(backup)){
                            Require(Same(Hash(backup),oldHash));
                            if(!File.Exists(target))File.Move(backup,target);
                            else if(!Same(Hash(target),oldHash))Swap(backup,target,null,newHash);
                        }
                        StartVersion(target,oldHash,token);
                        Inform("本次更新失败，已重新启动原版本。\n"+updateError.Message);
                    }catch{
                        Inform("未能自动重启，请手动检查程序。\n"+target+
                            (File.Exists(backup)?"\n原版本备份在 "+backup:""));
                    }
                }
            }finally{if(made)Clean(stage);}
        }
    }
}
