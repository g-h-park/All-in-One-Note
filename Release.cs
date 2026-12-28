using System;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace AllInOneNote {
    // No command line install mode. Only the running GUI can replace its own executable.
    internal sealed class Release {
        public const string BaseUrl="https://raw.githubusercontent.com/g-h-park/All-in-One-Note/main/";
        public const string FileName="AllInOneNote.exe";
        public static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        public static readonly string Executable=Assembly.GetExecutingAssembly().Location;
        public readonly Version Version;
        public readonly string Notes;
        internal byte[] SignedData {get;private set;}
        readonly string archiveHash,imageHash;
        public bool Newer {get{return Version>Current;}}
        public sealed class Envelope {public string payload {get;set;} public string signature {get;set;}}
        Release(string[] fields) {
            Version=new Version(fields[1]+".0");archiveHash=fields[2];imageHash=fields[3];Notes=fields[4];
        }
        public static string PublicKey() {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("update-key.xml"))
            using(var r=new StreamReader(stream))return r.ReadToEnd().Trim();
        }
        public static Release Parse(byte[] data,string key) {
            if(data.Length>16384)throw new InvalidDataException();
            var e=new JavaScriptSerializer {MaxJsonLength=16384,RecursionLimit=4}.Deserialize<Envelope>(new UTF8Encoding(false,true).GetString(data));
            using(var rsa=RSA.Create()) {
                rsa.FromXmlString(key);
                if(!rsa.VerifyData(Encoding.UTF8.GetBytes(e.payload),Convert.FromBase64String(e.signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                    throw new CryptographicException();
            }
            var f=e.payload.Split('\n');
            if(f.Length!=5 || f[0]!="all-in-one-note/windows/v1" ||
                !Regex.IsMatch(f[1],@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z") ||
                !Regex.IsMatch(f[2]+f[3],@"\A[A-F0-9]{128}\z") || f[2].Length!=64 ||
                f[4].Length>800 || f[4].Any(Char.IsControl))throw new InvalidDataException();
            return new Release(f){SignedData=data};
        }
        public static string Hash(byte[] bytes) {
            using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
        }
        internal static byte[] Limited(Stream source,int limit) {
            using(var output=new MemoryStream()) {
                var buf=new byte[16384];int count;
                while((count=source.Read(buf,0,buf.Length))>0){
                    if(output.Length+count>limit)throw new InvalidDataException();
                    output.Write(buf,0,count);
                }
                return output.ToArray();
            }
        }
        static byte[] Fetch(string name,int limit) {
            var request=(HttpWebRequest)WebRequest.Create(BaseUrl+name);
            request.AllowAutoRedirect=false;request.Timeout=16000;request.ReadWriteTimeout=16000;
            request.UserAgent="AllInOneNote/"+Current.ToString(3);
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)throw new InvalidDataException();
                using(var stream=response.GetResponseStream())return Limited(stream,limit);
            }
        }
        public static Release Check(){return Parse(Fetch("updates.json",16384),PublicKey());}
        internal byte[] Image(byte[] zip) {
            if(Hash(zip)!=archiveHash)throw new InvalidDataException();
            using(var z=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)) {
                var entry=z.Entries.Single(x=>x.FullName==FileName);
                using(var stream=entry.Open()){
                    var image=Limited(stream,16777216);
                    if(image.Length==0 || Hash(image)!=imageHash)throw new InvalidDataException();
                    return image;
                }
            }
        }
        public byte[] Download() {
            if(!Newer)throw new InvalidOperationException();
            return Image(Fetch("All-in-One-Note-Windows.zip",33554432));
        }
        internal static void Swap(string path,byte[] image,Version expected,Func<bool> start) {
            string id=Guid.NewGuid().ToString("N");
            string staged=path+"."+id+".tmp",backup=path+"."+id+".bak";
            var writer=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            try {
                using(writer){writer.Write(image,0,image.Length);writer.Flush(true);}
                if(!AssemblyName.GetAssemblyName(staged).Version.Equals(expected) || Hash(File.ReadAllBytes(staged))!=Hash(image))
                    throw new InvalidDataException();
                File.Replace(staged,path,backup);
                try {
                    if(!start())throw new IOException("Start failed");
                } catch {
                    File.Replace(backup,path,null);
                    throw;
                }
                try{File.Delete(backup);}catch(IOException){}catch(UnauthorizedAccessException){}
            } finally {
                if(File.Exists(staged)) File.Delete(staged);
            }
        }
        const string SignalName="ALLINONENOTE_RESTART";
        public static void SignalReady() {
            string name=Environment.GetEnvironmentVariable(SignalName);
            Environment.SetEnvironmentVariable(SignalName,null);
            if(name==null || !Regex.IsMatch(name,@"\AAION-[0-9a-f]{32}\z"))return;
            try {using(var ready=EventWaitHandle.OpenExisting(name))ready.Set();}
            catch(WaitHandleCannotBeOpenedException){}
        }
        internal static ProcessStartInfo StartInfo(string path,string vault) {
            var arg=vault.EndsWith("\\",StringComparison.Ordinal)?vault+"\\":vault;
            return new ProcessStartInfo(path,"--vault \""+arg+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)};
        }
        internal static bool Restart(string path,string vault) {
            string name="AION-"+Guid.NewGuid().ToString("N");
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name)){
                var info=StartInfo(path,vault);
                info.EnvironmentVariables[SignalName]=name;
                using(var child=Process.Start(info)){
                    for(int i=0;i<150;i++){
                        if(ready.WaitOne(200))return true;
                        if(child.HasExited)return false;
                    }
                    // Never terminate a process that may already be showing a document.
                    return !child.HasExited;
                }
            }
        }
        public void Install(byte[] image,string vault) {
            if(!Newer || Hash(image)!=imageHash || !String.Equals(Path.GetFileName(Executable),FileName,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            using(var gate=new Mutex(false,@"Local\AllInOneNote.Update.v1")){
                try {if(!gate.WaitOne(0))throw new IOException("Another update is running");}catch(AbandonedMutexException){}
                try {
                    if(AssemblyName.GetAssemblyName(Executable).Version!=Current)throw new IOException("Version changed");
                    Swap(Executable,image,Version,()=>Restart(Executable,vault));
                } finally {gate.ReleaseMutex();}
            }
        }
    }
}

