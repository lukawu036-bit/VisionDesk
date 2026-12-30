using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using AForge.Video;
using AForge.Video.DirectShow;

namespace VisionDesk
{
    // A single worker owns one camera. Enumeration only reads DirectShow monikers.
    internal sealed class Camera : IDisposable
    {
        private readonly object gate = new object();
        private VideoCaptureDevice source;
        private Action<Bitmap> process;
        private Action<string> report;
        private int failed;
        private volatile bool disposed;
        [ThreadStatic] private static Camera callbackOwner;

        internal static bool IsVisibleLight(string name, string moniker)
        {
            if (String.IsNullOrWhiteSpace(name)) return false;
            if (Regex.IsMatch(name, @"(^|[^a-z0-9])(ir|infra[- ]?red|depth|windows hello)([^a-z0-9]|$)|红外|紅外|深度",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
            // Some cameras expose RGB and IR interfaces under the same USB VID/PID.
            return (moniker ?? "").IndexOf("vid_09da&pid_2703&mi_02", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static FilterInfo[] Inputs()
        {
            return new FilterInfoCollection(FilterCategory.VideoInputDevice).Cast<FilterInfo>()
                .Where(d => IsVisibleLight(d.Name, d.MonikerString))
                .OrderByDescending(d => d.Name.IndexOf("RGB", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();
        }

        public static string[] Devices()
        {
            try { return Inputs().Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); }
            catch (COMException) { return new string[0]; }
        }

        internal static int ResolutionCost(Size size)
        {
            if (size.Width == 640 && size.Height == 360) return 0;
            if (size.Width == 640 && size.Height == 480) return 1;
            return 2 + Math.Abs(size.Width - 640) + Math.Abs(size.Height - 360)
                   + (size.Width < 320 || size.Height < 180 ? 2000 : 0);
        }

        public void Start(string preferredName, Action<Bitmap> onFrame, Action<string> onError)
        {
            if (onFrame == null) throw new ArgumentNullException("onFrame");
            if (onError == null) throw new ArgumentNullException("onError");
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException("Camera");
                if (source != null || failed != 0) throw new InvalidOperationException(L.T("此摄像头会话已启动。","The camera is already running."));
                process = onFrame;
                report = onError;
                try
                {
                    var input = Inputs().FirstOrDefault(d => String.IsNullOrWhiteSpace(preferredName)
                        || String.Equals(d.Name, preferredName, StringComparison.OrdinalIgnoreCase));
                    if (input == null)
                    {
                        Fail(L.T("未找到所选的彩色摄像头，请检查连接并重新选择 RGB 设备。","RGB camera not found. Reconnect it or select another camera."));
                        return;
                    }
                    source = new VideoCaptureDevice(input.MonikerString);
                    var mode = source.VideoCapabilities
                        .OrderBy(c => ResolutionCost(c.FrameSize))
                        .ThenBy(c => Math.Abs(c.AverageFrameRate - 15))
                        .FirstOrDefault();
                    if (mode != null) source.VideoResolution = mode;
                    source.NewFrame += OnFrame;
                    source.VideoSourceError += OnSourceError;
                    source.PlayingFinished += OnFinished;
                    source.Start();
                }
                catch (Exception ex)
                {
                    Fail(L.T("无法启动摄像头，请检查桌面应用权限和设备占用情况。","Cannot start the camera. Check permissions and other apps. ") + ex.Message);
                }
            }
        }

        private void OnFrame(object sender, NewFrameEventArgs args)
        {
            var consume = process;
            if (disposed || consume == null || Volatile.Read(ref failed) != 0) return;
            // Borrow AForge's bitmap only for this callback. The worker decides
            // whether this frame is due, without a clone, queue or disk copy.
            callbackOwner = this;
            try { consume(args.Frame); }
            catch (Exception ex) { Fail(L.T("处理摄像头画面时出错。","Camera frame error. ") + ex.Message); }
            finally { callbackOwner = null; }
        }

        private void OnSourceError(object sender, VideoSourceErrorEventArgs args)
        {
            Fail(L.T("无法读取摄像头，请检查隐私开关或关闭独占摄像头的应用。","Camera unavailable. Check the privacy switch or other apps. ") + args.Description);
        }

        private void OnFinished(object sender, ReasonToFinishPlaying reason)
        {
            if (!disposed) Fail(L.T("摄像头画面已中断，请检查设备连接。","Camera feed lost. Check the device connection."));
        }

        private void Fail(string message)
        {
            if (disposed || Interlocked.Exchange(ref failed, 1) != 0) return;
            // Never join the capture thread inside a DirectShow event.
            ThreadPool.QueueUserWorkItem(delegate
            {
                var notify = report;
                if (disposed || notify == null) return;
                try { notify(message); }
                finally { Dispose(); }
            });
        }

        public void Dispose()
        {
            VideoCaptureDevice device;
            lock (gate)
            {
                if (disposed)
                {
                    // An error handler can already be stopping this graph. Let
                    // another Start wait for the previous device to be released.
                    while (source != null && callbackOwner != this) Monitor.Wait(gate);
                    return;
                }
                disposed = true;
                device = source;
                process = null;
                report = null;
            }
            if (device == null) return;
            if (callbackOwner == this)
                ThreadPool.QueueUserWorkItem(delegate { CloseDevice(device); });
            else
                CloseDevice(device);
        }

        private void CloseDevice(VideoCaptureDevice device)
        {
            try
            {
                device.NewFrame -= OnFrame;
                device.VideoSourceError -= OnSourceError;
                device.PlayingFinished -= OnFinished;
                device.SignalToStop();
                device.WaitForStop();
            }
            finally
            {
                lock (gate)
                {
                    source = null;
                    Monitor.PulseAll(gate);
                }
            }
        }
    }
}
