using System;
using System.Text;
using System.Security.Cryptography;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
namespace AllInOneNote {
    public static partial class Tests {
        static byte[] Bundle(byte[] image,bool twice=false) {
            using(var ms=new MemoryStream()) {
                using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true)){
                    z.CreateEntry("../ignored");
                    for(int k=0;k<(twice?2:1);k++)
                        using(var w=z.CreateEntry(Release.FileName).Open())w.Write(image,0,image.Length);
                }
                return ms.ToArray();
            }
        }
        static void VerifyUpdates(string root) {
            byte[] image=File.ReadAllBytes("bin/AllInOneNote.exe"),zip=Bundle(image);
            string folder=Path.Combine(root,"update-cache");
            var cache=new UpdateCache(folder);
            Check(cache.Mode==1,"default notify only");
            cache.Mode=0;Check(cache.Mode==0,"manual mode");
            using(var rsa=RSA.Create()){
                string pub=rsa.ToXmlString(false);
                Func<string,byte[],byte[]> encode=(version,archive)=>{
                    string payload=String.Join("\n","all-in-one-note/windows/v1",version,Release.Hash(archive),Release.Hash(image),"Update · 업데이트");
                    string signature=Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(payload),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
                    return Encoding.UTF8.GetBytes(Json.Serialize(new{payload,signature}));
                };
                byte[] manifest=encode("1.2.3",zip);
                Release r=Release.Parse(manifest,pub);
                Check(r.Newer && r.Image(zip).SequenceEqual(image),"verify signed package and read one EXE");
                Invalid(()=>Release.Parse(manifest,Release.PublicKey()),"reject foreign publisher");
                Invalid(()=>Release.Parse(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest).Replace("1.2.3","1.2.4")),pub),"reject tampered metadata");
                Invalid(()=>Release.Parse(encode("malformed",zip),pub),"reject bad version");
                Invalid(()=>Release.Parse(new byte[16385],pub),"reject oversized metadata");
                Invalid(()=>Release.Limited(new MemoryStream(image),12),"bound uncompressed payload");
                Invalid(()=>r.Image(new byte[]{1,2,3}),"reject corrupted archive");
                var dup=Bundle(image,true);
                Invalid(()=>Release.Parse(encode("1.2.3",dup),pub).Image(dup),"ambiguous image");
                var changed=Bundle(new byte[]{1,2});
                Invalid(()=>Release.Parse(encode("1.2.3",changed),pub).Image(changed),"reject wrong image");
                Check(!Release.Parse(encode(Release.Current.ToString(3),zip),pub).Newer,"ignore current version");
                Check(!Release.Parse(encode("0.0.1",zip),pub).Newer,"ignore downgrade");
                string ready=Path.Combine(folder,"ready.json");
                cache.Stage(r,image);Check(!File.Exists(ready),"manual mode cannot stage");
                cache.Mode=2;cache.Stage(r,image);Check(File.Exists(ready),"opt-in stages update");
                cache.Mode=1;Check(!File.Exists(ready),"opting out clears pending installation");
                cache.Mode=2;cache.Stage(r,image);
                Invalid(()=>cache.TryInstall(root),"recheck publisher on restart");
                Check(!File.Exists(ready),"do not retry corrupt download on each launch");
            }
            string test=Path.Combine(root,"app.exe");
            File.WriteAllText(test,"previous");
            Invalid(()=>Release.Swap(test,image,new Version(99,0,0,0),()=>true),"skip unexpected file version");
            Invalid(()=>Release.Swap(test,image,Release.Current,()=>false),"simulate failed restart");
            Check(File.ReadAllText(test)=="previous","restore backup after failed startup");
            Release.Swap(test,image,Release.Current,()=>true);
            Check(File.ReadAllBytes(test).SequenceEqual(image),"atomic replacement");
            Check(!Directory.GetFiles(root).Any(f=>Path.GetFileName(f).StartsWith("app.exe.",StringComparison.Ordinal)),"transaction cleanup");
            if(File.Exists("updates.json") && File.Exists("All-in-One-Note-Windows.zip")){
                var release=Release.Parse(File.ReadAllBytes("updates.json"),Release.PublicKey());
                Check(release.Version==Release.Current && release.Image(File.ReadAllBytes("All-in-One-Note-Windows.zip")).Length>0,"published update verifies with embedded key");
            }
        }
        static void UpdateDialogTest(Window w,Application app,string code) {
            bool shown=false;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                foreach(Window popup in app.Windows) if(popup.Owner==w){
                    var panel=(StackPanel)popup.Content;
                    shown=panel.Children.OfType<CheckBox>().Count()==2 && popup.Title.Contains(((TextBlock)w.FindName("UpdateTitle")).Text);
                    popup.Close();break;
                }
            }));
            Click(w,"Updates");Check(shown,"update dialog "+code);
        }
    }
}
