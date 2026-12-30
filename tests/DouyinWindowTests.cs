using System;
using System.Drawing;
using System.Windows.Forms;
using H = System.IntPtr;

namespace VisionDesk
{
    internal static class DouyinWindowTests
    {
        static int checks;
        static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
            checks++;
        }

        static void Identity()
        {
            foreach (string name in new[] { "douyin", "DouYin", "DOUYIN.exe" })
                Check(DouyinWindow.IsClient(name), "client basename");
            foreach (string name in new[] { null, "", "douyin ", "chrome", "msedge", "Douyin - Chrome",
                "DouyinLive", "douyin_guard", "douyin.com", "mydouyin", "douyin.exe.exe", "VisionDesk" })
                Check(!DouyinWindow.IsClient(name), "unrelated program or tab title");

            string valid = @"D:\Apps\DoUYIN.exe";
            var image = (valid + ".bak").ToCharArray();
            Check(DouyinWindow.ClientPath(image, valid.Length), "only read the returned name length");
            Check(!DouyinWindow.ClientPath(image, image.Length), "wrong extension");
            Check(!DouyinWindow.ClientPath(image, image.Length + 1), "bad path length");
            foreach (string path in new[] { @"C:\otherdouyin.exe", @"C:\douyin.exe\chrome.exe", @"C:\douyin.dll" })
                Check(!DouyinWindow.ClientPath(path.ToCharArray(), path.Length), "invalid process path");
        }

        static void Targets()
        {
            Point p;
            Check(DouyinWindow.VideoPoint(new Rectangle(-2000, -1000, 2000, 1000), out p) &&
                  p == new Point(-1100, -450), "left display, away from comments");
            Check(DouyinWindow.VideoPoint(new Rectangle(2560, 0, 400, 700), out p) &&
                  p == new Point(2740, 385), "narrow client");
            Check(!DouyinWindow.VideoPoint(new Rectangle(0, 0, 280, 200), out p), "small popup");
            Check(!DouyinWindow.VideoPoint(new Rectangle(Int32.MaxValue, 0, 512, 512), out p), "overflow x");
            Check(!DouyinWindow.VideoPoint(new Rectangle(0, -45000, 512, 512), out p), "overflow y");
            var a = new H(11);
            var b = new H(12);
            var hit = new DouyinWindow.Hit { Pid = 42, Window = b };
            Check(hit.Matches(a, a, a, 42), "client child");
            Check(!hit.Matches(a, b, a, 42), "foreground changed");
            Check(!hit.Matches(a, a, b, 42), "covering window");
            Check(!hit.Matches(a, a, a, 17), "different process");
            Check(!hit.Matches(H.Zero, H.Zero, H.Zero, 42), "missing foreground");
            hit.Window = H.Zero;
            Check(!hit.Matches(a, a, a, 42), "missing child");
        }

        // Only an invisible message-only window owned by this test ever receives
        // a packet. No keyboard or mouse hook, visible UI or Douyin is needed.
        sealed class Sink : NativeWindow
        {
            int count;
            bool correct = true;
            protected override void WndProc(ref Message m)
            {
                if (m.Msg != 0x020A) { base.WndProc(ref m); return; }
                int data = m.WParam.ToInt32();
                int coords = m.LParam.ToInt32();
                correct &= (data >> 16) == (count == 0 ? -120 : 120) && (data & 0xffff) == 0 &&
                           unchecked((short)coords) == -1100 && (coords >> 16) == -450;
                count++;
            }

            public void Exercise()
            {
                CreateHandle(new CreateParams { Parent = new H(-3) });
                try
                {
                    Check(!DouyinWindow.Ready(Handle) && !DouyinWindow.Turn(Handle, 1), "inactive target");
                    var point = new Point(-1100, -450);
                    foreach (int step in new[] { 0, 2, -2, Int32.MinValue, Int32.MaxValue })
                        Check(!WheelRouter.PostWheel(Handle, DouyinWindow.WheelData(step), point), "invalid direction");
                    foreach (int step in new[] { 1, -1 })
                        Check(WheelRouter.PostWheel(Handle, DouyinWindow.WheelData(step), point), "accepted direction");
                    Application.DoEvents();
                    Check(count == 2 && correct, "signed wheel data, coordinates and order");
                }
                finally { DestroyHandle(); }
            }
        }

        [STAThread] static void Main()
        {
            Identity();
            Targets();
            Check(!DouyinWindow.Ready(H.Zero) && !DouyinWindow.Turn(H.Zero, -1), "null target");
            new Sink().Exercise();
            Console.WriteLine("PASS: {0} Douyin client, foreground, targeting and wheel checks.", checks);
        }
    }
}
