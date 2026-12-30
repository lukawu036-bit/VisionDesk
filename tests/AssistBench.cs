// Offline component comparison. Camera.cs is excluded. The dashboard never
// becomes visible, the card is transparent and far outside the virtual desktop,
// and the real global wheel hook and foreground window resolver are never used.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VisionDesk
{
    internal sealed class Camera : IDisposable
    {
        public static string[] Devices() { return new string[0]; }
        public void Start(string device, Action<Bitmap> frame, Action<string> error)
        {
            throw new InvalidOperationException("Camera disabled in offline comparison.");
        }
        public void Dispose() { }
    }

    internal partial class Host
    {
        WheelRouter.Direction direction;
        int routes, turns, rendered, offers, reads;
        string scenario;
        double inferenceMs;

        static void Require(bool condition, string diagnostic)
        {
            if (!condition) throw new InvalidOperationException(diagnostic);
        }

        void PrepareAssistant(string stage, string guideDir, Sample neutral)
        {
            Require(test && !Visible && neutral.Present && neutral.Smile > 0, "Expected test-only desktop and valid sample.");
            scenario = stage;
            bool guide = stage == "reading" || stage == "gesture";
            foreach (var feature in Feature.All) cfg.Switches[feature.Key] = false;
            cfg.Switches[guide ? "guide" : stage] = true;
            cfg.Eco = cfg.GuideMotion = true;
            cfg.Left = neutral.Yaw;
            cfg.Right = neutral.Yaw + 25;
            cfg.LeftPitch = cfg.Pitch = neutral.Pitch;
            cfg.Size = neutral.Size;
            cfg.GuideId = "stardew";
            mode = guide ? "game" : "work";
            frontType = mode;
            secondary = 0;
            master = true;
            sensor = new Sensing(this, Accept, Fail);
            Apply();
            Require(sensor != null && sensor.Analyze && sensor.Detail && !bound && wheel == null && tray == null, "Invalid test isolation.");
            if (guide)
            {
                guides = new GuideCatalog(guideDir, null);
                Require(SelectedGuide() != null && SelectedGuide().Pages.Length > 1, "Guide data missing.");
                guideArea = new Rectangle(-29000, -29000, 2560, 1400);
                Require(!SystemInformation.VirtualScreen.IntersectsWith(guideArea), "Virtual test area must be offscreen.");
                card = new GuideWindow { TopMost = false, Enabled = false, Opacity = 0 };
                RenderCard();
            }
        }

        // Host(true) suppresses ShowCurrentPage. Exercise the actual guide
        // layout and drawing once per change, including a temporary raster.
        void RenderCard()
        {
            var book = SelectedGuide();
            int index = PageOf(book);
            var p = book.Pages[index];
            var uri = GuideLink.Check(p.Url);
            card.Present(guideArea, book.Name, p.Title, p.Text, uri == null ? "" : uri.Host,
                index, book.Pages.Length, motion.Bright, motion.Bright ? "低头下一页，抬头上一页" : "看向本屏提亮攻略卡");
            Require(card.Opacity == 0 && !SystemInformation.VirtualScreen.IntersectsWith(card.Bounds), "Card escaped test area.");
            using (var canvas = new Bitmap(card.Width, card.Height)) card.DrawToBitmap(canvas, card.ClientRectangle);
            rendered++;
        }

        void Deliver(Sample sample, int sequence)
        {
            // The measured model output is unchanged except for a synthetic
            // downward nod lasting three samples in each two-second cycle.
            if (scenario == "gesture" && sequence % 8 >= 4 && sequence % 8 <= 6)
                sample.Pitch -= 20;
            int oldPage = card == null ? -1 : PageOf(SelectedGuide());
            bool bright = motion.Bright;
            Accept(sensor, sample, null, false);
            Require(track.Valid(Now) && !bound && wheel == null && !Visible, "Unexpected sensor or input state.");
            if (scenario == "scroll")
            {
                long time = Now;
                // Synthetic allow-listed applications and rectangles only.
                // Neither query windows nor issue a wheel event.
                if (direction.Update(track.Target(cfg, time), time) &&
                    WheelRouter.Compatible("WINWORD.exe") && WheelRouter.Compatible("msedge.exe") &&
                    WheelRouter.Eligible(0, 0, 120 << 16, new Rectangle(0,0,2560,1440), new Point(800,500))) routes++;
            }
            if (card != null)
            {
                bool changed = oldPage != PageOf(SelectedGuide());
                if (changed) turns++;
                if (changed || bright != motion.Bright) RenderCard();
            }
        }

        static void Until(Stopwatch clock, double ms)
        {
            double remaining = ms - clock.Elapsed.TotalMilliseconds;
            if (remaining > 0) Thread.Sleep((int)Math.Ceiling(remaining));
        }

        void Feed(Face face, Bitmap frame, int seconds)
        {
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 15 * seconds; ++i)
            {
                // Reuse the same RGB24 frame. Sample 0,4,8,12 out of each 15.
                // Shift each second by part of a Windows accounting tick.
                Until(watch, 1000.0*i/15 + ((i/15*7) % 16));
                offers++;
                if (i % 15 % 4 != 0) continue;
                long start = Stopwatch.GetTimestamp();
                Sample s = face.Read(frame, true);
                inferenceMs += 1000.0 * (Stopwatch.GetTimestamp() - start) / Stopwatch.Frequency;
                Require(s.Present && s.Smile > 0, "Dense model was not exercised.");
                int n = reads++;
                Invoke((Action)delegate { Deliver(s, n); });
            }
            Until(watch, seconds*1000.0);
        }

        internal async void CompareAssistants(string[] args, ApplicationContext loop)
        {
            try
            {
                int seconds = Int32.Parse(args[3], CultureInfo.InvariantCulture);
                using (var frame = new Bitmap(640, 360, PixelFormat.Format24bppRgb))
                using (var face = new Face())
                {
                    using (var image = new Bitmap(args[0]))
                    using (var g = Graphics.FromImage(frame))
                    {
                        float scale = Math.Min(640f / image.Width, 360f / image.Height);
                        float w = image.Width * scale, h = image.Height * scale;
                        g.DrawImage(image, (640-w)/2, (360-h)/2, w, h);
                    }
                    PrepareAssistant(args[2], args[1], face.Read(frame, true));
                    await Task.Run(delegate { Feed(face, frame, 2); });
                    routes = turns = rendered = offers = reads = 0;
                    inferenceMs = 0;
                    var cpu = self.TotalProcessorTime;
                    var clock = Stopwatch.StartNew();
                    await Task.Run(delegate { Feed(face, frame, seconds); });
                    clock.Stop();
                    double cost = (self.TotalProcessorTime - cpu).TotalMilliseconds;
                    double duration = clock.Elapsed.TotalSeconds;
                    self.Refresh();
                    Require(reads == seconds * 4 && offers == seconds * 15, "Wrong input cadence.");
                    Require(scenario != "scroll" || routes >= reads - 3, "Missing direction updates.");
                    Require(scenario != "reading" || (motion.Bright && turns == 0), "Unstable guide.");
                    Require(scenario != "gesture" || (turns >= seconds / 2 - 1 && rendered >= turns), "Missing page changes.");
                    Console.WriteLine("{0,-8} {1:F3}s | CPU {2:F3}% ({3:F2} ms) | WS {4:F2} MiB | private {5:F2} MiB | offered {6}, inferred {7}, {8:F2} ms/read | routed candidates {9}, turns {10}, paints {11}",
                        scenario, duration, cost / (10 * duration * Environment.ProcessorCount), cost,
                        self.WorkingSet64 / 1048576.0, self.PrivateMemorySize64 / 1048576.0,
                        offers, reads, inferenceMs/reads, routes, turns, rendered);
                }
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
            finally
            {
                SetMaster(false);
                if (closing != null) closing.Wait(1200);
                CloseGuide();
                loop.ExitThread();
            }
        }
    }

    internal static class AssistBench
    {
        [STAThread] static void Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using (var host = new Host(true))
            using (var loop = new ApplicationContext())
            {
                var hwnd = host.Handle;
                host.BeginInvoke((Action)delegate { host.CompareAssistants(args, loop); });
                Application.Run(loop);
                GC.KeepAlive(hwnd);
            }
        }
    }
}
