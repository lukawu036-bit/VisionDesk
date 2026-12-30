using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using H = System.IntPtr;

namespace VisionDesk
{
    // Explicitly enabled by the host only while calibrated and in work mode.
    // The low-level callback runs in this process. No keyboard hook, input log,
    // cursor movement or activation. No work on ordinary mouse movements.
    internal sealed class WheelRouter : IDisposable
    {
        const int WH_MOUSE_LL = 14, WM_MOUSEWHEEL = 0x020A, WM_QUIT = 0x12, SM_CMONITORS = 80;
        const uint GA_ROOT = 2, GW_OWNER = 4;
        delegate H MouseHook(int code, H message, H packet);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern H SetWindowsHookEx(int type, MouseHook cb, H module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(H hook);
        [DllImport("user32.dll")] static extern H CallNextHookEx(H hook, int code, H message, H packet);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool PostMessage(H window, int message, H data, H coordinates);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool PostThreadMessage(uint thread, int message, H data, H coordinates);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetMessage(out Msg msg, H window, uint first, uint last);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool PeekMessage(out Msg msg, H window, uint first, uint last, uint action);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern H GetModuleHandle(string name);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int metric);
        [DllImport("user32.dll")] static extern H GetForegroundWindow();
        [DllImport("user32.dll")] static extern H WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern H GetAncestor(H window, uint flag);
        [DllImport("user32.dll")] static extern H GetWindow(H window, uint flag);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(H window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(H window);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(H window);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(H window, out uint pid);
        [DllImport("kernel32.dll")] static extern H OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(H process, uint flags, StringBuilder file, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(H handle);
        [StructLayout(LayoutKind.Sequential)]
        struct Msg { public H Window; public uint Message; public H WParam, LParam; public uint Time; public Point Point; public uint Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct GuiInfo
        {
            public int Size, Flags;
            public H Active, Focus, Capture, Menu, Move, Caret;
            public int X, Y, Right, Bottom;
        }
        static readonly int GuiSize = Marshal.SizeOf(typeof(GuiInfo));
        static readonly int[] ModifiersAndButtons = { 0x10, 0x11, 0x12, 0x5B, 0x5C, 1, 2, 4, 5, 6 };
        static readonly HashSet<string> Readers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "chrome","msedge","firefox","brave","vivaldi","opera","Arc","Zen",
            "AcroRd32","Acrobat","SumatraPDF","PDFXEdit","FoxitPDFReader","FoxitReader",
            "WINWORD","EXCEL","POWERPNT","wps","et","wpp","notepad","Notepad++","Code","Obsidian","Notion"
        };

        // Time only advances on fresh sensor samples. A single sample never arms
        // a direction, even if a wheel event arrives much later.
        internal struct Direction
        {
            int index;
            long since, last;
            bool valid;
            public bool Update(int next, long now)
            {
                if (!valid || next != index || now - last > 700) since = now;
                valid = next == 0 || next == 1;
                index = next;
                last = now;
                return valid && now - since >= 300;
            }
        }

        internal static bool Compatible(string image)
        {
            return !String.IsNullOrEmpty(image) &&
                Readers.Contains(Path.GetFileNameWithoutExtension(image)) &&
                image.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) < 0;
        }
        static bool Reader(H window)
        {
            uint pid;
            if (window == H.Zero || GetWindow(window, GW_OWNER) != H.Zero ||
                !IsWindowVisible(window) || !IsWindowEnabled(window) ||
                GetWindowThreadProcessId(window, out pid) == 0) return false;
            H process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (process == H.Zero) return false;
            try
            {
                int size = 1024;
                var file = new StringBuilder(size);
                return QueryFullProcessImageName(process, 0, file, ref size) && Compatible(file.ToString());
            }
            finally { CloseHandle(process); }
        }

        // Keep only a short-lived destination and window identities. No pointer
        // positions or input events are retained. Only the UI thread builds these.
        sealed class Route
        {
            public long Time;
            public H Foreground, Root, Child;
            public Rectangle Source;
            public Point Center;
        }
        static Route Resolve(int index, long now)
        {
            if (DesktopSignals.IsRemote() || GetSystemMetrics(SM_CMONITORS) != 2) return null;
            var screens = Screen.AllScreens;
            if (screens.Length != 2) return null;
            Rectangle left = screens[0].Bounds, right = screens[1].Bounds;
            if (left.Left > right.Left) { var swap = left; left = right; right = swap; }
            if (left.Right > right.Left) return null; // Stacked or overlapping layout.
            var target = index == 0 ? left : right;
            var source = index == 0 ? right : left;
            // Most of the time the pointer and the reader are already on the same
            // display. Avoid opening processes or listening to the mouse then.
            Point pointer=Cursor.Position;
            if (!source.Contains(pointer)) return null;
            var center = new Point(target.Left + target.Width/2, target.Top + target.Height/2);
            if (center.X != (short)center.X || center.Y != (short)center.Y) return null;
            H front = GetForegroundWindow(), child = WindowFromPoint(center);
            H root = GetAncestor(child, GA_ROOT);
            if (child == H.Zero || root == front || GetAncestor(WindowFromPoint(pointer),GA_ROOT)!=front ||
                !Reader(front) || !Reader(root) || IsHungAppWindow(root)) return null;
            uint childPid, rootPid;
            if (GetWindowThreadProcessId(child, out childPid) == 0 ||
                GetWindowThreadProcessId(root, out rootPid) == 0 || childPid != rootPid) return null;
            return new Route { Foreground=front, Child=child, Root=root, Center=center,
                Source=source, Time=now };
        }

        internal static bool Eligible(long age, int flags, int data, Rectangle source, Point pointer)
        {
            return age >= 0 && age <= 700 && flags == 0 && data != 0 && (data & 0xffff) == 0 && source.Contains(pointer);
        }
        internal static bool PostWheel(H child, int data, Point target)
        {
            if (child == H.Zero || data == 0 || (data & 0xffff) != 0) return false;
            H position = new H((target.X & 0xffff) | (target.Y << 16));
            return PostMessage(child, WM_MOUSEWHEEL, new H(data), position);
        }
        static bool Forward(Route r, H packet)
        {
            // MSLLHOOKSTRUCT starts with POINT, mouseData and flags. The signed
            // high word preserves the hardware's original high-resolution delta.
            int data = Marshal.ReadInt32(packet, 8);
            Point pt = new Point(Marshal.ReadInt32(packet), Marshal.ReadInt32(packet, 4));
            if (!Eligible(Clock.ElapsedMilliseconds - r.Time, Marshal.ReadInt32(packet, 12), data, r.Source, pt)) return false;
            foreach (int key in ModifiersAndButtons) if (GetAsyncKeyState(key) < 0) return false;
            var gui = new GuiInfo { Size = GuiSize };
            if (!GetGUIThreadInfo(0, ref gui) || gui.Capture != H.Zero || (gui.Flags & 0x1e) != 0 ||
                gui.Active != r.Foreground || GetForegroundWindow() != r.Foreground ||
                GetAncestor(WindowFromPoint(pt), GA_ROOT) != r.Foreground ||
                WindowFromPoint(r.Center) != r.Child || GetAncestor(r.Child, GA_ROOT) != r.Root ||
                !IsWindowEnabled(r.Root) || !IsWindowEnabled(r.Child) ||
                GetSystemMetrics(SM_CMONITORS) != 2 || DesktopSignals.IsRemote()) return false;
            // Never wait for another application inside a low-level callback.
            // On UIPI rejection or queue failure leave the wheel entirely alone.
            return PostWheel(r.Child, data, r.Center);
        }

        static readonly Stopwatch Clock = Stopwatch.StartNew();
        // Isolate the low-level callback from UI painting, dialogs and photo I/O.
        // The pump sleeps in GetMessage until a callback or the shutdown signal.
        sealed class Pump
        {
            readonly TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>();
            readonly Thread thread;
            volatile bool stop;
            volatile uint threadId;
            public volatile Route Target;
            public Pump() { thread = new Thread(Run) { IsBackground = true, Name = "VisionDesk wheel" }; }
            public bool Alive { get { return !stop && thread.IsAlive; } }
            public bool Begin()
            {
                thread.Start();
                return ready.Task.Wait(1500) && ready.Task.Result;
            }
            public void End()
            {
                stop = true;
                Target = null;
                uint id = threadId;
                if (id != 0) PostThreadMessage(id, WM_QUIT, H.Zero, H.Zero);
                if (thread.IsAlive) thread.Join(300);
            }
            H OnMouse(int code, H message, H packet)
            {
                if (code == 0 && message == (H)WM_MOUSEWHEEL && !stop)
                {
                    Route route = Target;
                    try { if (route != null && Forward(route, packet)) return (H)1; }
                    catch (Exception) { Target = null; }
                }
                return CallNextHookEx(H.Zero, code, message, packet);
            }
            void Run()
            {
                MouseHook cb = OnMouse;
                H hook = H.Zero;
                try
                {
                    Msg msg;
                    PeekMessage(out msg, H.Zero, 0, 0, 0); // Create our own queue before signalling readiness.
                    threadId = GetCurrentThreadId();
                    if (stop) return;
                    hook = SetWindowsHookEx(WH_MOUSE_LL, cb, GetModuleHandle(null), 0);
                    if (hook == H.Zero) return;
                    ready.TrySetResult(true);
                    while (!stop && GetMessage(out msg, H.Zero, 0, 0) > 0) { }
                }
                catch (Exception) { /* Unavailable hook: keep normal scrolling. */ }
                finally
                {
                    stop = true;
                    threadId = 0;
                    if (hook != H.Zero) UnhookWindowsHookEx(hook);
                    GC.KeepAlive(cb);
                    ready.TrySetResult(false);
                }
            }
        }

        Pump pump;
        Direction direction;
        long lastUse, retryAt;
        bool enabled;
        public bool Active { get { return enabled; } }
        public bool Unavailable {get{return enabled && Clock.ElapsedMilliseconds<retryAt;}}
        public bool Start()
        {
            if (DesktopSignals.IsRemote() || GetSystemMetrics(SM_CMONITORS) != 2) { Dispose(); return false; }
            enabled=true;
            return true;
        }
        bool EnsurePump(long now) {
            if (pump!=null && pump.Alive) return true;
            if (now<retryAt) return false;
            pump = new Pump();
            try { if (pump.Begin()) return true; }
            catch (Exception) { }
            pump.End();pump=null;retryAt=now+15000;
            return false;
        }
        public void Aim(int index)
        {
            if (!Active) return;
            long now = Clock.ElapsedMilliseconds;
            Route route=null;
            try { if(direction.Update(index, now))route=Resolve(index, now); }
            catch (Exception) { route=null; }
            if(route!=null && EnsurePump(now)){
                pump.Target=route;lastUse=now;
            }else if(pump!=null){
                pump.Target=null;
                if(index<0 || now-lastUse>1200){pump.End();pump=null;}
            }
        }
        public void Dispose()
        {
            enabled=false;retryAt=0;
            direction = new Direction();
            if (pump != null) { pump.End(); pump = null; }
        }
    }
}
