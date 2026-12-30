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
            verify(!old.On("douyin") && !old.On("scroll") && !old.On("guide") && old.GuideMotion && old.GuideTilt==8,"opt-in and legacy defaults");
            old.GuideTilt=2;old.Normalize();verify(old.GuideTilt==8,"bad sensitivity restored");
            verify(old.Calibrated && old.On("photos") && !old.On("timer"),"old calibration, prefs");
            var l=new Rectangle(-2560,0,2560,1440);
            var r=new Rectangle(0,0,2560,1440);
            verify(OtherScreen(l,r,false,null)==0 && OtherScreen(l,r,true,null)==1,"default display");
            verify(OtherScreen(l,r,false,new Point(-100,150))==1 && OtherScreen(l,r,true,new Point(200,30))==0,"opposite game");
            verify(OtherScreen(r,new Rectangle(0,1440,2560,1440),true,null)<0,"reject stacked");
            foreach(var f in Feature.All)cfg.Switches[f.Key]=false;
            var dummy=new IntPtr(123);
            Toggle("douyin");SetMaster(true);
            verify(SwipeEnabled && swipeSession==0 && !cfg.Calibrated,"await client without screen calibration");
            SetSwipeWindow(dummy);Apply();
            int session=swipeSession;
            verify(session!=0 && !practicing && activeSwipeWindow==dummy && sensor==null,"isolated active session");
            swipe.Update(1,.5,.5,.2,0);swipe.Update(1,.5,.5,.2,200);
            SetSwipeWindow(IntPtr.Zero);Apply();
            verify(swipeSession==0 && !swipe.Armed,"window lost");
            SetSwipeWindow(dummy);Apply();
            verify(swipeSession!=0 && swipeSession!=session,"in-flight observations invalidated");
            mode="meeting";Apply();
            verify(swipeSession==0 && !SwipeEnabled,"meeting disables swipes");
            mode="game";Apply();
            verify(!SwipeEnabled && swipeSession==0,"gaming disables swipes");
            mode="work";SetSwipeWindow(dummy);Apply();
            remote=true;Apply();
            verify(!SwipeEnabled && swipeSession==0,"remote disables swipes");
            remote=false;SetSwipeWindow(dummy);Apply();Toggle("douyin");
            verify(swipeSession==0 && master && !SwipeEnabled,"feature off");
            Toggle("douyin");SetSwipeWindow(dummy);Apply();SetMaster(false);
            verify(swipeSession==0 && !SwipeEnabled && swipeWindow==IntPtr.Zero,"master off");
            Toggle("douyin");
            page=1;SetMaster(true);secondary=0;Toggle("scroll");
            verify(!bound && CanCalibrate && ForCalibration && !cfg.Calibrated,"scroll independent of jump");
            Func<double,double,Sample> pose=(yaw,pitch)=>new Sample{Present=true,Size=.3,Smile=.6,Yaw=yaw,Pitch=pitch};
            Action<int,double,double> record=(side,yaw,pitch)=>{
                track.Pause();Calibrate(side);
                long t=Now;
                var current=pose(yaw,pitch);
                calibration.Add(pose(yaw-1,pitch+1),t-500);
                calibration.Add(pose(yaw+1,pitch-1),t-250);
                calibration.Add(current,t);
                track.Update(current,t,cfg,true,false);
                verify(CalibrationSamples==3,"three steady frames");
                FinishCalibration(side);
            };
            record(0,-26,-5);
            record(1,5,4);
            verify(cfg.Left==-26 && cfg.Right==5 && cfg.Calibrated && cfg.LeftPitch==-5 && cfg.RightPitch==4 && !bound,"independent dual calibration");
            record(0,4,-16);
            verify(cfg.Left==-26 && cfg.LeftPitch==-5 && cfg.Right==5,"reject overlapping calibration");
            var window=new CalibrationWindow();
            window.Add(pose(-20,0),0);window.Add(pose(-9,2),240);
            verify(window.Count(240)==1 && window.Unsteady(240),"unstable observation");
            window.Add(new Sample(),500);verify(window.Count(500)==0,"missing sample");
            window.Add(pose(-20,1),600);window.Add(pose(-20,3),790);window.Add(pose(-20,2),940);
            verify(!window.Commit(cfg,1,1700) && cfg.Right==5,"reject stale observations");
            window.Add(pose(Double.NaN,2),1750);verify(window.Count(1750)==0,"invalid values");
            track.Pause();
            // The tracker uses a negative start time for an unarmed direction.
            System.Threading.Thread.Sleep((int)Math.Max(0,350-Now));
            track.Update(pose(-26,-14),Now-320,cfg,true,false);
            track.Update(pose(-26,-14),Now,cfg,true,false);
            verify(PreviewTilt==9 && cfg.GuideTilt==8,"relative nod preview");
            noticeUntil=0;
            using(var capture=new Bitmap(1060,704)){
                using(var g=Graphics.FromImage(capture))Draw(g,capture.Size);
                capture.Save(Path.Combine(build,"CalibrationReady.png"),ImageFormat.Png);
                Calibrate(0);calibration.Add(pose(-26,-6),Now-250);calibration.Add(pose(-26,-5),Now);
                using(var g=Graphics.FromImage(capture))Draw(g,capture.Size);
                capture.Save(Path.Combine(build,"CalibrationProgress.png"),ImageFormat.Png);
                Calibrate(0);
            }
            verify(calibrating<0 && CalibrationSamples==0 && cfg.Left==-26,"cancel keeps values");
            Toggle("scroll");Toggle("guide");
            verify(CanCalibrate && !GuideOn && !ScreenTracking,"guide independent");
            Go(5);
            using(var capture=new Bitmap(1060,704)){
                using(var g=Graphics.FromImage(capture))Draw(g,capture.Size);
                foreach(int angle in new[]{6,10,13,8}){
                    hits.Find(z=>z.Caption==angle+"°").Click();
                    verify(cfg.GuideTilt==angle && !motion.Bright,"adjust sensitivity "+angle);
                }
            }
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
            roundtrip.Normalize();verify(roundtrip.GuidePages["cs2"]==2 && roundtrip.On("guide") && roundtrip.GuideTilt==8,"bookmark and sensitivity persisted");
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
