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
            var cancel=ActionButton("취소");cancel.IsCancel=true;bar.Children.Add(cancel);
            var ok=ActionButton("확인",true);ok.IsDefault=true;ok.Click+=delegate {dialog.DialogResult=true;};bar.Children.Add(ok);
            form.Children.Add(bar);
            dialog.Loaded+=delegate {input.Focus();input.SelectAll();};
            return dialog.ShowDialog()==true?Vault.Name(input.Text.Trim()):null;
        }
        void NewProject() {
            string name=Prompt("프로젝트 만들기","");if(name==null)return;
            Save();v.NewProject(name);Open(name,Vault.Inbox,true);
        }
        void NewNote() {
            string name=Prompt("새 노트","");if(name==null)return;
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
            menu.Items.Add(new Separator());Item(menu,"＋  프로젝트 만들기",NewProject);menu.IsOpen=true;
        }
        void MoreMenu() {
            var menu=new ContextMenu{PlacementTarget=Btn("More"),Placement=PlacementMode.Bottom};
            Item(menu,"이름 변경",delegate {
                string next=Prompt("노트 이름 변경",note);if(next==null||next==note)return;
                Save();v.Rename(project,note,next);search.Clear();Open(project,next,editing);
            });
            Item(menu,"Markdown 복사",delegate {Save();Clipboard.SetText(baseline);Toast("Markdown을 복사했습니다.");});
            Item(menu,"휴지통으로 이동",delegate {
                if(MessageBox.Show(View,"‘"+note+"’ 노트를 프로젝트의 .trash 폴더로 옮길까요?","All in One Note",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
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
            var dialog=Dialog("AI 연결",510,panel);
            panel.Children.Add(new TextBlock{Text=project,FontWeight=FontWeights.Bold,Foreground=accent,TextWrapping=TextWrapping.Wrap});
            var options=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,6)};
            var choices=new List<RadioButton>();
            int level=v.Access(project);
            foreach(string name in new[]{"꺼짐","읽기","읽기 + 추가"}) {
                var radio=new RadioButton{Content=name,Margin=new Thickness(0,0,24,0),IsChecked=choices.Count==level};
                choices.Add(radio);options.Children.Add(radio);
            }
            panel.Children.Add(options);
            panel.Children.Add(new TextBlock {Text="허용한 모든 로컬 MCP 클라이언트가 이 프로젝트의 노트와 연결된 그림, 공통 지침을 읽을 수 있습니다. 추가를 허용하면 새 노트를 만들거나 끝에 기록할 수 있습니다.",
                TextWrapping=TextWrapping.Wrap,Foreground=muted,LineHeight=22,Margin=new Thickness(0,6,0,18)});
            panel.Children.Add(new TextBlock{Text="클라이언트 설정 복사",FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,8)});
            var actions=new WrapPanel();
            var status=new TextBlock {Text="기존 설정에 병합하고 클라이언트를 다시 시작하세요.",TextWrapping=TextWrapping.Wrap,Foreground=accent,FontSize=13,Margin=new Thickness(0,9,0,12)};
            foreach(string name in new[]{"Claude / Gemini CLI · JSON","Codex · TOML"}) {
                bool toml=name.StartsWith("Codex");
                var b=ActionButton(name);
                b.Click+=delegate {
                    try {Clipboard.SetText(Config(toml));status.Text=toml?"복사됨  ·  ~/.codex/config.toml":"복사됨  ·  claude_desktop_config.json 또는 ~/.gemini/settings.json";}
                    catch(Exception ex){status.Text=ex.Message;}
                };
                actions.Children.Add(b);
            }
            panel.Children.Add(actions);panel.Children.Add(status);
            var hint=new TextBlock {Text="ChatGPT Desktop은 로컬 플러그인을 지원하는 환경에서 동봉된 ZIP을 사용하세요. 일반 채팅에서는 ‘AI용 복사’로 지침과 노트 본문을 전달할 수 있습니다.",TextWrapping=TextWrapping.Wrap,LineHeight=22,Foreground=muted};
            panel.Children.Add(hint);
            var bar=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right,Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,-7,0)};
            var cancel=ActionButton("취소");cancel.IsCancel=true;bar.Children.Add(cancel);
            var save=ActionButton("권한 저장",true);save.Click+=delegate {dialog.DialogResult=true;};bar.Children.Add(save);panel.Children.Add(bar);
            if(dialog.ShowDialog()==true) {
                v.SetAccess(project,choices.FindIndex(r=>r.IsChecked==true));AccessLabel();Toast("프로젝트 접근 권한을 저장했습니다.");
            }
        }
        void CopyContext() {
            var selected=editing?editor.SelectedText:(reader.Selection==null?"":reader.Selection.Text);
            Save();
            if(note==null) Clipboard.SetText(baseline);
            else Clipboard.SetText("[공통 지침]\n"+Vault.Read(v.Instructions)+"\n\n[참고 자료 · "+project+" / "+note+"]\n"+
                 (String.IsNullOrWhiteSpace(selected)?baseline:selected));
            Toast(note==null?"지침을 복사했습니다.":"지침과 "+(String.IsNullOrWhiteSpace(selected)?"노트 본문":"선택한 내용")+"을 복사했습니다. 첨부는 별도로 전송하세요.");
        }
        void CreateFormats() {
            Format("제목","## ","","소제목");
            Format("굵게","**","**","강조");
            Format("인용","> ","","인용문");
            Format("할 일","- [ ] ","","확인할 내용");
            Format("코드","\n```python\n","\n```\n","print('hello')");
            Format("수식","\n$$\n","\n$$\n",@"\sum_{i=1}^{n} x_i");
            Format("표","\n| 항목 | 내용 |\n| --- | --- |\n| "," | 값 |\n","조건");
            Format("도식","\n```mermaid\nflowchart LR\n  ","\n```\n","A[입력] --> B[출력]");
            Format("그래프","\n```chart\n","\n```\n","측정 항목 (단위)\n항목 A | 값\n항목 B | 값");
            Format("링크","[","](https://)","출처");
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
                if(bmp==null)throw new IOException("그림을 읽을 수 없습니다.");
                using(var ms=new MemoryStream()) {
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(bmp));png.Save(ms);ms.Position=0;
                    Add(v.Attach(project,"clipboard.png",ms),atCursor);
                }
            } else if(Clipboard.ContainsText() && !String.IsNullOrWhiteSpace(Clipboard.GetText())) Add(Clipboard.GetText(),atCursor);
            else Toast("먼저 텍스트나 이미지를 복사하세요.");
        }
        void AttachFiles(string[] files) {
            if(note==null) {Toast("노트에서 파일을 추가하세요.");return;}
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
            RefreshList();Toast(project+"  /  "+note+"에 저장했습니다.");
        }
    }
}
