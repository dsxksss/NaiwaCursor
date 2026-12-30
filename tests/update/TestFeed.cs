using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Reflection;
using System.Diagnostics;
[assembly: AssemblyTitle("test")]
[assembly: AssemblyProduct("not naiwa")]
[assembly: AssemblyVersion("1.0.10.42")]
namespace Lihua {
    static class UpdateTrust {
        public static string PublicKeyXml;
        public static string[] Origins={"https://127.0.0.1/naiwa/","https://127.0.0.1:6666/naiwa/"};
    }
    static class TestFeed {
        static readonly BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance;
        static readonly string temp=Path.Combine(Environment.CurrentDirectory,"temp-"+Guid.NewGuid().ToString("N")+".exe");
        static int passed;
        static byte[] valid;
        static RSACryptoServiceProvider key;
        static string Hex(byte[] a){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(a)).Replace("-","").ToLowerInvariant();}
        static string Make(byte[] exe,string version="1.0.11"){
            return "{\"id\":\"naiwa\",\"version\":\""+version+"\",\"schema\":1,\"sha256\":\""+Hex(exe)+"\",\"exe\":\"files/naiwa/"+version+"/NaiwaCursor.exe\",\"size\":"+exe.Length+",\"notes\":[\"更新说明一\",\"更新说明二\"],\"released\":\"2026-12-30\"}";
        }
        static byte[] Envelope(string payload,bool bad=false){
            var bytes=Encoding.UTF8.GetBytes(payload);
            var sig=key.SignData(bytes,CryptoConfig.MapNameToOID("SHA256"));
            if(bad)sig[10]^=1;
            return Encoding.UTF8.GetBytes("{\"signature\":\""+Convert.ToBase64String(sig)+"\",\"payload\":\""+Convert.ToBase64String(bytes)+"\"}");
        }
        static UpdateFeed Parse(byte[] bytes){return (UpdateFeed)Activator.CreateInstance(typeof(UpdateFeed),flags,null,new object[]{bytes,0},null);}
        static void Write(UpdateFeed item,byte[] exe){
            typeof(UpdateFeed).GetMethod("WritePackage",flags).Invoke(item,new object[]{temp,exe});
        }
        static void Good(bool ok,string name){if(!ok)throw new Exception("assertion:"+name);passed++;}
        static void Reject(Action a,string name){
            try{a();}catch(Exception ex){
                if(ex is TargetInvocationException)ex=ex.InnerException;
                if(ex is OutOfMemoryException||ex is NullReferenceException||ex is MissingMethodException)throw;
                Console.WriteLine("Rejected "+name+" ("+ex.GetType().Name+")");passed++;return;
            }
            throw new Exception("accepted "+name);
        }
        static void Main(string[] args){
            valid=File.ReadAllBytes(args[0]);
            string payload=Make(valid);
            using(key=new RSACryptoServiceProvider(2048,new CspParameters(24))){
                key.PersistKeyInCsp=false;
                UpdateTrust.PublicKeyXml=key.ToXmlString(false);
                var feed=Parse(Envelope(payload));
                Good(feed.VersionText=="1.0.11"&&feed.Sha256==Hex(valid)&&feed.Notes=="更新说明一\r\n更新说明二"&&feed.Size==valid.Length,"manifest");
                Good(feed.IsNewer,"newer");
                Good(!Parse(Envelope(Make(valid,"1.0.10"))).IsNewer,"revision ignored");
                Good(Parse(Envelope(Make(valid,"1.1.0"))).IsNewer,"minor");
                Good(!Parse(Envelope(Make(valid,"1.0.9"))).IsNewer,"numeric order");
                Reject(()=>Parse(Envelope(payload,true)),"signature");
                Reject(()=>Parse(Envelope(payload.Replace("naiwa/1","naiwa/../1"))),"path");
                Reject(()=>Parse(Envelope(payload.Replace(":\"naiwa\"",":\"x\""))),"id");
                Reject(()=>Parse(Envelope(payload.Replace("schema\":1","schema\":2"))),"schema");
                Reject(()=>Parse(Envelope(payload.Replace("1.0.11","1.0.11.0"))),"revision");
                Reject(()=>Parse(Envelope(payload.Replace(Hex(valid),"ZZZZ"))),"hash");
                Reject(()=>Parse(Envelope(payload.Replace(":"+valid.Length+",",":72999999,"))),"size");
                Reject(()=>Parse(Envelope(payload.Replace("\"schema\":1","\"schema\":1,\"schema\":2"))),"duplicate schema");
                Reject(()=>Parse(Encoding.UTF8.GetBytes("{}")),"no payload");
                Reject(()=>Parse(new byte[65537]),"envelope oversized");
                Reject(()=>Parse(new byte[]{255,255,0}),"utf8");
                Reject(()=>Parse(Envelope("{bad json")),"corrupt json");
                var addr=typeof(UpdateFeed).GetMethod("Address",flags);
                Good(addr.Invoke(null,new object[]{1,"updates/naiwa.json"}).ToString()=="https://127.0.0.1:6666/naiwa/updates/naiwa.json","URI root");
                UpdateTrust.Origins[0]="http://localhost/";
                Reject(()=>addr.Invoke(null,new object[]{0,"updates/naiwa.json"}),"plain HTTP");
                var sources=typeof(UpdateFeed).GetMethod("FromOrigins",flags).MakeGenericMethod(typeof(int));
                Func<int,int> failFirst=i=>{if(i==0)throw new InvalidDataException("bad");return i;};
                Good((int)sources.Invoke(null,new object[]{0,failFirst})==1,"fallback without network");
                Reject(()=>Parse(Envelope(Make(valid,"1.0.9"))).Download(temp,null),"downgrade");
                Reject(()=>Write(feed,new byte[valid.Length]),"corrupt hash");
                Good(!File.Exists(temp),"cleanup");
                Reject(()=>Write(Parse(Envelope(Make(valid,"1.0.12"))),valid),"version mismatch");
                Good(!File.Exists(temp),"cleanup");
                byte[] badPE=new byte[64000];
                Reject(()=>Write(Parse(Envelope(Make(badPE))),badPE),"invalid PE");
                Good(!File.Exists(temp),"cleanup");
                var wrong=File.ReadAllBytes(args[1]);
                Reject(()=>Write(Parse(Envelope(Make(wrong))),wrong),"wrong product");
                Good(!File.Exists(temp),"cleanup");
                Write(feed,valid);
                Good(Hex(File.ReadAllBytes(temp))==feed.Sha256,"persist valid");
                Reject(()=>Write(feed,valid),"no clobber");
                Good(Hex(File.ReadAllBytes(temp))==feed.Sha256,"existing remains");
                File.Delete(temp);
            }
            Console.WriteLine("PASS "+passed);
        }
    }
}
