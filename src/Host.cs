using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer=System.Windows.Forms.Timer;
[assembly:System.Reflection.AssemblyVersion("0.5.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.5.0.0")]
[assembly:System.Reflection.AssemblyProduct("VisionDesk")]
namespace VisionDesk {
    internal partial class Host : Form {
        const int WM_HOTKEY=0x0312, HOT=0x5644;
        [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr w,int id,uint mod,uint key);
        [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr w,int id);
        readonly Settings cfg;
        readonly Tracking track=new Tracking();
        readonly PhotoStore photos;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Timer timer=new Timer();
        readonly bool test;
        readonly Process self=Process.GetCurrentProcess();
        long lastUsage,noticeUntil,arrival,lastRefresh,latestContext,shotRequested;
        long blockedBytes=-1;
        int blockedLimit;
        TimeSpan cpuTime;
        double cpu,mem;
        int tier,page,historyPage,calibrating=-1;
        long captureAt;
        string mode="work",notice="",password="";
        bool remote,master,bound,quitting,obsBusy,obsSaving,waiting,full,issue,hook;
        Task closing;
        Sensing sensor;
        NotifyIcon tray;
        ToolStripMenuItem power;
        CancellationTokenSource obs;
        long Now{get{return clock.ElapsedMilliseconds;}}
        bool Game{get{return mode=="game";}}
        bool Work{get{return mode=="work";}}
        bool EnabledFeature(string key){return master && !remote && cfg.On(key);}
        bool ActivePhoto{get{return EnabledFeature("photos") && mode!="meeting" && !full && !issue;}}
        public Host(bool testing=false){
            test=testing;
            cfg=test?new Settings():Settings.Load();
            cfg.Normalize();
            photos=new PhotoStore(Path.Combine(Settings.Home,"Photos"));
            mode=cfg.Mode;
            Text="VisionDesk";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode=AutoScaleMode.None;
            BackColor=Color.FromArgb(246,248,248);
            StartPosition=FormStartPosition.CenterScreen;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            SizeToDisplay();
            if(test)return;
            remote=DesktopSignals.IsRemote();
            var menu=new ContextMenuStrip();
            menu.Items.Add(L.T("打开控制台","Open dashboard"),null,delegate{Restore();});
            power=new ToolStripMenuItem(L.T("开启总开关","Turn on VisionDesk"),null,delegate{SetMaster(!master);});
            menu.Items.Add(power);
            menu.Items.Add(L.T("副屏攻略助手","Game guides"),null,delegate{Restore();Go(5);});
            menu.Items.Add(L.T("照片空间","Photos"),null,delegate{Restore();Go(3);});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("退出","Exit"),null,delegate{Close();});
            tray=new NotifyIcon{Text=L.T("VisionDesk · 已关闭","VisionDesk · Off"),Icon=Icon,ContextMenuStrip=menu,Visible=true};
            tray.DoubleClick+=delegate{Restore();};
            tray.BalloonTipClicked+=delegate{Restore();if(tier>0)Go(3);};
            timer.Interval=2500;
            timer.Tick+=Tick;
            timer.Start();
            try{SystemEvents.SessionSwitch+=SessionChanged;hook=true;}catch{}
            cpuTime=self.TotalProcessorTime;
            Usage();
            Shown+=delegate{RefreshPhotos();};
        }
        void SizeToDisplay(){
            float d;
            using(var g=CreateGraphics()) d=Math.Max(1,g.DpiX/96f);
            var a=Screen.FromControl(this).WorkingArea;
            float k=Math.Min(d,Math.Min((a.Width-28)/1060f,(a.Height-52)/704f));
            ClientSize=new Size((int)(1060*k),(int)(704*k));
            MinimumSize=new Size(Math.Min(905,a.Width-12),Math.Min(636,a.Height-8));
        }
        void SessionChanged(object sender,SessionSwitchEventArgs e){
            if(quitting||!IsHandleCreated)return;
            try{BeginInvoke((Action)delegate{
                bool suspend=e.Reason==SessionSwitchReason.RemoteConnect || e.Reason==SessionSwitchReason.ConsoleDisconnect ||
                e.Reason==SessionSwitchReason.RemoteDisconnect || e.Reason==SessionSwitchReason.SessionLock;
                CheckSession(suspend);
            });}catch(InvalidOperationException){}
        }
        void CheckSession(bool stop){
            if(test)return;
            bool next=DesktopSignals.IsRemote();
            if(next!=remote){remote=next;Invalidate();}
            if((stop||remote) && master){SetMaster(false);Say(L.T("会话已切换，感知已关闭","Session changed. VisionDesk is off."));}
        }
        // Frames may already be queued when Windows reports a session change.
        bool LocalSession(){
            if(quitting || !master)return false;
            CheckSession(false);
            return master && !remote;
        }
        void Restore(){
            Show();WindowState=FormWindowState.Normal;Activate();Apply();
        }
        protected override void OnResize(EventArgs e){
            base.OnResize(e);
            if(tray!=null && WindowState==FormWindowState.Minimized){
                Hide();calibrating=-1;ReleaseArt();Apply();
                BufferedGraphicsManager.Current.Invalidate();
            }
        }
        void UpdateTimer(){
            if(test || quitting)return;
            if(!Visible && !master && closing==null){timer.Stop();return;}
            bool preview=Visible && page==1 && Work && master && sensor!=null;
            timer.Interval=preview?300:master || closing!=null || Now<noticeUntil?850:3000;
            timer.Start();
        }
        void Usage(){
            self.Refresh();
            mem=self.WorkingSet64/1048576.0;
            var t=self.TotalProcessorTime;
            long now=Now;
            if(now>lastUsage+500)cpu=100*(t-cpuTime).TotalMilliseconds/((now-lastUsage)*Environment.ProcessorCount);
            lastUsage=now;cpuTime=t;
        }
        void Tick(object sender,EventArgs e){
            if(quitting)return;
            if(master || remote)CheckSession(false);
            if(closing!=null && closing.IsCompleted){
                closing=null;Apply();
                if(sensor==null && !Visible)BufferedGraphicsManager.Current.Invalidate();
            }
            if(master){
                if(calibrating>=0 && Now>=captureAt && (CalibrationSamples==3 || Now>=captureAt+3000)
                    && LocalSession())FinishCalibration(calibrating);
                if(card!=null && GuideNeedsMotion && motion.Expire(Now))ShowCurrentPage();
                if((cfg.On("auto") || cfg.On("guide") || cfg.On("scroll") || cfg.On("douyin")) &&
                    (cfg.On("douyin") || Now-latestContext>990)){
                    latestContext=Now;
                    if(RefreshContext())Apply();
                }
                if(updates!=null && updates.Consume(Now)){
                    LoadGuides(true);
                    RefreshContext();Apply();
                }
                if(guideDirty && Now-pageChangedAt>1800)Save();
                if(sensor!=null && Now-arrival>10500){SetMaster(false);Say(L.T("未收到画面，请检查摄像头权限或占用情况。","No camera feed. Check permissions and other apps."),true);}
                if(waiting && sensor==null && Now-shotRequested>10500){
                    waiting=false;Say(L.T("摄像头仍在关闭，已取消拍照，请稍后重试。","Camera is still stopping. Photo canceled. Try again later."));
                }
                if((cfg.On("photos") || cfg.On("warn")) && Now-lastRefresh>60000)RefreshPhotos();
            }
            if(Visible){
                bool usageDue=Now-lastUsage>=2900;
                bool expired=noticeUntil>0 && Now>=noticeUntil;
                if(expired)noticeUntil=0;
                if(usageDue)Usage();
                // Other pages repaint on actions, state changes and the usage
                // refresh. Only the dashboard and pose preview show live data.
                if(usageDue || expired || (sensor!=null && (page==0 || (page==1 && Work))))Invalidate();
            }
            UpdateTimer();
        }
        void Save(){guideDirty=false;if(!test && !cfg.Save()) Say(L.T("偏好无法写入本机，下次启动可能无法恢复。","Could not save preferences on this device."),true);}
        void Say(string text,bool notify=false){
            notice=text;noticeUntil=Now+4800;
            if(notify && tray!=null && !remote)tray.ShowBalloonTip(5000,"VisionDesk",text,ToolTipIcon.Info);
            UpdateTimer();Invalidate();
        }
        void ReleaseArt(){
            if(scene!=null){scene.Dispose();scene=null;}
            if(brand!=null){brand.Dispose();brand=null;}
        }
        void Go(int n){page=n;calibrating=-1;focus=hover=-1;noticeUntil=0;historyPage=0;if(n==3)RefreshPhotos();if(n!=0)ReleaseArt();if(n==5)LoadGuides(false);Apply();}
        void SetMaster(bool value){
            if(value && !test && DesktopSignals.IsRemote()){remote=true;Say(L.T("检测到远程会话，总开关保持关闭","Remote session detected. VisionDesk will stay off."));return;}
            if(value)remote=false;
            if(master==value)return;
            master=value;
            track.Pause();
            if(!master){calibration.Reset();CancelObs();password="";CancelShot();if(guideDirty)Save();}
            else{
                mode=cfg.Mode;
                if(!test)RefreshContext();
                RefreshPhotos();
            }
            if(power!=null)power.Text=value?L.T("关闭总开关","Turn off VisionDesk"):L.T("开启总开关","Turn on VisionDesk");
            Apply();
        }
        void Toggle(string key){
            cfg.Switches[key]=!cfg.On(key);
            if(key=="auto")mode=cfg.Mode;
            if(key=="obs" && !cfg.On(key)){CancelObs();password="";}
            if(key=="moments"){track.ResetTrigger();CancelObs();}
            if(key=="photos"){
                CancelShot();
                if(cfg.On(key)){RefreshPhotos();Say(L.T("允许手动拍照，并在游戏标记时保存一张照片","You can take photos. Game highlights also save a photo."));}
            }
            if(key=="warn"){tier=0;RefreshPhotos();}
            if((key=="posture" && !cfg.Size.HasValue || (key=="jump"||key=="scroll") && !cfg.Calibrated) && cfg.On(key)) Say(L.T("请前往「屏幕与坐姿」完成校准","Open Calibration to finish setup."));
            if(key=="guide" && cfg.On(key))Say(L.T("在「副屏攻略」选择游戏或跟随前台游戏自动匹配","Choose a game in Game guides or match the active game."));
            if(key=="douyin" && cfg.On(key))Say(L.T("手掌或单指先停稳，再上划或下划。可点「试手势」练习。","Hold a hand or finger still, then swipe. Use Try it to practice."));
            if((key=="guide" || key=="scroll" || key=="auto" || key=="douyin") && master && !test)RefreshContext();
            if(key=="obs" && cfg.On(key))Say(L.T("请前往「游戏时刻」检查 OBS 回放缓冲","Check the OBS replay buffer under Highlights."));
            if(key=="timer")track.Pause();
            Save();Apply();
        }
        void Apply(){
            SyncSwipe();
            bool jump=EnabledFeature("jump") && Work && cfg.Calibrated && DesktopSignals.Screens().Length==2;
            bool posture=EnabledFeature("posture") && Work;
            bool moment=EnabledFeature("moments") && Game;
            bool aim=(Work && ScreenTracking && cfg.Calibrated) || ForCalibration;
            bool detail=posture || moment || aim || GuideNeedsMotion;
            if(!Work || !(calibrating==2?EnabledFeature("posture"):CanCalibrate))calibrating=-1;
            bool analyze=EnabledFeature("timer") || detail;
            if(!ActivePhoto && waiting)CancelShot();
            bool capture=mode!="meeting" && (analyze || swipeSession!=0 || (waiting && ActivePhoto));
            if(!moment && obsSaving)CancelObs();
            if(Game==false)track.ResetTrigger();
            if(!capture && sensor!=null){
                var old=sensor;sensor=null;waiting=false;track.Pause();closing=old.Stop();
            }
            bool start=capture && sensor==null && closing==null && !test;
            if(start){
                if(!LocalSession())return;
                arrival=Now;track.Pause();sensor=new Sensing(this,Accept,Fail);
                if(waiting)sensor.Request(true);
            }
            if(sensor!=null){
                sensor.HandSession=swipeSession;
                sensor.Analyze=analyze;
                sensor.Detail=detail;
                sensor.Candidate=moment && ActivePhoto && track.PendingMark;
                sensor.Wide=(float)(cfg.Mouth>0.5?cfg.Mouth+0.15:0.99);
                sensor.Eco=cfg.Eco;
                if(start)sensor.Start(cfg.CameraName);
            }
            if(bound && (!jump || sensor==null)){UnregisterHotKey(Handle,HOT);bound=false;}
            if(!bound && jump && sensor!=null){
                bound=RegisterHotKey(Handle,HOT,0x4003,0x4A);
                if(!bound)Say(L.T("Ctrl + Alt + J 被其他程序占用，切屏暂不可用","Ctrl + Alt + J is in use. Move pointer is unavailable."));
            }
            SyncAssistants();
            if(tray!=null)tray.Text="VisionDesk · "+(master?ModeName(mode)+(sensor!=null?L.T(" · 摄像头使用中"," · Camera on"):L.T(" · 摄像头已关闭"," · Camera off")):L.T("总开关已关闭","Master switch off"));
            UpdateTimer();Invalidate();
        }
        void Fail(Sensing source,string msg){
            if(source!=sensor)return;
            SetMaster(false);Say(msg.Length>58?msg.Substring(0,58):msg,true);
        }
        void Accept(Sensing source,Sample s,Bitmap frame,bool manual){
            if(source!=sensor || !LocalSession())return;
            arrival=Now;
            if(s.HandSession!=0)AcceptSwipe(source,s);
            if(s.HandOnly || source!=sensor)return;
            bool marked=track.Update(s,Now,cfg,Work,Game);
            source.Candidate=Game && cfg.On("moments") && ActivePhoto && track.PendingMark;
            if(calibrating>=0 && arrival>=captureAt-1300)calibration.Add(s,arrival);
            AssistSample(s);
            if(track.BadSince>=0 && Now-track.BadSince>20000 && Now-track.LastWarn>180000){
                track.LastWarn=Now;Say(L.T("你已持续低头或前倾 20 秒，试试调整坐姿。","You’ve been leaning in or looking down for 20 seconds. Sit back and reset."),true);
            }
            bool requested=manual && waiting;
            if(requested)waiting=false;
            // One exposure can satisfy a manual request and a coincident marker.
            if(marked)Bookmark(s.Jaw>=0.29?"张嘴":"笑容",manual && !requested?null:frame);
            else if(requested && ActivePhoto && frame!=null)TakePhoto(frame);
            if(requested && !source.Analyze)Apply();
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==WM_HOTKEY && m.WParam.ToInt32()==HOT && bound && EnabledFeature("jump") && Work && sensor!=null) {
                int index=track.Target(cfg,Now);
                if(index>=0 && DesktopSignals.Screens().Length==2)DesktopSignals.Jump(index);
                else Say(L.T("朝向不明确，请转向目标屏幕再按快捷键","Face the target display, then try the shortcut again."));
                return;
            }
            base.WndProc(ref m);
        }
        void RefreshPhotos(){
            if(test)return;
            try{
                photos.Refresh();issue=false;
                // A JPEG can be larger than the few bytes left under the limit.
                // Keep writes paused until space is actually freed or the cap rises.
                if(photos.Bytes<blockedBytes || cfg.Limit>blockedLimit)blockedBytes=-1;
                full=blockedBytes>=0 || photos.Bytes>=cfg.Limit*1048576L;
                Quota();
            }
            catch{issue=true;Say(L.T("照片目录无法读取，已暂停写入。","Cannot read the photo folder. Saving paused."));}
            lastRefresh=Now;
            if(sensor!=null)sensor.Candidate=EnabledFeature("moments") && Game && ActivePhoto && track.PendingMark;
            if(waiting && !ActivePhoto){CancelShot();Apply();Say(full?L.T("空间不足，已取消拍照。","Not enough space. Photo canceled."):L.T("已取消拍照，请检查照片设置。","Photo canceled. Check photo settings."));}
        }
        void Quota(){CheckUsage(photos.Bytes,full);}
        void CheckUsage(long bytes,bool blocked){
            long cap=cfg.Limit*1048576L;
            int current=blocked || bytes>=cap?2:bytes*10>=cap*9?1:0;
            if(current>tier && EnabledFeature("warn")){
                Say(current==2?L.T("照片达到上限，已暂停新增。请打开照片空间清理。","Photo limit reached. Saving paused. Free space in Photos."):L.T("照片空间已使用 90% 以上，请及时清理。","Photo storage is at least 90% full. Free up some space."),true);
            }
            tier=master?current:0;
        }
        string TakePhoto(Bitmap frame){
            if(test || !ActivePhoto || frame==null || !LocalSession())return "";
            try{
                string path=photos.Save(frame,cfg.Limit);
                full=path==null || photos.Bytes>=cfg.Limit*1048576L;
                if(path==null){
                    blockedBytes=photos.Bytes;blockedLimit=cfg.Limit;
                    Say(L.T("剩余空间不足以保存这张照片，请清理照片或调高上限。","Not enough room for this photo. Free space or raise the limit."));
                }else Say(L.T("照片已保存到本机","Photo saved on this device."));
                if(full && sensor!=null)sensor.Candidate=false;
                Quota();return path==null?"空间不足":Path.GetFileName(path);
            }catch{
                issue=true;if(sensor!=null)sensor.Candidate=false;
                Say(L.T("照片写入失败，请检查磁盘和目录权限。","Cannot save the photo. Check disk space and permissions."),true);return "写入失败";
            }
        }
        void CancelShot(){
            waiting=false;
            if(sensor!=null)sensor.Request(false);
        }
        void Shoot(){
            if(test || waiting)return;
            if(!LocalSession() || !EnabledFeature("photos") || mode=="meeting"){
                Say(L.T("请开启总开关和保存照片，并切换至办公或游戏模式","Enable VisionDesk and Save photos in Work or Gaming mode."));return;
            }
            RefreshPhotos();
            if(!ActivePhoto){Say(issue?L.T("照片目录不可用，请检查目录权限。","Cannot access the photo folder. Check permissions."):L.T("空间不足，请清理照片或调高上限。","Not enough space. Remove photos or raise the limit."));return;}
            waiting=true;shotRequested=Now;
            if(sensor!=null)sensor.Request(true);
            else Apply();
            if(waiting)Say(L.T("正在拍照…","Taking photo…"));
        }
        void Bookmark(string label,Bitmap frame){
            if(!EnabledFeature("moments") || !Game || !LocalSession())return;
            var entry=new Mark{Time=DateTime.Now,Label=label,Photo="",Replay=""};
            if(EnabledFeature("photos")){
                if(frame!=null)entry.Photo=TakePhoto(frame);
                else entry.Photo=full?"空间不足":"未拍摄";
            }
            cfg.History.Insert(0,entry);
            if(cfg.History.Count>100)cfg.History.RemoveAt(100);
            historyPage=0;Save();Invalidate();
            if(EnabledFeature("obs"))RunObs(entry);
        }
        void CancelObs(){if(obs!=null)obs.Cancel();}
        async void RunObs(Mark entry){
            if(!EnabledFeature("obs") || obsBusy || test || !LocalSession()){Say(L.T("请先开启总开关和 OBS 回放，等待上次请求完成","Enable VisionDesk and OBS replay. Wait for pending requests."));return;}
            if(entry!=null && (!Game || !cfg.On("moments")))return;
            obsBusy=true;obsSaving=entry!=null;
            var request=obs=new CancellationTokenSource();
            string result;
            try{result=await Replay.RunAsync(password,entry!=null,request.Token);}
            catch{result="无法连接 OBS";}
            if(!quitting && !request.IsCancellationRequested){
                if(entry!=null){entry.Replay=result;Save();}
                Say(L.History(result));
            }
            obsBusy=obsSaving=false;obs=null;request.Dispose();
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            quitting=true;
            if(hook)SystemEvents.SessionSwitch-=SessionChanged;
            SetMaster(false);timer.Dispose();
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();tray=null;}
            if(closing!=null)try{closing.Wait(1200);}catch{}
            ReleaseArt();self.Dispose();
            base.OnFormClosing(e);
        }
        [STAThread] public static void Main(){
            bool owns;
            using(var mutex=new Mutex(true,@"Local\VisionDesk.Desktop.1",out owns)){
                if(!owns){MessageBox.Show(L.T("VisionDesk 已在运行，请双击任务栏托盘图标打开。","VisionDesk is already running. Double-click its system tray icon to open it."),"VisionDesk");return;}
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var app=new Host())Application.Run(app);
            }
        }
    }
}
