using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace AllInOneNote {
    public static class Tests {
        static int count;
        static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
        static void Check(bool ok,string what) {
            if(!ok) throw new Exception("FAIL "+what);
            Console.WriteLine("OK "+(++count)+" "+what);
        }
        static void Invalid(Action a,string label) {
            bool rejected=false;
            try{a();}catch{rejected=true;}
            Check(rejected,label);
        }
        static void Frame(Window view,string name) {
            var root=(FrameworkElement)view.Content;
            view.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            root.UpdateLayout();
            int width=(int)root.ActualWidth,height=(int)root.ActualHeight;
            Check(width>760 && height>400,name+" layout");
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);
            var outp=new PngBitmapEncoder();outp.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create("bin/"+name+".png"))outp.Save(file);
        }
        static void Click(Window w,string id) {
            ((Button)w.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Protocol(string root,bool ro) {
            var start=new ProcessStartInfo("bin\\AllInOneNote.exe","--mcp --vault \""+root+"\""+(ro?" --read-only":"")){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true,StandardOutputEncoding=new UTF8Encoding(false)
            };
            using(var child=Process.Start(start)) {
                var input=new StreamWriter(child.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
                Func<string,object,Map> send=(method,pars)=>{
                    input.WriteLine(Json.Serialize(new {jsonrpc="2.0",id=17,method=method,@params=pars}));
                    string line=child.StandardOutput.ReadLine();
                    if(line==null) throw new Exception("No MCP response");
                    var reply=Json.Deserialize<Map>(line);
                    if(!reply.ContainsKey("result"))throw new Exception(line);
                    return (Map)reply["result"];
                };
                Func<string,object,Map> call=(name,args)=>send("tools/call",new {name=name,arguments=args});
                var hello=send("initialize",new {protocolVersion="2025-06-18"});
                Check(hello["protocolVersion"].ToString()=="2025-06-18","initialize");
                input.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
                Check(send("server/discover",new {}).ContainsKey("supportedVersions"),"discover");
                Check(Json.Serialize(send("tools/list",new {})).Contains("append_note")!=ro,"tool permissions");
                var projects=Json.Serialize(call("list_projects",new {}));
                Check(projects.Contains("demo") && !projects.Contains("private"),"visible projects");
                var item=new {project="demo",note="새 기록",markdown="**한글** 🧪\n근거",source="Figure 1"};
                var result=call("append_note",item);
                Check((bool)result["isError"]==ro,"write access");
                Check(Json.Serialize(call("read_note",new {project="demo",note="새 기록"})).Contains("한글"),"UTF8 roundtrip");
                Check(Json.Serialize(call("search_notes",new {project="demo",query="근거"})).Contains("새 기록"),"search");
                Check((bool)call("read_note",new {project="private",note="스크랩"})["isError"],"hidden project");
                Check((bool)call("read_note",new {project="demo",note="../INSTRUCTIONS"})["isError"],"path blocked");
                Check(Json.Serialize(call("read_instructions",new {})).Contains("가정"),"instructions");
                Check((bool)call("append_note",new {project="readonly",note="n",markdown="bad"})["isError"],"readonly project");
                string leaf=Path.GetFileName(Directory.GetFiles(Path.Combine(root,"Projects","demo","assets")).First(f=>f.Contains("한글")));
                Check(Json.Serialize(call("read_image",new {project="demo",note="사진",file=leaf})).Contains("image/png"),"image retrieval");
                Check((bool)call("read_image",new {project="demo",note="새 기록",file=leaf})["isError"],"unreferenced image");
                var record=new {project="demo",title="실험 결과",kind="연구",period="2026",role="연구자",contribution="검증",
                    markdown="|조건|결과|\n|---|---|\n|A|3|",chart="TEST (s)\nA | 3\nB | 2"};
                Check((bool)call("record_portfolio",record)["isError"]==ro,"record access");
                Check((bool)call("record_portfolio",record)["isError"],"do not overwrite");
                if(!ro) {
                    string photo=Convert.ToBase64String(File.ReadAllBytes(Path.Combine(root,"Projects","demo","assets",leaf)));
                    Check(!(bool)call("attach_png",new {project="demo",note=Record.Prefix+"실험 결과",png_base64=photo})["isError"],"agent adds PNG");
                }
                input.Close();
                Check(child.WaitForExit(6000) && child.ExitCode==0,"clean shutdown");
            }
        }
        [STAThread]
        public static int Main() {
            try {
                Console.OutputEncoding=Encoding.UTF8;
                string root=Path.GetFullPath("bin/test-"+Guid.NewGuid().ToString("N").Substring(0,8));
                var v=new Vault(root);
                Check(v.Projects().Length==1 && v.Access(Vault.DefaultProject)==0,"private by default");
                foreach(string name in new[]{"..","COm1","C:foo","Lpt2.txt","../x","file:ads","end.","a/b","AUX","a\\b",".trash","bad~1"})
                    Invalid(()=>Vault.Name(name),"reject "+name);
                v.NewProject("private");v.NewProject("demo");v.NewProject("readonly");
                v.SetAccess("demo",2);v.SetAccess("readonly",1);
                Invalid(()=>v.Append("readonly","test","no","",true),"read only");
                v.NewNote("demo","merge");v.Append("demo","merge","AI addition","",true);
                string copy;
                string merged=v.Save("demo","merge","","local",out copy);
                Check(copy==null && merged.StartsWith("local") && merged.Contains("AI addition"),"preserve concurrent append");
                v.Save("demo","merge","stale","new edit",out copy);
                Check(copy!=null && Vault.Read(v.Note("demo",copy))=="new edit" && Vault.Read(v.Note("demo","merge"))==merged,"conflict preservation");
                Parallel.For(0,8,i=>v.Append("demo","thread","line "+i,"",true));
                Check(Vault.Read(v.Note("demo","thread")).Split(new[]{"<!-- all-in-one-note:"},StringSplitOptions.None).Length==9,"serialize eight appends");
                using(var ms=new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="))) {
                    string link=v.Attach("demo","한글 그림.png",ms);
                    v.Append("demo","사진",link,"",false);
                    Check(link.StartsWith("![") && link.Contains("](assets/"),"relative image");
                }
                var bounds=new System.Drawing.Rectangle(0,0,150,100);
                Check(Snip.Selected(new System.Drawing.Point(120,91),new System.Drawing.Point(-10,10),bounds)==new System.Drawing.Rectangle(0,10,120,81),"crop coordinates");
                Protocol(root,false);Protocol(root,true);
                var portfolio=Record.All(v).ToList();
                Check(portfolio.Count==1,"one portfolio entry");
                string html=Record.Export(v,portfolio,"<script>Test</script>");
                Check(html.Contains("&lt;script&gt;") && !html.Contains("<script>") && html.Contains("<table>") &&
                    html.Split(new[]{"data:image/png;base64,"},StringSplitOptions.None).Length==3 && !html.Contains("AI addition"),"CV selected data, table, image, chart, safe HTML");
                Check(Charts.Draw("TEST\nA | NaN")==null && Charts.Draw("Test\nA | -2\nB | 4")!=null,"chart validation");
                v.Remember(Vault.DefaultProject,Vault.Welcome);
                var app=new Application();
                var desk=new Desk(v,false);var window=desk.View;
                window.ShowActivated=false;window.ShowInTaskbar=false;window.WindowStartupLocation=WindowStartupLocation.Manual;
                window.Left=-12000;window.Top=-12000;
                window.Show();Frame(window,"reader");
                Click(window,"Edit");
                var editor=(TextBox)window.FindName("Editor");
                editor.AppendText("\n\nUI 저장 확인");Click(window,"Preview");
                Check(Vault.Read(v.Note(Vault.DefaultProject,Vault.Welcome)).Contains("UI 저장 확인"),"UI save");
                Click(window,"Instructions");Click(window,"Edit");window.Width=855;window.Height=600;Frame(window,"editor");
                Check(editor.Text.Contains("가정"),"shared instructions");
                Click(window,"Instructions");
                var imageDoc=Markdown.Render(v,"demo",Vault.Read(v.Note("demo","사진")));
                Check(imageDoc.Blocks.OfType<System.Windows.Documents.BlockUIContainer>().Any(),"embedded image preview");
                bool connected=false;
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    foreach(Window modal in app.Windows) if(modal.Owner==window) {
                        connected=modal.Title.Contains("AI 연결");modal.Close();break;
                    }
                }));
                Click(window,"Connect");Check(connected,"connection dialog");
                bool cv=false;
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    foreach(Window modal in app.Windows) if(modal.Owner==window) {
                        cv=modal.Title.Contains("CV");modal.Close();break;
                    }
                }));
                Click(window,"Portfolio");Check(cv,"portfolio dialog");
                var chartDoc=Markdown.Render(v,"demo",Vault.Read(v.Note("demo",Record.Prefix+"실험 결과")));
                Check(chartDoc.Blocks.OfType<System.Windows.Documents.BlockUIContainer>().Count()==2,"plot and image preview");
                var config=Json.Deserialize<Map>(desk.Config(false));
                Check(config.ContainsKey("mcpServers") && desk.Config(true).Contains("[mcp_servers.all-in-one-note]"),"client config");
                window.Close();app.Shutdown();
                Console.WriteLine("PASS "+count);return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
