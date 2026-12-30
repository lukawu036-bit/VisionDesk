// Build with src/GuideWindow.cs, src/Language.cs, System.Drawing and System.Windows.Forms.
// Exercises only this test's own off-screen form, never the user's input devices.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VisionDesk
{
    static class GuideWindowTest
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr w, int index);
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Guide = "从营地往北走，经过木桥后沿河岸向东。看到石拱门时先别进洞，右侧松树下有一只补给箱。\n\n带上火把和两组绳索。穿过瀑布后的石阶，沿蓝色路标上山，在瞭望台旁点亮第二座灯塔。";
        const string Hint = "转头查看攻略，回到主屏后卡片自动调暗。";

        static void Check(bool valid, string reason)
        {
            if (!valid) throw new Exception(reason);
        }
        static T Field<T>(GuideWindow card, string name)
        {
            return (T)typeof(GuideWindow).GetField(name,Private).GetValue(card);
        }
        static IntPtr MessageToCard(GuideWindow card, int id, int wp, int lp)
        {
            var args = new object[] { Message.Create(card.Handle, id, (IntPtr)wp, (IntPtr)lp) };
            typeof(GuideWindow).GetMethod("WndProc", Private).Invoke(card,args);
            return ((Message)args[0]).Result;
        }
        static int ButtonPoint(GuideWindow card, int id)
        {
            var r = Field<RectangleF[]>(card, "targets")[id];
            float zoom = Field<float>(card,"zoom");
            return ((int)((r.Y+r.Height/2)*zoom) << 16) | (int)((r.X+r.Width/2)*zoom);
        }
        static void Click(GuideWindow card, int id)
        {
            int lp = ButtonPoint(card,id);
            MessageToCard(card,0x201,1,lp);
            MessageToCard(card,0x202,0,lp);
        }
        static void Draw(GuideWindow card, Rectangle area, bool bright)
        {
            card.Present(area,"山海旅记","穿过北岸林地，点亮灯塔",Guide,"guide.example.org",2,8,bright,Hint);
            // A simulated 4K screen may be larger than the test host's virtual desktop.
            // Check the full card outline as well as the native window size. WinForms
            // can clamp the HWND to the host limit after the outline is centered.
            Size outline;
            using (var g = card.CreateGraphics()) outline = Rectangle.Round(card.Region.GetBounds(g)).Size;
            Size limit = SystemInformation.MaxWindowTrackSize;
            var layout = new Rectangle(card.Location, outline);
            string details = String.Format(" area={0}, layout={1}, native={2}, limit={3}", area, layout, card.Bounds, limit);
            Check(area.Contains(card.Bounds) && area.Contains(layout), "Window outside work area" + details);
            Check(card.Width == outline.Width || card.Width == Math.Min(outline.Width,limit.Width), "Unexpected width" + details);
            Check(card.Height == outline.Height || card.Height == Math.Min(outline.Height,limit.Height), "Unexpected height" + details);
            Check(Math.Abs(layout.Left*2+layout.Width-area.Left*2-area.Width)<=1, "Horizontal center" + details);
            Check(Math.Abs(layout.Top*2+layout.Height-area.Top*2-area.Height)<=1, "Vertical center" + details);
            if (card.Size != outline) Console.WriteLine("Native host size cap:" + details);
        }

        [STAThread]
        static void Main(string[] args)
        {
            try { Verify(args); }
            catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode=1; }
        }
        static void Verify(string[] args)
        {
            Application.EnableVisualStyles();
            int steps = 0, links = 0, dismiss = 0, activated = 0, invalidations = 0;
            using (var card = new GuideWindow())
            {
                var area = new Rectangle(-30000,-30000,1920,1040);
                card.Activated += delegate { activated++; };
                card.StepRequested += d => steps += d;
                card.LinkRequested += () => links++;
                card.DismissRequested += () => dismiss++;
                card.Invalidated += delegate { invalidations++; };
                IntPtr before = GetForegroundWindow();
                Action<string> checkFocus = stage => {
                    Console.WriteLine("{0} activation events={1}, foreground same={2}, focused={3}, selfForeground={4}",
                        stage, activated, GetForegroundWindow()==before, card.ContainsFocus, GetForegroundWindow()==card.Handle);
                };
                Draw(card,area,true);
                Application.DoEvents();
                checkFocus("show");
                int style = GetWindowLong(card.Handle,-20);
                Check((style & 0x08000080)==0x08000080 && (style & 0xc0000)==0 && !card.ShowInTaskbar,"No-activate style");
                Check(MessageToCard(card,0x21,0,0)==(IntPtr)3,"MA_NOACTIVATE");
                using (var image = new Bitmap(card.Width,card.Height))
                {
                    card.DrawToBitmap(image,card.ClientRectangle);
                    image.Save(args[0],ImageFormat.Png);
                }
                int old = invalidations;
                for (int i=0;i<100;i++) Draw(card,area,true);
                Check(old==invalidations,"Unchanged frame repainted");
                checkFocus("repaint");
                Click(card,1); Check(steps==-1,"Previous"); checkFocus("click");
                Click(card,2); Check(steps==0,"Next");
                Click(card,3); Click(card,4);
                Check(links==1 && dismiss==1 && card.Visible,"Link and dismiss");
                MessageToCard(card,0x20a,-120 << 16,0);
                Check(steps==1,"Wheel");
                Draw(card,area,false);
                checkFocus("wheel");
                Check(invalidations>old,"Theme did not refresh");
                MessageToCard(card,0x201,1,ButtonPoint(card,3));
                card.Present(area,"Game",new string('长',32),Guide,"new.example.org",3,8,true,Hint);
                MessageToCard(card,0x202,0,ButtonPoint(card,3));
                Check(links==1,"On mouse-up a different page opened its own link");
                using (var text = new Bitmap(card.Width,card.Height)) card.DrawToBitmap(text,card.ClientRectangle);
                Check(GetForegroundWindow()==before && activated==0 && !card.ContainsFocus,"Unexpected activation");
                foreach (var screen in new[]{new Size(640,480),new Size(1280,680),new Size(1080,1920),new Size(3840,2110)})
                {
                    var work = new Rectangle(new Point(-30000,-30000),screen);
                    Draw(card,work,true);
                    card.Present(work,"Game","Title",new string('长',620),"",0,1,false,Hint);
                    Check(work.Contains(card.Bounds) && Field<RectangleF[]>(card,"targets")[3].IsEmpty,"Long text or empty URL");
                    Click(card,1); Click(card,2);
                    Check(steps==1 && links==1 && activated==0,"Disabled navigation or activation");
                    Click(card,6); Check(Field<int>(card,"first")>0,"Overflow down");
                    Click(card,5); Check(Field<int>(card,"first")==0,"Overflow up");
                }
            }
            Console.WriteLine("PASS non-activating form, navigation, overflow, no-op updates and positioning.");
        }
    }
}
