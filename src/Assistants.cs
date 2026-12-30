using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VisionDesk {
    internal partial class Host {
        IGameGuideProvider guides;
        GuideUpdates updates;
        GuideWindow card;
        WheelRouter wheel;
        readonly GuideMotion motion=new GuideMotion();
        string detected="",showing="",frontType="";
        bool guideDirty,scrollFailed;
        long pageChangedAt,guideLoadedAt=-5000;
        int secondary=-1;
        Rectangle guideArea;
        bool ScreenTracking {get{return EnabledFeature("jump") || (EnabledFeature("scroll") && swipeSession==0 && secondary>=0 && frontType!="game" && frontType!="meeting");}}
        bool CanCalibrate {get{return EnabledFeature("jump") || EnabledFeature("scroll") || (EnabledFeature("guide") && cfg.GuideMotion);}}
        bool GuideOn {get{return Game && EnabledFeature("guide") && secondary>=0 && !quitting;}}
        bool GuideNeedsMotion {get{return GuideOn && cfg.GuideMotion && cfg.Calibrated;}}
        bool ForCalibration {get{return Work && CanCalibrate && page==1 && (Visible || test);}}
        static readonly string ExtraGuides=Path.Combine(Settings.Home,"Guides");

        void LoadGuides(bool force) {
            if(guides!=null && !force)return;
            string user=test?"":ExtraGuides;
            var built=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"guides");
            guides=new GuideCatalog(built,test?Path.Combine(built,"_test_empty"):user);
            guideLoadedAt=Now;
        }

        // Select the monitor opposite the game. Without an actual game window
        // (manual selection) place the card on the non-primary display.
        internal static int OtherScreen(Rectangle first,Rectangle second,bool firstPrimary,Point? gamePoint){
            if(first.Right>second.Left)return -1;
            if(gamePoint.HasValue){
                if(first.Contains(gamePoint.Value))return 1;
                if(second.Contains(gamePoint.Value))return 0;
            }
            return firstPrimary?1:0;
        }
        bool DetectDisplays(IntPtr gameWindow,bool keep){
            int old=secondary;
            Rectangle previous=guideArea;
            var pair=Screen.AllScreens;
            secondary=-1;guideArea=Rectangle.Empty;
            if(pair.Length==2){
                var l=pair[0].Bounds.Left<pair[1].Bounds.Left?pair[0]:pair[1];
                var r=l==pair[0]?pair[1]:pair[0];
                Point? gamePoint=null;
                if(gameWindow!=IntPtr.Zero)gamePoint=Screen.FromHandle(gameWindow).Bounds.Location;
                else if(keep && old>=0 && previous==(old==0?l:r).WorkingArea)gamePoint=(old==0?r:l).Bounds.Location;
                secondary=OtherScreen(l.Bounds,r.Bounds,l.Primary,gamePoint);
                if(secondary>=0)guideArea=(secondary==0?l:r).WorkingArea;
            }
            bool changed=old!=secondary || previous!=guideArea;
            if(changed)motion.Reset();
            return changed;
        }
        bool RefreshContext(){
            string oldMode=mode,oldId=detected,prior=frontType;
            bool useGuide=EnabledFeature("guide"), useWheel=EnabledFeature("scroll");
            if(!useGuide){detected="";if(page!=5)guides=null;}
            if(!cfg.On("auto") && !useGuide && !useWheel && !cfg.On("douyin"))return SetSwipeWindow(IntPtr.Zero);
            string exe;IntPtr window;
            string current=DesktopSignals.Context(out exe,out window);
            if(useGuide){
                LoadGuides(false);
                GameGuide match=string.IsNullOrEmpty(exe) || current=="meeting" || current=="self" ? null : guides.Find(exe);
                if(match!=null && match.Id!="general")current="game";
                if(current=="game")detected=match==null?"":match.Id;
                else if(current!="self" && cfg.On("auto"))detected="";
            }
            if(current!="self" && cfg.On("auto"))mode=current;
            frontType=current;
            bool changed=SetSwipeWindow(EnabledFeature("douyin") && Work && DouyinWindow.IsClient(exe)
                && DouyinWindow.Ready(window)?window:IntPtr.Zero);
            if(useWheel || useGuide)
                changed=DetectDisplays(current=="game"?window:IntPtr.Zero,Game && current!="game") || changed;
            return changed || oldMode!=mode || oldId!=detected || (useWheel && prior!=current);
        }
        GameGuide SelectedGuide(){
            if(guides==null)return null;
            string key=string.IsNullOrEmpty(cfg.GuideId)?detected:cfg.GuideId;
            return (string.IsNullOrEmpty(key)?null:guides.ById(key)) ?? guides.ById("general") ?? guides.All.FirstOrDefault();
        }
        int PageOf(GameGuide info){
            int n;
            return cfg.GuidePages.TryGetValue(info.Id,out n) && n>=0 && n<info.Pages.Length?n:0;
        }
        void StepGuide(int direction){
            GameGuide info=SelectedGuide();
            if(info==null || info.Pages.Length<=1)return;
            int n=(PageOf(info)+direction+info.Pages.Length)%info.Pages.Length;
            cfg.GuidePages[info.Id]=n;
            guideDirty=true;pageChangedAt=Now;
            if(!master)Save();
            if(card!=null)ShowCurrentPage();
            if(Visible && page==5)Invalidate();
        }
        void CloseGuide(){
            if(updates!=null){updates.Dispose();updates=null;}
            if(card!=null){
                var old=card;card=null;old.Dispose();
                // The shared WinForms buffer keeps the largest painted surface.
                // A high-DPI guide can be substantially larger than the dashboard.
                BufferedGraphicsManager.Current.Invalidate();
            }
            showing="";motion.Reset();
        }
        void OpenGuideLink(){
            if(test || card==null || !GuideOn || !LocalSession())return;
            var data=SelectedGuide();
            if(data==null || data.Id!=showing)return;
            if(!GuideLink.OpenOnClick(data.Pages[PageOf(data)].Url))Say(L.T("无法打开资料，请检查链接和默认浏览器。","Cannot open the page. Check the link and default browser."),true);
        }
        int GuideHintState{
            get{
                if(!motion.Bright)return 0;
                if(!motion.Tracking)return 1;
                if(!motion.Armed)return 2;
                if(motion.Progress>0)return motion.Tilt>0?3:4;
                return 5;
            }
        }
        string GuideHint(){
            if(!cfg.GuideMotion)return L.T("手动阅读 · 用卡片按钮或滚轮翻页","Use the card buttons or mouse wheel to turn pages.");
            if(!cfg.Calibrated)return L.T("手动阅读 · 请先在办公模式校准双屏","Calibrate both displays in Work mode for gestures.");
            switch(GuideHintState){
                case 0:return L.T("看向本屏提亮攻略卡","Look at this display to brighten the guide.");
                case 1:return L.T("请看向卡片中央，保持面部可见","Face the guide and keep your face in view.");
                case 2:return L.T("请平视卡片中央，回正后再翻页","Level your head before turning another page.");
                case 3:return L.T("保持低头片刻 · 下一页","Hold this tilt to advance.");
                case 4:return L.T("保持抬头片刻 · 上一页","Hold this tilt to go back.");
                default:return L.T("低头下一页 · 抬头上一页 · 保持约半秒","Tilt down for next, up for previous. Hold briefly.")+"  "+cfg.GuideTilt+"°";
            }
        }
        void ShowCurrentPage(){
            if(!GuideOn || test || guideArea.IsEmpty)return;
            var info=SelectedGuide();
            if(info==null || info.Pages.Length==0){CloseGuide();return;}
            if(card==null || card.IsDisposed){
                card=new GuideWindow();
                card.StepRequested+=delegate(int direction){if(GuideOn && LocalSession())StepGuide(direction);};
                card.DismissRequested+=delegate{if(cfg.On("guide"))Toggle("guide");};
                card.LinkRequested+=OpenGuideLink;
            }
            if(showing!=info.Id){showing=info.Id;motion.Reset();}
            int n=PageOf(info);
            var p=info.Pages[n];var uri=GuideLink.Check(p.Url);
            card.Present(guideArea,info.Name,p.Title,p.Text,uri==null?"":uri.Host,n,info.Pages.Length,!GuideNeedsMotion || motion.Bright,GuideHint());
        }
        void SyncAssistants(){
            bool canRoute=EnabledFeature("scroll") && Work && swipeSession==0 && cfg.Calibrated && secondary>=0 &&
                frontType!="game" && frontType!="meeting" && sensor!=null && !test && !quitting;
            if(!canRoute){
                if(wheel!=null){wheel.Dispose();wheel=null;}
                scrollFailed=false;
            } else if(wheel==null){
                wheel=new WheelRouter();
                scrollFailed=!wheel.Start();
                if(scrollFailed)Say(L.T("滚轮路由不可用，已保留原来的滚动行为。","Smart scrolling is unavailable. Normal scrolling stays on."));
            }
            if(GuideOn && !test){
                if(updates==null){
                    updates=new GuideUpdates(ExtraGuides);
                    LoadGuides(Now-guideLoadedAt>800);
                }
                if(!GuideNeedsMotion)motion.Reset();
                ShowCurrentPage();
            }else CloseGuide();
            if(!master){detected=frontType="";secondary=-1;guideArea=Rectangle.Empty;}
            if((!master || !cfg.On("guide")) && page!=5)guides=null;
        }
        void AssistSample(Sample frame){
            if(wheel==null && card==null)return;
            int aim=calibrating<0 && track.Valid(Now)?track.Target(cfg,Now):-1;
            if(wheel!=null){
                wheel.Aim(aim);
                if(wheel.Unavailable && !scrollFailed)Say(L.T("无法使用智能滚动，将保留原滚动行为。","Smart scrolling is unavailable. Normal scrolling stays on."));
                scrollFailed=!wheel.Active || wheel.Unavailable;
            }
            if(card!=null && GuideNeedsMotion){
                int prior=GuideHintState;
                int step=motion.Update(aim,secondary,frame.Present && frame.Smile>0 && calibrating<0,
                    frame.Yaw,frame.Pitch,secondary==0?cfg.Left.Value:cfg.Right.Value,
                    secondary==0?cfg.Right.Value:cfg.Left.Value,secondary==0?cfg.LeftPitch:cfg.RightPitch,cfg.GuideTilt,Now);
                if(motion.RequestBurst && sensor!=null)sensor.SampleGesture();
                if(step!=0)StepGuide(step);
                else if(prior!=GuideHintState)ShowCurrentPage();
            }
        }
        void ChooseGuide(){
            LoadGuides(false);
            GameGuide[] all=guides.All;
            string[] items=new string[all.Length+1];items[0]=L.T("自动匹配前台游戏","Match the active game");
            int picked=0;
            for(int i=0;i<all.Length;i++){
                items[i+1]=all[i].Name;
                if(all[i].Id==cfg.GuideId)picked=i+1;
            }
            MenuAt(items,picked,X+22,282,delegate(int i){
                cfg.GuideId=i==0?"":all[i-1].Id;Save();Apply();
            });
        }
        void GuideFolder(){
            if(test)return;
            IntPtr id=IntPtr.Zero;
            try{
                Directory.CreateDirectory(ExtraGuides);
                id=ILCreateFromPathW(ExtraGuides);
                if(id==IntPtr.Zero || SHOpenFolderAndSelectItems(id,0,IntPtr.Zero,0)!=0)throw new IOException();
            }catch{Say(L.T("无法打开自定义攻略目录。","Cannot open the custom guides folder."));}
            finally{if(id!=IntPtr.Zero)ILFree(id);}
        }
        void ReloadGuides(){
            LoadGuides(true);
            int count=guides.All.Length,issues=guides.Errors;
            if(master && !test)RefreshContext();
            Apply();
            Say(L.English?"Loaded "+count+" guides."+(issues>0?" Skipped "+issues+" invalid files.":""):"已加载 "+count+" 份攻略"+(issues>0?"，跳过 "+issues+" 个无效文件":""));
        }
    }
}
