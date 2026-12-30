// Inference-only benchmark. Each invocation starts a fresh x64 process.
// Input is the public sample documented in FaceTests.cs. Never opens a camera.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Threading;

namespace VisionDesk
{
    internal static class Benchmark
    {
        const int Width = 640, Height = 360, Warmup = 24;
        const double MiB = 1024.0 * 1024.0;

        static void PrepareFrame(Bitmap frame, string path)
        {
            using (var photo = new Bitmap(path))
            using (var g = Graphics.FromImage(frame))
            {
                float scale = Math.Min((float)Width / photo.Width, (float)Height / photo.Height);
                float w = photo.Width * scale, h = photo.Height * scale;
                g.Clear(Color.Black);
                g.DrawImage(photo, (Width - w) / 2, (Height - h) / 2, w, h);
            }
        }

        static void Validate(Sample sample, bool detail)
        {
            if (!sample.Present || (detail && !(sample.Smile > .4)))
                throw new InvalidOperationException("The sample did not exercise the requested model path.");
        }

        static void WaitUntil(Stopwatch timer, double seconds)
        {
            // Absolute deadlines include idle time and avoid accumulating sleep drift.
            double left = seconds - timer.Elapsed.TotalSeconds;
            if (left > 0) Thread.Sleep((int)Math.Ceiling(left * 1000));
        }

        static void Measure(Face face, Bitmap frame, int hz, int seconds)
        {
            bool detail = hz != 2;
            int frames = hz * seconds, cores = Environment.ProcessorCount;
            var costs = new double[frames];
            for (int i = 0; i < Warmup; ++i) Validate(face.Read(frame, detail), detail);

            using (var process = Process.GetCurrentProcess())
            {
                var timer = new Stopwatch();
                double total = 0;
                var cpuStart = process.TotalProcessorTime;
                timer.Start();
                for (int i = 0; i < frames; i++)
                {
                    // At 2/4 Hz an exact 500/250 ms sleep can hit the same
                    // 15.625 ms Windows CPU accounting phase on every frame.
                    // Spread deadlines over one tick. Keep the full-window
                    // frame count and duration identical for all repetitions.
                    double phase = ((i * 7) % 16) / 1024.0;
                    WaitUntil(timer, (double)i / hz + phase);
                    long start = Stopwatch.GetTimestamp();
                    var result = face.Read(frame, detail);
                    costs[i] = 1000.0 * (Stopwatch.GetTimestamp() - start) / Stopwatch.Frequency;
                    total += costs[i];
                    Validate(result, detail);
                }
                WaitUntil(timer, seconds);
                timer.Stop();
                double cpu = (process.TotalProcessorTime - cpuStart).TotalMilliseconds;
                process.Refresh();
                long working = process.WorkingSet64, priv = process.PrivateMemorySize64;
                double elapsed = timer.Elapsed.TotalSeconds;
                Array.Sort(costs);
                Console.WriteLine(
                    "{0} Hz {1} | {2} frames / {3:F3} s | {4} logical CPUs | CPU {5:F3}% ({6:F3} ms) | mean {7:F3} ms/frame | p95 {8:F3} ms | WS {9:F2} MiB | private {10:F2} MiB",
                    hz, detail ? "detail" : "detect", frames, elapsed, cores,
                    cpu / (10 * elapsed * cores), cpu, total / frames,
                    costs[(int)Math.Ceiling(.95 * frames) - 1], working / MiB, priv / MiB);
            }
        }

        static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                int hz, seconds;
                if (args.Length != 3 || !Int32.TryParse(args[1], out hz) || (hz != 2 && hz != 4 && hz != 7)
                    || !Int32.TryParse(args[2], out seconds) || seconds < 6 || seconds > 300)
                    throw new ArgumentException("Benchmark.exe <sample.jpg> <2|4|7> <6..300 seconds>");
                using (var frame = new Bitmap(Width, Height, PixelFormat.Format24bppRgb))
                {
                    PrepareFrame(frame, args[0]);
                    using (var face = new Face()) Measure(face, frame, hz, seconds);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
