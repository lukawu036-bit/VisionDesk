// Sample from https://github.com/yakhyo/mediapipe-face-mesh-onnx/blob/main/assets/inputs/man_smiling.jpg
// Test-only asset. No camera or desktop access.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;

namespace VisionDesk
{
    internal static class FaceTests
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static void PoseSigns()
        {
            // Synthetic front-facing axes rotated 30 degrees to the subject's
            // right and 20 degrees up. In camera coordinates x is viewer-right,
            // y is down, and z points away from the lens.
            float[] p = new float[468*3];
            p[263*3] = 86.60254f;
            p[263*3+2] = -50;
            p[152*3] = -17.10101f;
            p[152*3+1] = 93.96926f;
            p[152*3+2] = -29.61981f;
            Sample s = new Sample();
            Face.Measure(p, s);
            Check(Math.Abs(s.Yaw-30) < .01 && Math.Abs(s.Pitch-20) < .01, "pose signs");
        }

        static void Main(string[] args)
        {
            PoseSigns();
            using (var face = new Face())
            using (var source = new Bitmap(args.Length == 0 ? @"tests\FaceSample.jpg" : args[0]))
            using (var blank = new Bitmap(640, 360))
            {
                Check(!face.Read(blank, false).Present && !face.Read(blank, true).Present, "empty frame");
                var simple = face.Read(source, false);
                Check(simple.Present && simple.Size > 0 && simple.Size <= 1 && simple.Smile == 0, "presence");
                var full = face.Read(source, true);
                Console.WriteLine("Sample: {0}x{1} size={2:F3} yaw={3:F1} pitch={4:F1} jaw={5:F3} smile={6:F3}",
                    source.Width, source.Height, full.Size, full.Yaw, full.Pitch, full.Jaw, full.Smile);
                Check(full.Size == simple.Size && full.Smile > .4 && full.Jaw >= 0, "landmark geometry");
                using (var frame = new Bitmap(640, 360, PixelFormat.Format24bppRgb))
                {
                    using (var draw = Graphics.FromImage(frame)) {
                        float scale = Math.Min(640f / source.Width, 360f / source.Height);
                        float w = source.Width * scale, h = source.Height * scale;
                        draw.DrawImage(source, (640-w)/2, (360-h)/2, w, h);
                    }
                    var normal = face.Read(frame, true);
                    frame.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    var flipped = face.Read(frame, true);
                    Console.WriteLine("640x360 normal yaw={0:F1}, mirrored yaw={1:F1}", normal.Yaw, flipped.Yaw);
                    Check(normal.Smile > .4 && flipped.Smile > .4 && Math.Abs(normal.Yaw + flipped.Yaw) < 8, "mirror");
                    foreach (bool detail in new[] { false, true })
                    {
                        var timer = Stopwatch.StartNew();
                        for (int i = 0; i < 100; ++i) Check(face.Read(frame, detail).Present, "repeated read");
                        Console.WriteLine("Detail={0} {1:F2} ms/frame", detail, timer.Elapsed.TotalMilliseconds / 100);
                    }
                }
            }
        }
    }
}
