using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace VisionDesk {
    internal partial class Host {
        protected override bool ShowWithoutActivation {get{return true;}}
        public void Prep() {
            ShowInTaskbar=false;
            Opacity=0;
            StartPosition=FormStartPosition.Manual;
            Location=new Point(-30000,-30000);
            Shown+=CheckOff;
        }
        async void CheckOff(object sender,EventArgs e){
            try{
                await Task.Delay(1300);
                if(master || sensor!=null || bound || !tray.Visible) throw new Exception("Startup guard or tray failed");
                self.Refresh();Console.WriteLine("Native window and tray, master OFF. WS {0:F2} MiB / private {1:F2} MiB.",self.WorkingSet64/1048576d,self.PrivateMemorySize64/1048576d);
                WindowState=FormWindowState.Minimized;
                await Task.Delay(800);
                if(Visible || timer.Enabled || sensor!=null||master)throw new Exception("Tray idle state failed");
                Console.WriteLine("Closed to tray with idle timer off, no camera, no hotkey.");
            } catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}
            finally{Close();}
        }
    }
    static class Startup{
        [STAThread]public static void Main(){
            try{
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using(var w=new Host()){w.Prep();Application.Run(w);}
                Console.WriteLine("Native exit completed.");
            }catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}
        }
    }
}
