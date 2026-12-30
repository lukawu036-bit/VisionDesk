// From VisionDesk, compile with .NET Framework csc.exe:
// csc /nologo /codepage:65001 /r:System.Drawing.dll /out:tests\PhotoTests.exe src\Language.cs src\PhotoStore.cs tests\PhotoTests.cs
// All files belong to one newly generated fixture. No camera is used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace VisionDesk
{
    internal static class PhotoTests
    {
        private static int checks;
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            checks++;
        }

        private static void Main()
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PhotoTest_" + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(root) || File.Exists(root)) throw new IOException("Fixture path exists");
            string album = Path.Combine(root, "照片");
            string nested = Path.Combine(album, "nested");
            var created = new List<string>();
            try
            {
                var store = new PhotoStore(album);
                store.Refresh();
                Check(store.Bytes == 0 && store.Count == 0 && !Directory.Exists(root), "Empty refresh");
                using (var frame = new Bitmap(80, 60))
                {
                    using (var graphics = Graphics.FromImage(frame))
                    {
                        graphics.Clear(Color.CornflowerBlue);
                        graphics.FillEllipse(Brushes.White, 10, 15, 25, 25);
                    }
                    Check(store.Save(frame, 0) == null && !Directory.Exists(root), "Zero cap");
                    string first = store.Save(frame, 1);
                    Check(first != null && Path.GetDirectoryName(first) == album && first.EndsWith(".jpg"), "Destination");
                    created.Add(first);
                    byte[] sample = File.ReadAllBytes(first);
                    using (var reopened = Image.FromFile(first))
                        Check(reopened.Width == 80 && reopened.Height == 60 && reopened.RawFormat.Guid == ImageFormat.Jpeg.Guid, "JPEG");
                    using (var stream = new MemoryStream())
                    using (var settings = new EncoderParameters(1))
                    {
                        settings.Param[0] = new EncoderParameter(Encoder.Quality, 85L);
                        frame.Save(stream, ImageCodecInfo.GetImageEncoders().First(x => x.MimeType == "image/jpeg"), settings);
                        Check(sample.SequenceEqual(stream.ToArray()), "Quality 85");
                    }
                    Check(store.Count == 1 && store.Bytes == sample.Length, "Initial stats");
                    Directory.CreateDirectory(nested);
                    string ignored = Path.Combine(album, "readme.txt");
                    string child = Path.Combine(nested, "sub.jpg");
                    File.WriteAllText(ignored, "fixture");
                    created.Add(ignored);
                    File.WriteAllBytes(child, sample);
                    created.Add(child);
                    store.Refresh();
                    Check(store.Count == 1 && store.Bytes == sample.Length, "Top level photos only");

                    string filler = Path.Combine(album, "capacity.JPEG");
                    using (var padding = File.Open(filler, FileMode.CreateNew, FileAccess.Write))
                    {
                        created.Add(filler);
                        padding.SetLength(1048576 - 2 * sample.Length + 1);
                    }
                    Check(store.Save(frame, 1) == null && store.Count == 2 && Directory.GetFiles(album).Length == 3, "One byte over");
                    using (var padding = File.OpenWrite(filler)) padding.SetLength(padding.Length - 1);
                    string second = store.Save(frame, 1);
                    Check(second != null && second != first && Path.GetDirectoryName(second) == album, "Distinct path");
                    created.Add(second);
                    Check(store.Count == 3 && store.Bytes == 1048576 && store.Save(frame, 1) == null, "Boundary and full cap");
                    Check(sample.SequenceEqual(File.ReadAllBytes(first)), "Earlier frame unchanged");
                    File.Delete(filler);
                    store.Refresh();
                    Check(store.Count == 2 && store.Bytes == 2*sample.Length, "Refresh after freeing space");
                    string third = store.Save(frame, 1);
                    Check(third != null && store.Count == 3, "Writing resumes after freeing space");
                    created.Add(third);
                    bool rejected = false;
                    try { new PhotoStore(Path.Combine(ignored, "bad")).Save(frame, 1); }
                    catch (IOException) { rejected = true; }
                    Check(rejected, "Invalid directory");
                }
                Console.WriteLine("PhotoStore: {0} local fixture checks passed", checks);
            }
            finally
            {
                foreach (string path in created) File.Delete(path);
                if (Directory.Exists(nested)) Directory.Delete(nested);
                if (Directory.Exists(album)) Directory.Delete(album);
                if (Directory.Exists(root)) Directory.Delete(root);
            }
        }
    }
}
