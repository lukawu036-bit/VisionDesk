using System;
using System.Drawing;

namespace VisionDesk
{
    // The camera worker owns both nets. Only a point, size and pose label
    // are passed to the UI. No image crops or landmark histories are kept.
    internal sealed class HandTracker : IDisposable
    {
        readonly Palm palm = new Palm();
        Net pose;
        long lastPalm;

        public void Read(Bitmap image, Sample result, long now)
        {
            double x, y, height;
            result.Aspect = (double)image.Width / image.Height;
            if (!palm.Read(image, out x, out y, out height))
            {
                if (pose != null && now - lastPalm >= 3000) { pose.Dispose(); pose = null; }
                return;
            }
            lastPalm = now;
            double cx, cy, side, cos, sin;
            if (!Region(palm.Points, out cx, out cy, out side, out cos, out sin)) return;
            if (pose == null) pose = new Net("handpose_estimation_mediapipe_2023feb.onnx", 224, true);
            Palm.Fill(image, pose, cx, cy, side, cos, sin);
            var output = pose.Run();
            if (output.Length < 2 || output[0].Length != 63 || output[1].Length != 1 ||
                !(output[1][0] >= .65f)) return;
            var p = output[0];
            int tip;
            int kind = Classify(p, out tip);
            if (kind == 0) return;
            if (kind > 1)
            {
                double u = (p[3 * tip] / 224.0 - .5) * side;
                double v = (p[3 * tip + 1] / 224.0 - .5) * side;
                x = (cx + u * cos - v * sin) / image.Width;
                y = (cy + u * sin + v * cos) / image.Height;
            }
            if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1)) return;
            result.HandKind = kind;
            result.HandX = x;
            result.HandY = y;
            result.HandSize = height;
        }

        // Use the wrist and middle knuckle to build an upright local basis.
        // The crop extends towards the fingertips, independent of handedness.
        internal static bool Region(double[] points, out double x, out double y,
            out double side, out double cos, out double sin)
        {
            x = y = side = cos = sin = 0;
            double dx = points[4] - points[0], dy = points[5] - points[1];
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (!(len >= 4)) return false;
            cos = -dy / len; sin = dx / len;
            double left = Double.MaxValue, right = Double.MinValue;
            double top = left, bottom = right;
            for (int i = 0; i < 14; i += 2)
            {
                double u = points[i] * cos + points[i + 1] * sin;
                double v = -points[i] * sin + points[i + 1] * cos;
                left = Math.Min(left, u); right = Math.Max(right, u);
                top = Math.Min(top, v); bottom = Math.Max(bottom, v);
            }
            double mid = (left + right) * .5;
            double vertical = top + .1 * (bottom - top);
            x = mid * cos - vertical * sin;
            y = mid * sin + vertical * cos;
            side = Math.Max(right - left, bottom - top) * 3;
            return side >= 18;
        }

        static double Span(float[] p, int a, int b)
        {
            double x = p[a * 3] - p[b * 3], y = p[a * 3 + 1] - p[b * 3 + 1];
            return Math.Sqrt(x * x + y * y);
        }

        // 1 is an open hand. For a single digit the id identifies that digit,
        // so a change of pose or finger cannot masquerade as a long swipe.
        internal static int Classify(float[] p, out int tip)
        {
            tip = 0;
            double scale = Math.Max(Span(p, 0, 9), Span(p, 5, 17));
            if (!(scale >= 12 && scale <= 190)) return 0;
            int extended = 0;
            for (int i = 8; i <= 20; i += 4)
            {
                double reach = Span(p, i, i - 3);
                if (reach < .43 * scale || Span(p, i, 0) < Span(p, i - 2, 0) + .115 * scale ||
                    reach < .8 * (Span(p, i, i - 2) + Span(p, i - 2, i - 3))) continue;
                extended++; tip = i;
            }
            if (extended >= 3) return 1;
            if (extended == 1) return tip / 4 + 1;
            if (extended == 0 && Span(p, 4, 5) > .74 * scale && Span(p, 4, 17) > 1.1 * scale &&
                Span(p, 4, 0) > Span(p, 3, 0) + .09 * scale) { tip = 4; return 2; }
            return 0;
        }

        public void Dispose()
        {
            try { if (pose != null) { pose.Dispose(); pose = null; } }
            finally { palm.Dispose(); }
        }
    }
}
