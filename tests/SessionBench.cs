// This asset is the public test photo described in FaceTests.cs.
// Camera.cs is deliberately absent from the compiler inputs.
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
        internal static string SamplePath;
        internal static int Frames, Active;
        readonly ManualResetEvent end = new ManualResetEvent(false);
        Thread worker;
        public static string[] Devices() { return new string[] { "Offline sample" }; }

        public void Start(string preferred, Action<Bitmap> receive, Action<string> error)
        {
            worker = new Thread(delegate()
            {
                Interlocked.Increment(ref Active);
                try
                {
                    using (var frame = new Bitmap(640, 360, PixelFormat.Format24bppRgb))
                    {
                        using (var photo = new Bitmap(SamplePath))
                        using (var g = Graphics.FromImage(frame))
                        {
                            float scale = Math.Min(640f / photo.Width, 360f / photo.Height);
                            float w = photo.Width * scale, h = photo.Height * scale;
                            g.Clear(Color.Black);
                            g.DrawImage(photo, (640f - w)/2, (360f - h)/2, w, h);
                        }
                        var clock = Stopwatch.StartNew();
                        int i = 0;
                        while (!end.WaitOne(0))
                        {
                            receive(frame);
                            Interlocked.Increment(ref Frames);
                            double remaining = ++i*1000.0/15 - clock.Elapsed.TotalMilliseconds;
                            if (remaining > 0 && end.WaitOne((int)Math.Ceiling(remaining))) break;
                        }
                    }
                }
                catch (Exception ex) { error(ex.Message); }
                finally { Interlocked.Decrement(ref Active); }
            }) { IsBackground = true };
            worker.Start();
        }
        public void Dispose()
        {
            end.Set();
            if (worker != null) worker.Join();
            end.Dispose();
        }
    }

    internal partial class Host
    {
        int accepted;
        protected override bool ShowWithoutActivation { get { return true; } }

        internal void PrepareBench()
        {
            if (!test) throw new InvalidOperationException("Only in-memory Host settings are permitted.");
            ShowInTaskbar = false;
            Opacity = 0;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-30000, -30000);
            Enabled = false;
            foreach (var feature in Feature.All) cfg.Switches[feature.Key] = false;
            cfg.Mode = "work";
            cfg.Eco = true;
            timer.Tick += Tick;
            timer.Interval = 3000;
            timer.Start();
            Shown += RunBench;
        }

        async Task Stage(string name, bool active, bool detail)
        {
            cfg.Switches["timer"] = active && !detail;
            cfg.Switches["posture"] = active && detail;
            SetMaster(active);
            // Host(true) intentionally suppresses automatic sensor creation.
            // Bridge just that step; keep the real Apply/Receive/Accept chain.
            if (active && sensor == null)
            {
                arrival = Now;
                sensor = new Sensing(this, delegate(Sensing src, Sample s, Bitmap b, bool manual)
                {
                    if (s.Present && (!src.Detail || s.Smile > 0)) accepted++;
                    Accept(src, s, b, manual);
                }, Fail);
                Apply();
                sensor.Start("Offline sample");
            }
            Apply();
            timer.Interval = active ? 850 : 3000;
            await Task.Delay(1700);
            if (master != active || (sensor != null) != active || bound || waiting ||
                (active && (!track.Present(Now) || !sensor.Analyze || sensor.Detail != detail)) ||
                (detail && !track.Valid(Now))) throw new InvalidOperationException("Invalid " + name + " state " + notice);
            var before = self.TotalProcessorTime;
            int seen = accepted, frames = Volatile.Read(ref Camera.Frames);
            var watch = Stopwatch.StartNew();
            await Task.Delay(8500);
            watch.Stop();
            var cpuMs = (self.TotalProcessorTime - before).TotalMilliseconds;
            self.Refresh();
            double elapsed = watch.Elapsed.TotalSeconds;
            Console.WriteLine("{0} {1:F3}s | CPU {2:F3}% ({3:F3}ms) | WS {4:F2} MiB | private {5:F2} MiB | {6} offered, {7} accepted",
                name, elapsed, cpuMs / (10 * elapsed * Environment.ProcessorCount), cpuMs,
                self.WorkingSet64 / 1048576.0, self.PrivateMemorySize64 / 1048576.0,
                Volatile.Read(ref Camera.Frames) - frames, accepted - seen);
            if (master != active || bound || waiting || (active && (accepted - seen < 10 || !track.Present(Now))) ||
                (!active && Camera.Frames != frames)) throw new Exception("Unexpected sample state " + notice);
        }

        async void RunBench(object sender, EventArgs args)
        {
            try
            {
                await Stage("master off", false, false);
                await Stage("presence", true, false);
                await Stage("posture", true, true);
                SetMaster(false);
                if (closing != null) await closing;
                await Task.Delay(400);
                if (master || sensor != null || Camera.Active != 0 || bound || waiting)
                    throw new Exception("Worker still active");
                Console.WriteLine("PASS master off, source stopped, window closing.");
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
            finally { Close(); }
        }
    }

    static class SessionBench
    {
        [STAThread] static void Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Camera.SamplePath = args[0];
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Console.WriteLine("Eco, 15 Hz simulated RGB24, 640x360, invisible dashboard, {0} logical CPUs.", Environment.ProcessorCount);
            using (var host = new Host(true))
            {
                host.PrepareBench();
                Application.Run(host);
            }
        }
    }
}
