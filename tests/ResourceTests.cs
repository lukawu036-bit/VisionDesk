// The Resource test target excludes Camera.cs. These stand-ins give Sensing
// a deterministic UI queue and never open a window or start a capture graph.
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace VisionDesk
{
    internal sealed class Camera : IDisposable
    {
        public void Start(string name, Action<Bitmap> receive, Action<string> error)
        {
            throw new InvalidOperationException("Camera access disabled in tests.");
        }
        public void Dispose() { }
    }

    internal sealed class Control
    {
        public Action Queued;
        public bool Closed;
        public void BeginInvoke(Action action)
        {
            if (Closed) throw new InvalidOperationException("No UI handle");
            if (Queued != null) throw new Exception("More than one frame queued");
            Queued = action;
        }
        public void Drain()
        {
            var action = Queued;
            Queued = null;
            if (action != null) action();
        }
    }

    internal static class ResourceTests
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PendingPhoto = typeof(Sensing).GetField("photo", Private);

        static void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception(reason);
        }

        static void CheckReleased(Bitmap copy)
        {
            try { copy.GetPixel(0, 0); }
            catch (ArgumentException) { return; } // GDI+ invalid image handle
            catch (ObjectDisposedException) { return; }
            throw new Exception("Queued bitmap was retained");
        }

        static void QueueTest(bool stopEarly, bool closed, bool analyze = false)
        {
            var ui = new Control { Closed = closed };
            int delivered = 0;
            using (var frame = new Bitmap(8, 8))
            {
                var sensor = new Sensing(ui, delegate(Sensing sender, Sample sample, Bitmap copy, bool manual)
                {
                    Check(manual && copy != null && copy != frame && copy.Width == 8, "Expected a live manual copy");
                    delivered++;
                }, (sender, message) => { throw new Exception(message); })
                { Analyze = analyze, Detail = analyze, Eco = true };
                var receive = (Action<Bitmap>)Delegate.CreateDelegate(typeof(Action<Bitmap>), sensor, "Receive");
                sensor.Request(true);
                receive(frame);
                var held = (Bitmap)PendingPhoto.GetValue(sensor);
                if (closed)
                    Check(held == null && ui.Queued == null, "Failed post retained the copy");
                else
                {
                    Check(held != null && held != frame && ui.Queued != null, "Missing pending copy");
                    sensor.Request(true);
                    receive(frame);
                    Check(held == PendingPhoto.GetValue(sensor), "Pending copy replaced");
                    if (!stopEarly)
                    {
                        ui.Drain();
                        CheckReleased(held);
                    }
                }
                sensor.Stop().Wait();
                Check(PendingPhoto.GetValue(sensor) == null, "Stop retained the copy");
                if (held != null) CheckReleased(held);
                ui.Drain();
                Check(delivered == (stopEarly || closed ? 0 : 1), "Unexpected delivery after stop");
                Check(frame.Width == 8, "Borrowed frame disposed");
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string name);

        static void MissingModel()
        {
            try { using (var bad = new Net("missing-resource-test.onnx", 128)) { } }
            catch (InvalidOperationException) { return; }
            throw new Exception("Missing model unexpectedly loaded");
        }

        static void HandLifecycle(string path, IntPtr initial)
        {
            var ui=new Control();
            Sample sample=null;
            var sensor=new Sensing(ui,delegate(Sensing sender, Sample result, Bitmap photo, bool manual)
            {
                Check(photo==null && !manual,"unexpected photo in gesture mode");
                sample=result;
            },(sender,message)=>{throw new Exception(message);});
            var receive=(Action<Bitmap>)Delegate.CreateDelegate(typeof(Action<Bitmap>), sensor,"Receive");
            using(var frame=new Bitmap(320,180))
            {
                sensor.HandSession=1;
                receive(frame);ui.Drain();
                Check(sample.HandSession==1 && sample.HandKind==0 && GetModuleHandle(path)!=IntPtr.Zero,
                    "idle palm detector");
                sensor.HandSession=0;
                receive(frame);ui.Drain();
                Check(sample.HandSession==0 && GetModuleHandle(path)==initial,"gesture model released on foreground loss");
                sensor.HandSession=2;
                receive(frame);
                sensor.Stop().Wait();
                ui.Drain();
                Check(sample.HandSession==0 && GetModuleHandle(path)==initial,"pending gesture discarded on shutdown");
                using(var pose=new Net("handpose_estimation_mediapipe_2023feb.onnx",224,true))
                {
                    var result=pose.Run();
                    Check(result[0].Length==63 && result[1].Length==1,"hand landmark model");
                }
                Check(GetModuleHandle(path)==initial,"hand pose model released");
            }
        }

        static void RuntimeTests()
        {
            string path = Path.Combine(Environment.SystemDirectory, "onnxruntime.dll");
            if (!File.Exists(path))
            {
                Console.WriteLine("SKIP runtime reload tests: no system onnxruntime.dll");
                return;
            }
            IntPtr initial = GetModuleHandle(path);
            for (int cycle = 0; cycle < 4; cycle++)
            {
                MissingModel();
                Check(GetModuleHandle(path) == initial, "Failed construction retained the runtime");
                using (var detector = new Net("face_detection_short_range.onnx", 128))
                {
                    Check(GetModuleHandle(path) != IntPtr.Zero, "System runtime was not loaded");
                    using (var mesh = new Net("face_mesh_Nx3x192x192.onnx", 192))
                    {
                        MissingModel();
                        Check(mesh.Run()[0].Length == 468 * 3, "Mesh output");
                        Task.Run(() => mesh.Dispose()).Wait();
                    }
                    Check(GetModuleHandle(path) != IntPtr.Zero, "Sibling disposal unloaded a live session");
                    Check(detector.Run()[1].Length == 896, "Detector output");
                    detector.Dispose();
                    bool rejected = false;
                    try { detector.Run(); } catch (ObjectDisposedException) { rejected = true; }
                    Check(rejected, "Disposed session accepted a run");
                }
                Check(GetModuleHandle(path) == initial, "Last session retained the runtime");
            }
            QueueTest(true, false, true);
            Check(GetModuleHandle(path) == initial, "Stopping the sensor retained the runtime");
            HandLifecycle(path,initial);
            Console.WriteLine("PASS hand model loading, window loss and pending observation disposal");
            Console.WriteLine("PASS runtime reload, failed model, overlapping sessions and cross-thread disposal");
        }

        static void Main()
        {
            QueueTest(false, false);
            QueueTest(true, false);
            QueueTest(false, true);
            Console.WriteLine("PASS synthetic frame delivery, cancellation and closed UI");
            RuntimeTests();
        }
    }
}
