using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;

namespace AllInOneNote {
    public static class Markdown {
        public static Brush Color(string hex) {
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze(); return b;
        }
        static Palette theme {get{return Palette.Current;}}
        static double size {get{return theme.Options.Size;}}
        static double leading {get{return Math.Round(size*theme.Options.Leading,1);}}
        static readonly FontFamily mono=new FontFamily("Cascadia Mono, Consolas, Malgun Gothic");
        static readonly Regex SpanRx=new Regex(@"(`[^`\n]+`|\*\*[^*\n]+\*\*|!?\[[^\]\n]{0,400}\]\([^) \n]{1,2000}\))");
        static readonly Regex ImageRx=new Regex(@"^!\[([^\]]*)\]\(assets/([^/\\)]+)\)$");
        static readonly Regex SepRx=new Regex(@"^\s*\|?(\s*:?-+:?\s*\|)+\s*:?-*:?\s*$");
        static readonly Regex Header=new Regex(@"^(#{1,6})\s+(.+)$");
        static readonly Regex Meta=new Regex(@"^\d{4}\.\d\d\.\d\d  \d\d:\d\d  ·  (AI|스크랩|Clip|クリップ|摘录)");
        static void Open(string target,bool file) {
            try {
                if(file) Process.Start("explorer.exe","/select,\""+target+"\"");
                else Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
            } catch(Exception ex) {MessageBox.Show(ex.Message,"All in One Note");}
        }
        static void Inline(Paragraph para,string s,Vault v,string project) {
            foreach(string token in SpanRx.Split(s)) {
                if(token=="") continue;
                if(token.Length>=3 && token[0]=='`' && token.EndsWith("`")) {
                    para.Inlines.Add(new Run(token.Substring(1,token.Length-2)){FontFamily=mono,Foreground=theme.Link,FontWeight=FontWeights.SemiBold,FontSize=size*.92});
                } else if(token.Length>4 && token.StartsWith("**") && token.EndsWith("**")) {
                    para.Inlines.Add(new Bold(new Run(token.Substring(2,token.Length-4))));
                } else if((token.StartsWith("[")||token.StartsWith("![")) && token.Contains("](") && token.EndsWith(")")) {
                    int pos=token.IndexOf("](",StringComparison.Ordinal);
                    string url=token.Substring(pos+2,token.Length-pos-3), label=token.Substring(token.IndexOf('[')+1,pos-token.IndexOf('[')-1);
                    Uri uri;
                    string path=null;
                    if(url.StartsWith("assets/",StringComparison.Ordinal) && project!=null) {
                        try { path=v.Asset(project,url.Substring(7)); } catch {}
                    }
                    bool local=path!=null && File.Exists(path);
                    if(local || (Uri.TryCreate(url,UriKind.Absolute,out uri) && (uri.Scheme=="https"||uri.Scheme=="http") && !url.Contains("\""))) {
                        var link=new Hyperlink(new Run(local?L.T("첨부  ·  ")+label:label)){Foreground=theme.Link,ToolTip=local?L.T("폴더에서 보기"):url};
                        link.Click+=delegate {Open(local?path:url,local);};
                        para.Inlines.Add(link);
                    } else para.Inlines.Add(new Run(token));
                } else para.Inlines.Add(new Run(token));
            }
        }
        static Paragraph Para() {
            return new Paragraph {Margin=new Thickness(0,0,0,10),LineHeight=leading};
        }
        static void Code(FlowDocument doc,string title,string code) {
            var p=Para(); p.Background=theme.Soft; p.Padding=new Thickness(15,10,15,12); p.FontFamily=mono; p.FontSize=size*.92; p.LineHeight=leading*.94;
            if(title!="") p.Inlines.Add(new Run(title+"\n"){FontWeight=FontWeights.Bold,Foreground=theme.Link,FontSize=12});
            p.Inlines.Add(new Run(code)); doc.Blocks.Add(p);
        }
        static bool Picture(FlowDocument doc,Vault v,string project,Match m) {
            if(project==null || !Vault.Picture(m.Groups[2].Value)) return false;
            try {
                string path=v.Asset(project,m.Groups[2].Value);
                if(new FileInfo(path).Length>32*1024*1024) return false;
                var img=new BitmapImage();
                using(var stream=File.OpenRead(path)) {
                    img.BeginInit(); img.CacheOption=BitmapCacheOption.OnLoad; img.StreamSource=stream;
                    var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    int original=frame.PixelWidth,height=frame.PixelHeight;
                    if(original<1 || height<1 || (long)original*height>60000000) return false;
                    stream.Position=0;
                    if(original>1440)img.DecodePixelWidth=1440;
                    img.EndInit(); img.Freeze();
                }
                var pic=new Image {Source=img,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,MaxHeight=550,HorizontalAlignment=HorizontalAlignment.Left,
                                   Cursor=System.Windows.Input.Cursors.Hand,ToolTip=L.T("폴더에서 원본 보기")};
                pic.MouseLeftButtonUp+=delegate {Open(path,true);};
                doc.Blocks.Add(new BlockUIContainer(pic){Margin=new Thickness(0,4,0,8)});
                return true;
            } catch {return false;}
        }
        static void Row(TableRowGroup rows,string lineText,bool heading,Vault v,string project) {
            var tr=new TableRow {Background=heading?theme.Soft:theme.Paper,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal};
            foreach(string cell in lineText.Trim().Trim('|').Split('|').Take(24)) {
                var para=Para(); para.Margin=new Thickness(); para.LineHeight=leading*.89;
                Inline(para,cell.Trim(),v,project);
                tr.Cells.Add(new TableCell(para){BorderThickness=new Thickness(0,0,0,1),BorderBrush=theme.Line,Padding=new Thickness(15,8,15,8)});
            }
            rows.Rows.Add(tr);
        }
        public static FlowDocument Render(Vault v,string project,string body) {
            var doc=new FlowDocument {PagePadding=new Thickness(0,15,8,32),FontFamily=theme.Options.Family(),
                FontSize=size,Foreground=theme.Body,TextAlignment=TextAlignment.Left};
            if (String.IsNullOrWhiteSpace(body)) body=L.T("아직 기록이 없습니다. 편집을 누르거나 아래에서 첫 스크랩을 추가하세요.");
            if(body.Length>320000) body=Vault.Slice(body,0,320000)+L.T("\n\n**긴 노트의 앞부분만 표시합니다. 편집 모드에서 전체 내용을 확인하세요.**");
            string[] lines=body.Replace("\r","").Split('\n');
            for(int i=0;i<lines.Length;i++) {
                string s=lines[i], t=s.Trim();
                if(t=="" || t.StartsWith("<!-- all-in-one-note:")) continue;
                if(t.StartsWith("```") || t.StartsWith("~~~") || t=="$$") {
                    string tag=t=="$$"?t:t.Substring(0,3);
                    int start=i+1;
                    while(++i<lines.Length && !lines[i].Trim().StartsWith(tag)) {}
                    string data=String.Join("\n",lines,start,i-start);
                    string lang=tag=="$$"?"LaTeX":t.Substring(3);
                    byte[] chart=lang=="chart"?Charts.Draw(data,true):null;
                    if(chart!=null) {
                        var pic=new Image{Source=Charts.Bitmap(chart),Stretch=Stretch.Uniform,MaxWidth=900,ToolTip=data};
                        doc.Blocks.Add(new BlockUIContainer(pic){Margin=new Thickness(0,6,0,14)});
                    } else Code(doc,lang,data);
                    continue;
                }
                if(t.Contains("|") && i+1<lines.Length && SepRx.IsMatch(lines[i+1])) {
                    var table=new Table {CellSpacing=0,Margin=new Thickness(0,3,0,15),FontSize=size*.93};
                    var rows=new TableRowGroup(); table.RowGroups.Add(rows);
                    Row(rows,t,true,v,project); i++;
                    while(i+1<lines.Length && lines[i+1].Contains("|")) Row(rows,lines[++i],false,v,project);
                    doc.Blocks.Add(table);continue;
                }
                var p=Para();
                Match h=Header.Match(t),img=ImageRx.Match(t);
                if(img.Success && Picture(doc,v,project,img)) continue;
                if(h.Success) {
                    int level=h.Groups[1].Length;
                    p.FontWeight=FontWeights.Bold; p.Foreground=theme.Ink;p.FontSize=level==1?size*1.56:level==2?size*1.3:size*1.13;
                    p.LineHeight=p.FontSize+9;p.Margin=new Thickness(0,doc.Blocks.Count==0?2:16,0,11);
                    s=h.Groups[2].Value;
                } else if(t=="---" || t=="***") {
                    p.BorderBrush=theme.Line;p.BorderThickness=new Thickness(0,1,0,0);p.LineHeight=1;p.FontSize=1;
                    p.Margin=new Thickness(0,15,0,8);s="";
                } else if(Meta.IsMatch(t)) {
                    p.FontSize=12.5;p.Foreground=theme.Dim;p.FontWeight=FontWeights.SemiBold;
                } else if(t.StartsWith(">")) {
                    p.BorderBrush=theme.Accent;p.BorderThickness=new Thickness(3,0,0,0);
                    p.Padding=new Thickness(16,10,14,10);p.Background=theme.Tint;p.FontSize=size*.94;s=t.Substring(1).TrimStart();
                } else if(t.StartsWith("- ") || t.StartsWith("* ")) {
                    p.Margin=new Thickness(18,0,0,6);p.TextIndent=-17;
                    s=t.Substring(2);
                    if(s.StartsWith("[ ] ")) s="☐  "+s.Substring(4);
                    else if(s.StartsWith("[x] ",StringComparison.OrdinalIgnoreCase)) s="☑  "+s.Substring(4);
                    else s="•   "+s;
                }
                Inline(p,s,v,project);doc.Blocks.Add(p);
            }
            return doc;
        }
    }
}
