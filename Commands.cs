using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Diagnostics;

namespace AllInOneNote {
    public sealed partial class Desk {
        Window Dialog(string title,double width,StackPanel form) {
            var dialog=new Window{Owner=View,Width=width,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=title+"  —  All in One Note",ShowInTaskbar=false,
                FontFamily=View.FontFamily,FontSize=14,Background=Palette.Current.Paper,Foreground=Palette.Current.Ink,Content=form,Resources=View.Resources};
            form.Margin=new Thickness(25,20,25,22);
            form.Children.Add(new TextBlock{Text=title,FontSize=21,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,15)});
            return dialog;
        }
        static Button ActionButton(string label,bool main=false) {
            return new Button{Content=label,Background=main?Palette.Current.Accent:Palette.Current.Soft,Foreground=main?Palette.Current.ActionInk:accent,
                Padding=new Thickness(15,8,15,8),Margin=new Thickness(0,0,7,0)};
        }
        string Prompt(string title,string value) {
            var form=new StackPanel();var dialog=Dialog(title,405,form);
            var input=new TextBox{Text=value,MaxLength=80,Padding=new Thickness(8,7,8,7),BorderBrush=accent,BorderThickness=new Thickness(1)};
            form.Children.Add(input);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,-7,0)};
            var cancel=ActionButton(L.T("취소"));cancel.IsCancel=true;bar.Children.Add(cancel);
            var ok=ActionButton(L.T("확인"),true);ok.IsDefault=true;ok.Click+=delegate {dialog.DialogResult=true;};bar.Children.Add(ok);
            form.Children.Add(bar);
            dialog.Loaded+=delegate {input.Focus();input.SelectAll();};
            return dialog.ShowDialog()==true?Vault.Name(input.Text.Trim()):null;
        }
        void NewProject() {
            string name=Prompt(L.T("프로젝트 만들기"),"");if(name==null)return;
            Save();v.NewProject(name);Open(name,Vault.Inbox,true);
        }
        void NewNote() {
            string name=Prompt(L.T("새 노트"),"");if(name==null)return;
            Save();v.NewNote(project,name);search.Clear();Open(project,name,true);
        }
        void Item(ContextMenu menu,string label,Action task) {
            var entry=new MenuItem{Header=label.Replace("_","__"),Padding=new Thickness(10,6,15,6)};
            entry.Click+=delegate {Run(task);};menu.Items.Add(entry);
        }
        void ProjectsMenu() {
            var menu=new ContextMenu{PlacementTarget=Btn("Project"),Placement=PlacementMode.Bottom,MinWidth=220};
            foreach(var p in v.Projects()) {
                string sel=p;
                Item(menu,(p==project?"✓   ":"     ")+p,()=>Open(sel,sel==project && File.Exists(v.Note(sel,lastNote))?lastNote:First(sel),false));
            }
            menu.Items.Add(new Separator());Item(menu,L.T("＋  프로젝트 만들기"),NewProject);menu.IsOpen=true;
        }
        void MoreMenu() {
            var menu=new ContextMenu{PlacementTarget=Btn("More"),Placement=PlacementMode.Bottom};
            Item(menu,L.T("이름 변경"),delegate {
                string next=Prompt(L.T("노트 이름 변경"),note);if(next==null||next==note)return;
                Save();v.Rename(project,note,next);search.Clear();Open(project,next,editing);
            });
            Item(menu,L.T("Markdown 복사"),delegate {Save();Clipboard.SetText(baseline);Toast(L.T("Markdown을 복사했습니다."));});
            Item(menu,L.T("휴지통으로 이동"),delegate {
                if(MessageBox.Show(View,"‘"+note+L.T("’ 노트를 프로젝트의 .trash 폴더로 옮길까요?"),"All in One Note",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                Save();v.Archive(project,note);Open(project,First(project),false);
            });
            menu.IsOpen=true;
        }
        public string Config(bool toml) {
            var json=new JavaScriptSerializer();
            string exe=Assembly.GetExecutingAssembly().Location;
            string[] args=v.Root==Vault.DefaultRoot?new[]{"--mcp"}:new[]{"--mcp","--vault",v.Root};
            if(toml)return "[mcp_servers.all-in-one-note]\r\ncommand = "+json.Serialize(exe)+"\r\nargs = "+json.Serialize(args);
            return json.Serialize(new{mcpServers=new Dictionary<string,object>{{"all-in-one-note",new {command=exe,args=args}}}});
        }
        void Connections() {
            Save();
            var panel=new StackPanel();
            var dialog=Dialog(L.T("AI 연결"),565,panel);
            dialog.MaxHeight=Math.Max(360,SystemParameters.WorkArea.Height-20);
            dialog.Content=null;
            dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            panel.Children.Add(new TextBlock{Text=project,FontWeight=FontWeights.Bold,Foreground=accent,TextWrapping=TextWrapping.Wrap});
            var options=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,6)};
            var choices=new List<RadioButton>();
            int level=v.Access(project);
            foreach(string name in new[]{L.T("꺼짐"),L.T("읽기"),L.T("읽기 + 추가")}) {
                var radio=new RadioButton{Content=name,Margin=new Thickness(0,0,24,0),IsChecked=choices.Count==level};
                choices.Add(radio);options.Children.Add(radio);
            }
            panel.Children.Add(options);
            panel.Children.Add(new TextBlock {Text=L.T("허용한 모든 로컬 MCP 클라이언트가 이 프로젝트의 노트와 연결된 그림, 공통 지침을 읽을 수 있습니다. 추가를 허용하면 새 노트를 만들거나 끝에 기록할 수 있습니다."),
                TextWrapping=TextWrapping.Wrap,Foreground=muted,LineHeight=22,Margin=new Thickness(0,6,0,18)});
            panel.Children.Add(new TextBlock{Text=L.T("클라이언트 설정 복사"),FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,8)});
            var actions=new WrapPanel();
            var status=new TextBlock {Text=L.T("기존 설정에 병합하고 클라이언트를 다시 시작하세요."),TextWrapping=TextWrapping.Wrap,Foreground=accent,FontSize=13,Margin=new Thickness(0,9,0,12)};
            foreach(string name in new[]{"Claude / Gemini CLI · JSON","Codex · TOML"}) {
                bool toml=name.StartsWith("Codex");
                var b=ActionButton(name);
                b.Click+=delegate {
                    try {Clipboard.SetText(Config(toml));status.Text=toml?L.T("복사됨  ·  ~/.codex/config.toml"):L.T("복사됨  ·  claude_desktop_config.json 또는 ~/.gemini/settings.json");}
                    catch(Exception ex){status.Text=ex.Message;}
                };
                actions.Children.Add(b);
            }
            string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex","config.toml");
            var openConfig=ActionButton(L.T("Codex 설정 열기"));
            openConfig.Click+=delegate {
                try {
                    if(!File.Exists(file)){status.Text=L.T("설정 파일을 찾지 못했습니다. Codex 설정의 MCP servers에서 STDIO를 추가하세요.");return;}
                    if(File.ReadLines(file).Any(line=>line.Trim().StartsWith("[mcp_servers.all-in-one-note]")))status.Text=L.T("이미 등록된 항목이 있습니다. 중복 추가하지 말고 실행 경로를 확인하세요.");
                    Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+file+"\""){UseShellExecute=false});
                } catch(Exception ex){status.Text=ex.Message;}
            };
            actions.Children.Add(openConfig);
            panel.Children.Add(actions);panel.Children.Add(status);
            panel.Children.Add(new TextBlock{Text=L.T("설정을 복사한 뒤 Codex 설정 → MCP servers에서 STDIO로 추가하거나 아래 파일 끝에 붙여 넣으세요. 한 가지 방법만 사용하세요."),TextWrapping=TextWrapping.Wrap,LineHeight=20});
            panel.Children.Add(new TextBlock{Text=@"%USERPROFILE%\.codex\config.toml",Foreground=accent,Margin=new Thickness(0,3,0,6)});
            panel.Children.Add(new TextBlock{Text=L.T("먼저 권한을 저장한 뒤 Codex를 다시 시작하고 새 대화에서 “All in One Note의 공유 프로젝트 목록을 보여줘”라고 요청하세요."),TextWrapping=TextWrapping.Wrap,LineHeight=20,Margin=new Thickness(0,0,0,12)});
            var hint=new TextBlock {Text=L.T("ChatGPT Desktop은 로컬 플러그인을 지원하는 환경에서 동봉된 ZIP을 사용하세요. 일반 채팅에서는 ‘AI용 복사’로 지침과 노트 본문을 전달할 수 있습니다."),TextWrapping=TextWrapping.Wrap,LineHeight=22,Foreground=muted};
            panel.Children.Add(hint);
            var bar=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right,Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,-7,0)};
            var cancel=ActionButton(L.T("취소"));cancel.IsCancel=true;bar.Children.Add(cancel);
            var save=ActionButton(L.T("권한 저장"),true);save.Click+=delegate {dialog.DialogResult=true;};bar.Children.Add(save);panel.Children.Add(bar);
            if(dialog.ShowDialog()==true) {
                v.SetAccess(project,choices.FindIndex(r=>r.IsChecked==true));AccessLabel();Toast(L.T("프로젝트 접근 권한을 저장했습니다."));
            }
        }
        void CopyContext() {
            var selected=editing?editor.SelectedText:(reader.Selection==null?"":reader.Selection.Text);
            Save();
            if(note==null) Clipboard.SetText(baseline);
            else Clipboard.SetText(L.T("[공통 지침]\n")+Vault.Read(v.Instructions)+L.T("\n\n[참고 자료 · ")+project+" / "+note+"]\n"+
                 (String.IsNullOrWhiteSpace(selected)?baseline:selected));
            Toast(note==null?L.T("지침을 복사했습니다."):L.T("지침과 ")+(String.IsNullOrWhiteSpace(selected)?L.T("노트 본문"):L.T("선택한 내용"))+L.T("을 복사했습니다. 첨부는 별도로 전송하세요."));
        }
        void CreateFormats() {
            Format(L.T("제목"),"## ","",L.T("소제목"));
            Format(L.T("굵게"),"**","**",L.T("강조"));
            Format(L.T("인용"),"> ","",L.T("인용문"));
            Format(L.T("할 일"),"- [ ] ","",L.T("확인할 내용"));
            Format(L.T("코드"),"\n```python\n","\n```\n","print('hello')");
            Format(L.T("수식"),"\n$$\n","\n$$\n",@"\sum_{i=1}^{n} x_i");
            Format(L.T("표"),L.T("\n| 항목 | 내용 |\n| --- | --- |\n| "),L.T(" | 값 |\n"),L.T("조건"));
            Format(L.T("도식"),"\n```mermaid\nflowchart LR\n  ","\n```\n",L.T("A[입력] --> B[출력]"));
            Format(L.T("그래프"),"\n```chart\n","\n```\n",L.T("측정 항목 (단위)\n항목 A | 값\n항목 B | 값"));
            Format(L.T("링크"),"[","](https://)",L.T("출처"));
        }
        void Format(string title,string left,string right,string fallback) {
            var b=new Button{Content=title,FontSize=13,Padding=new Thickness(8,4,8,4)};
            b.Click+=delegate {
                string text=editor.SelectionLength>0?editor.SelectedText:fallback;
                int at=editor.SelectionStart;editor.SelectedText=left+text+right;
                editor.Focus();editor.Select(at+left.Length,text.Length);
            };
            Find<WrapPanel>("Format").Children.Add(b);
        }
        void Keys(object sender,KeyEventArgs e) {
            if(e.Key==Key.Escape && configuring){EndLook(false);e.Handled=true;return;}
            if(e.Key==Key.F && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){Run(ToggleFocus);e.Handled=true;return;}
            if(e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control){Run(BeginLook);e.Handled=true;return;}
            if(configuring && Find<TextBox>("Hex").IsKeyboardFocusWithin)return;
            if(e.Key==Key.Escape && search.IsKeyboardFocusWithin){search.Clear();return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.N) Run(NewNote);
            else if(e.Key==Key.S)Run(Save);
            else if(e.Key==Key.K){
                if(configuring)return;
                if(folded)ToggleFocus();
                search.Focus();search.SelectAll();
            }
            else if(e.Key==Key.E)Run(()=>Mode(!editing));
            else if(e.Key==Key.V && !search.IsKeyboardFocusWithin && !source.IsKeyboardFocusWithin && note!=null) {
                if(editing && !Clipboard.ContainsFileDropList() && !Clipboard.ContainsImage())return;
                Run(()=>ClipboardContent(editing));
            } else return;
            e.Handled=true;
        }
        void Capture() {
            if(note==null)return;
            Save();
            bool hide=View.IsActive;
            if(hide)View.Hide();
            MemoryStream png=null;
            try {if(hide)System.Threading.Thread.Sleep(150);png=Snip.Grab();}
            finally {if(hide){View.Show();View.Activate();}}
            if(png!=null)using(png) Add(v.Attach(project,"capture.png",png),false);
        }
        void ClipboardContent(bool atCursor) {
            if(Clipboard.ContainsFileDropList()) {AttachFiles(Clipboard.GetFileDropList().Cast<string>().ToArray());return;}
            if(Clipboard.ContainsImage()) {
                BitmapSource bmp=Clipboard.GetImage();
                if(bmp==null)throw new IOException(L.T("그림을 읽을 수 없습니다."));
                using(var ms=new MemoryStream()) {
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(bmp));png.Save(ms);ms.Position=0;
                    Add(v.Attach(project,"clipboard.png",ms),atCursor);
                }
            } else if(Clipboard.ContainsText() && !String.IsNullOrWhiteSpace(Clipboard.GetText())) Add(Clipboard.GetText(),atCursor);
            else Toast(L.T("먼저 텍스트나 이미지를 복사하세요."));
        }
        void AttachFiles(string[] files) {
            if(note==null) {Toast(L.T("노트에서 파일을 추가하세요."));return;}
            var links=new List<string>();
            foreach(var f in files) {
                if(!File.Exists(f))continue;
                using(var input=File.OpenRead(f)) links.Add(v.Attach(project,Path.GetFileName(f),input));
            }
            if(links.Count>0) Add(String.Join("\n\n",links),false);
        }
        void Add(string text,bool atCursor) {
            if(atCursor && editing) {
                editor.SelectedText="\r\n"+text+"\r\n";editor.CaretIndex=editor.SelectionStart+editor.SelectionLength;Save();
            } else {
                Save();
                string updated=v.Append(project,note,text,source.Text,false);
                LoadBody(updated,true);
                if(editing)editor.ScrollToEnd();else Render(true);
            }
            RefreshList();Toast(project+"  /  "+note+L.T("에 저장했습니다."));
        }
    }
}
