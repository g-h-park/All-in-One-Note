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
    public static partial class Tests {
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
            Check(width>(name.StartsWith("connect-")?450:760) && height>400,name+" layout");
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);
            var outp=new PngBitmapEncoder();outp.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create("bin/"+name+".png"))outp.Save(file);
        }
        static void Click(Window w,string id) {
            ((Button)w.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void ThemeFrame(Window w,string name) {
            // Wait for the same debounced document repaint that the slider uses.
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(165)};
            timer.Tick+=delegate {timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);Frame(w,name);
        }
        static void Design(Window w,Vault vault) {
            foreach(string c in Look.Colors) {
                double h,s,v;Palette.Components(Palette.Parse(c),out h,out s,out v);
                Check(Palette.Hex(Palette.Hsv(h,s,v))==c,"HSV "+c);
            }
            foreach(string bg in new[]{"#FFFFFF","#000000","#787878","#FF00EC","#A1FFEA"}) {
                var p=new Palette(new Look{Page=bg,Text=bg,Accent=bg},false);
                Check(Palette.Ratio(p.Ink.Color,p.Paper.Color)>=4.5 &&
                      Palette.Ratio(p.ActionInk.Color,p.Accent.Color)>=4.5,"readable text "+bg);
            }
            var side=(Border)w.FindName("Sidebar");
            Click(w,"Focus");Check(side.Visibility==Visibility.Collapsed,"focus mode");
            Click(w,"Focus");Click(w,"Appearance");
            Check(((Border)w.FindName("Design")).IsVisible,"open design panel");
            Click(w,"Base2");Click(w,"Swatch5");
            ThemeFrame(w,"dark");
            Check(Palette.Current.Options.Mode==2 && Palette.Current.Options.Accent==Look.Colors[5],"switch to dark and lime");
            double beforeW=w.Width,beforeH=w.Height;
            w.Width=w.MinWidth;w.Height=w.MinHeight;
            Frame(w,"compact");
            var prefs=(ScrollViewer)w.FindName("Preferences");
            Check(prefs.ScrollableHeight>0 && ((Button)w.FindName("ApplyLook")).ActualWidth>110,"compact settings scroll and save");
            w.Width=beforeW;w.Height=beforeH;
            var hex=(TextBox)w.FindName("Hex");
            hex.Text="#00XZ";
            Check(!((Button)w.FindName("ApplyLook")).IsEnabled,"invalid hex rejected");
            hex.Text="e575aa";
            Check(Palette.Current.Options.Accent=="#E575AA","direct hex");
            ((Slider)w.FindName("Hue")).Value=190;
            ((Slider)w.FindName("Saturation")).Value=80;
            ((Slider)w.FindName("Brightness")).Value=92;
            Check(hex.Text==Palette.Hex(Palette.Hsv(190,80,92)) && hex.Text==Palette.Current.Options.Accent,"live color sliders");
            Click(w,"TypeTab");Click(w,"Orbit");Click(w,"Dense");
            ((Slider)w.FindName("Size")).Value=18;
            ((Slider)w.FindName("Leading")).Value=1.85;
            ((Slider)w.FindName("Measure")).Value=660;
            ThemeFrame(w,"type");
            var a=Palette.Current.Options;
            Check(a.Dense && a.Art==1 && a.Measure==660 && a.Size==18 && a.Leading==1.85,"typography and layout preview");
            Click(w,"Revert");
            Check(!File.Exists(vault.LookFile) && Palette.Current.Options.Mode==2 && Palette.Current.Options.Size==16,"cancel restores defaults without writing");
            Click(w,"Appearance");Click(w,"Base1");Click(w,"Swatch3");Click(w,"TypeTab");Click(w,"Orbit");Click(w,"Dense");
            ((Slider)w.FindName("Size")).Value=15;Click(w,"ApplyLook");
            a=Look.Read(vault);
            Check(a.Mode==1 && a.Accent==Look.Colors[3] && a.Dense && a.Art==1 && a.Size==15,"reload saved theme");
            ThemeFrame(w,"paper");
            Click(w,"Appearance");Click(w,"ResetLook");Click(w,"ApplyLook");
            Check(Look.Read(vault).Accent==Look.Colors[5] && Look.Read(vault).Mode==2,"reset saved theme");
            vault.WriteLook("{bad");
            Check(Look.Read(vault).Accent==Look.Colors[5],"invalid settings fallback");
            new Look{Nav="#050607",Page="#E1D1C1",Text="#002248",Face="Malgun Gothic"}.Save(vault);
            var custom=Look.Read(vault);
            Check(custom.Nav=="#050607" && custom.Page=="#E1D1C1" && custom.Face=="Malgun Gothic" &&
                  Palette.Hex(new Palette(custom,false).Body.Color)=="#002248","custom surface and text colors and font persist");
            new Look().Save(vault);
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
                Check(Json.Serialize(call("read_instructions",new {})).Contains(L.Guide(Vault.Guide).Split('\n')[0].Trim()),"instructions");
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
                VerifyUpdates(root);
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
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var desk=new Desk(v,false);var window=desk.View;
                window.ShowActivated=false;window.ShowInTaskbar=false;window.WindowStartupLocation=WindowStartupLocation.Manual;
                window.Left=-12000;window.Top=-12000;
                window.Show();Frame(window,"native");Design(window,v);
                Click(window,"Edit");
                var editor=(TextBox)window.FindName("Editor");
                editor.AppendText("\n\nUI 저장 확인");
                var draft=editor.Text;
                Click(window,"Appearance");Click(window,"Base2");Click(window,"Revert");
                Check(editor.Text==draft,"theme preview preserves current draft");
                Click(window,"Preview");
                Check(Vault.Read(v.Note(Vault.DefaultProject,Vault.Welcome)).Contains("UI 저장 확인"),"UI save");
                Click(window,"Instructions");Click(window,"Edit");window.Width=855;window.Height=600;Frame(window,"editor");
                Check(editor.Text.Contains(L.Guide(Vault.Guide).Split('\n')[0].Trim()),"shared instructions");
                Click(window,"Instructions");
                var imageDoc=Markdown.Render(v,"demo",Vault.Read(v.Note("demo","사진")));
                Check(imageDoc.Blocks.OfType<System.Windows.Documents.BlockUIContainer>().Any(),"embedded image preview");
                bool connected=false;
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    foreach(Window modal in app.Windows) if(modal.Owner==window) {
                        connected=modal.Title.Contains(L.T("AI 연결"));modal.Close();break;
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
                window.Close();
                foreach(string code in L.Codes) {
                    var local=Path.Combine(root,"locale-"+code);
                    Directory.CreateDirectory(local);
                    File.WriteAllText(Path.Combine(local,".appearance.json"),Json.Serialize(new Look{Language=code}));
                    var store=new Vault(local);
                    var ui=new Desk(store,false);
                    var w=ui.View;w.ShowActivated=false;w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;
                    w.Left=-12000;w.Top=-12000;w.Show();
                    Check(L.Code==code && Palette.Current.Options.Mode==2 && Palette.Current.Options.Accent=="#95E33F","startup "+code);
                    Frame(w,code=="en"?"reader":"home-"+code);
                    bool shown=false;
                    w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                        foreach(Window popup in app.Windows) if(popup.Owner==w) {
                            try {Frame(popup,"connect-"+code);shown=popup.Title.Contains(L.T("AI 연결"));}
                            finally {popup.Close();}
                            break;
                        }
                    }));
                    Click(w,"Connect");Check(shown,"AI dialog "+code);
                    UpdateDialogTest(w,app,code);
                    var original=Vault.Read(store.Note(Vault.DefaultProject,Vault.Welcome));
                    Click(w,"Appearance");ThemeFrame(w,code=="en"?"design":"settings-"+code);
                    ui.SelectLanguage(code=="ko"?"en":"ko");
                    Check((string)((Button)w.FindName("ApplyLook")).Content==L.T("디자인 저장"),"live language "+code);
                    Click(w,"Revert");Check(L.Code==code,"cancel language "+code);
                    Click(w,"Appearance");ui.SelectLanguage("en");Click(w,"ApplyLook");
                    Check(Look.Read(store).Language=="en" && Vault.Read(store.Note(store.Projects().First(),store.Notes(store.Projects().First()).First()))==original,"save language without changing note "+code);
                    Click(w,"Appearance");Click(w,"Base0");Click(w,"Swatch0");Click(w,"ApplyLook");
                    Check(Look.Read(store).Mode==0 && Look.Read(store).Accent=="#2456FF","retain custom light mode "+code);
                    w.Close();
                }
                Check(Record.IsEntry("CV · Paper") && Record.IsEntry("이력 · 과제"),"legacy and international CV");
                app.Shutdown();
                Console.WriteLine("PASS "+count);return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
