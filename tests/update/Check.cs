using System;
using System.Reflection;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyProduct("奶蛙指针")]
#if OLD
[assembly: AssemblyFileVersion("1.0.0.0")]
#else
[assembly: AssemblyFileVersion("1.1.0.0")]
#endif
namespace Lihua {
 class Test {
  static string Digest(string f){using(var s=File.OpenRead(f))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");}
  static int Main(string[] args){
    if(PortableUpdate.HandleArguments(args))return 0;
    if(PortableUpdate.AwaitingStartup){
#if BROKEN
       File.AppendAllText("trace.txt","crash\n");
       return 1;
#else
       Thread.Sleep(120);
       PortableUpdate.ConfirmStartup();
       File.AppendAllText("trace.txt",FileVersionInfo()+" started\n");
       Thread.Sleep(1100);
       return 0;
#endif
    }
    try{
      string src=Path.GetFullPath(args[0]);
      PortableUpdate.Begin(src,args.Length>1?args[1]:Digest(src));
      File.AppendAllText("trace.txt","handoff\n");
       return 0;
    }catch(Exception e){
      File.AppendAllText("trace.txt","blocked "+e+"\n");
      return 2;
    }
  }
  static string FileVersionInfo(){return System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion;}
 }
}