// Build from the VisionDesk directory with the .NET Framework C# compiler.
// csc /out:tests\SignalsTests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll src\DesktopSignals.cs tests\SignalsTests.cs
using System;
using System.Linq;

namespace VisionDesk
{
    internal static class SignalsTests
    {
        private static void Verify(bool pass, string test)
        {
            if (!pass) throw new Exception(test);
        }

        public static void Main()
        {
            foreach (string name in new[] { "Zoom", "Teams", "MS-Teams", "wemeetapp" })
                Verify(DesktopSignals.Classify(name + ".exe", true) == "meeting", name);
            foreach (string name in new[] { "explorer", "Chrome", "msedge", "Firefox", "PowerPnt", "mstsc", "Steam", "Douyin" })
                Verify(DesktopSignals.Classify(name + ".exe", true) == "work", name);
            Verify(DesktopSignals.Classify("VisionDesk.exe", true) == "self", "self");
            Verify(DesktopSignals.Classify("StardewModdingAPI.exe", false) == "game", "modded game");
            Verify(DesktopSignals.Classify(@"D:\SteamApps\Common\Sample\Sample.exe", false) == "game", "Steam game");
            Verify(DesktopSignals.Classify("", true) == "work", "missing name");
            Verify(DesktopSignals.Classify("Example.exe", true) == "game", "full screen");
            Verify(DesktopSignals.Classify("Example.exe", false) == "work", "windowed");
            Verify(new[] { "work", "game", "self", "meeting" }.Contains(DesktopSignals.Context()), "context");
            object[] screens = DesktopSignals.Screens();
            int previous = Int32.MinValue;
            foreach (var screen in screens)
            {
                var type = screen.GetType();
                var x = (int)type.GetProperty("x").GetValue(screen);
                Verify(x >= previous, "sort order");
                previous = x;
                Verify((int)type.GetProperty("w").GetValue(screen) > 0, "width");
                Verify((int)type.GetProperty("h").GetValue(screen) > 0, "height");
                Verify(type.GetProperty("primary").GetValue(screen) is bool, "primary");
            }
            // Only impossible indices. No input or user settings touched.
            Verify(!DesktopSignals.Jump(-1) && !DesktopSignals.Jump(Int32.MaxValue), "invalid screen");
            Console.WriteLine("PASS. Screens: {0}. Remote guard: {1}.", screens.Length, DesktopSignals.IsRemote());
        }
    }
}
