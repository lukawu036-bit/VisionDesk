using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace VisionDesk
{
    // One instance per inference worker. Read consumes an unmirrored RGB frame.
    // Models and their preprocessing conventions are credited in models/NOTICE.txt.
    internal sealed class Face : IDisposable
    {
        readonly Net detector = new Net("face_detection_short_range.onnx", 128);
        Net mesh;

        struct Box
        {
            public double X, Y, W, H, EyeX, EyeY;

            // Coordinates in the 128x128 letterboxed input. Each of the 16x16
            // cells has 2 anchors, followed by 8x8 cells with 6 anchors each.
            public Box(float[] boxes, int i)
            {
                int step = i < 512 ? 8 : 16;
                int cell = i < 512 ? i / 2 : (i - 512) / 6;
                int grid = 128 / step;
                int offset = i * 16;
                X = (cell % grid + 0.5) * step + boxes[offset];
                Y = (cell / grid + 0.5) * step + boxes[offset + 1];
                W = boxes[offset + 2];
                H = boxes[offset + 3];
                EyeX = boxes[offset + 6] - boxes[offset + 4];
                EyeY = boxes[offset + 7] - boxes[offset + 5];
            }

            public bool SameFace(Box other)
            {
                double w = Math.Min(Math.Min(W, other.W), (W + other.W) * 0.5 - Math.Abs(X - other.X));
                double h = Math.Min(Math.Min(H, other.H), (H + other.H) * 0.5 - Math.Abs(Y - other.Y));
                return w > 0 && h > 0 && w * h > 0.3 * (W * H + other.W * other.H - w * h);
            }
        }

        // Keep the best-supported face only. Blend overlapping anchors to reduce
        // jitter without building or sorting a list of all detections.
        static bool Detect(float[][] output, out Box face)
        {
            face = new Box();
            var boxes = output[0];
            var logits = output[1];
            int best = -1;
            double max = 0.405; // sigmoid(logit) > 0.60
            for (int i = 0; i < logits.Length; i++)
                if (logits[i] > max) { best = i; max = logits[i]; }
            if (best < 0) return false;
            var top = new Box(boxes, best);
            double total = 0;
            for (int i = 0; i < logits.Length; i++)
            {
                if (logits[i] < 0) continue;
                var b = new Box(boxes, i);
                if (!top.SameFace(b)) continue;
                double weight = 1 / (1 + Math.Exp(-logits[i]));
                total += weight;
                face.X += weight * b.X;
                face.Y += weight * b.Y;
                face.W += weight * b.W;
                face.H += weight * b.H;
                face.EyeX += weight * b.EyeX;
                face.EyeY += weight * b.EyeY;
            }
            if (total <= 0) return false;
            face.X /= total;
            face.Y /= total;
            face.W /= total;
            face.H /= total;
            return face.W > 4 && face.H > 4 && face.W <= 160 && face.H <= 160;
        }

        // Bilinear sampling into the reused planar input, with zero-padded borders.
        // No intermediate large RGB image, mirrored frame, or rotated bitmap.
        static unsafe void Fill(BitmapData data, int bpp, Net net,
            double cx, double cy, double side, double angle)
        {
            if (net.Input == IntPtr.Zero) throw new ObjectDisposedException("Face");
            float* dest = (float*)net.Input;
            int n = net.Side;
            int plane = n * n;
            float scale = n == 128 ? 2f / 255f : 1f / 255f;
            float black = n == 128 ? -1f : 0f;
            double a = Math.Cos(angle) * side / n;
            double b = Math.Sin(angle) * side / n;
            var basePtr = (byte*)data.Scan0;
            int stride = data.Stride, width = data.Width, height = data.Height;
            int i = 0;
            for (int y = 0; y < n; y++)
            {
                double sx = cx - a * (n / 2) - b * (y - n / 2);
                double sy = cy - b * (n / 2) + a * (y - n / 2);
                for (int x = 0; x < n; x++, i++, sx += a, sy += b)
                {
                    if (!(sx >= 0 && sy >= 0 && sx < width - 1 && sy < height - 1))
                    {
                        dest[i] = dest[i + plane] = dest[i + plane * 2] = black;
                        continue;
                    }
                    int ix = (int)sx, iy = (int)sy;
                    float fx = (float)(sx - ix), fy = (float)(sy - iy);
                    byte* p = basePtr + stride * iy + ix * bpp;
                    for (int channel = 0; channel < 3; channel++)
                    {
                        byte* q = p + (2 - channel);
                        float top = q[0] + fx * (q[bpp] - q[0]);
                        float bottom = q[stride] + fx * (q[stride + bpp] - q[stride]);
                        dest[i + plane * channel] = (top + fy * (bottom - top)) * scale + black;
                    }
                }
            }
        }

        static double Distance(float[] xyz, int left, int right)
        {
            int a = 3 * left, b = 3 * right;
            double x = xyz[a] - xyz[b], y = xyz[a + 1] - xyz[b + 1], z = xyz[a + 2] - xyz[b + 2];
            return Math.Sqrt(x*x + y*y + z*z);
        }

        internal static void Measure(float[] p, Sample s)
        {
            // Mean of outer and inner eye spans approximates centre-to-centre
            // eye distance. Distances include relative depth to reduce yaw bias.
            double eyes = (Distance(p, 33, 263) + Distance(p, 133, 362)) * 0.5;
            if (!(eyes > 5)) return;
            s.Jaw = Distance(p, 13, 14) / eyes;
            s.Smile = Distance(p, 61, 291) / eyes;

            // The model predicts increasing depth away from the camera. Average
            // the eye and temple axes for yaw, then undo yaw for the chin axis.
            double dx = p[263*3] - p[33*3] + p[454*3] - p[234*3];
            double dz = p[263*3+2] - p[33*3+2] + p[454*3+2] - p[234*3+2];
            double yaw = Math.Atan2(-dz, dx);
            double vx = p[152*3] - p[10*3];
            double vy = p[152*3+1] - p[10*3+1];
            double vz = p[152*3+2] - p[10*3+2];
            s.Yaw = yaw * (180 / Math.PI);
            s.Pitch = Math.Atan2(-vx * Math.Sin(yaw) - vz * Math.Cos(yaw), vy) * (180 / Math.PI);
        }

        public Sample Read(Bitmap frame, bool detail)
        {
            if (!detail) ReleaseMesh();
            if (frame == null) throw new ArgumentNullException("frame");
            var result = new Sample();
            int width = frame.Width, height = frame.Height;
            int bpp = frame.PixelFormat == PixelFormat.Format24bppRgb ? 3 : 4;
            var format = bpp == 3 ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb;
            var data = frame.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, format);
            try
            {
                double size = Math.Max(width, height), scale = size / 128.0;
                Fill(data, bpp, detector, width * 0.5, height * 0.5, size, 0);
                Box box;
                if (!Detect(detector.Run(), out box)) return result;
                double x = (box.X - 64) * scale + width * 0.5;
                double y = (box.Y - 64) * scale + height * 0.5;
                if (!(x > 0 && y > 0 && x < width && y < height)) return result;
                result.Present = true;
                result.Size = Math.Min(1, box.W * scale / width);
                if (!detail) return result;
                if (mesh == null) mesh = new Net("face_mesh_Nx3x192x192.onnx", 192);
                Fill(data, bpp, mesh, x, y, Math.Max(box.W, box.H) * scale * 1.5,
                    Math.Atan2(box.EyeY, box.EyeX));
            }
            finally { frame.UnlockBits(data); }
            var output = mesh.Run();
            if (output[1][0] > 0) Measure(output[0], result);
            return result;
        }

        // Presence detection can continue when a detailed session has been idle.
        internal void ReleaseMesh()
        {
            if (mesh != null) { mesh.Dispose(); mesh = null; }
        }

        public void Dispose()
        {
            try { ReleaseMesh(); }
            finally { detector.Dispose(); }
        }
    }
}
