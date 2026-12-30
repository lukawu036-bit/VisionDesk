using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
namespace VisionDesk {
    internal partial class Host {
        internal void VerifyUI(string dir) {
            if(!test || master || sensor!=null)throw new Exception("startup");
            Usage();
            using(var icon=new Bitmap(64,64)){
                using(var canvas=Graphics.FromImage(icon))MakeIcon(canvas);
                using(var s=new MemoryStream()){
                    icon.Save(s,ImageFormat.Png);
                    using(var w=new BinaryWriter(File.Create(Path.Combine(dir,"VisionDesk.ico")))){
                        w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)1);
                        w.Write((byte)64);w.Write((byte)64);w.Write((ushort)0);
                        w.Write((ushort)1);w.Write((ushort)32);w.Write((int)s.Length);w.Write(22);w.Write(s.ToArray());
                    }
                }
            }
            foreach(int i in new[]{0,1,2,3,4,5,6,7,8}){
                page=i==8?5:i%6;
                var size=i==6 || i==8?new Size(905,600):i==7?new Size(1510,980):new Size(1060,704);
                using(var bmp=new Bitmap(size.Width,size.Height)){
                    using(var canvas=Graphics.FromImage(bmp))Draw(canvas,size);
                    bmp.Save(Path.Combine(dir,"Page"+i+".png"));
                    if(i==0){
                        foreach(var f in Feature.All){
                            var item=hits.Last(z=>z.Caption==f.Name);
                            bool old=cfg.On(f.Key);item.Click();
                            if(cfg.On(f.Key)==old || master || sensor!=null)throw new Exception("Toggle "+f.Key);
                            item.Click();
                        }
                        var powerHit=hits.Single(z=>z.Caption==L.T("总开关","Master"));
                        powerHit.Click();if(!master)throw new Exception("on");
                        CheckUsage(89L*1048576,false);
                        if(tier!=0)throw new Exception("below warning threshold");
                        CheckUsage(90L*1048576,false);
                        if(tier!=1 || !notice.Contains("90%"))throw new Exception("warning threshold");
                        CheckUsage(100L*1048576,false);
                        if(tier!=2 || !notice.Contains(L.T("暂停新增","Saving paused")))throw new Exception("full threshold");
                        CheckUsage(0,false);
                        if(tier!=0)throw new Exception("quota reset");
                        cfg.Switches["warn"]=false;
                        notice="";
                        CheckUsage(95L*1048576,true);
                        if(tier!=2 || notice!="")throw new Exception("disabled notification");
                        cfg.Switches["warn"]=true;tier=0;
                        powerHit.Click();if(master||sensor!=null||bound)throw new Exception("off");
                        noticeUntil=0;
                    }
                    foreach(var item in hits) if(item.Area.Right*scale>size.Width+.1 || item.Area.Bottom*scale>size.Height+.1)throw new Exception(item.Caption);
                }
            }
            Console.WriteLine("UI: 9 renders, 10 independently toggled features, 5 capacity checks, master off/on/off (no camera).");
            TestAssistants(dir);
        }
    }
    class Layout {
        [STAThread]static void Main(string[] args){
            Application.EnableVisualStyles();
            try{if(L.English!=(args[1]=="en-US"))throw new Exception("Package language mismatch");using(var h=new Host(true))h.VerifyUI(args[0]);}
            catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);Environment.ExitCode=1;}
        }
    }
}
