using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Lihua {
    // This synchronous reader runs on the update worker. Neither a catalog entry
    // nor any response header can select the signing key, host or local path.
    internal sealed class UpdateFeed {
        const int MaxFeed=64*1024, MaxPackage=64*1024*1024;
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static readonly Version Running=typeof(UpdateFeed).Assembly.GetName().Version;
        readonly Version version;
        readonly int preferred;
        readonly string package;
        internal readonly string VersionText,Sha256,Notes;
        internal readonly long Size;
        internal bool IsNewer { get { return CompareRunning()>0; } }
        int CompareRunning(){
            return version.CompareTo(new Version(Running.Major,Running.Minor,Running.Build));
        }

        [DataContract] sealed class Envelope {
            [DataMember(Name="payload",IsRequired=true)] public string Payload {get;set;}
            [DataMember(Name="signature",IsRequired=true)] public string Signature {get;set;}
        }
        [DataContract] sealed class Manifest {
            [DataMember(Name="schema",IsRequired=true)] public int Schema {get;set;}
            [DataMember(Name="id",IsRequired=true)] public string Id {get;set;}
            [DataMember(Name="version",IsRequired=true)] public string VersionText {get;set;}
            [DataMember(Name="exe",IsRequired=true)] public string Exe {get;set;}
            [DataMember(Name="size",IsRequired=true)] public long Length {get;set;}
            [DataMember(Name="sha256",IsRequired=true)] public string Hash {get;set;}
            [DataMember(Name="notes",IsRequired=true)] public string[] Notes {get;set;}
        }

        static T ReadJson<T>(byte[] data) where T:class {
            if(data==null||data.Length==0||data.Length>MaxFeed)throw InvalidFeed();
            // Reject broken UTF-8 instead of silently changing signed text.
            Utf8.GetCharCount(data);
            using(var input=new MemoryStream(data,false)){
                var reader=new DataContractJsonSerializer(typeof(T),null,128,false,null,false);
                var value=reader.ReadObject(input) as T;
                if(value==null)throw InvalidFeed();
                return value;
            }
        }
        static InvalidDataException InvalidFeed(){
            return new InvalidDataException("更新信息格式不正确，已停止更新。");
        }
        static string Hash(Stream input){
            using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant();
        }
        UpdateFeed(byte[] json,int origin){
            var env=ReadJson<Envelope>(json);
            if(String.IsNullOrEmpty(env.Payload)||String.IsNullOrEmpty(env.Signature))throw InvalidFeed();
            byte[] raw=Convert.FromBase64String(env.Payload),signature=Convert.FromBase64String(env.Signature);
            // Verify the original bytes, never a re-serialization of the JSON.
            using(var key=new RSACryptoServiceProvider(new CspParameters(24))){
                key.PersistKeyInCsp=false;
                key.FromXmlString(UpdateTrust.PublicKeyXml);
                if(key.KeySize<2048||signature.Length!=key.KeySize/8||
                   !key.VerifyData(raw,CryptoConfig.MapNameToOID("SHA256"),signature))
                    throw new InvalidDataException("更新信息签名无效，已停止更新。");
            }
            var item=ReadJson<Manifest>(raw);
            if(item.Schema!=1||item.Id!="naiwa"||!Version.TryParse(item.VersionText,out version)||
               version.Build<0||version.Revision!=-1||version.Major>=65535||
               version.Minor>=65535||version.Build>=65535||version.ToString(3)!=item.VersionText)
                throw InvalidFeed();
            package="files/naiwa/"+item.VersionText+"/NaiwaCursor.exe";
            if(item.Exe!=package||item.Length<1||item.Length>MaxPackage||
               item.Hash==null||item.Hash.Length!=64||item.Notes==null||item.Notes.Length>16)
                throw InvalidFeed();
            foreach(char ch in item.Hash)if(!Uri.IsHexDigit(ch))throw InvalidFeed();
            foreach(var note in item.Notes)
                if(String.IsNullOrWhiteSpace(note)||note.Length>500||note.IndexOf('\0')>=0)throw InvalidFeed();
            preferred=origin;
            VersionText=item.VersionText;
            Size=item.Length;
            Sha256=item.Hash.ToLowerInvariant();
            Notes=String.Join(Environment.NewLine,item.Notes);
        }

        static Uri Address(int source,string relative){
            Uri root;
            if(!Uri.TryCreate(UpdateTrust.Origins[source],UriKind.Absolute,out root)||
                root.Scheme!=Uri.UriSchemeHttps||root.UserInfo!=""||root.Query!=""||
                root.Fragment!=""||!root.AbsolutePath.EndsWith("/",StringComparison.Ordinal))
                throw InvalidFeed();
            return new Uri(root,relative);
        }
        static byte[] Fetch(int source,string relative,int expected,Action<long,long> progress){
            bool manifest=expected==0;
            int limit=manifest?MaxFeed:expected,deadline=manifest?10000:120000;
            // Old .NET Framework defaults can omit TLS 1.2. Preserve OS defaults
            // on current runtimes, and never override certificate validation.
            if((int)ServicePointManager.SecurityProtocol!=0)
                ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072|
                    (ServicePointManager.SecurityProtocol&(SecurityProtocolType)12288);
            var request=(HttpWebRequest)WebRequest.Create(Address(source,relative));
            request.AllowAutoRedirect=false;
            request.UseDefaultCredentials=false;
            request.KeepAlive=false;
            request.UserAgent="NaiwaCursor/"+Running.ToString(3);
            request.Timeout=10000;
            request.ReadWriteTimeout=10000;
            request.MaximumResponseHeadersLength=32;
            // Abort trickling responses even if individual reads never time out.
            using(var timeout=new Timer(delegate{request.Abort();},null,deadline,Timeout.Infinite))
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit||
                   (!manifest&&response.ContentLength>=0&&response.ContentLength!=expected)||
                   !String.IsNullOrEmpty(response.ContentEncoding))
                    throw new InvalidDataException("更新服务器返回的文件不完整或格式不正确。");
                var data=new byte[limit];
                int count=0;
                using(var stream=response.GetResponseStream()){
                    while(count<limit){
                        int n=stream.Read(data,count,Math.Min(32768,limit-count));
                        if(n==0)break;
                        count+=n;
                        if(progress!=null)progress(count,expected);
                    }
                    if(stream.ReadByte()!=-1||(!manifest&&count!=expected))
                        throw new InvalidDataException("下载的文件长度不正确，请重试。");
                }
                if(manifest)Array.Resize(ref data,count);
                return data;
            }
        }

        static T FromOrigins<T>(int start,Func<int,T> operation){
            string message=null;
            int count=UpdateTrust.Origins.Length;
            for(int i=0;i<count;i++){
                try{return operation((start+i)%count);}
                catch(WebException error){
                    if(error.Response!=null)error.Response.Close();
                    if(message==null&&(error.Status==WebExceptionStatus.TrustFailure||
                        error.Status==WebExceptionStatus.SecureChannelFailure))
                        message="与更新服务器的安全连接失败，请检查系统时间和网络。";
                }
                catch(InvalidDataException error){message=error.Message;}
                catch(IOException){}
                catch(CryptographicException){message="无法验证更新签名，已停止更新。";}
                catch(SerializationException){message=InvalidFeed().Message;}
                catch(FormatException){message=InvalidFeed().Message;}
                catch(DecoderFallbackException){message=InvalidFeed().Message;}
            }
            throw new IOException(message??"暂时无法连接更新服务器，请稍后重试。");
        }
        internal static UpdateFeed Check(){
            return FromOrigins(0,i=>new UpdateFeed(Fetch(i,"updates/naiwa.json",0,null),i));
        }
        internal void Download(string target,Action<long,long> progress){
            if(CompareRunning()<0)throw new InvalidOperationException("不能安装比当前版本更旧的程序。");
            string path=Path.GetFullPath(target);
            if(File.Exists(path)||Directory.Exists(path))throw new IOException("更新临时文件已存在，请重试。");
            // Never persist a partially received or unauthenticated executable.
            byte[] data=FromOrigins(preferred,delegate(int i){
                byte[] blob=Fetch(i,package,(int)Size,progress);
                using(var input=new MemoryStream(blob,false))
                    if(Hash(input)!=Sha256)throw new InvalidDataException("更新文件校验失败，已停止更新。");
                return blob;
            });
            WritePackage(path,data);
        }
        void WritePackage(string path,byte[] data){
            bool created=false,valid=false;
            try{
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    output.Write(data,0,data.Length);
                    output.Flush(true);
                }
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(input.Length!=Size||Hash(input)!=Sha256||
                       AssemblyName.GetAssemblyName(path).Version!=new Version(version.Major,version.Minor,version.Build,0)||
                       FileVersionInfo.GetVersionInfo(path).ProductName!="奶蛙指针")
                        throw new InvalidDataException("更新文件的版本或产品信息不匹配。");
                    valid=true;
                }
            }catch(BadImageFormatException){
                throw new InvalidDataException("更新文件不是可识别的奶蛙指针程序。");
            }finally{
                if(created&&!valid)File.Delete(path);
            }
        }
    }
}
