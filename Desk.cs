using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
[assembly: AssemblyTitle("All in One Note")]
[assembly: AssemblyProduct("All in One Note")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace AllInOneNote {
    public static class Program {
        [STAThread]
        public static int Main(string[] args) {
            bool server=args.Contains("--mcp");
            try {
                int k=Array.IndexOf(args,"--vault");
                var vault=new Vault(k>=0?args[k+1]:Vault.DefaultRoot);
                if(server) {new Bridge(vault,args.Contains("--read-only")).Serve();return 0;}
                var app=new Application();
                var desk=new Desk(vault,true);
                return app.Run(desk.View);
            } catch(Exception ex) {
                if(!server) MessageBox.Show(ex.Message,"All in One Note",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }
    }

    public sealed partial class Desk {
        public readonly Window View;
        readonly Vault v;
        readonly TextBox editor,search,source;
        readonly FlowDocumentScrollViewer reader;
        readonly ListBox notes;
        string project,note,lastNote,baseline="";
        bool changing,editing,dirty,listing,busy,loading;
        DateTime stamp;
        IntPtr handle;
        bool hotV,hotS;
        System.Windows.Forms.NotifyIcon notify;
        readonly DispatcherTimer autosave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
        readonly DispatcherTimer poll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        readonly DispatcherTimer popupTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3.2)};
        readonly DispatcherTimer filter=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        static readonly Brush teal=Markdown.Color("#166454"),muted=Markdown.Color("#697C75");
        T Find<T>(string name) where T:FrameworkElement {return (T)View.FindName(name);}
        TextBlock Label(string name) {return Find<TextBlock>(name);}
        Button Btn(string name) {return Find<Button>(name);}
        void Show(string name,bool visible) {Find<FrameworkElement>(name).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        void Wire(string id,Action fn) {Btn(id).Click+=delegate {Run(fn);};}
        string Current {get{return note==null?v.Instructions:v.Note(project,note);}}
        string Body {get{return editor.Text.Replace("\r\n","\n").Replace("\r","\n");}}
        public Desk(Vault vault,bool hotkeys) {
            v=vault;
            using(var x=Assembly.GetExecutingAssembly().GetManifestResourceStream("main.xaml")) View=(Window)XamlReader.Load(x);
            View.Width=Math.Min(View.Width,SystemParameters.WorkArea.Width);
            View.Height=Math.Min(View.Height,SystemParameters.WorkArea.Height);
            editor=Find<TextBox>("Editor");reader=Find<FlowDocumentScrollViewer>("Reader");
            search=Find<TextBox>("Search");notes=Find<ListBox>("Notes");source=Find<TextBox>("Source");
            Wire("Project",ProjectsMenu);Wire("NewProject",NewProject);Wire("NewNote",NewNote);
            Wire("Folder",()=>Process.Start("explorer.exe","\""+(note==null?v.Root:v.Project(project))+"\""));
            Wire("Portfolio",PortfolioDialog);Wire("Connect",Connections);Wire("CopyAI",CopyContext);
            Wire("Instructions",()=>{if(note==null)Open(project,lastNote,false);else Open(project,null,false);});
            Wire("Preview",()=>Mode(false));Wire("Edit",()=>Mode(true));
            Wire("More",MoreMenu);Wire("Clip",()=>ClipboardContent(false));Wire("Capture",Capture);
            Wire("Attach",delegate {
                var dlg=new Microsoft.Win32.OpenFileDialog {Multiselect=true,Title="파일 첨부"};
                if(dlg.ShowDialog(View)==true) AttachFiles(dlg.FileNames);
            });
            CreateFormats();
            notes.SelectionChanged+=delegate {
                if(listing || notes.SelectedItem==null)return;
                string selected=(string)((ListBoxItem)notes.SelectedItem).Tag;
                if(selected!=note) Run(()=>Open(project,selected,false));
            };
            search.TextChanged+=delegate {Show("SearchHint",search.Text.Length==0);filter.Stop();filter.Start();};
            filter.Tick+=delegate {filter.Stop();Run(RefreshList);};
            source.TextChanged+=delegate {Show("SourceHint",source.Text.Length==0);};
            editor.TextChanged+=delegate {
                if(changing)return;
                dirty=true;autosave.Stop();autosave.Start();Status();
            };
            autosave.Tick+=delegate {autosave.Stop();Run(Save);};
            poll.Tick+=delegate {if(!busy && !dirty && !loading) Run(RefreshExternal);};
            popupTimer.Tick+=delegate {popupTimer.Stop();Show("Toast",false);};
            View.PreviewKeyDown+=Keys;
            View.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
            View.PreviewDrop+=(s,e)=>{
                if(e.Data.GetDataPresent(DataFormats.FileDrop)){
                    e.Handled=true;Run(()=>AttachFiles((string[])e.Data.GetData(DataFormats.FileDrop)));
                }
            };
            View.Closing+=(s,e)=>{try {Save();}catch(Exception ex){e.Cancel=true;Error(ex);}};
            View.Closed+=delegate {
                poll.Stop();filter.Stop();autosave.Stop();popupTimer.Stop();
                if(hotV) Snip.UnregisterHotKey(handle,1);
                if(hotS) Snip.UnregisterHotKey(handle,2);
                if(notify!=null)notify.Dispose();
            };
            if(hotkeys) View.SourceInitialized+=delegate {
                handle=new WindowInteropHelper(View).Handle;
                HwndSource.FromHwnd(handle).AddHook(Hook);
                hotV=Snip.RegisterHotKey(handle,1,0x4003,0x56);
                hotS=Snip.RegisterHotKey(handle,2,0x4003,0x53);
                if(!hotV || !hotS) Toast("다른 앱에서 사용 중인 단축키가 있습니다. 하단 버튼을 이용하세요.");
            };
            var available=v.Projects();
            string[] session=File.Exists(v.SessionFile)?Vault.Read(v.SessionFile).Split('\n'):new string[0];
            string p=session.Length>=2 && available.Contains(session[0])?session[0]:available[0];
            string n=session.Length>=2 && session[0]==p && v.Notes(p).Contains(session[1])?session[1]:First(p);
            Open(p,n,false);poll.Start();
        }
        string First(string p) {
            string first=v.Notes(p).FirstOrDefault();
            if(first==null) {v.NewNote(p,Vault.Inbox);return Vault.Inbox;}
            return first;
        }
        void Error(Exception ex) {
            Label("State").Text=dirty?"저장되지 않음 · Ctrl+S로 다시 시도":"작업을 완료하지 못했습니다.";
            MessageBox.Show(View,ex.Message,"All in One Note",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        void Run(Action task) {
            if(busy)return;
            busy=true;
            try {task();} catch(Exception ex) {Error(ex);} finally {busy=false;}
        }
        void Toast(string message) {
            Label("Message").Text=message;Show("Toast",true);popupTimer.Stop();popupTimer.Start();
            if(!View.IsActive && View.IsVisible) {
                if(notify==null) {
                    notify=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Information,Text="All in One Note"};
                    notify.Click+=delegate {View.Show();View.WindowState=WindowState.Normal;View.Activate();};
                    notify.BalloonTipClosed+=delegate {notify.Visible=false;};
                }
                notify.Visible=true;notify.ShowBalloonTip(2000,"All in One Note",message,System.Windows.Forms.ToolTipIcon.Info);
            }
        }
        void Status() {
            string time=stamp.ToLocalTime().ToString("yyyy. MM. dd.   HH:mm");
            Label("State").Text=(dirty?"저장 중…":time+"   ·   저장됨")+"   ·   "+editor.Text.Length.ToString("N0")+"자";
        }
        void AccessLabel() {
            int level=v.Access(project);
            Label("Access").Text=new[]{"꺼짐","읽기","읽기 + 추가"}[level];
            Label("Access").Foreground=level>0?teal:muted;
        }
        void RefreshList() {
            listing=true;
            try {
                string q=search.Text.Trim();notes.Items.Clear();
                foreach(string n in v.Notes(project)) {
                    string f=v.Note(project,n);
                    string sub=File.GetLastWriteTime(f).ToString("MM.dd   HH:mm");
                    if(q!="" && n.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0) {
                        string body;
                        try {body=Vault.Read(f);}catch {continue;}
                        int hit=body.IndexOf(q,StringComparison.OrdinalIgnoreCase);
                        if(hit<0)continue;
                        sub=Vault.Slice(body,Math.Max(0,hit-5),55).Replace("\n"," ");
                    }
                    var panel=new DockPanel();
                    panel.Children.Add(new TextBlock{Text="\uE8A5",FontFamily=new FontFamily("Segoe MDL2 Assets"),Foreground=teal,FontSize=15,Margin=new Thickness(0,4,10,0),VerticalAlignment=VerticalAlignment.Top});
                    var details=new StackPanel();
                    details.Children.Add(new TextBlock{Text=n,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
                    details.Children.Add(new TextBlock{Text=sub,FontSize=12,Foreground=muted,Margin=new Thickness(0,3,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
                    panel.Children.Add(details);
                    var row=new ListBoxItem {Tag=n,Content=panel,ToolTip=n};
                    notes.Items.Add(row);
                    if(n==note)notes.SelectedItem=row;
                }
                Show("NoMatch",notes.Items.Count==0);
                Label("ListLabel").Text=(q==""?"노트":"검색 결과")+"   "+notes.Items.Count;
            } finally {listing=false;}
        }
        void LoadBody(string value,bool tail=false) {
            changing=true;
            int caret=editor.CaretIndex;
            try {
                baseline=value;editor.Text=value;
                editor.CaretIndex=tail?editor.Text.Length:Math.Min(caret,editor.Text.Length);
                dirty=false;stamp=File.GetLastWriteTimeUtc(Current);Status();
            } finally {changing=false;}
        }
        void Open(string p,string n,bool edit) {
            Save();
            loading=true;
            try {
                string data=Vault.Read(n==null?v.Instructions:v.Note(p,n));
                if(p!=project)search.Clear();
                project=p;note=n;source.Clear();
                if(n!=null){lastNote=n;v.Remember(p,n);}
                Label("ProjectTitle").Text=project;
                Label("Title").Text=note??"공통 지침";
                Label("Crumb").Text=note==null?"모든 프로젝트   /   INSTRUCTIONS.md":project+"   /   "+note+".md";
                View.Title=(note??"공통 지침")+"  —  All in One Note";
                Btn("Instructions").Background=note==null?Markdown.Color("#DDECE5"):Brushes.Transparent;
                Btn("More").IsEnabled=note!=null;
                Find<DockPanel>("Bottom").IsEnabled=note!=null;
                AccessLabel();LoadBody(data);editor.CaretIndex=0;editor.ScrollToHome();
                RefreshList();Mode(edit);
            } finally {loading=false;}
        }
        void Mode(bool edit) {
            if(!edit) Save();
            editing=edit;
            Show("Editor",edit);Show("Reader",!edit);Show("FormatRow",edit);
            Btn("Edit").Background=edit?Brushes.White:Brushes.Transparent;
            Btn("Preview").Background=edit?Brushes.Transparent:Brushes.White;
            Btn("Edit").Foreground=edit?teal:muted;Btn("Preview").Foreground=edit?muted:teal;
            if(edit) editor.Focus();
            else Render(false);
        }
        static ScrollViewer Scroll(DependencyObject x) {
            if(x is ScrollViewer)return (ScrollViewer)x;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(x);i++) {
                var sv=Scroll(VisualTreeHelper.GetChild(x,i));if(sv!=null)return sv;
            }
            return null;
        }
        void Render(bool tail) {
            reader.Document=Markdown.Render(v,note==null?null:project,baseline);
            reader.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate {
                var sv=Scroll(reader);if(sv!=null){if(tail)sv.ScrollToBottom();else sv.ScrollToHome();}
            }));
        }
        void Save() {
            autosave.Stop();
            if(!dirty)return;
            string conflict;
            string text=Body;
            string saved=v.Save(project,note,baseline,text,out conflict);
            dirty=false;
            if(conflict!=null) {
                Open(project,conflict,true);
                Toast("외부 수정이 있어 편집본을 별도 노트로 보존했습니다.");return;
            }
            if(saved!=text) {LoadBody(saved);Toast("AI가 새로 추가한 내용도 함께 저장했습니다.");}
            else {baseline=saved;stamp=File.GetLastWriteTimeUtc(Current);Status();}
            RefreshList();
        }
        DateTime folderStamp;
        void RefreshExternal() {
            if(!Directory.Exists(v.Project(project))) {string p=v.Projects().FirstOrDefault();if(p!=null)Open(p,First(p),false);return;}
            if(!File.Exists(Current)) {Open(project,First(project),false);return;}
            var now=File.GetLastWriteTimeUtc(Current);
            if(now!=stamp) {
                string file=Vault.Read(Current);
                bool tail=file.StartsWith(baseline,StringComparison.Ordinal);
                LoadBody(file);
                if(!editing)Render(tail);
                Toast("외부에서 변경된 기록을 불러왔습니다.");
            }
            var dir=Directory.GetLastWriteTimeUtc(v.Project(project));
            if(dir!=folderStamp){folderStamp=dir;RefreshList();}
            AccessLabel();
        }
        IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
            if(msg==0x0312) {
                handled=true;
                View.Dispatcher.BeginInvoke(new Action(()=>Run(delegate {
                    if(note==null){Toast("노트를 선택한 후 다시 시도하세요.");return;}
                    if(w.ToInt32()==1)ClipboardContent(false);else Capture();
                })));
            }
            return IntPtr.Zero;
        }
    }
}
