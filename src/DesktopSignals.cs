using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VisionDesk
{
    internal static class DesktopSignals
    {
        private const int SM_REMOTESESSION = 0x1000;
        private const int SM_REMOTECONTROL = 0x2001;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] private static extern bool ProcessIdToSessionId(uint pid, out uint session);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        // Treat a console switch or disconnected session as remote. Third-party screen
        // sharing software can use the local console, so a hotkey is still required.
        public static bool IsRemote()
        {
            uint session;
            return GetSystemMetrics(SM_REMOTESESSION) != 0 ||
                   GetSystemMetrics(SM_REMOTECONTROL) != 0 ||
                   !ProcessIdToSessionId(GetCurrentProcessId(), out session) ||
                   WTSGetActiveConsoleSessionId() != session;
        }

        private static readonly HashSet<string> Meetings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Teams", "ms-teams", "Zoom", "Zoom Workplace", "Webex", "CiscoCollabHost", "wemeetapp", "DingTalkMeeting"
        };
        private static readonly HashSet<string> Games = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Stardew Valley", "StardewModdingAPI", "Terraria", "eldenring", "Cyberpunk2077", "cs2",
            "TslGame", "dota2", "r5apex", "League of Legends", "Overwatch", "GTA5", "GTA5_Enhanced",
            "ForzaHorizon5", "eurotrucks2", "acs", "FlightSimulator", "FlightSimulator2024", "VALORANT-Win64-Shipping"
        };
        private static readonly HashSet<string> NonGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp", "SystemSettings",
            "chrome", "msedge", "msedgewebview2", "firefox", "brave", "vivaldi", "opera", "opera_gx", "iexplore",
            "Arc", "Zen", "Chromium", "QQBrowser", "360chrome", "360se", "Steam", "steamwebhelper", "Discord",
            "wallpaper32", "wallpaper64", "obs64", "mstsc", "msrdc", "AnyDesk", "TeamViewer", "RustDesk",
            "Parsec", "Moonlight", "PowerPnt", "WINWORD", "Excel", "wpp", "wps", "Acrobat", "AcroRd32",
            "Code", "devenv", "WindowsTerminal", "vlc", "mpv", "PotPlayerMini64", "MediaPlayer", "Video.UI", "douyin"
        };

        // Only the classification and executable basename leave this component.
        internal static string Classify(string imagePath, bool fullScreen)
        {
            if (String.IsNullOrEmpty(imagePath)) return "work";
            string name = Path.GetFileNameWithoutExtension(imagePath);
            if (String.Equals(name, "VisionDesk", StringComparison.OrdinalIgnoreCase)) return "self";
            if (Meetings.Contains(name)) return "meeting";
            if (NonGames.Contains(name)) return "work";
            return Games.Contains(name) || fullScreen ||
                   imagePath.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0
                ? "game" : "work";
        }

        public static string Context(){
            string name; IntPtr h; return Context(out name,out h);
        }
        public static string Context(out string exeName, out IntPtr window)
        {
            exeName="";
            window = GetForegroundWindow();
            uint pid;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out pid) == 0) return "work";
            if (pid == GetCurrentProcessId()) return "self";
            IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == IntPtr.Zero) return "work";
            try
            {
                var path = new StringBuilder(2048);
                int length = path.Capacity;
                if (!QueryFullProcessImageName(process, 0, path, ref length)) return "work";
                Rect client;
                var corner = Point.Empty;
                var screen = Screen.FromHandle(window).Bounds;
                // Compare the client area, not the outer bounds of maximized windows.
                bool full = GetClientRect(window, out client) && ClientToScreen(window, ref corner) &&
                    Math.Abs(corner.X - screen.X) <= 2 && Math.Abs(corner.Y - screen.Y) <= 2 &&
                    Math.Abs(client.Right - screen.Width) <= 2 && Math.Abs(client.Bottom - screen.Height) <= 2;
                var image=path.ToString();
                exeName=Path.GetFileNameWithoutExtension(image);
                return Classify(image, full);
            }
            finally { CloseHandle(process); }
        }

        private static Screen[] OrderedScreens()
        {
            return Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToArray();
        }

        public static object[] Screens()
        {
            return OrderedScreens().Select(s => (object)new {
                x = s.Bounds.X, y = s.Bounds.Y, w = s.Bounds.Width, h = s.Bounds.Height, primary = s.Primary
            }).ToArray();
        }

        // Only the host's explicit, user-enabled hotkey handler may request a jump.
        public static bool Jump(int index)
        {
            var screens = OrderedScreens();
            if (screens.Length < 2 || index < 0 || index >= screens.Length || IsRemote()) return false;
            var target = screens[index].Bounds;
            return SetCursorPos(target.X + target.Width / 2, target.Y + target.Height / 2);
        }
    }
}
