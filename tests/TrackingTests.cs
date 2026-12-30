// From tests, with the .NET Framework C# compiler:
// csc /nologo /codepage:65001 /unsafe /r:System.Web.Extensions.dll /out:TrackingTests.exe ..\src\Language.cs ..\src\Settings.cs ..\src\Net.cs TrackingTests.cs
// All samples and milliseconds are synthetic. No model, device or preferences file is opened.
using System;
using System.Collections.Generic;

namespace VisionDesk
{
    internal static class TrackingTests
    {
        private static int checks;

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Tracking: " + name);
            checks++;
        }

        private static Settings Fresh()
        {
            var settings = new Settings();
            settings.Normalize();
            return settings;
        }

        private static Sample Face(double yaw = 0, double pitch = 0, double size = .25, double jaw = .06, double smile = .76)
        {
            return new Sample { Present = true, Size = size, Yaw = yaw, Pitch = pitch, Jaw = jaw, Smile = smile };
        }

        private static void Defaults()
        {
            var s = Fresh();
            var keys = new HashSet<string>();
            foreach (var feature in Feature.All)
            {
                Check(keys.Add(feature.Key), "unique feature " + feature.Key);
                Check(s.Switches.ContainsKey(feature.Key) && s.On(feature.Key) == feature.Default,
                    "normalized initial state for " + feature.Key);
            }
            Check(s.On("timer") && s.On("auto") && s.On("warn"), "default timer, mode and capacity warning");
            foreach (var key in new[] { "jump", "posture", "moments", "obs", "photos" })
                Check(keys.Contains(key) && !s.On(key), "initially opt-in: " + key);
            Check(!s.On("unknown") && !keys.Contains("lock"), "unknown switches have no actions");
            Check(s.Mode == "work" && s.Eco && !s.Calibrated && s.Limit == 100, "starting mode, energy and capacity");
            var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
            var state=Fresh();state.Limit=429;state.Switches["photos"]=true;
            state.Left=-25;state.Right=4;state.Size=.25;state.Eco=false;
            string json=serializer.Serialize(state);
            var restored=serializer.Deserialize<Settings>(json);restored.Normalize();
            Check(restored.On("photos") && !restored.Eco && restored.Limit==429 && restored.Calibrated && restored.Size==.25,"preference round trip");
            Check(!json.Contains("master") && !json.Contains("password"),"no persisted master or OBS password");
            s.Switches["timer"] = false;
            s.Switches.Remove("auto");
            s.Mode = "invalid";
            s.Limit = -1;
            s.CameraName = null;
            s.History.Add(null);
            for (int i = 0; i < 103; i++) s.History.Add(new Mark { Label = i.ToString() });
            s.Normalize();
            Check(!s.On("timer") && s.On("auto"), "respect opt-out while filling missing switches");
            Check(s.Mode == "work" && s.Limit == 100 && s.CameraName == "", "repair invalid values");
            Check(s.History.Count == 100 && s.History[0].Label == "0" && s.History[99].Label == "99", "keep newest 100 valid marks");
            s.Switches = null;
            s.History = null;
            s.Normalize();
            Check(s.On("timer") && !s.On("photos") && s.History.Count == 0, "absent preference groups");
        }

        private static void Presence()
        {
            var s = Fresh();
            var t = new Tracking();
            var absent = new Sample();
            Check(!t.Valid(0) && !t.Present(0), "no initial presence");
            t.Update(Face(), 100, s, true, false);
            Check(t.Elapsed == 0 && t.Valid(100), "first frame starts a new interval");
            t.Update(Face(), 500, s, true, false);
            t.Update(absent, 700, s, true, false);
            Check(t.Elapsed == 400 && !t.Valid(700), "missing face invalidates actions and immediately pauses counting");
            Check(t.Present(2899) && !t.Present(2900), "short presence grace period only");
            t.Update(absent, 3500, s, true, false);
            t.Update(Face(), 9000, s, true, false);
            Check(t.Elapsed == 400 && t.Since == 9000, "do not count time away");
            t.Update(Face(), 9450, s, true, false);
            Check(t.Elapsed == 850, "timer resumes on connected frames");
            t.Update(Face(), 15000, s, true, false);
            Check(t.Elapsed == 850 && t.Since == 15000, "long capture gap is not counted");
            s.Switches["timer"] = false;
            t.Update(Face(), 15400, s, true, false);
            Check(t.Elapsed == 850, "timer disabled");
            s.Switches["timer"] = true;
            t.Pause();
            Check(t.Elapsed == 850 && !t.Valid(15400) && !t.Present(15400), "pause clears live state without erasing totals");
            t.Update(Face(), 15700, s, true, false);
            t.Update(Face(), 15900, s, true, false);
            Check(t.Elapsed == 1050, "resume starts a fresh interval");
        }

        private static void Screens()
        {
            var s = Fresh();
            s.Switches["jump"] = true;
            var t = new Tracking();
            t.Update(Face(-18), 0, s, true, false);
            Check(t.Target(s, 300) == -1, "uncalibrated");
            s.Left = -18;
            s.Right = -13;
            Check(!s.Calibrated && t.Target(s, 300) == -1, "targets too close");
            s.Right = 16;
            Check(t.Target(s, 299) == -1 && t.Target(s, 300) == 0, "minimum presence then left display");
            Check(t.Target(s, 1350) == -1, "stale frames cannot move a pointer");
            t.Update(Face(16), 2000, s, true, false);
            Check(t.Target(s, 2300) == 1, "right display");
            s.Left = 16;
            s.Right = -18;
            Check(t.Target(s, 2300) == 0, "calibration also handles a reversed camera axis");
            t.Update(Face(-1), 4000, s, true, false);
            Check(t.Target(s, 4300) == -1, "ambiguous central direction");
            t.Update(Face(72), 6000, s, true, false);
            Check(t.Target(s, 6300) == -1, "far outside both target angles");
            t.Update(Face(16), 8000, s, true, false);
            t.Update(new Sample(), 8400, s, true, false);
            Check(t.Target(s, 8400) == -1, "no display when face disappears");
        }

        private static void PresenceOnlyFrames()
        {
            var s = Fresh();
            s.Left = -18;
            s.Right = 0;
            s.Size = .25;
            s.Switches["posture"] = s.Switches["jump"] = s.Switches["moments"] = true;
            var t = new Tracking();
            var partial = new Sample { Present = true, Size = .45 };
            t.Update(Face(yaw: -18, pitch: -30), 0, s, true, false);
            t.Update(partial, 500, s, true, false);
            t.Update(partial, 1000, s, true, false);
            Check(t.Present(1300) && t.Elapsed == 1000, "presence-only frames count toward time");
            Check(!t.Valid(1300) && t.Target(s, 1300) == -1, "no target or stale pose without mesh");
            Check(t.BadSince == -1, "presence-only sample clears pending posture reminder");
            t.Update(Face(yaw: 0), 1500, s, true, false);
            Check(t.Valid(1800) && t.Target(s, 1800) == 1 && t.Yaw == 0, "face details resume without old yaw");
            t.Update(Face(jaw: .4), 2000, s, false, true);
            t.Update(partial, 2100, s, false, true);
            Check(!t.Update(Face(jaw: .4), 2300, s, false, true), "lost details cancel pending marker");
        }

        private static void Posture()
        {
            var s = Fresh();
            var t = new Tracking();
            t.Update(Face(size: .5), 0, s, true, false);
            Check(!t.Bad(s) && t.BadSince == -1, "no baseline");
            s.Size = .25;
            s.Pitch = 0;
            t.Update(Face(size: .5), 250, s, true, false);
            Check(t.BadSince == -1, "posture is opt-in");
            s.Switches["posture"] = true;
            t.Update(Face(size: .5), 500, s, true, false);
            t.Update(Face(size: .5), 1000, s, true, false);
            Check(t.Bad(s) && t.BadSince == 500, "sustained forward lean");
            t.Update(Face(), 1300, s, true, false);
            t.Update(Face(), 1600, s, true, false);
            Check(!t.Bad(s) && t.BadSince == -1, "recovery after smoothing");
            t.Update(Face(pitch: -25), 3100, s, true, false);
            Check(t.BadSince == 3100, "head lowered");
            t.Update(Face(pitch: -25), 3400, s, false, true);
            Check(t.BadSince == -1, "no work reminder during game");
            t.Update(Face(pitch: -25), 3700, s, true, false);
            t.Update(new Sample(), 4000, s, true, false);
            Check(t.BadSince == -1, "no reminder after leaving");
        }

        private static void Moments()
        {
            var s = Fresh();
            var t = new Tracking();
            var open = Face(jaw: .4);
            var neutral = Face();
            t.Update(neutral, 0, s, false, true);
            t.Update(open, 200, s, false, true);
            Check(!t.Update(open, 400, s, false, true), "game markers disabled by default");
            s.Switches["moments"] = true;
            t.Update(open, 600, s, true, false);
            Check(!t.Update(open, 800, s, true, false), "no game marker at work");
            Check(!t.Update(open, 1000, s, false, true) && !t.Update(open, 1159, s, false, true), "debounce");
            Check(t.PendingMark, "only a pending highlight needs a candidate image");
            Check(t.Update(open, 1160, s, false, true), "sustained jaw opening marks once");
            Check(!t.PendingMark, "a held expression no longer needs a candidate image");
            bool repeated = false;
            for (int at = 2160; at <= 28160; at += 1000)
                repeated |= t.Update(open, at, s, false, true);
            Check(!repeated, "held expression must not retrigger even after cooldown");
            t.Update(neutral, 28360, s, false, true);
            t.Update(open, 28560, s, false, true);
            Check(t.Update(open, 28760, s, false, true), "neutral expression re-arms");
            t.Update(neutral, 28960, s, false, true);
            t.Update(open, 29160, s, false, true);
            Check(!t.Update(open, 29360, s, false, true), "re-armed but still on cooldown");
            Check(!t.PendingMark, "avoid image copies during cooldown");
            t.Pause();
            t.Update(neutral, 53000, s, false, true);
            t.Update(open, 53500, s, false, true);
            Check(!t.Update(open, 53759, s, false, true), "pause cannot bypass cooldown");
            Check(t.PendingMark, "request the image before the first eligible sample");
            Check(t.Update(open, 53760, s, false, true), "25 second cooldown boundary");

            t = new Tracking();
            t.Update(neutral, 0, s, false, true);
            t.Update(Face(smile: .98), 200, s, false, true);
            Check(!t.Update(Face(smile: .98), 400, s, false, true), "default smile threshold excludes .98");
            t.Update(Face(smile: 1.01), 600, s, false, true);
            Check(t.Update(Face(smile: 1.01), 800, s, false, true), "default smile threshold includes 1.01");
            t = new Tracking();
            s.Mouth = .72;
            var smile = Face(smile: .875);
            t.Update(neutral, 0, s, false, true);
            t.Update(smile, 200, s, false, true);
            t.Update(new Sample(), 300, s, false, true);
            Check(!t.Update(smile, 500, s, false, true), "absence cancels pending marker");
            t.Update(smile, 700, s, false, true);
            t.ResetTrigger();
            Check(!t.Update(smile, 900, s, false, true), "manual reset clears pending marker");
            Check(t.Update(smile, 1100, s, false, true), "smile uses calibrated mouth width");
        }

        public static void Main()
        {
            Defaults();
            Presence();
            Screens();
            PresenceOnlyFrames();
            Posture();
            Moments();
            Console.WriteLine("Tracking: {0} synthetic checks passed", checks);
        }
    }
}
