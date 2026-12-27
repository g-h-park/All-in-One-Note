using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.IO;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using D=System.Drawing;
using System.Drawing.Imaging;

namespace AllInOneNote {
    public static class Charts {
        // One unit per plot. Data stays editable in the Markdown fence.
        static D.Color ToDrawing(System.Windows.Media.Color c){return D.Color.FromArgb(c.R,c.G,c.B);}
        public static byte[] Draw(string text,bool screen=false) {
            string[] lines=text.Replace("\r","").Trim().Split('\n');
            if(lines.Length<2 || lines.Length>25 || lines[0].Length>90)return null;
            var bars=new List<KeyValuePair<string,double>>();
            foreach(string row in lines.Skip(1)) {
                var a=row.Split('|');double value;
                if(a.Length!=2 || String.IsNullOrWhiteSpace(a[0]) || a[0].Length>60 ||
                    !Double.TryParse(a[1].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out value) ||
                    Double.IsNaN(value) || Double.IsInfinity(value) || Math.Abs(value)>1e100)return null;
                bars.Add(new KeyValuePair<string,double>(a[0].Trim(),value));
            }
            double low=Math.Min(0,bars.Min(t=>t.Value)), high=Math.Max(0,bars.Max(t=>t.Value));
            if(low==high)high=1;
            Func<double,float> xpos=x=>206+(float)((x-low)/(high-low)*515);
            float zero=xpos(0);
            int height=70+bars.Count*41;
            using(var canvas=new D.Bitmap(1800,height*2))
            using(var g=D.Graphics.FromImage(canvas))
            using(var title=new D.Font("Malgun Gothic",18,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
            using(var font=new D.Font("Malgun Gothic",15,D.FontStyle.Regular,D.GraphicsUnit.Pixel))
            using(var ink=new D.SolidBrush(screen?ToDrawing(Palette.Current.Ink.Color):D.Color.FromArgb(29,34,47)))
            using(var pos=new D.SolidBrush(screen?ToDrawing(Palette.Readable(Palette.Current.Accent.Color,Palette.Current.Soft.Color,3)):D.Color.FromArgb(34,81,238)))
            using(var neg=new D.SolidBrush(D.Color.FromArgb(174,83,41)))
            using(var border=new D.Pen(screen?ToDrawing(Palette.Current.Thumb.Color):D.Color.FromArgb(177,183,194),1))
            using(var fmt=new D.StringFormat{Trimming=D.StringTrimming.EllipsisCharacter,FormatFlags=D.StringFormatFlags.NoWrap,LineAlignment=D.StringAlignment.Center})
            using(var stream=new MemoryStream()) {
                g.ScaleTransform(2,2);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(screen?ToDrawing(Palette.Current.Soft.Color):D.Color.FromArgb(246,247,250));g.DrawString(lines[0],title,ink,new D.RectangleF(21,9,850,32),fmt);
                g.DrawLine(border,zero,49,zero,height-18);
                for(int i=0;i<bars.Count;i++) {
                    var b=bars[i];float y=53+i*41, x=xpos(b.Value);
                    g.DrawString(b.Key,font,ink,new D.RectangleF(22,y,169,28),fmt);
                    g.FillRectangle(b.Value<0?neg:pos,Math.Min(x,zero),y+5,Math.Abs(x-zero),18);
                    g.DrawString(b.Value.ToString("G10",CultureInfo.InvariantCulture),font,ink,new D.RectangleF(740,y,155,28),fmt);
                }
                canvas.Save(stream,ImageFormat.Png);return stream.ToArray();
            }
        }
        public static BitmapImage Bitmap(byte[] data) {
            var image=new BitmapImage();
            using(var s=new MemoryStream(data)) {
                image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=s;image.EndInit();image.Freeze();
            }
            return image;
        }
    }
    public sealed class Record {
        public static string Prefix {get{return L.T("이력 · ");}}
        public static bool IsEntry(string name) {
            return name.StartsWith(@"이력 · ",StringComparison.Ordinal) || name.StartsWith("CV · ",StringComparison.Ordinal);
        }
        public readonly string Project,Note;
        public Record(string p,string n){Project=p;Note=n;}
        public static IEnumerable<Record> All(Vault v) {
            foreach(var p in v.Projects()) foreach(var n in v.Notes(p))
                if(IsEntry(n))yield return new Record(p,n);
        }
        public static string Template(string kind,string period,string role,string work,string results,string source,string details) {
            return L.T("**구분**  ")+kind+L.T("\n\n**기간**  ")+period+L.T("\n\n**역할**  ")+role+
                L.T("\n\n### 기여 및 방법\n\n")+work+L.T("\n\n### 성과와 한계\n\n")+results+L.T("\n\n**출처**  ")+source+"\n\n"+details;
        }
        static string Escape(string value){return WebUtility.HtmlEncode(value);}
        static string Rich(string value) {
            return Regex.Replace(Escape(value),@"\*\*([^*\n]+)\*\*","<strong>$1</strong>");
        }
        static string Picture(byte[] bytes,string mime,string title) {
            return "<figure><img alt=\""+Escape(title)+"\" src=\"data:"+mime+";base64,"+Convert.ToBase64String(bytes)+"\"></figure>";
        }
        static void Entry(StringBuilder html,Vault v,Record entry) {
            string[] lines=Vault.Read(v.Note(entry.Project,entry.Note)).Split('\n');
            html.Append("<article><div class='project'>"+Escape(entry.Project)+"</div><h2>"+Escape(entry.Note.Substring(Prefix.Length))+"</h2>");
            bool table=false;
            for(int i=0;i<lines.Length;i++){
                string s=lines[i].Trim();
                bool cells=s.StartsWith("|") && s.EndsWith("|") && s.Length>1;
                if(table && !cells){html.Append("</table>");table=false;}
                if(s=="" || s=="---" || s.StartsWith("<!--"))continue;
                if(s.StartsWith("```")) {
                    int at=i+1;
                    while(++i<lines.Length && !lines[i].Trim().StartsWith("```")){}
                    string body=String.Join("\n",lines,at,i-at);
                    var png=s=="```chart"?Charts.Draw(body):null;
                    html.Append(png==null?"<pre>"+Escape(body)+"</pre>":Picture(png,"image/png",body));continue;
                }
                if(cells){
                    if(Regex.IsMatch(s,@"^[ |:\-]+$"))continue;
                    if(!table){table=true;html.Append("<table>");}
                    html.Append("<tr>");
                    foreach(string cell in s.Trim('|').Split('|'))html.Append("<td>"+Rich(cell.Trim())+"</td>");
                    html.Append("</tr>");continue;
                }
                Match m=Regex.Match(s,@"^!\[([^\]]*)\]\(assets/([^/\\)]+)\)$");
                if(m.Success){
                    string file=m.Groups[2].Value;
                    string ext=Path.GetExtension(file).ToLowerInvariant();
                    string mime=ext==".png"?"image/png":ext==".jpg"||ext==".jpeg"?"image/jpeg":ext==".gif"?"image/gif":null;
                    try {
                        string path=v.Asset(entry.Project,file);
                        if(mime!=null && new FileInfo(path).Length<=8*1024*1024) {
                            html.Append(Picture(File.ReadAllBytes(path),mime,m.Groups[1].Value));continue;
                        }
                    } catch(IOException) {} catch(ArgumentException) {}
                    html.Append(L.T("<p>[이미지 제외] ")+Escape(m.Groups[1].Value)+"</p>");continue;
                }
                if(s.StartsWith("#"))html.Append("<h3>"+Rich(s.TrimStart('#',' '))+"</h3>");
                else html.Append("<p>"+Rich(s)+"</p>");
            }
            if(table)html.Append("</table>");
            html.Append("</article>");
        }
        public static string Export(Vault v,IEnumerable<Record> selected,string name) {
            var html=new StringBuilder(@"<!doctype html><html lang='"+L.Code+@"'><meta charset='utf-8'>
<meta name='viewport' content='width=device-width,initial-scale=1'>
<meta http-equiv=""Content-Security-Policy"" content=""default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'"">
<title>Portfolio</title><style>
@page{size:A4;margin:17mm}body{margin:48px auto;padding:0 22px;max-width:820px;color:#191c24;font:15px/1.75 'Segoe UI','Malgun Gothic',sans-serif;overflow-wrap:anywhere}
header{border-bottom:3px solid #2456ff;padding:0 0 20px}h1{margin:0;font-size:32px;letter-spacing:-.6px}article{padding:26px 0;border-bottom:1px solid #d7dbe5}
.project,strong{color:#2047c6;font-weight:650}.project{font-size:13px}h2{margin:0 0 14px;font-size:24px}h3{font-size:16px;margin:17px 0 2px}h2,h3,.project{break-after:avoid}p{margin:4px 0}strong{margin-right:10px}
table{width:100%;border-collapse:collapse;margin:14px 0}td{border-bottom:1px solid #dee1e9;padding:7px}tr:first-child,pre{background:#f5f6fa}pre{padding:12px;white-space:pre-wrap}
img{max-width:100%;max-height:470px}figure{margin:16px 0;break-inside:avoid}tr{break-inside:avoid}
@media print{body{margin:0;padding:0;font-size:10.5pt}h1{font-size:23pt}h2{font-size:16pt}article{padding:16px 0}}
</style><body><header><h1>");
            html.Append(Escape(String.IsNullOrWhiteSpace(name)?"Portfolio":name)+"</h1></header>");
            foreach(Record entry in selected)Entry(html,v,entry);
            return html.Append("</body></html>").ToString();
        }
    }
    public sealed partial class Desk {
        void PortfolioDialog() {
            Save();
            var form=new StackPanel();var dlg=Dialog(L.T("포트폴리오 · CV"),580,form);
            form.Children.Add(new TextBlock{Text=L.T("내보낼 이력을 선택하세요. 다른 프로젝트의 이력도 함께 볼 수 있습니다."),Foreground=muted,TextWrapping=TextWrapping.Wrap});
            var title=new TextBox{Text="Portfolio",BorderThickness=new Thickness(1),BorderBrush=Palette.Current.Line,Margin=new Thickness(0,14,0,12),Padding=new Thickness(9,7,9,7),ToolTip=L.T("내보낼 문서 제목 또는 이름"),MaxLength=100};
            form.Children.Add(title);
            var list=new StackPanel();
            var rows=new List<CheckBox>();
            Record open=null;
            foreach(var entry in Record.All(v)) {
                var e=entry;
                var row=new DockPanel {Margin=new Thickness(0,3,0,3)};
                var show=ActionButton(L.T("열기"));show.Click+=delegate {open=e;dlg.DialogResult=true;};
                DockPanel.SetDock(show,Dock.Right);row.Children.Add(show);
                var cb=new CheckBox{Tag=e,Content=new TextBlock{Text=e.Project+"   /   "+e.Note.Substring(Record.Prefix.Length),TextWrapping=TextWrapping.Wrap,MaxWidth=382},VerticalAlignment=VerticalAlignment.Center};
                rows.Add(cb);row.Children.Add(cb);list.Children.Add(row);
            }
            if(rows.Count==0)list.Children.Add(new TextBlock{Text=L.T("첫 이력을 만들어 기간, 역할, 기여, 성과와 근거를 남겨 보세요."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,14,0,15)});
            form.Children.Add(new ScrollViewer{Content=list,MaxHeight=224,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var status=new TextBlock{Text=L.T("선택한 노트 본문과 그림이 HTML 한 파일에 포함됩니다. 공유 전 내용을 확인하세요."),TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=muted,Margin=new Thickness(0,18,0,15)};
            form.Children.Add(status);
            var buttons=new WrapPanel();
            var add=ActionButton(L.T("＋ 이력 만들기"));var copy=ActionButton(L.T("Markdown 복사"));var export=ActionButton(L.T("CV 내보내기"),true);
            bool newEntry=false;
            add.Click+=delegate {newEntry=true;dlg.DialogResult=true;};
            foreach(Button button in new[]{copy,export}) {
                bool saveFile=button==export;
                button.IsEnabled=rows.Count>0;
                button.Click+=delegate {
                    try {
                        var selection=rows.Where(c=>c.IsChecked==true).Select(c=>(Record)c.Tag).ToList();
                        if(selection.Count==0){status.Text=L.T("먼저 왼쪽 체크박스에서 이력을 하나 이상 선택하세요.");return;}
                        if(!saveFile) {
                            Clipboard.SetText("# "+title.Text+"\n\n"+String.Join("\n\n",selection.Select(r=>"## "+r.Project+" / "+r.Note.Substring(Record.Prefix.Length)+"\n\n"+Vault.Read(v.Note(r.Project,r.Note)))));
                            status.Text=L.T("선택한 이력을 복사했습니다. 이미지 파일은 HTML 내보내기에 포함됩니다.");return;
                        }
                        var dialog=new Microsoft.Win32.SaveFileDialog{Title=L.T("브라우저에서 열 수 있는 CV 저장"),FileName="Portfolio.html",Filter="HTML (*.html)|*.html",DefaultExt=".html"};
                        if(dialog.ShowDialog(dlg)!=true)return;
                        string html=Record.Export(v,selection,title.Text);
                        File.WriteAllText(dialog.FileName,html,Vault.Utf8);
                        status.Text=L.T("저장 완료 · 브라우저에서 열고 Ctrl+P로 PDF를 만들 수 있습니다.");
                    } catch(Exception ex){status.Text=ex.Message;}
                };
            }
            buttons.Children.Add(add);buttons.Children.Add(copy);buttons.Children.Add(export);form.Children.Add(buttons);
            if(dlg.ShowDialog()!=true)return;
            if(open!=null){search.Clear();Open(open.Project,open.Note,false);}
            else if(newEntry) {
                string titleText=Prompt(L.T("프로젝트 또는 논문 제목"),"");if(titleText==null)return;
                string n=Record.Prefix+titleText;
                v.CreateRecord(project,n,Record.Template(L.T("프로젝트 / 논문"),"","","","","",""),false);
                search.Clear();Open(project,n,true);
            }
        }
    }
}
