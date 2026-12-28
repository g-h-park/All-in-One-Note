using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using M=System.Windows.Media;
using FilePath=System.IO.Path;

namespace AllInOneNote {
    // Only data is stored. Fonts are selected from installed families, never loaded from a URI.
    public sealed class Look {
        public string Language=L.SystemLanguage;
        public string Accent="#95E33F", Page="", Nav="", Text="";
        public int Mode=2, Size=16, Measure=770, Art=0;
        public double Leading=1.75;
        public string Face="";
        public bool Dense=false;
        public static readonly string[] Pages={"#FFFFFF","#FCF8EF","#191A20"};
        public static readonly string[] Rails={"#F5F6FA","#F3EDE1","#131419"};
        public static readonly string[] Inks={"#191C24","#332B21","#F0F1F6"};
        public static readonly string[] Colors={"#2456FF","#7744FF","#EE337A","#FF5629","#F5AF16","#95E33F","#02B68B","#149CED"};
        public const string Ui="Segoe UI Variable Text, Segoe UI, Noto Sans KR, Malgun Gothic";
        public Look Copy(){return (Look)MemberwiseClone();}
        public string Background(){return Page==""?Pages[Mode]:Page;}
        public string Sidebar(){return Nav==""?Rails[Mode]:Nav;}
        public string Ink(){return Text==""?Inks[Mode]:Text;}
        public FontFamily Family(){return new FontFamily(Face==""?Ui:Face+", "+Ui);}
        public static bool Valid(string c){return c!=null && Regex.IsMatch(c,@"\A#[a-fA-F0-9]{6}\z");}
        public static bool SafeFont(string name) {
            return !String.IsNullOrWhiteSpace(name) && name.Length<90 && Regex.IsMatch(name,@"\A[\p{L}\p{M}\p{N} _().+-]+\z");
        }
        public static Look Read(Vault v) {
            try {
                string f=v.LookFile;
                if(!File.Exists(f) || new FileInfo(f).Length>8192)return new Look();
                var a=new JavaScriptSerializer().Deserialize<Look>(Vault.Read(f));
                if(a==null || !Valid(a.Accent) || a.Mode<0 || a.Mode>2 || a.Art<0 || a.Art>2 ||
                    a.Size<13 || a.Size>23 || !(a.Leading>=1.3 && a.Leading<=2.2) || a.Measure<520 || a.Measure>1060 ||
                    new[]{a.Nav,a.Page,a.Text}.Any(x=>x!="" && !Valid(x)))return new Look();
                if(Array.IndexOf(L.Codes,a.Language)<0)a.Language=L.SystemLanguage;
                if(!SafeFont(a.Face)) a.Face="";
                return a;
            } catch {return new Look();}
        }
        public void Save(Vault v) {v.WriteLook(new JavaScriptSerializer().Serialize(this));}
    }

    public sealed class Palette {
        public static Palette Current=new Palette(new Look(),false);
        public readonly Look Options;
        public readonly SolidColorBrush Paper,Rail,Ink,Body,Dim,Line,Soft,Accent,ActionInk,Link,Highlight,Panel,Hover,Thumb,Tint;
        public static Color Parse(string s){return (Color)ColorConverter.ConvertFromString(s);}
        public static string Hex(Color c){return String.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
        public static SolidColorBrush Brush(Color c){var brush=new SolidColorBrush(c);brush.Freeze();return brush;}
        static double Linear(double a) {a/=255;return a<=.04045?a/12.92:Math.Pow((a+.055)/1.055,2.4);}
        static double Luma(Color c){return Linear(c.R)*.2126+Linear(c.G)*.7152+Linear(c.B)*.0722;}
        public static double Ratio(Color a,Color b){double x=Luma(a)+.05,y=Luma(b)+.05;return Math.Max(x,y)/Math.Min(x,y);}
        static Color Best(Color bg){return Ratio(bg,Colors.Black)>Ratio(bg,Colors.White)?Colors.Black:Colors.White;}
        public static Color Blend(Color a,Color b,double t) {
            return Color.FromRgb((byte)Math.Round(a.R*(1-t)+b.R*t),(byte)Math.Round(a.G*(1-t)+b.G*t),(byte)Math.Round(a.B*(1-t)+b.B*t));
        }
        public static Color Readable(Color text,Color bg,double target) {
            Color end=Best(bg);
            for(int i=0;i<=100;i++){
                Color c=Blend(text,end,i/100.0);if(Ratio(c,bg)>=target)return c;
            }
            return end;
        }
        public Palette(Look look,bool side) {
            Options=look;
            Color a=Parse(look.Accent),paper=Parse(look.Background()),rail=Parse(look.Sidebar()),bg=side?rail:paper;
            Color text=Readable(Parse(look.Ink()),bg,6.5);
            bool dark=Best(bg)==Colors.White;
            Color wash=Blend(bg,text,dark?.09:.044);
            Color selected=Blend(bg,Readable(a,bg,3),dark?.21:.115);
            Paper=Brush(paper); Rail=Brush(rail); Ink=Brush(text);
            Body=look.Text==""?Brush(Readable(Blend(bg,text,.85),bg,6.2)):Ink;
            Dim=Brush(Readable(Blend(bg,text,.60),bg,4.65));
            Line=Brush(Blend(bg,text,dark?.14:.112));Soft=Brush(wash);
            Accent=Brush(a);ActionInk=Brush(Best(a));Link=Brush(Readable(Readable(a,bg,4.65),selected,4.55));
            Highlight=Brush(selected); Panel=Brush(Blend(bg,Colors.White,dark?.08:.85));
            Hover=Brush(Blend(bg,text,dark?.115:.075)); Thumb=Brush(Blend(bg,text,.26)); Tint=Brush(Blend(bg,Link.Color,dark?.12:.066));
        }
        public void Install(FrameworkElement element) {
            var dict=element.Resources;
            dict["Paper"]=Paper;dict["Rail"]=Rail;dict["Ink"]=Ink;dict["Body"]=Body;dict["Dim"]=Dim;dict["Line"]=Line;
            dict["Soft"]=Soft;dict["Accent"]=Accent;dict["ActionInk"]=ActionInk;dict["Link"]=Link;dict["Highlight"]=Highlight;
            dict["Panel"]=Panel;dict["Hover"]=Hover;dict["Thumb"]=Thumb;dict["Tint"]=Tint;
            TextElement.SetForeground(element,Ink);
        }
        public static Color Hsv(double hue,double saturation,double brightness) {
            var h=(hue%360)/60; double s=saturation/100,value=brightness/100;
            double chroma=value*s,x=chroma*(1-Math.Abs(h%2-1)),m=value-chroma;
            double[] channels={chroma,x,0,0,x,chroma};
            int k=(int)h;
            Func<int,byte> channel=i=>(byte)Math.Round(255*(channels[(k+i)%6]+m));
            return Color.FromRgb(channel(0),channel(4),channel(2));
        }
        public static void Components(Color c,out double h,out double s,out double v) {
            double r=c.R,g=c.G,b=c.B,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),d=max-min;
            v=max/255*100;s=max==0?0:d/max*100;
            h=(d==0?0:max==r?(g-b)/d:max==g?2+(b-r)/d:4+(r-g)/d)*60;
            if(h<0)h+=360;
        }
    }

    public static class HeaderArt {
        // Vector line work drawn in the selected accent at native monitor resolution.
        public static DrawingImage Draw(Palette palette,int style) {
            var g=new DrawingGroup();Color accent=Palette.Readable(palette.Accent.Color,palette.Paper.Color,2.05);
            var brush=Palette.Brush(accent);
            Func<double,SolidColorBrush> shade=t=>Palette.Brush(Palette.Blend(palette.Paper.Color,accent,t));
            using(var dc=g.Open()) {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,260,118));
                if(style==0) {
                    for(int x=7;x<=252;x+=12) for(int y=10;y<105;y+=12)
                        if((x+y*2)%7!=1)dc.DrawEllipse(shade(.19),null,new Point(x,y),.82,.82);
                    dc.DrawEllipse(brush,null,new Point(173,39),31,31);
                    for(int j=0;j<23;j++){
                        var fig=new StreamGeometry();
                        using(var stream=fig.Open()){
                            double t=j/22.0;
                            for(int x=0;x<=260;x+=2) {
                                double u=x/260.0,fade=Math.Pow(Math.Sin(u*Math.PI),.7);
                                double hill=35*Math.Exp(-Math.Pow((u-.30-t*.20)*6.1,2))+
                                    23*Math.Exp(-Math.Pow((u-.72+t*.04)*8.1,2))+
                                    8*Math.Sin(u*10-1+t*3);
                                double y=82+(27*t-hill*(1-t*.9))*fade;
                                if(x==0)stream.BeginFigure(new Point(x,y),true,false);else stream.LineTo(new Point(x,y),true,false);
                            }
                            stream.LineTo(new Point(260,119),false,false);stream.LineTo(new Point(0,119),false,false);
                        }
                        fig.Freeze();dc.DrawGeometry(palette.Paper,new Pen(shade(.82-j*.014),1.1),fig);
                    }
                } else {
                    for(int i=0;i<14;i++) {
                        dc.PushTransform(new RotateTransform(-34+3.4*i,139,59));
                        dc.DrawEllipse(null,new Pen(shade(.36+.038*i),1.2),new Point(139,59),86,15);
                        dc.Pop();
                    }
                    dc.DrawEllipse(brush,null,new Point(139,59),20,20);
                    dc.DrawEllipse(brush,null,new Point(79,92),6,6);
                    dc.DrawEllipse(brush,null,new Point(210,37),4,4);
                }
            }
            g.Freeze();var image=new DrawingImage(g);image.Freeze();return image;
        }
    }

    public sealed partial class Desk {
        Look look,saved;
        Palette rail;
        bool configuring,sync,folded;
        readonly List<Button> modes=new List<Button>(),colors=new List<Button>();
        readonly DispatcherTimer paintDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
        Slider SliderFor(string name){return Find<Slider>(name);}
        void StartDesign() {
            look=Look.Read(v);
            WindowChrome.SetWindowChrome(View,new WindowChrome{CaptionHeight=47,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
            foreach(string name in new[]{"WindowActions","TopActions","Focus","Folder","Design"})
                WindowChrome.SetIsHitTestVisibleInChrome(Find<FrameworkElement>(name),true);
            Wire("Minimize",()=>View.WindowState=WindowState.Minimized);
            Wire("Maximize",()=>View.WindowState=View.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            Wire("Close",()=>View.Close());
            View.StateChanged+=delegate {
                Find<Grid>("Shell").Margin=View.WindowState==WindowState.Maximized?new Thickness(7):new Thickness();
                Find<System.Windows.Shapes.Path>("MaxGlyph").Data=Geometry.Parse(View.WindowState==WindowState.Maximized?"M0 3H8V11H0Z M3 3V0H11V8H8":"M0 0H10V10H0Z");
            };
            Wire("Focus",ToggleFocus);
            Wire("Appearance",BeginLook);Wire("CancelLook",()=>EndLook(false));Wire("Revert",()=>EndLook(false));
            Wire("ApplyLook",()=>EndLook(true));
            Wire("ResetLook",delegate {look=new Look{Language=look.Language};SyncLook();Paint();});
            Wire("PaletteTab",()=>DesignTab(false));Wire("TypeTab",()=>DesignTab(true));
            Wire("Typeface",FontMenu);Wire("Language",LanguageMenu);
            Wire("CustomColor",()=>Choose("accent"));Wire("PageColor",()=>Choose("page"));
            Wire("NavColor",()=>Choose("nav"));Wire("TextColor",()=>Choose("text"));
            foreach(string id in new[]{"Wave","Orbit","Plain","Roomy","Dense"}) {
                string target=id;
                Wire(id,delegate {
                    if(target=="Dense" || target=="Roomy")look.Dense=target=="Dense";
                    else look.Art=target=="Wave"?0:target=="Orbit"?1:2;
                    Paint();
                });
            }
            MakeChoices();
            Find<TextBox>("Hex").TextChanged+=delegate {
                if(sync)return;
                string val="#"+Find<TextBox>("Hex").Text.Trim().TrimStart('#').ToUpperInvariant();
                bool valid=Look.Valid(val);Show("HexError",!valid);Btn("ApplyLook").IsEnabled=valid;
                if(valid) {look.Accent=val;SyncLook(false);Paint();}
            };
            foreach(string key in new[]{"Hue","Saturation","Brightness","Size","Leading","Measure"}) {
                string name=key;
                SliderFor(key).ValueChanged+=delegate {
                    if(sync || !configuring)return;
                    if(name=="Hue"||name=="Saturation"||name=="Brightness") {
                        look.Accent=Palette.Hex(Palette.Hsv(SliderFor("Hue").Value,SliderFor("Saturation").Value,SliderFor("Brightness").Value));
                        sync=true;Find<TextBox>("Hex").Text=look.Accent;sync=false;
                        Show("HexError",false);Btn("ApplyLook").IsEnabled=true;
                    } else {
                        look.Size=(int)SliderFor("Size").Value;look.Measure=(int)SliderFor("Measure").Value;
                        look.Leading=Math.Round(SliderFor("Leading").Value,2);
                    }
                    Paint();
                };
            }
            paintDelay.Tick+=delegate {paintDelay.Stop();RepaintNote();};
            View.Closed+=delegate {paintDelay.Stop();};
            View.SizeChanged+=delegate {FitArt();};
            Paint();
        }
        void FitArt() {
            var width=Find<Grid>("Head").ActualWidth;
            bool show=look.Art!=2 && width>=535 && Label("Title").Text.Length<=(width<680?17:31);
            Show("Art",show);
            Find<Image>("Art").Width=width<670?154:222;
            Find<Grid>("Head").Children[0].SetValue(FrameworkElement.MinHeightProperty,show?123.0:100.0);
        }
        void SetRail() {
            Show("Sidebar",!configuring && !folded);Show("Design",configuring);
            Find<Grid>("Shell").ColumnDefinitions[0].Width=new GridLength(configuring?312:folded?0:266);
            View.UpdateLayout();FitArt();
        }
        void ToggleFocus(){if(configuring)EndLook(false);else {folded=!folded;SetRail();}}
        void BeginLook() {
            if(configuring)return;
            saved=look.Copy();configuring=true;
            SetRail();SyncLook();DesignTab(false);Paint();
        }
        void EndLook(bool keep) {
            if(!configuring)return;
            if(keep) {if(!Btn("ApplyLook").IsEnabled)return;look.Save(v);}
            else look=saved;
            configuring=false;SetRail();Paint();paintDelay.Stop();RepaintNote();
            if(keep)Toast(L.T("디자인을 저장했습니다."));
        }
        void RepaintNote() {
            if(!editing && project!=null)Render(false,true);
            if(project!=null)RefreshList();
        }
        void Picked(Button b,bool on) {
            b.Background=on?rail.Panel:Brushes.Transparent;
            b.Foreground=on?rail.Link:rail.Dim;
            b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        }
        void DesignTab(bool type) {
            Show("ColorFields",!type);Show("TypeFields",type);
            Picked(Btn("PaletteTab"),!type);Picked(Btn("TypeTab"),type);
            Find<ScrollViewer>("Preferences").ScrollToTop();
        }
        void Paint() {
            ApplyLanguage();
            var p=Palette.Current=new Palette(look,false);rail=new Palette(look,true);
            UpdateLabels();
            p.Install(View);rail.Install(Find<Border>("Sidebar"));rail.Install(Find<Border>("Design"));
            var ff=look.Family();editor.FontFamily=ff;editor.FontSize=look.Size;TextBlock.SetLineHeight(editor,look.Size*look.Leading);
            Label("Title").FontFamily=ff;Label("Title").FontSize=Math.Max(28,Math.Min(37,look.Size+16));
            foreach(string id in new[]{"Head","Tray","Sheet","FormatRow"})
                Find<FrameworkElement>(id).MaxWidth=look.Measure+(id=="Sheet"?10:0);
            Find<Image>("Art").Source=look.Art==2?null:HeaderArt.Draw(p,look.Art);
            FitArt();StyleModes();
            Btn("Instructions").Background=note==null?rail.Highlight:Brushes.Transparent;
            if(project!=null){AccessLabel();paintDelay.Stop();paintDelay.Start();}
            if(!configuring)return;
            Picked(Btn("PaletteTab"),Find<StackPanel>("ColorFields").Visibility==Visibility.Visible);
            Picked(Btn("TypeTab"),Find<StackPanel>("TypeFields").Visibility==Visibility.Visible);
            for(int k=0;k<modes.Count;k++) {
                modes[k].BorderBrush=k==look.Mode?rail.Link:rail.Line;
                modes[k].Foreground=k==look.Mode?rail.Link:rail.Body;
            }
            for(int k=0;k<colors.Count;k++) {
                var ring=(Border)colors[k].Content;
                ring.BorderBrush=String.Equals(Look.Colors[k],look.Accent,StringComparison.OrdinalIgnoreCase)?rail.Ink:Brushes.Transparent;
            }
            Label("PageCode").Text=look.Background();Label("NavCode").Text=look.Sidebar();Label("TextCode").Text=Palette.Hex(p.Ink.Color);
            Label("TypefaceName").Text=look.Face==""?L.T("기본 산세리프"):look.Face;Label("TypefaceName").FontFamily=ff;
            Label("SizeVal").Text=look.Size+" px";Label("MeasureVal").Text=look.Measure+" px";
            Label("LeadingVal").Text=look.Leading.ToString("0.00");
            foreach(string n in new[]{"Hue","Saturation","Brightness"})Label(n+"Val").Text=Math.Round(SliderFor(n).Value)+(n=="Hue"?"°":"%");
            double h=SliderFor("Hue").Value,s=SliderFor("Saturation").Value;
            var rainbow=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            for(int k=0;k<=6;k++)rainbow.GradientStops.Add(new GradientStop(Palette.Hsv(k*60,92,100),k/6.0));
            SliderFor("Hue").Background=rainbow;
            SliderFor("Saturation").Background=new LinearGradientBrush(M.Colors.LightGray,Palette.Hsv(h,100,100),0);
            SliderFor("Brightness").Background=new LinearGradientBrush(M.Colors.Black,Palette.Hsv(h,s,100),0);
            Picked(Btn("Orbit"),look.Art==1);Picked(Btn("Wave"),look.Art==0);Picked(Btn("Plain"),look.Art==2);
            Picked(Btn("Roomy"),!look.Dense);Picked(Btn("Dense"),look.Dense);
        }
        void SyncLook(bool updateHex=true) {
            sync=true;
            if(updateHex) {Find<TextBox>("Hex").Text=look.Accent;Show("HexError",false);Btn("ApplyLook").IsEnabled=true;}
            double h,s,b; Palette.Components(Palette.Parse(look.Accent),out h,out s,out b);
            SliderFor("Hue").Value=h;SliderFor("Saturation").Value=s;SliderFor("Brightness").Value=b;
            SliderFor("Size").Value=look.Size;SliderFor("Leading").Value=look.Leading;SliderFor("Measure").Value=look.Measure;
            sync=false;
        }
        void MakeChoices() {
            for(int k=0;k<3;k++) {
                int n=k;
                var text=new TextBlock{Text=new[]{L.T("라이트"),L.T("페이퍼"),L.T("다크")}[n],FontSize=12.5,HorizontalAlignment=HorizontalAlignment.Center};
                var sample=new Border{CornerRadius=new CornerRadius(5),Background=Markdown.Color(Look.Pages[n]),Height=37,Margin=new Thickness(0,0,0,5),Padding=new Thickness(6)};
                var pane=new DockPanel();
                pane.Children.Add(new Border{Width=14,Background=Markdown.Color(Look.Rails[n]),CornerRadius=new CornerRadius(3)});
                var lines=new StackPanel{Margin=new Thickness(6,2,0,0)};
                foreach(double w in new[]{.80,.40,.26})lines.Children.Add(new Border{Height=3,Margin=new Thickness(0,2,0,3),CornerRadius=new CornerRadius(1.5),Opacity=w,Background=Markdown.Color(Look.Inks[n])});
                pane.Children.Add(lines);sample.Child=pane;
                var box=new StackPanel();box.Children.Add(sample);box.Children.Add(text);
                var btn=new Button{Name="Base"+n,Content=box,Padding=new Thickness(5,6,5,7),BorderThickness=new Thickness(1.5),Margin=new Thickness(0,0,5,0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
                btn.Click+=delegate{look.Mode=n;look.Page=look.Nav=look.Text="";Paint();};
                modes.Add(btn);Find<System.Windows.Controls.Primitives.UniformGrid>("Modes").Children.Add(btn);View.RegisterName(btn.Name,btn);
            }
            for(int k=0;k<Look.Colors.Length;k++) {
                int n=k;
                var shape=new Border{CornerRadius=new CornerRadius(16),Width=32,Height=32,BorderThickness=new Thickness(1.6),Padding=new Thickness(3),
                    Child=new Ellipse{Fill=Markdown.Color(Look.Colors[k])}};
                var btn=new Button{Name="Swatch"+n,Padding=new Thickness(),Content=shape,ToolTip=Look.Colors[k]};
                btn.Click+=delegate {look.Accent=Look.Colors[n];SyncLook();Paint();};
                colors.Add(btn);Find<System.Windows.Controls.Primitives.UniformGrid>("Swatches").Children.Add(btn);View.RegisterName(btn.Name,btn);
            }
        }
        void Choose(string what) {
            string hex=what=="accent"?look.Accent:what=="page"?look.Background():what=="nav"?look.Sidebar():look.Ink();
            using(var chooser=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(hex)}) {
                if(chooser.ShowDialog(new WindowOwner(View))!=System.Windows.Forms.DialogResult.OK)return;
                var c=chooser.Color;hex=Palette.Hex(Color.FromRgb(c.R,c.G,c.B));
                if(what=="accent")look.Accent=hex;else if(what=="page")look.Page=hex;else if(what=="nav")look.Nav=hex;else look.Text=hex;
                SyncLook();Paint();
            }
        }
        sealed class WindowOwner : System.Windows.Forms.IWin32Window {
            public IntPtr Handle {get;private set;}
            public WindowOwner(Window w){Handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;}
        }
        void FontMenu() {
            var menu=new ContextMenu{PlacementTarget=Btn("Typeface"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,MaxHeight=360,MinWidth=250};
            Item(menu,L.T("기본 산세리프"),delegate {look.Face="";Paint();});
            foreach(string n in Fonts.SystemFontFamilies.Select(f=>f.Source).Where(Look.SafeFont).OrderBy(name=>Regex.IsMatch(name,"Noto Sans KR$|Noto Serif KR$|Malgun Gothic|Pretendard|Consolas|맑은 고딕|나눔고딕")?0:1).ThenBy(x=>x)){
                string face=n;
                Item(menu,face,delegate {look.Face=face;Paint();});
            }
            menu.IsOpen=true;
        }
    }
}
