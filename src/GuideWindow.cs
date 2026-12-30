using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VisionDesk
{
    // This window owns no shortcuts, camera, clock, browser or system display settings.
    internal sealed class GuideWindow : Form
    {
        public event Action<int> StepRequested;
        public event Action DismissRequested, LinkRequested;

        const int W = 804, Pad = 36, TextWidth = W - 2 * Pad;
        const int Previous = 1, Next = 2, Link = 3, Dismiss = 4, Up = 5, Down = 6;
        readonly RectangleF[] targets = new RectangleF[7];
        readonly List<string> rows = new List<string>();
        Rectangle area;
        string game, title, body, host, hint;
        bool bright;
        int index, count, height, fontSize, leading, capacity, first, hover, pressed, wheel;
        float zoom = 1;

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);

        public GuideWindow()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Text = L.T("VisionDesk · 副屏攻略","VisionDesk · Game guides");
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle = (p.ExStyle & ~0x40000) | 0x08000000 | 0x80; // NOACTIVATE, TOOLWINDOW
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }

        public void Present(Rectangle workArea, string gameName, string title, string body,
            string linkHost, int index, int count, bool bright, string hint)
        {
            if (workArea.Width < 1 || workArea.Height < 1 || IsDisposed) return;
            gameName = gameName ?? "";
            title = title ?? "";
            body = body ?? "";
            hint = hint ?? "";
            linkHost = String.IsNullOrWhiteSpace(linkHost) ? "" : linkHost;
            count = Math.Max(1, count);
            index = Math.Min(count - 1, Math.Max(0, index));
            bool pageChanged = this.index != index || this.body != body || game != gameName || this.title != title;
            bool arrange = pageChanged || area != workArea || this.count != count || host != linkHost;
            bool repaint = arrange || this.hint != hint || this.bright != bright;
            if (!repaint && Visible) return;
            area = workArea;
            game = gameName;
            this.title = title;
            this.body = body;
            host = linkHost;
            this.hint = hint;
            this.index = index;
            this.count = count;
            this.bright = bright;
            // A head gesture may turn a page between mouse-down and release.
            // Never treat a release over a different source as consent to open it.
            if (pageChanged)
            {
                first = 0;
                AccessibleName = String.IsNullOrEmpty(game) ? title : game + " · " + title;
            }
            if (repaint)
                AccessibleDescription = String.Format(L.T("第 {0} 页，共 {1} 页。{2} {3}","Page {0} of {1}. {2} {3}"),
                    index+1,count,body,hint);
            if (arrange) pressed = 0;
            if (arrange) ArrangeCard();
            if (!Visible)
            {
                Show();
                // Form.TopMost can activate a newly created handle on .NET Framework.
                // Raise only this card, expressly without activating it.
                SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); // NOSIZE | NOMOVE | NOACTIVATE
            }
            if (repaint) Invalidate();
        }

        static Font MakeFont(float size, bool bold)
        {
            return new Font(L.English ? "Segoe UI" : "Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        void Wrap(Graphics g, int size)
        {
            rows.Clear();
            using (var font = MakeFont(size, false))
            using (var format = new StringFormat(StringFormatFlags.LineLimit))
            {
                format.Trimming = StringTrimming.None;
                foreach (string line in body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                {
                    if (line.Length == 0) rows.Add("");
                    for (int start = 0; start < line.Length;)
                    {
                        int fit, lines;
                        var text = line.Substring(start, Math.Min(160, line.Length - start));
                        g.MeasureString(text, font, new SizeF(TextWidth, font.GetHeight(g) * 1.3f),
                            format, out fit, out lines);
                        fit = Math.Max(1, fit);
                        if (fit < text.Length && Char.IsHighSurrogate(text[fit-1])) fit++;
                        rows.Add(text.Substring(0, fit).TrimEnd());
                        start += fit;
                    }
                }
            }
        }

        void ArrangeCard()
        {
            // Scale for pixel density on large displays, then constrain both axes.
            zoom = Math.Min(1.85f, Math.Max(1, Math.Min(area.Width/1920f, area.Height/1080f)));
            zoom = Math.Min(zoom, Math.Min(area.Width*.94f/W, area.Height*.93f/530f));
            int maxHeight = Math.Min(840, (int)(area.Height*.93f/zoom));
            using (var scratch = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(scratch))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                fontSize = 25;
                leading = 41;
                Wrap(g, fontSize);
                if (rows.Count * leading > maxHeight - 300)
                {
                    fontSize = 22;
                    leading = 34;
                    Wrap(g, fontSize);
                }
            }
            capacity = Math.Max(1, (maxHeight - 300) / leading);
            height = 300 + Math.Max(88, Math.Min(capacity, rows.Count) * leading);
            first = Math.Min(first, Math.Max(0, rows.Count - capacity));
            int w = Math.Max(1, (int)Math.Round(W*zoom)), h = Math.Max(1, (int)Math.Round(height*zoom));
            var bounds = new Rectangle(area.Left + (area.Width-w)/2, area.Top + (area.Height-h)/2, w, h);
            if (Bounds != bounds)
            {
                Bounds = bounds;
                using (var outline = Round(0, 0, w, h, 18*zoom)) Region = new Region(outline);
            }
            targets[Dismiss] = new RectangleF(W-60, 18, 40, 40);
            targets[Previous] = new RectangleF(W-Pad-260, height-76, 124, 48);
            targets[Next] = new RectangleF(W-Pad-124, height-76, 124, 48);
            targets[Link] = host.Length == 0 ? RectangleF.Empty : new RectangleF(Pad, height-76, 138, 48);
            targets[Up] = rows.Count > capacity ? new RectangleF(504, height-129, 32, 30) : RectangleF.Empty;
            targets[Down] = rows.Count > capacity ? new RectangleF(543, height-129, 32, 30) : RectangleF.Empty;
        }

        int At(Point point)
        {
            for (int i = 1; i < targets.Length; i++)
                if (targets[i].Contains(point.X / zoom, point.Y / zoom) && Available(i)) return i;
            return 0;
        }

        bool Available(int id)
        {
            if (id == Previous || id == Next) return count > 1;
            if (id == Up) return first > 0;
            if (id == Down) return first + capacity < rows.Count;
            return true;
        }

        void Hover(int id)
        {
            if (hover == id) return;
            hover = id;
            Cursor = id == 0 ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) { Hover(At(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { Hover(0); pressed = 0; }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) pressed = At(e.Location);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int id = pressed;
            pressed = 0;
            if (e.Button != MouseButtons.Left || id == 0 || id != At(e.Location)) return;
            if (id == Next || id == Previous) Step(id == Next ? 1 : -1);
            else if (id == Link) { var open = LinkRequested; if (open != null) open(); }
            else if (id == Dismiss) { var close = DismissRequested; if (close != null) close(); }
            else
            {
                first = Math.Max(0, Math.Min(rows.Count-capacity, first + (id == Up ? -capacity : capacity)));
                Hover(At(e.Location));
                Invalidate();
            }
        }
        void Step(int delta)
        {
            var step = StepRequested;
            if (count > 1 && step != null) step(delta);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            wheel += e.Delta;
            if (Math.Abs(wheel) < 120) return;
            int step = wheel < 0 ? 1 : -1;
            wheel %= 120;
            Step(step);
        }

        static Color C(int hex) { return Color.FromArgb(unchecked((int)0xff000000) | hex); }
        Color Tone(int lit, int dim) { return C(bright ? lit : dim); }
        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = Math.Min(2*r, Math.Min(w,h));
            p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        static void Box(Graphics g, RectangleF r, float radius, Color color)
        {
            using (var path = Round(r.X, r.Y, r.Width, r.Height, radius))
            using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
        }
        static void Label(Graphics g, string text, float x, float y, float w, int size, Color color,
            bool bold = false, StringAlignment align = StringAlignment.Near)
        {
            using (var font = MakeFont(size, bold))
            using (var brush = new SolidBrush(color))
            using (var fmt = new StringFormat(StringFormatFlags.NoWrap))
            {
                fmt.Alignment = align;
                fmt.LineAlignment = StringAlignment.Center;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, brush, new RectangleF(x-1, y-size, w+2, 2*size), fmt);
            }
        }
        static void Polygon(Graphics g, Color color, params int[] xy)
        {
            var points = new Point[xy.Length/2];
            for (int i = 0; i < points.Length; ++i) points[i] = new Point(xy[2*i], xy[2*i+1]);
            using (var brush = new SolidBrush(color)) g.FillPolygon(brush, points);
        }
        void Header(Graphics g)
        {
            Color baseTint = Tone(0x0b4342, 0x102c2c);
            using (var sky = new LinearGradientBrush(new Point(380, 0), new Point(770, 0),
                baseTint, Tone(0x64a48e,0x264940)))
            {
                sky.WrapMode = WrapMode.TileFlipX;
                g.FillRectangle(sky, 380, -1, W-379, 129);
            }
            using (var cover = new SolidBrush(baseTint)) g.FillRectangle(cover, 0, -1, 381, 129);
            using (var sun = new SolidBrush(Tone(0xffe6a9,0x968c65)))
            using (var halo = new Pen(Color.FromArgb(70, sun.Color), 1.2f))
            {
                g.FillEllipse(sun, 633, 34, 49, 49);
                g.DrawEllipse(halo, 625, 26, 65, 65);
                g.DrawEllipse(halo, 615, 16, 85, 85);
            }
            Polygon(g,Tone(0x82bba2,0x355649), 456,128,540,86,569,89,610,60,624,67,644,69,687,91,738,74,806,93,806,128);
            Polygon(g,Tone(0x448575,0x27423c), 440,128,529,77,556,84,605,97,630,88,657,93,714,55,758,74,806,51,806,128);
            Polygon(g,Tone(0x23645d,0x1d3835), 431,128,503,83,570,105,629,116,686,94,711,96,745,86,806,67,806,128);
            Polygon(g,baseTint, 377,128,436,78,485,87,543,107,608,121,665,128,762,94,806,90,806,128);
            for (int i = 0; i < 22; i++)
            {
                int x = 731 + i*4, y = 106 - i, h = 12 + (i*13)%19;
                Polygon(g,baseTint,x-5,y+2,x,y-h,x+5,y+2);
            }
            var mint = Tone(0xa3efd4,0x77a295);
            Polygon(g,mint, Pad,31,Pad+15,31,Pad+15,51,Pad+8,46,Pad,51);
            Label(g, String.IsNullOrEmpty(game) ? L.T("副屏攻略","Game guides") : game + L.T("   /   副屏攻略","   /   Game guides"), Pad+27,41,490,17,mint,true);
            if (title.Length <= (L.English ? 26 : 20))
                Label(g,title,Pad-2,88,556,title.Length > 16 ? 27 : 32,Tone(0xf4fff9,0xaac5bb),true);
            else
            {
                // Wrap long titles within the left side of the header.
                using (var font = MakeFont(24,true))
                using (var text = new SolidBrush(Tone(0xf4fff9,0xaac5bb)))
                using (var format = new StringFormat(StringFormatFlags.LineLimit))
                {
                    format.LineAlignment = StringAlignment.Center;
                    g.DrawString(title,font,text,new RectangleF(Pad-2,54,493,71),format);
                }
            }
            Box(g,targets[Dismiss],20,Color.FromArgb(hover == Dismiss ? 165 : 85, 8,36,35));
            using (var p = new Pen(Tone(0xecfff4,0x8ea99e),2))
            {
                g.DrawLine(p,W-46,32,W-34,44);
                g.DrawLine(p,W-46,44,W-34,32);
            }
            using (var track = new SolidBrush(Tone(0xc4dfd5,0x223b37)))
            using (var fill = new SolidBrush(Tone(0x27b988,0x477f70)))
            {
                g.FillRectangle(track,0,128,W,4);
                g.FillRectangle(fill,0,128,W*((index+1f)/count),4);
            }
        }

        void Button(Graphics g, int id, string label)
        {
            var r = targets[id];
            if (r.IsEmpty) return;
            bool enabled = Available(id), over = hover == id && enabled, strong = id == Next && enabled;
            Color bg = strong ? (over ? Tone(0x055a50,0x386358) : Tone(0x087968,0x2e584e))
                : (over ? Tone(0xcdebe1,0x234640) : Tone(0xe2f0eb,0x1c3431));
            Color fg = !enabled ? Tone(0x819b96,0x536965) :
                strong ? Tone(0xffffff,0xb6d6cb) : Tone(0x116457,0x86ad9e);
            Box(g, r, 10, bg);
            float x = r.X + r.Width/2, y = r.Y + r.Height/2;
            using (var p = new Pen(fg, 2) { LineJoin=LineJoin.Round, StartCap=LineCap.Round, EndCap=LineCap.Round })
            {
                if (id == Up || id == Down)
                {
                    int d = id == Up ? -1 : 1;
                    g.DrawLines(p, new[]{new PointF(x-5,y-d*2),new PointF(x,y+d*3),new PointF(x+5,y-d*2)});
                    return;
                }
                bool left = id == Previous;
                Label(g,label,r.X+(left?11:-11),y,r.Width,17,fg,true,StringAlignment.Center);
                if (id == Link)
                {
                    x += 44;
                    g.DrawLine(p,x-5,y+5,x+5,y-5);
                    g.DrawLines(p,new[]{new PointF(x-5,y-5),new PointF(x+5,y-5),new PointF(x+5,y+5)});
                }
                else
                {
                    int d = left ? -1 : 1;
                    x += d*(L.English ? (left ? 40 : 26) : 34);
                    g.DrawLines(p,new[]{new PointF(x-2*d,y-6),new PointF(x+4*d,y),new PointF(x-2*d,y+6)});
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (height == 0) return;
            var g = e.Graphics;
            var old = g.Save();
            g.Clear(Tone(0xf7fbf9,0x102421));
            g.ScaleTransform(zoom,zoom);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Header(g);
            Color ink = Tone(0x183c38,0x97afa6), muted = Tone(0x5a736d,0x748e85);
            for (int j = 0; j < capacity && first+j < rows.Count; j++)
                Label(g,rows[first+j],Pad,157 + leading*.5f + j*leading,TextWidth,fontSize,ink);
            Label(g,hint,Pad,height-114,rows.Count > capacity ? 450 : 603,16,muted);
            Label(g,String.Format("{0:00}  /  {1:00}",index+1,count),W-Pad-148,height-114,148,18,
                Tone(0x127064,0x77a99a),true,StringAlignment.Far);
            Button(g,Up,""); Button(g,Down,"");
            using (var line = new Pen(Tone(0xdce8e3,0x243b36)))
                g.DrawLine(line,Pad,height-93,W-Pad,height-93);
            if (host.Length != 0)
            {
                Button(g,Link,L.T("打开资料","Open link"));
                Label(g,host,Pad+155,height-52,285,15,muted);
            }
            Button(g,Previous,L.T("上一页","Previous"));
            Button(g,Next,L.T("下一页","Next"));
            g.Restore(old);
        }
    }
}
