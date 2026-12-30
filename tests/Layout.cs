using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
namespace VisionDesk {
    // Keep icon encoding in the build harness. The application only needs the
    // embedded resource, and never has to implement an ICO reader or writer.
    static class IconBuilder {
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

        // A classic icon stores an uncompressed 32-bit XOR image followed by a
        // 1-bit AND mask. Both run bottom to top and use DWORD-aligned rows.
        static byte[] Dib(Bitmap image) {
            int side = image.Width, stride = ((side + 31) / 32) * 4;
            var mask = new byte[stride * side];
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream)) {
                w.Write(40);                 // BITMAPINFOHEADER
                w.Write(side);
                w.Write(2 * side);           // includes the AND mask
                w.Write((ushort)1);
                w.Write((ushort)32);
                w.Write(0);                  // BI_RGB
                w.Write(4 * side * side);
                w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int row = 0; row < side; row++) {
                    for (int x = 0; x < side; x++) {
                        Color c = image.GetPixel(x, side - 1 - row);
                        // Little-endian ARGB gives straight BGRA bytes on disk.
                        w.Write(c.A == 0 ? 0 : c.ToArgb());
                        if (c.A == 0) mask[row * stride + x / 8] |= (byte)(0x80 >> (x % 8));
                    }
                }
                w.Write(mask);
                return stream.ToArray();
            }
        }

        static byte[] Render(int side) {
            using (var image = BrandMark.Render(side)) {
                if (image.Width != side || image.Height != side)
                    throw new InvalidDataException("Unexpected rendered icon dimensions at " + side);
                if (side <= 48) return Dib(image);
                using (var stream = new MemoryStream()) {
                    image.Save(stream, ImageFormat.Png);
                    return stream.ToArray();
                }
            }
        }

        internal static void Write(string directory) {
            string path = Path.Combine(directory, "VisionDesk.ico");
            var images = Sizes.Select(Render).ToArray();
            using (var w = new BinaryWriter(File.Create(path))) {
                w.Write((ushort)0);
                w.Write((ushort)1);
                w.Write((ushort)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++) {
                    byte dimension = (byte)(Sizes[i] == 256 ? 0 : Sizes[i]);
                    w.Write(dimension); w.Write(dimension);
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((ushort)1); w.Write((ushort)32);
                    w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var data in images) w.Write(data);
            }
            File.WriteAllBytes(Path.Combine(directory, "VisionDesk.png"), images[images.Length - 1]);
            Verify(path);
        }

        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr LoadImage(IntPtr module, string path, uint type, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

        static void Verify(string path) {
            using (var icon = new Icon(path, 32, 32)) {
                if (icon.Size != new Size(32, 32)) throw new InvalidDataException(".NET icon selection failed.");
            }
            // Read the finished file via Windows as well. LoadImage returns an
            // owned HICON; Icon.FromHandle wraps it without taking ownership.
            foreach (int side in Sizes) {
                var handle = LoadImage(IntPtr.Zero, Path.GetFullPath(path), 1, side, side, 0x10);
                if (handle == IntPtr.Zero)
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Loading icon at " + side);
                try {
                    using (var icon = Icon.FromHandle(handle)) {
                        if (icon.Size != new Size(side, side))
                            throw new InvalidDataException("Unexpected Windows icon size at " + side);
                    }
                } finally { DestroyIcon(handle); }
            }
            Console.WriteLine("PASS: .NET and Windows icon loading, 6 masked BGRA and 4 PNG sizes.");
        }
    }

    internal partial class Host {
        internal void VerifyUI(string dir) {
            if(!test || master || sensor!=null)throw new Exception("startup");
            Usage();
            IconBuilder.Write(dir);
            foreach(int i in new[]{0,1,2,3,4,5,6,7,8}){
                page=i==8?5:i%6;
                var size=i==6 || i==8?new Size(905,600):i==7?new Size(1510,980):new Size(1060,704);
                using(var bmp=new Bitmap(size.Width,size.Height)){
                    using(var canvas=Graphics.FromImage(bmp))Draw(canvas,size);
                    bmp.Save(Path.Combine(dir,"Page"+i+".png"));
                    if(page==0){
                        foreach(var f in Feature.All){
                            var card=hits.Last(z=>z.Caption==f.Name);
                            if(card.Area.Bottom>high-32 || card.Area.Height*scale<40 ||
                               hits.Any(z=>z!=card && z.Area.IntersectsWith(card.Area)))
                                throw new Exception("Dashboard feature bounds: "+f.Key);
                        }
                        var swipe=hits.Single(z=>z.Caption==Feature.All.Single(f=>f.Key=="douyin").Name);
                        var trial=hits.Single(z=>z.Caption==L.T("试手势","Try it"));
                        Func<RectangleF,int> atCenter=area=>Under(new Point((int)((area.Left+area.Width/2)*scale),
                            (int)((area.Top+area.Height/2)*scale)));
                        if(swipe.Extra.IsEmpty || swipe.Extra.IntersectsWith(trial.Area) || swipe.Extra.Right>wide ||
                           atCenter(swipe.Area)!=hits.IndexOf(swipe) || atCenter(swipe.Extra)!=hits.IndexOf(swipe) ||
                           atCenter(trial.Area)!=hits.IndexOf(trial))
                            throw new Exception("Gesture practice must be separate from the toggle.");
                    }
                    if(i==0){
                        foreach(var f in Feature.All){
                            var item=hits.Last(z=>z.Caption==f.Name);
                            bool old=cfg.On(f.Key);item.Click();
                            if(cfg.On(f.Key)==old || master || sensor!=null)throw new Exception("Toggle "+f.Key);
                            item.Click();
                        }
                        var powerHit=hits.Single(z=>z.Caption==L.T("总开关","Master"));
                        powerHit.Click();if(!master)throw new Exception("on");
                        CheckUsage(89L*1048576,false);
                        if(tier!=0)throw new Exception("below warning threshold");
                        CheckUsage(90L*1048576,false);
                        if(tier!=1 || !notice.Contains("90%"))throw new Exception("warning threshold");
                        CheckUsage(100L*1048576,false);
                        if(tier!=2 || !notice.Contains(L.T("暂停新增","Saving paused")))throw new Exception("full threshold");
                        CheckUsage(0,false);
                        if(tier!=0)throw new Exception("quota reset");
                        cfg.Switches["warn"]=false;
                        notice="";
                        CheckUsage(95L*1048576,true);
                        if(tier!=2 || notice!="")throw new Exception("disabled notification");
                        cfg.Switches["warn"]=true;tier=0;
                        powerHit.Click();if(master||sensor!=null||bound)throw new Exception("off");
                        noticeUntil=0;
                    }
                    foreach(var item in hits) if(item.Area.Right*scale>size.Width+.1 || item.Area.Bottom*scale>size.Height+.1)throw new Exception(item.Caption);
                }
            }
            Console.WriteLine("UI: 9 renders, {0} independently toggled features, 5 capacity checks, master off/on/off (no camera).",Feature.All.Length);
            TestAssistants(dir);
        }
    }
    class Layout {
        [STAThread]static void Main(string[] args){
            Application.EnableVisualStyles();
            try{if(L.English!=(args[1]=="en-US"))throw new Exception("Package language mismatch");using(var h=new Host(true))h.VerifyUI(args[0]);}
            catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);Environment.ExitCode=1;}
        }
    }
}
