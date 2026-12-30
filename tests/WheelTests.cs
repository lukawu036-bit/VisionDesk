using System;
using System.Drawing;
using System.Windows.Forms;

namespace VisionDesk
{
    internal static class WheelTests
    {
        static void Check(bool condition, string label)
        {
            if (!condition) throw new Exception(label);
        }

        // Test message packing on our own invisible message-only HWND. No
        // desktop hook is installed and no user application receives input.
        sealed class Sink : NativeWindow
        {
            int count;
            protected override void WndProc(ref Message m)
            {
                if (m.Msg != 0x020A) { base.WndProc(ref m); return; }
                Check((m.WParam.ToInt32() >> 16) == -35, "precision delta");
                Check(unchecked((short)m.LParam.ToInt32()) == -1280, "signed x");
                Check((m.LParam.ToInt32() >> 16) == -720, "signed y");
                count++;
            }
            public void Exercise()
            {
                CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
                try
                {
                    Check(Handle != IntPtr.Zero, "message-only window");
                    Point center = new Point(-1280, -720);
                    Check(!WheelRouter.PostWheel(IntPtr.Zero, -35 << 16, center), "missing target");
                    Check(!WheelRouter.PostWheel(Handle, 0, center), "empty wheel");
                    Check(WheelRouter.PostWheel(Handle, -35 << 16, center), "post");
                    Application.DoEvents();
                    Check(count == 1, "single delivery");
                }
                finally { DestroyHandle(); }
            }
        }

        [STAThread] static void Main()
        {
            var d = new WheelRouter.Direction();
            Check(!d.Update(0, 0) && !d.Update(0, 299) && d.Update(0, 300), "warmup");
            Check(!d.Update(1, 350) && d.Update(1, 700), "turn");
            Check(!d.Update(-1, 705) && !d.Update(1, 710), "invalid direction");
            Check(!d.Update(1, 1411) && d.Update(1, 1750), "stale stream");
            var area = new Rectangle(0, 0, 2560, 1440);
            var p = new Point(100, 100);
            int delta = -120 << 16;
            Check(WheelRouter.Eligible(700, 0, delta, area, p), "normal wheel");
            Check(!WheelRouter.Eligible(701, 0, delta, area, p), "late wheel");
            Check(!WheelRouter.Eligible(-1, 0, delta, area, p), "clock error");
            Check(!WheelRouter.Eligible(5, 1, delta, area, p) && !WheelRouter.Eligible(5, 2, delta, area, p), "injected");
            Check(!WheelRouter.Eligible(5, 0, 0, area, p) && !WheelRouter.Eligible(5, 0, delta | 1, area, p), "bad packet");
            Check(!WheelRouter.Eligible(5, 0, delta, area, new Point(-1, 50)), "same monitor");
            foreach (string app in new[] { "msedge", "Chrome", "firefox", "AcroRd32", "WINWORD", "SumatraPDF" })
                Check(WheelRouter.Compatible(app + ".exe"), app);
            foreach (string app in new[] { "mstsc", "msrdc", "AnyDesk", "TeamViewer", "Stardew Valley", "cs2", "VisionDesk", "unknown" })
                Check(!WheelRouter.Compatible(app + ".exe"), app);
            Check(!WheelRouter.Compatible(@"C:\SteamApps\common\Example\chrome.exe"), "embedded game");
            using (var inactive = new WheelRouter())
            {
                inactive.Aim(1);
                inactive.Dispose();
                Check(!inactive.Active, "inactive");
            }
            new Sink().Exercise();
            Console.WriteLine("PASS: direction, expiry, app filters, injected input, signed coordinates, hidden HWND.");
        }
    }
}
