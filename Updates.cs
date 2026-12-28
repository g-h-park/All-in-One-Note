using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Diagnostics;

namespace AllInOneNote {
    internal static class UpdateText {
        internal static string Pick(string ko,string en,string ja,string zh) {
            return L.Code=="ko"?ko:L.Code=="ja"?ja:L.Code=="zh"?zh:en;
        }
        internal static string Failed {get{return Pick("업데이트를 적용하지 못했습니다. 기존 버전과 폴더 쓰기 권한을 확인해 주세요.","Update failed. Check your existing version and folder write access.","更新できません。バージョンと書き込み権限を確認してください。","更新失败，请检查版本和文件夹写入权限。");}}
    }
    internal sealed class UpdateCache {
        readonly string folder;
        public static string DefaultFolder {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AllInOneNote","Updates",
                Release.Hash(Encoding.UTF8.GetBytes(Release.Executable.ToUpperInvariant())).Substring(0,20));}
        }
        internal UpdateCache(string path){folder=path;}
        string FileAt(string name){return Path.Combine(folder,name);}
        void Write(string name,byte[] data) {
            Directory.CreateDirectory(folder);
            string target=FileAt(name),temp=FileAt(Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    stream.Write(data,0,data.Length);stream.Flush(true);
                }
                if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
        // 0 = manual, 1 = notify (default), 2 = download and apply on next GUI launch.
        public int Mode {
            get {
                try {using(var f=File.OpenRead(FileAt("mode"))){int m=f.ReadByte();if(m==0 || m==2)return m;}}
                catch(FileNotFoundException){}catch(DirectoryNotFoundException){}catch{return 0;}
                return 1;
            }
            set {
                if(value<0 || value>2)throw new ArgumentOutOfRangeException();
                Write("mode",new byte[]{(byte)value});
                if(value!=2)Discard();
            }
        }
        public void Discard(){File.Delete(FileAt("ready.json"));File.Delete(FileAt("ready.bin"));}
        public void Stage(Release release,byte[] image) {
            if(Mode!=2 || !release.Newer)return;
            Write("ready.bin",image);Write("ready.json",release.SignedData);
            if(Mode!=2)Discard();
        }
        public bool TryInstall(string vault) {
            if(Mode!=2 || !File.Exists(FileAt("ready.json")))return false;
            try {
                Release release;
                using(var stream=File.OpenRead(FileAt("ready.json")))
                    release=Release.Parse(Release.Limited(stream,16384),Release.PublicKey());
                if(!release.Newer)return false;
                byte[] image;
                using(var stream=File.OpenRead(FileAt("ready.bin")))image=Release.Limited(stream,16777216);
                Discard();
                release.Install(image,vault);
                return true;
            } finally {try{Discard();}catch{}}
        }
    }

    public sealed partial class Desk {
        readonly UpdateCache updates=new UpdateCache(UpdateCache.DefaultFolder);
        readonly DispatcherTimer updateClock=new DispatcherTimer{Interval=TimeSpan.FromDays(1)};
        internal Release Pending;
        internal byte[] PendingImage;
        Release availableUpdate;
        bool checking,staged,closed;
        Window updateWindow;
        TextBlock updateStatus;
        Button checkNow,installNow;
        static string U(string ko,string en,string ja,string zh){return UpdateText.Pick(ko,en,ja,zh);}
        void UpdateLabels() {
            Label("UpdateTitle").Text=U("업데이트","Updates","アップデート","更新");
            Label("UpdateVersion").Text=availableUpdate==null?"v"+Release.Current.ToString(3):"↑ "+availableUpdate.Version.ToString(3);
            Label("UpdateVersion").Foreground=availableUpdate==null?rail.Dim:rail.Link;
        }
        void StartUpdates(bool live) {
            Wire("Updates",ShowUpdates);
            View.Closed+=delegate {closed=true;updateClock.Stop();};
            if(!live)return;
            updateClock.Tick+=delegate {if(updates.Mode!=0)CheckUpdates(true);};
            View.Loaded+=delegate {
                updateClock.Start();
                if(updates.Mode!=0)CheckUpdates(true);
            };
        }
        string message="";
        void RefreshUpdateDialog() {
            UpdateLabels();
            if(updateWindow==null)return;
            updateStatus.Text=message;
            checkNow.IsEnabled=!checking;
            installNow.Visibility=availableUpdate==null?Visibility.Collapsed:Visibility.Visible;
            installNow.IsEnabled=!checking;
        }
        async void CheckUpdates(bool background) {
            if(checking || closed)return;
            checking=true;
            message=U("새 버전 확인 중…","Checking for updates…","更新を確認中…","正在检查更新…");
            RefreshUpdateDialog();
            try {
                var release=await Task.Run(()=>Release.Check());
                if(closed || (background && updates.Mode==0)){message="";return;}
                if(!release.Newer) {
                    message=U("최신 버전입니다.","You're up to date.","最新バージョンです。","已是最新版本。");
                    availableUpdate=null;return;
                }
                availableUpdate=release;
                message="v"+release.Version.ToString(3)+"\n"+release.Notes;
                if(updates.Mode==2){
                    RefreshUpdateDialog();
                    var image=await Task.Run(()=>release.Download());
                    if(closed || updates.Mode!=2)return;
                    updates.Stage(release,image);staged=true;
                    message+="\n\n"+U("다음 실행 시 설치됩니다.","Ready for the next launch.","次回の起動時に更新します。","下次启动时安装。");
                }
                if(background && View.IsActive && updateWindow==null)Toast(U("새 버전이 있습니다.","Update available.","更新があります。","有可用更新。"));
            }catch(Exception){message=UpdateError();}
            finally {checking=false;if(!closed)RefreshUpdateDialog();}
        }
        string UpdateError(){
            return U("업데이트 확인 또는 검증에 실패했습니다. 네트워크와 저장 권한을 확인하고 다시 시도하세요.","Could not fetch or verify the update. Check connectivity and write access, then retry.","更新の取得または検証に失敗しました。接続と書き込み権限を確認してください。","获取或验证失败。请检查网络与写入权限后重试。");
        }
        async void InstallNow() {
            var target=availableUpdate;var window=updateWindow;
            if(checking || target==null || window==null)return;
            checking=true;message=U("다운로드 및 서명 검증 중…","Downloading and verifying…","ダウンロードと検証中…","正在下载和验证…");
            RefreshUpdateDialog();
            try {
                var image=await Task.Run(()=>target.Download());
                if(closed || updateWindow!=window || !window.IsVisible){message=target.Notes;return;}
                Save();
                Pending=target;PendingImage=image;
                window.DialogResult=true;
            }catch(Exception){message=UpdateError();}
            finally {checking=false;if(!closed)RefreshUpdateDialog();}
        }
        void ShowUpdates() {
            var panel=new StackPanel();
            var dialog=updateWindow=Dialog(Label("UpdateTitle").Text,490,panel);
            panel.Children.Add(new TextBlock{Text="All in One Note   ·   v"+Release.Current.ToString(3),FontWeight=FontWeights.SemiBold,Foreground=accent});
            var auto=new CheckBox{Content=U("시작할 때와 24시간마다 확인","Check at launch and every 24 hours","起動時と24時間ごとに確認","启动时和每隔 24 小时检查"),Margin=new Thickness(0,20,0,10)};
            var apply=new CheckBox{Content=U("자동 다운로드 후 다음 실행 시 설치","Download and install on next launch","自動ダウンロードして次回起動時に更新","自动下载并在下次启动时安装")};
            Action load=delegate {int mode=updates.Mode;auto.IsChecked=mode!=0;apply.IsEnabled=mode!=0;apply.IsChecked=mode==2;};
            load();
            RoutedEventHandler change=delegate {
                try {
                    updates.Mode=auto.IsChecked!=true?0:apply.IsChecked==true?2:1;
                    if(updates.Mode!=2 && staged){message="";staged=false;}
                }catch{message=UpdateError();}
                load();RefreshUpdateDialog();
                if(updates.Mode==2)CheckUpdates(true);
            };
            auto.Click+=change;apply.Click+=change;
            panel.Children.Add(auto);panel.Children.Add(apply);
            panel.Children.Add(new TextBlock{Text=U(
                "GitHub에서 서명된 배포 정보를 확인합니다. 노트는 전송하지 않습니다. 실행 파일만 교체하며 AI 확장 패키지는 별도로 업데이트합니다.",
                "Checks GitHub for signed releases without sending notes. Only the app executable is replaced. Update AI extensions separately.",
                "GitHub で署名を検証します。ノートは送信しません。アプリ本体のみを更新します。AI 拡張は別途更新してください。",
                "通过 GitHub 检查签名版本，不发送笔记。仅更新应用程序，AI 扩展需另行更新。"),TextWrapping=TextWrapping.Wrap,LineHeight=21,Margin=new Thickness(0,15,0,10),Foreground=muted});
            updateStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,LineHeight=22,Foreground=accent};
            panel.Children.Add(new ScrollViewer{Content=updateStatus,MaxHeight=132,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var bar=new WrapPanel{Margin=new Thickness(0,14,0,0)};
            checkNow=ActionButton(U("지금 확인","Check now","今すぐ確認","立即检查"));
            installNow=ActionButton(U("설치 후 다시 시작","Install and restart","更新して再起動","安装并重启"),true);
            checkNow.Click+=delegate {CheckUpdates(false);};
            installNow.Click+=delegate {InstallNow();};
            bar.Children.Add(checkNow);bar.Children.Add(installNow);
            var close=ActionButton(L.T("닫기"));close.IsCancel=true;bar.Children.Add(close);panel.Children.Add(bar);
            RefreshUpdateDialog();
            bool go=dialog.ShowDialog()==true;
            updateWindow=null;
            if(go && Pending!=null)View.Close();
        }
    }
}

