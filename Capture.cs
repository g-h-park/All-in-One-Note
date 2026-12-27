using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;

namespace AllInOneNote {
    // One frozen frame: only the rectangle confirmed by mouse-up is written.
    internal sealed class Snip : Form {
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        readonly Bitmap screen;
        Rectangle selection;
        Point anchor;
        bool dragging;
        public Snip(Rectangle area,Bitmap frame) {
            screen=frame;
            FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None; Bounds=area; TopMost=true; ShowInTaskbar=false;
            DoubleBuffered=true; Cursor=Cursors.Cross;
            KeyDown+=(s,e)=>{ if(e.KeyCode==Keys.Escape) Close(); };
            MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Left){Close();return;}
                dragging=true;anchor=e.Location;Capture=true;Invalidate();
            };
            MouseMove+=(s,e)=>{ if(dragging) {selection=Selected(anchor,e.Location,ClientRectangle);Invalidate();} };
            MouseUp+=(s,e)=>{
                if(!dragging)return;
                Capture=false; selection=Selected(anchor,e.Location,ClientRectangle);
                if(selection.Width>=3 && selection.Height>=3) DialogResult=DialogResult.OK;
                Close();
            };
            Shown+=delegate {Activate();};
        }
        public static Rectangle Selected(Point a,Point b,Rectangle bounds) {
            return Rectangle.Intersect(Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y)),bounds);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.DrawImageUnscaled(screen,0,0);
            using(var shade=new SolidBrush(Color.FromArgb(106,12,14,24)))g.FillRectangle(shade,ClientRectangle);
            if(!selection.IsEmpty) {
                g.DrawImage(screen,selection,selection,GraphicsUnit.Pixel);
                var accent=Palette.Current.Accent.Color;
                var edge=Palette.Current.ActionInk.Color;
                using(var outline=new Pen(Color.FromArgb(edge.R,edge.G,edge.B),4))g.DrawRectangle(outline,selection);
                using(var pen=new Pen(Color.FromArgb(accent.R,accent.G,accent.B),2))g.DrawRectangle(pen,selection);
            }
            if(!dragging) {
                var cur=PointToClient(Cursor.Position);
                var box=new Rectangle(Math.Max(0,Math.Min(cur.X+12,Width-285)),Math.Max(0,Math.Min(cur.Y+16,Height-48)),274,37);
                using(var brush=new SolidBrush(Color.FromArgb(25,28,36)))g.FillRectangle(brush,box);
                using(var font=new Font("Malgun Gothic",10)) TextRenderer.DrawText(g,L.T("드래그하여 캡처    ·    Esc 취소"),font,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
        }
        public static MemoryStream Grab() {
            var area=SystemInformation.VirtualScreen;
            using(var frozen=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb)) {
                using(var g=Graphics.FromImage(frozen))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                using(var popup=new Snip(area,frozen)) {
                    if(popup.ShowDialog()!=DialogResult.OK) return null;
                    var result=new MemoryStream();
                    using(var crop=frozen.Clone(popup.selection,PixelFormat.Format32bppRgb)) crop.Save(result,ImageFormat.Png);
                    result.Position=0;return result;
                }
            }
        }
    }
}
