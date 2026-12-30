using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace VisionDesk {
    internal partial class Host {
        internal void TestAssistants(string build){
            if(!test || master || sensor!=null)throw new Exception("startup");
            int checks=0;
            Action<bool,string> verify=delegate(bool ok,string label){ if(!ok)throw new Exception(label);checks++;};
            var old=new JavaScriptSerializer().Deserialize<Settings>("{\"Version\":1,\"Left\":-18,\"Right\":6,\"Switches\":{\"photos\":true,\"timer\":false}}");
            old.Normalize();
            verify(!old.On("scroll") && !old.On("guide") && old.GuideMotion,"new features opt-in");
            verify(old.Calibrated && old.On("photos") && !old.On("timer"),"old calibration, prefs");
            var l=new Rectangle(-2560,0,2560,1440);
            var r=new Rectangle(0,0,2560,1440);
            verify(OtherScreen(l,r,false,null)==0 && OtherScreen(l,r,true,null)==1,"default display");
            verify(OtherScreen(l,r,false,new Point(-100,150))==1 && OtherScreen(l,r,true,new Point(200,30))==0,"opposite game");
            verify(OtherScreen(r,new Rectangle(0,1440,2560,1440),true,null)<0,"reject stacked");
            foreach(var f in Feature.All)cfg.Switches[f.Key]=false;
            page=1;SetMaster(true);secondary=0;Toggle("scroll");
            verify(!bound && CanCalibrate && ForCalibration && !cfg.Calibrated,"scroll independent of jump");
            track.Update(new Sample{Present=true,Size=.3,Smile=.6,Yaw=-26,Pitch=-5},Now,cfg,true,false);
            FinishCalibration(0);track.Pause();
            track.Update(new Sample{Present=true,Size=.3,Smile=.6,Yaw=5,Pitch=4},Now,cfg,true,false);
            FinishCalibration(1);
            verify(cfg.Left==-26 && cfg.Right==5 && cfg.Calibrated && cfg.LeftPitch==-5 && cfg.RightPitch==4 && !bound,"independent dual calibration");
            Toggle("scroll");Toggle("guide");
            verify(CanCalibrate && !GuideOn && !ScreenTracking,"guide independent");
            Go(5);
            verify(guides.All.Length>=14 && guides.Errors==0,"shipped profiles");
            detected=guides.Find("StardewModdingAPI").Id;mode="game";Apply();
            verify(GuideOn && GuideNeedsMotion && !cfg.On("jump") && !cfg.On("scroll") && !bound,"guide only");
            GameGuide farmer=SelectedGuide();verify(farmer.Id=="stardew","autoselection");
            verify(farmer.Name==L.T("星露谷物语","Stardew Valley"),"localized guide");
            verify(L.History("笑容")==L.T("笑容","Smile") && L.History("OBS 请求失败，错误码 400")==L.T("OBS 请求失败，错误码 400","OBS request failed, code 400"),"legacy highlights");
            StepGuide(1);verify(PageOf(farmer)==1,"next");
            cfg.GuideId="cs2";verify(SelectedGuide().Id=="cs2" && PageOf(SelectedGuide())==0,"manual game");
            StepGuide(-1);verify(PageOf(SelectedGuide())==SelectedGuide().Pages.Length-1,"wrap previous");
            cfg.GuideId="";verify(PageOf(SelectedGuide())==1,"restore bookmarked page");
            StepGuide(-1);
            var persisted=new JavaScriptSerializer().Serialize(cfg);
            var roundtrip=new JavaScriptSerializer().Deserialize<Settings>(persisted);
            roundtrip.Normalize();verify(roundtrip.GuidePages["cs2"]==2 && roundtrip.On("guide"),"bookmark persisted");
            cfg.GuideMotion=false;verify(GuideOn && !GuideNeedsMotion,"manual guide without camera");
            cfg.GuideMotion=true;remote=true;Apply();
            verify(!GuideOn && !ScreenTracking && !bound && wheel==null && card==null,"remote pause");
            remote=false;mode="meeting";Apply();
            verify(!GuideOn && !GuideNeedsMotion && !bound && wheel==null,"meeting");
            SetMaster(false);verify(!GuideOn && !ScreenTracking && wheel==null && updates==null && sensor==null && card==null,"shutdown");
            var p=farmer.Pages[0];
            using(var panel=new GuideWindow()){
                var off=new Rectangle(-30000,-30000,1920,1040);
                foreach(bool bright in new[]{true,false}){
                    panel.Present(off,farmer.Name,p.Title,p.Text,GuideLink.Check(p.Url).Host,0,farmer.Pages.Length,bright,
                        bright?L.T("低头下一页，抬头上一页 · 保持片刻后回正","Tilt down to advance or up to go back. Hold briefly, then level your head."):L.T("看向本屏提亮攻略卡","Look at this screen to brighten the card."));
                    using(var image=new Bitmap(panel.Width,panel.Height)){
                        panel.DrawToBitmap(image,panel.ClientRectangle);
                        image.Save(Path.Combine(build,bright?"StardewGuide.png":"StardewGuideDim.png"),ImageFormat.Png);
                    }
                }
            }
            Console.WriteLine("PASS: {0} integration checks, preferences, calibration, game selection, bookmarks and shutdown.",checks);
        }
    }
}
