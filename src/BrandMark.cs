using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace VisionDesk {
    // The same paths supply the Windows icon resource and the sidebar.
    internal static class BrandMark {
        static Color RGB(int hex) { return Color.FromArgb(unchecked((int)0xff000000)|hex); }

        static GraphicsPath Tile(float x, float y, float size) {
            var p = new GraphicsPath();
            float r = size * .31f, a = size * .075f;
            float right = x + size, bottom = y + size;
            p.AddLine(x+r,y,right-r,y);
            p.AddBezier(right-r,y,right-a,y,right,y+a,right,y+r);
            p.AddLine(right,y+r,right,bottom-r);
            p.AddBezier(right,bottom-r,right,bottom-a,right-a,bottom,right-r,bottom);
            p.AddLine(right-r,bottom,x+r,bottom);
            p.AddBezier(x+r,bottom,x+a,bottom,x,bottom-a,x,bottom-r);
            p.AddLine(x,bottom-r,x,y+r);
            p.AddBezier(x,y+r,x,y+a,x+a,y,x+r,y);
            p.CloseFigure();
            return p;
        }

        static void Shine(Graphics g, float x, float y, float r, int color) {
            float a = r * .18f;
            using (var star = new GraphicsPath())
            using (var b = new SolidBrush(RGB(color))) {
                star.AddBezier(x,y-r,x+a,y-a,x+a,y-a,x+r,y);
                star.AddBezier(x+r,y,x+a,y+a,x+a,y+a,x,y+r);
                star.AddBezier(x,y+r,x-a,y+a,x-a,y+a,x-r,y);
                star.AddBezier(x-r,y,x-a,y-a,x-a,y-a,x,y-r);
                g.FillPath(b,star);
            }
        }

        static void Paint(Graphics g, int pixels) {
            bool small = pixels <= 24;
            using (var baseTile = Tile(3,4,250))
            using (var top = Tile(3,2,250))
            using (var glaze = new LinearGradientBrush(new Point(10,-12),new Point(162,307),Color.White,Color.Black)) {
                using (var b = new SolidBrush(RGB(0x041B30))) g.FillPath(b,baseTile);
                glaze.InterpolationColors = new ColorBlend {
                    Colors = new[]{RGB(0x32D5AF),RGB(0x088577),RGB(0x044252),RGB(0x042340),RGB(0x06162E)},
                    Positions = new[]{0f,.29f,.56f,.82f,1f}
                };
                g.FillPath(glaze,top);
                if (!small) {
                    using (var edge = new LinearGradientBrush(new Point(45,-12),new Point(102,285),
                        Color.FromArgb(155,202,255,245),Color.FromArgb(22,120,205,251)))
                    using (var pen = new Pen(edge,2)) g.DrawPath(pen,top);
                }
            }
            // The sun sits just behind the two overlapping ribbons of water.
            if (!small) {
                using (var disc = new GraphicsPath()) {
                    disc.AddEllipse(70,75,116,116);
                    using (var halo = new PathGradientBrush(disc)) {
                        halo.CenterColor=Color.FromArgb(136,255,191,65);
                        halo.SurroundColors=new[]{Color.FromArgb(0,255,191,65)};
                        g.FillPath(halo,disc);
                    }
                }
            }
            using (var sun = new LinearGradientBrush(new Point(117,95),new Point(140,165),
                RGB(0xFFFFC5),RGB(0xFFA032))) {
                float radius = small ? 32 : 30;
                g.FillEllipse(sun,128-radius,132-radius,radius*2,radius*2);
            }
            using (var lid = new GraphicsPath())
            using (var sky = new LinearGradientBrush(new Point(42,78),new Point(234,140),
                RGB(0xFFFFFF),RGB(0x6DFADB))) {
                lid.AddBezier(26,128,83,36,173,36,230,128);
                lid.AddBezier(230,128,235,136,228,142,217,151);
                lid.AddBezier(217,151,165,66,98,55,47,151);
                lid.AddLine(47,151,26,128);
                lid.CloseFigure();
                g.FillPath(sky,lid);
            }
            using (var wave = new GraphicsPath())
            using (var jade = new LinearGradientBrush(new Point(16,124),new Point(184,210),
                RGB(0x4EEAC9),RGB(0x028B9D))) {
                jade.InterpolationColors=new ColorBlend {
                    Colors=new[]{RGB(0x0AB296),RGB(0x9AFFD8),RGB(0x2CDCC5),RGB(0x04828E),RGB(0x04828E)},
                    Positions=new[]{0f,.24f,.5f,.78f,1f}
                };
                wave.AddBezier(26,128,22,134,26,139,34,148);
                wave.AddBezier(34,148,78,205,149,206,208,153);
                wave.AddBezier(208,153,150,183,107,110,44,146);
                wave.AddBezier(44,146,39,139,35,125,35,115);
                wave.CloseFigure();
                g.FillPath(jade,wave);
            }
            using (var water = new GraphicsPath())
            using (var aqua = new LinearGradientBrush(new Point(47,198),new Point(228,110),
                RGB(0x006FC6),RGB(0x5BFFDA))) {
                aqua.InterpolationColors=new ColorBlend{
                    Colors=new[]{RGB(0x04569D),RGB(0x0DA8DD),RGB(0x16DFE7),RGB(0x64FFDA)},
                    Positions=new[]{0f,.44f,.75f,1f}
                };
                water.AddBezier(51,166,109,217,192,201,230,139);
                water.AddBezier(230,139,235,132,231,128,227,123);
                water.AddBezier(227,123,198,99,162,147,129,161);
                water.AddBezier(129,161,101,175,80,179,51,166);
                g.FillPath(aqua,water);
            }
            if (!small) Shine(g,194,55,14,0xFFFBDB);
        }

        public static Bitmap Render(int pixelSize) {
            int n = pixelSize * 4;
            using (var master = new Bitmap(n,n,PixelFormat.Format32bppPArgb)) {
                using (var g = Graphics.FromImage(master)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.ScaleTransform(n/256f,n/256f);
                    Paint(g,pixelSize);
                }
                var image = new Bitmap(pixelSize,pixelSize,PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(image)) {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(master,new Rectangle(0,0,pixelSize,pixelSize),0,0,n,n,GraphicsUnit.Pixel);
                }
                return image;
            }
        }
    }
}
