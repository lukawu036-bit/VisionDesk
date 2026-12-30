using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace VisionDesk
{
    internal sealed class PhotoStore
    {
        private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".bmp", ".gif",
            ".webp", ".heic", ".heif", ".avif", ".tif", ".tiff"
        };
        private readonly object gate = new object();
        private long bytes;
        private int count;

        public string Folder { get; private set; }
        public long Bytes { get { lock (gate) return bytes; } }
        public int Count { get { lock (gate) return count; } }

        public PhotoStore(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory)) throw new ArgumentException(L.T("请指定照片文件夹。","Choose a photo folder."), "directory");
            Folder = Path.GetFullPath(directory);
        }

        // Check from the root down so an existing junction in a parent cannot
        // silently redirect a new subfolder. A missing path is not an error.
        private bool HasFolder()
        {
            if (Folder.StartsWith(@"\\", StringComparison.Ordinal) ||
                new DriveInfo(Path.GetPathRoot(Folder)).DriveType == DriveType.Network)
                throw new IOException(L.T("请选择本机照片文件夹。","Choose a local photo folder."));
            var parents = new Stack<DirectoryInfo>();
            for (var dir = new DirectoryInfo(Folder); dir != null; dir = dir.Parent)
                parents.Push(dir);
            foreach (var part in parents)
            {
                FileAttributes attr;
                try { attr = File.GetAttributes(part.FullName); }
                catch (FileNotFoundException) { return false; }
                catch (DirectoryNotFoundException) { return false; }
                if ((attr & FileAttributes.Directory) == 0)
                    throw new IOException(L.T("照片文件夹路径被同名文件占用。","A file blocks the photo folder path."));
                if ((attr & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(L.T("照片文件夹路径包含重解析点，请选择普通本地文件夹。","Choose a local folder without links or junctions."));
            }
            return true;
        }

        public void Refresh()
        {
            lock (gate)
            {
                long total = 0;
                int files = 0;
                if (HasFolder())
                {
                    foreach (var photo in new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.TopDirectoryOnly))
                    {
                        if (!Extensions.Contains(photo.Extension) || (photo.Attributes & FileAttributes.ReparsePoint) != 0)
                            continue;
                        total = checked(total + photo.Length);
                        files++;
                    }
                }
                bytes = total;
                count = files;
            }
        }

        private static void Encode(Bitmap frame, Stream destination)
        {
            var jpeg = Array.Find(ImageCodecInfo.GetImageEncoders(), codec => codec.FormatID == ImageFormat.Jpeg.Guid);
            if (jpeg == null) throw new InvalidOperationException(L.T("系统缺少 JPEG 编码器。","JPEG encoder not found."));
            using (var settings = new EncoderParameters(1))
            {
                settings.Param[0] = new EncoderParameter(Encoder.Quality, 85L);
                frame.Save(destination, jpeg, settings);
            }
        }

        public string Save(Bitmap frame, int limitMB)
        {
            if (frame == null) throw new ArgumentNullException("frame");
            lock (gate)
            using (var encoded = new MemoryStream())
            {
                Refresh();
                long limit = (long)limitMB * 1024 * 1024;
                if (bytes >= limit) return null;
                Encode(frame, encoded);
                if (encoded.Length > limit - bytes) return null;

                if (!HasFolder()) Directory.CreateDirectory(Folder);
                if (!HasFolder()) throw new DirectoryNotFoundException(L.T("照片文件夹不可用。","The photo folder is unavailable."));

                string stem = "VisionDesk_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                for (int i = 0; ; i++)
                {
                    string suffix = i == 0 ? "" : "_" + i.ToString(CultureInfo.InvariantCulture);
                    string path = Path.Combine(Folder, stem + suffix + ".jpg");
                    FileStream output;
                    try { output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
                    catch (IOException error)
                    {
                        int code = error.HResult & 0xffff;
                        if (code == 80 || code == 183) continue; // Existing name, including a repeated local time.
                        throw;
                    }
                    using (output) encoded.WriteTo(output);
                    bytes += encoded.Length;
                    count++;
                    return path;
                }
            }
        }
    }
}
