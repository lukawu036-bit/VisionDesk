using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using AForge.Video;
using VisionDesk;

// Run via tests/camera.ps1. No valid device is ever passed to Camera.Start.
internal static class CameraTests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    private static void SyntheticFrame()
    {
        // Inject only the event and callback. No capture graph or device is built.
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        using (var camera = new Camera())
        using (var image = new Bitmap(640, 360))
        {
            int calls = 0;
            bool borrowed = false;
            Action<Bitmap> consume = bitmap => {
                calls++;
                borrowed = Object.ReferenceEquals(image, bitmap);
                camera.Dispose();
            };
            typeof(Camera).GetField("process", flags).SetValue(camera, consume);
            var frame = new NewFrameEventArgs(image);
            var handler = typeof(Camera).GetMethod("OnFrame", flags);
            handler.Invoke(camera, new object[] { null, frame });
            handler.Invoke(camera, new object[] { null, frame });
            Check(calls == 1 && borrowed && image.Width == 640, "Borrow frame synchronously, ignore after stop");
        }
    }

    public static void Main(string[] args)
    {
        Check(Camera.IsVisibleLight("A4tech FHD 1080P RGB PC Camera", ""), "RGB filter");
        Check(Camera.IsVisibleLight("Logitech BRIO", ""), "Ordinary webcam filter");
        foreach (string name in new[] { "A4tech FHD 1080P IR PC Camera", "Infra-Red", "Depth camera", "红外摄像头", "Windows Hello" })
            Check(!Camera.IsVisibleLight(name, ""), name);
        Check(!Camera.IsVisibleLight("Camera", @"usb#vid_09da&pid_2703&mi_02#"), "A4tech IR moniker");
        var sizes = new[] { new Size(1920, 1080), new Size(640, 480), new Size(640, 360), new Size(320, 240) };
        var ranked = sizes.OrderBy(Camera.ResolutionCost).ToArray();
        Check(ranked[0] == sizes[2] && ranked[1] == sizes[1] && ranked[2] == sizes[3], "Small frames first");
        SyntheticFrame();

        using (var disposed = new Camera())
        {
            disposed.Dispose();
            bool refused = false;
            try { disposed.Start("invalid", _ => {}, _ => {}); }
            catch (ObjectDisposedException) { refused = true; }
            Check(refused, "Disposed camera started");
        }

        if (args.Contains("--enumerate"))
        {
            var devices = Camera.Devices();
            Console.WriteLine("Visible cameras: " + String.Join(", ", devices));
            Check(devices.All(d => Camera.IsVisibleLight(d, "")), "IR device listed");
            using (var camera = new Camera())
            using (var done = new ManualResetEvent(false))
            {
                int frames = 0, errors = 0;
                camera.Start("Missing-" + Guid.NewGuid().ToString("N"),
                    frame => Interlocked.Increment(ref frames),
                    error => { Interlocked.Increment(ref errors); done.Set(); });
                Check(done.WaitOne(5000) && errors == 1 && frames == 0, "Missing device must not trigger fallback capture");
            }
        }
        Console.WriteLine("PASS camera selection, resolution, synthetic frame and disposal");
    }
}
