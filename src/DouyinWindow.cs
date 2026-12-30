using System;
using System.Drawing;
using System.Runtime.InteropServices;
using H = System.IntPtr;

namespace VisionDesk
{
    // For the Windows desktop client only. A browser tab's title, the pointer
    // position and the last active window are never used to choose a receiver.
    internal static class DouyinWindow
    {
        const uint GA_ROOT = 2, GW_OWNER = 4, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const string ClientImage = @"\douyin.exe";
        [ThreadStatic] static char[] image;
        static readonly int[] ModifiersAndButtons = { 0x10, 0x11, 0x12, 0x5B, 0x5C, 1, 2, 4, 5, 6 };

        [DllImport("user32.dll")] static extern H GetForegroundWindow();
        [DllImport("user32.dll")] static extern H GetAncestor(H window, uint flag);
        [DllImport("user32.dll")] static extern H GetWindow(H window, uint flag);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(H window);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(H window);
        [DllImport("user32.dll")] static extern bool IsIconic(H window);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(H window);
        [DllImport("user32.dll")] static extern bool GetClientRect(H window, out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(H window, ref Point point);
        [DllImport("user32.dll")] static extern H WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(H window, out uint pid);
        [DllImport("kernel32.dll")] static extern H OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(H process, uint flags, [Out] char[] file, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(H handle);
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct GuiInfo
        {
            public int Size, Flags;
            public H Active, Focus, Capture, Menu, Move, Caret;
            public Rect CaretRect;
        }

        public static bool IsClient(string exe)
        {
            return String.Equals(exe, "douyin", StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(exe, "douyin.exe", StringComparison.OrdinalIgnoreCase);
        }

        // Verify the actual file name independently from the host's mode check.
        internal static bool ClientPath(char[] path, int length)
        {
            if (path == null || length > path.Length || length <= ClientImage.Length) return false;
            int start = length - ClientImage.Length;
            for (int i = 0; i < ClientImage.Length; i++)
            {
                char c = path[start + i];
                if (c >= 'A' && c <= 'Z') c = (char)(c + ('a' - 'A'));
                if (c != ClientImage[i]) return false;
            }
            return true;
        }

        static bool VerifyProcess(uint pid)
        {
            H process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == H.Zero) return false;
            try
            {
                if (image == null) image = new char[1024];
                int length = image.Length;
                return QueryFullProcessImageName(process, 0, image, ref length) && ClientPath(image, length);
            }
            finally { CloseHandle(process); }
        }

        // Aim a little left of center to avoid the right-hand comments pane.
        // WM_MOUSEWHEEL carries signed 16-bit screen coordinates on both axes.
        internal static bool VideoPoint(Rectangle area, out Point point)
        {
            point = Point.Empty;
            if (area.Width < 320 || area.Height < 300) return false;
            long x = area.X + area.Width * 45L / 100;
            long y = area.Y + area.Height * 55L / 100;
            if (x != (short)x || y != (short)y) return false;
            point = new Point((int)x, (int)y);
            return true;
        }

        internal struct Hit
        {
            public H Window;
            public uint Pid;
            public Point At;
            public bool Matches(H front, H actual, H root, uint childPid)
            {
                return front != H.Zero && actual == front && root == front &&
                       Window != H.Zero && Pid != 0 && childPid == Pid;
            }
        }

        static bool Resolve(H front, out Hit hit)
        {
            hit = new Hit();
            if (front == H.Zero || GetForegroundWindow() != front || DesktopSignals.IsRemote() ||
                GetWindow(front, GW_OWNER) != H.Zero || IsIconic(front) ||
                !IsWindowEnabled(front) || !IsWindowVisible(front) || IsHungAppWindow(front) ||
                GetWindowThreadProcessId(front, out hit.Pid) == 0 || !VerifyProcess(hit.Pid)) return false;
            Rect client;
            Point origin = Point.Empty;
            if (!GetClientRect(front, out client) || !ClientToScreen(front, ref origin) ||
                !VideoPoint(new Rectangle(origin.X, origin.Y, client.Right, client.Bottom), out hit.At)) return false;
            hit.Window = WindowFromPoint(hit.At);
            uint childPid;
            return hit.Window != H.Zero && IsWindowVisible(hit.Window) && IsWindowEnabled(hit.Window) &&
                   GetWindowThreadProcessId(hit.Window, out childPid) != 0 &&
                   hit.Matches(front, GetForegroundWindow(), GetAncestor(hit.Window, GA_ROOT), childPid);
        }

        public static bool Ready(H foreground)
        {
            Hit hit;
            return Resolve(foreground, out hit);
        }

        internal static int WheelData(int step)
        {
            return step == 1 ? (-120 << 16) : step == -1 ? (120 << 16) : 0;
        }

        // A successful post means queued, not confirmed playback. Never retry
        // or fall back to global input if a window changes or rejects delivery.
        public static bool Turn(H foreground, int step)
        {
            int data = WheelData(step);
            Hit hit;
            if (data == 0 || !Resolve(foreground, out hit)) return false;
            var gui = new GuiInfo { Size = Marshal.SizeOf(typeof(GuiInfo)) };
            if (!GetGUIThreadInfo(0, ref gui) || gui.Active != foreground ||
                gui.Capture != H.Zero || gui.Menu != H.Zero || gui.Move != H.Zero ||
                (gui.Flags & 0x1f) != 0) return false; // caret, drag or menu in progress
            foreach (int key in ModifiersAndButtons) if (GetAsyncKeyState(key) < 0) return false;

            uint rootPid, childPid;
            if (DesktopSignals.IsRemote() || GetWindowThreadProcessId(foreground, out rootPid) == 0 ||
                rootPid != hit.Pid || WindowFromPoint(hit.At) != hit.Window ||
                GetWindowThreadProcessId(hit.Window, out childPid) == 0 ||
                !hit.Matches(foreground, GetForegroundWindow(), GetAncestor(hit.Window, GA_ROOT), childPid))
                return false;
            return WheelRouter.PostWheel(hit.Window, data, hit.At);
        }
    }
}
