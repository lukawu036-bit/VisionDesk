using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace VisionDesk {
    internal partial class Host {
        static readonly string appVersion=typeof(Host).Assembly.GetName().Version.ToString(3);
        readonly string[] pages={L.T("控制台","Dashboard"),L.T("屏幕与坐姿","Calibration"),L.T("游戏时刻","Highlights"),L.T("照片空间","Photos"),L.T("偏好设置","Settings"),L.T("副屏攻略","Game guides")};
        static readonly string[] nav={"home","screen","game","photos","settings","book"};
        static readonly int[] order={0,1,5,2,3,4};
        static string ModeName(string m){return m=="game"?L.T("游戏","Gaming"):m=="meeting"?L.T("会议","Meeting"):L.T("办公","Work");}
        class Hit {public RectangleF Area;public Action Click;public string Caption;}
        readonly List<Hit> hits=new List<Hit>();
        int focus=-1,hover=-1;
        float scale=1,wide,high,X=221,W;
        Bitmap scene;
        void Zone(float x,float y,float w,float h,string name,Action click){
            hits.Add(new Hit{Area=new RectangleF(x,y,w,h),Click=click,Caption=name});
        }
        int Under(Point p){return hits.FindIndex(b=>b.Area.Contains(p.X/scale,p.Y/scale));}
        protected override void OnMouseMove(MouseEventArgs e){
            int n=Under(e.Location);
            if(n!=hover){hover=n;Cursor=n>=0?Cursors.Hand:Cursors.Default;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnMouseClick(MouseEventArgs e){
            int n=Under(e.Location);focus=-1;
            if(n>=0 && e.Button==MouseButtons.Left)hits[n].Click();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k){
            if(hits.Count>0 && (k==Keys.Tab || k==(Keys.Shift|Keys.Tab))){
                focus=(focus+hits.Count+(k==Keys.Tab?1:-1))%hits.Count;
                AccessibleDescription=hits[focus].Caption;Invalidate();return true;
            }
            if((k==Keys.Enter || k==Keys.Space) && focus>=0 && focus<hits.Count){hits[focus].Click();return true;}
            if(k==Keys.Escape){Go(0);return true;}
            return base.ProcessCmdKey(ref msg,k);
        }
        void Switch(float x,float y,bool on,bool main=false){
            int h=main?29:23,w=main?54:41;
            Box(x,y,w,h,h/2f,on?green:C("C4CED0"));
            Dot(x+(on?w-h/2f:h/2f),y+h/2f,h/2f-3,white);
        }
        void Btn(string text,float x,float y,float w,Action a,bool strong=false,bool allow=true){
            bool over=allow && hover==hits.Count;
            Box(x,y,w,36,9,!allow?bg:strong?(over?C("07584E"):green):(over?pale:white),strong || !allow?(Color?)null:line);
            Txt(text,x,y+6,14,allow?(strong?white:green):muted,true,w,1);
            if(allow)Zone(x,y,w,36,text,a);
        }
        void Panel(float x,float y,float w,float h){Box(x,y,w,h,15,white,line);}
        void Title(string s,float y){Txt(s,X,y,18,ink,true,W);}
        void Row(string name,string desc,float y,Action click,bool active){
            Panel(X,y,W,79);Txt(name,X+20,y+12,16,ink,true,W-104);
            Txt(desc,X+20,y+40,13,muted,false,W-100);Switch(X+W-64,y+28,active);
            Zone(X,y,W,79,name,click);
        }
        protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,ClientSize);}
        internal void Draw(Graphics canvas,Size size){
            if(size.Width<100 || size.Height<100)return;
            g=canvas;
            var state=g.Save();
            g.Clear(bg);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.SmoothingMode=SmoothingMode.AntiAlias;
            scale=Math.Min(size.Width/1060f,size.Height/704f);
            wide=size.Width/scale;high=size.Height/scale;
            if(wide>1350){wide=1350;}
            g.ScaleTransform(scale,scale);
            W=wide-X-30;
            hits.Clear();
            Box(0,0,190,high,0,white);
            Ln(190,0,190,high,line);
            Logo(23,26,35);
            Txt("VisionDesk",65,25,21,ink,true,120,0,"Segoe UI");
            for(int pos=0;pos<order.Length;pos++){
                int i=order[pos],j=i;
                float y=98+pos*54;
                if(page==i || hover==hits.Count)Box(15,y,160,44,10,page==i?pale:bg);
                Glyph(nav[i],31,y+11,21,i==page?green:muted);
                Txt(pages[i],62,y+9,15,i==page?green:ink,i==page,110);
                Zone(15,y,160,44,pages[i],()=>Go(j));
            }
            if(photos.Bytes>0 && (tier>0 || full))Dot(155,336,4,amber);
            float bottom=high-162;
            Ln(23,bottom,166,bottom,line);
            Glyph("shield",24,bottom+18,18,green);
            Txt(L.T("本机处理","On-device"),48,bottom+15,14,green,true,115);
            Txt(L.T("内存","Memory"),23,bottom+51,13,muted,false,55);
            Txt(mem.ToString("0.0")+" MB",65,bottom+50,14,ink,false,101,2,"Segoe UI");
            Txt("CPU",23,bottom+76,13,muted,false,55);
            Txt(cpu.ToString("0.00")+"%",65,bottom+75,14,ink,false,101,2,"Segoe UI");
            Txt("VisionDesk  "+appVersion,23,bottom+119,13,C("77878F"),false,152,0,"Segoe UI");
            Txt(pages[page],X,23,25,ink,true,290);
            float end=X+W;
            float menuWidth=L.English?198:150;
            float menuX=end-menuWidth-166;
            Box(menuX,25,menuWidth,37,10,hover==hits.Count?pale:white,line);
            Glyph(mode=="game"?"game":mode=="meeting"?"camera":"screen",menuX+12,34,19,green);
            Txt((cfg.On("auto")?L.T("自动","Auto"):L.T("手动","Manual"))+" · "+ModeName(mode),menuX+39,31,14,ink,false,menuWidth-65);
            Glyph("down",menuX+menuWidth-26,35,16,muted);
            Zone(menuX,25,menuWidth,37,L.T("选择工作模式","Choose mode"),SelectMode);
            Ln(end-145,30,end-145,58,C("D1DCDD"));
            Txt(L.T("总开关","Master"),end-126,30,16,ink,true,67);
            Switch(end-54,29,master,true);
            Zone(end-132,21,135,46,L.T("总开关","Master"),()=>SetMaster(!master));
            if(page==0)Dashboard();
            if(page==1)Calibrations();
            if(page==2)Moments();
            if(page==3)Storage();
            if(page==4)Options();
            if(page==5)GuidePanel();
            if(focus>=0 && focus<hits.Count) {
                var b=hits[focus].Area;Box(b.X-2,b.Y-2,b.Width+4,b.Height+4,12,Color.Transparent,green);
            }
            if(Now<noticeUntil){
                float width=Math.Min(W,Math.Max(305,notice.Length*15+48));
                Box(X+(W-width)/2,high-64,width,44,12,ink);
                Txt(notice,X+(W-width)/2+10,high-54,14,white,false,width-20,1);
            }
            g.Restore(state);
        }
        void Dashboard(){
            float h=148,y=81;
            int tw=(int)Math.Ceiling(W*scale),th=(int)Math.Ceiling(h*scale);
            if(scene==null || scene.Width!=tw || scene.Height!=th){
                if(scene!=null)scene.Dispose();
                scene=new Bitmap(tw,th);
                var hold=g;
                using(var p=Graphics.FromImage(scene)){g=p;g.SmoothingMode=SmoothingMode.AntiAlias;Sky(0,0,tw,th);}
                g=hold;
            }
            g.DrawImage(scene,X,y,W,h);
            Txt(L.T("本次在座","Time at desk"),X+25,y+13,15,C("CCE5DD"),true,160);
            long t=track.Elapsed/1000;
            string value=string.Format("{0:00}:{1:00}:{2:00}",t/3600,t/60%60,t%60);
            Txt(value,X+21,y+30,41,white,true,336,0,"Segoe UI");
            Dot(X+34,y+116,4.5f,sensor==null?C("A3BEBA"):C("9CF7BB"));
            string state=remote?L.T("远程会话 · 感知已关闭","Remote session · Sensing off"):!master?L.T("总开关已关闭","Master switch off"):mode=="meeting"?L.T("会议模式 · 摄像头已释放","Meeting mode · Camera released"):sensor==null?L.T("摄像头未启用","Camera off"):
            !sensor.Analyze?L.T("拍照待命","Camera ready"):track.Present(Now)?L.T("在座","At your desk"):Now-arrival>2200?L.T("正在等待画面","Waiting for video"):L.T("未检测到人脸","No face detected");
            Txt(state,X+45,y+104,14,white,false,245);
            if(track.Elapsed>0){
                Txt(L.T("重置","Reset"),X+129,y+15,13,C("C7EBDC"),false,50);
                Zone(X+124,y+12,52,26,L.T("重置计时","Reset timer"),()=>{track.Elapsed=0;Invalidate();});
            }
            Title(L.T("功能开关","Features"),242);
            Txt(master?L.T("按当前模式运行","Features follow the current mode"):L.T("总开关关闭时，仍可调整各项偏好","You can change settings while the master switch is off."),X+200,246,13,muted,false,W-200,2);
            int selected=0;
            float bw=(W-14)/2;
            for(int i=0;i<Feature.All.Length;i++){
                var f=Feature.All[i]; bool on=cfg.On(f.Key);if(on)selected++;
                float xx=X+i%2*(bw+14),yy=282+i/2*78;
                Box(xx,yy,bw,68,13,white,hover==hits.Count?C("70B7A8"):line);
                Box(xx+17,yy+14,40,40,12,C(tints[f.Color]));
                Glyph(f.Glyph,xx+26,yy+23,22,C(tones[f.Color]));
                Txt(f.Name,xx+71,yy+9,16,ink,true,bw-147);
                string hint=f.Hint;
                if(on && (f.Key=="jump"||f.Key=="scroll") && !cfg.Calibrated)hint=L.T("请先校准左右屏幕","Calibrate both screens first");
                if(on && f.Key=="scroll" && scrollFailed)hint=L.T("暂不可用 · 保留原滚动","Unavailable · Normal scrolling");
                if(on && f.Key=="guide" && master)hint=!Game?L.T("等待游戏模式","Waiting for Gaming mode"):secondary<0?L.T("需要两台并排显示器","Two side-by-side screens required"):L.T("攻略卡已在副屏显示","Guide open on second screen");
                if(on && f.Key=="posture" && !cfg.Size.HasValue)hint=L.T("请先校准正常坐姿","Set your usual posture first");
                if(on && f.Key=="obs" && !cfg.On("moments"))hint=L.T("需同时开启游戏时刻","Enable Game highlights first");
                if(f.Key=="warn")hint=L.T("使用达 90% 和 100% 时提醒","Alerts at 90% and 100%");
                if(f.Key=="photos" && full)hint=L.T("容量已满 · 暂停保存","Storage full · Saving paused");
                Txt(hint,xx+71,yy+35,13,muted,false,bw-141);
                Switch(xx+bw-58,yy+22,on);
                Zone(xx,yy,bw,68,f.Name,()=>Toggle(f.Key));
            }
            Txt(L.T("已选择 "+selected+" 项",selected+" selected"),X,673,12,muted,false,130);
            Txt(sensor==null?L.T("摄像头未启用","Camera off"):L.T("摄像头使用中","Camera on"),X+135,673,12,muted,false,W-135,2);
        }
        void Calibrations(){
            Panel(X,84,W,300);
            Txt(L.T("双屏校准","Screen calibration"),X+22,101,18,ink,true,W-100);
            Txt(cfg.Calibrated?L.T("已校准","Calibrated"):L.T("尚未校准","Not calibrated"),X+W-170,102,14,cfg.Calibrated?green:muted,true,145,2);
            Txt(L.T("办公模式下点击记录，转向对应屏幕并保持 3 秒。滚动、切屏和攻略卡共享校准结果。","In Work mode, click Set left and face the left screen for 3 seconds. Repeat on the right for all dual-screen tools."),X+22,137,14,muted,false,W-40);
            float cx=X+W/2;
            int target=track.Target(cfg,Now);
            for(int i=0;i<2;i++){
                int j=i;float x=cx+(i==0?-226:25);
                bool active=target==i;
                Box(x,180,201,102,10,active?green:C("526873"));
                Box(x+5,185,191,92,6,active?pale:bg);
                Txt(i==0?L.T("左屏","Left screen"):L.T("右屏","Right screen"),x,199,17,active?green:ink,true,201,1);
                double? v=i==0?cfg.Left:cfg.Right;
                Txt(v.HasValue?L.T("已记录  ","Saved  ")+v.Value.ToString("0.0")+"°":L.T("尚未校准","Not calibrated"),x,232,14,muted,false,201,1);
                Box(x+90,281,21,9,0,active?green:C("526873"));Box(x+68,289,65,4,2,active?green:C("526873"));
                Btn(calibrating==i?L.T("取消  ","Cancel  ")+Math.Max(1,(int)Math.Ceiling((captureAt-Now)/1000.0))+L.T(" 秒"," s"):i==0?L.T("记录左屏","Set left"):L.T("记录右屏","Set right"),x+38,306,125,()=>Calibrate(j),calibrating==i,calibrating<0||calibrating==i);
            }
            string msg=!master || !Work?L.T("开启总开关并选择办公模式后可校准","Turn on the master switch and select Work mode to calibrate."):!ForCalibration?L.T("打开智能滚动、转头切屏或攻略体感后可校准","Turn on Smart scrolling, Move pointer or guide gestures to calibrate."):!track.Valid(Now)?L.T("请保持面部可见","Keep your face in view."):L.T("当前朝向  ","Head angle  ")+track.Yaw.ToString("0.0")+"°    "+(target<0?L.T("方向待确认","Waiting for a clear direction"):target==0?L.T("左屏","Left screen"):L.T("右屏","Right screen"));
            Txt(msg,X+20,349,14,green,true,W-40,1);
            Row(L.T("双屏智能滚动","Smart scrolling"),scrollFailed?L.T("暂不可用，保留原有滚轮行为","Unavailable. Your mouse wheel will scroll normally."):master && cfg.On("scroll") && secondary<0?L.T("请连接两台并排显示器","Connect two side-by-side screens."):L.T("鼠标留在办公窗口，转向另一屏并滚动。目标文档需覆盖屏幕中央。","Look at the other display and scroll without moving the pointer. Keep the document centered on that screen."),397,()=>Toggle("scroll"),cfg.On("scroll"));
            Row(L.T("转头切屏","Move pointer"),L.T("面向目标屏幕按 Ctrl + Alt + J 移动指针，独立于智能滚动。","Face a screen and press Ctrl + Alt + J to move the pointer there. Smart scrolling is optional."),488,()=>Toggle("jump"),cfg.On("jump"));
            Panel(X,579,W,100);
            Txt(L.T("坐姿提醒","Posture alerts"),X+22,591,16,ink,true,W-160);Switch(X+W-65,599,cfg.On("posture"));Zone(X+W-74,587,65,42,L.T("坐姿提醒","Posture alerts"),()=>Toggle("posture"));
            Txt(L.T("持续低头或靠近 20 秒才提醒。","Alerts after 20 seconds of leaning in or looking down."),X+22,626,14,muted,false,W-400);
            Btn(calibrating==2?L.T("取消  ","Cancel  ")+Math.Max(1,(int)Math.Ceiling((captureAt-Now)/1000.0))+L.T(" 秒"," s"):L.T("记录正常坐姿","Set usual posture"),X+W-245,619,145,()=>Calibrate(2),true,calibrating<0||calibrating==2);
            Txt(!cfg.Size.HasValue?L.T("未设定基准","No baseline"):!track.Valid(Now) || !cfg.On("posture")?L.T("已记录基准","Baseline saved"):track.Bad(cfg)?L.T("低头或偏近","Head down or close"):L.T("坐姿正常","Posture OK"),X+W-410,626,14,green,true,148,2);
        }
        void Moments(){
            Row(L.T("自动标记","Automatic markers"),L.T("游戏模式下识别明显张嘴或笑容，两次标记间隔至少 25 秒。","Gaming mode marks wide smiles and open-mouth reactions at least 25 seconds apart."),84,()=>Toggle("moments"),cfg.On("moments"));
            Row(L.T("保存 OBS 回放","Save OBS replays"),L.T("需启用自动标记，并在本机 OBS 开启 WebSocket 和回放缓冲。","Enable automatic markers here, then turn on WebSocket and Replay Buffer in OBS on this PC."),175,()=>Toggle("obs"),cfg.On("obs"));
            Btn(password.Length==0?L.T("输入 OBS 密码","Set OBS password"):L.T("更改 OBS 密码","Edit OBS password"),X,270,158,AskPassword);
            Btn(obsBusy?L.T("正在检查…","Checking…"):L.T("检查回放缓冲","Check replay buffer"),X+168,270,L.English?168:144,()=>RunObs(null),false,!obsBusy);
            Txt(L.T("本机端口 4455 · 密码仅在本次开启期间有效","Local port 4455 · Password kept for this session only"),X+350,276,13,muted,false,W-355,2);
            Title(L.T("最近标记","Recent markers"),330);
            int n=cfg.History.Count;
            Txt(n+L.T(" / 100 条"," / 100"),X+200,334,14,muted,false,W-200,2);
            Panel(X,377,W,244);
            if(n==0){
                Glyph("play",X+W/2-22,432,44,green);
                Txt(L.T("暂无游戏标记","No highlights yet"),X,492,17,ink,true,W,1);
                Txt(L.T("默认仅记录时间和表情，保存照片需另行开启","Markers save the time and expression. Turn on Save photos to include a picture."),X,528,14,muted,false,W,1);
            }
            for(int i=0;i<4 && historyPage*4+i<n;i++){
                var item=cfg.History[historyPage*4+i];float y=377+i*61;
                if(i>0)Ln(X+18,y,X+W-18,y,line);
                Txt(item.Time.ToString("MM/dd  HH:mm:ss"),X+19,y+17,15,ink,false,144,0,"Segoe UI");
                Txt(L.History(item.Label),X+162,y+17,15,green,true,110);
                Txt(string.IsNullOrEmpty(item.Photo)?L.T("仅标记","Marker only"):item.Photo.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)?L.T("已保存照片","Photo saved"):L.History(item.Photo),X+280,y+18,14,muted,false,108);
                Txt(L.History(item.Replay),X+392,y+18,13,muted,false,W-411,2);
            }
            Btn(L.T("上一页","Previous"),X,638,96,()=>{historyPage--;Invalidate();},false,historyPage>0);
            Btn(L.T("下一页","Next"),X+108,638,96,()=>{historyPage++;Invalidate();},false,(historyPage+1)*4<n);
            Txt(L.T("回放的时长和保存路径由 OBS 决定","OBS controls replay length and save location."),X+240,645,13,muted,false,W-240,2);
        }
        void Storage(){
            double used=photos.Bytes/1048576d;float fraction=Math.Min(1f,(float)(used/cfg.Limit));Color color=full || fraction>=.9?amber:green;
            Panel(X,84,W,184);
            Txt(L.T("照片用量","Storage used"),X+22,103,18,ink,true,155);
            Txt(photos.Count+L.T(" 张照片",photos.Count==1?" photo":" photos"),X+200,105,14,muted,false,W-223,2);
            Txt(used.ToString("0.00")+" MB   /   "+cfg.Limit+" MB",X+20,139,26,color,true,W-260,0,"Segoe UI");
            Btn(L.T("调整上限","Edit limit"),X+W-134,144,112,ChangeLimit);
            Box(X+23,197,W-46,10,5,bg);
            if(fraction>0)Box(X+23,197,Math.Max(4,(W-46)*fraction),10,5,color);
            Txt(issue?L.T("目录异常，暂时无法保存","Photo folder unavailable. Saving is paused."):full?L.T("已暂停保存，请清理照片或调高上限","Saving paused. Remove photos or raise the limit to make space."):fraction>=.9?L.T("接近上限，请及时清理","Nearly full. Free up space soon."):L.T("达到上限会暂停新增照片，已有文件不会被自动删除。","At the limit, VisionDesk stops saving new photos and keeps your existing files."),X+22,222,14,color,false,W-46);
            Row(L.T("保存照片","Save photos"),L.T("允许手动拍照。开启游戏标记时，每次标记也会保存一张照片。","Take photos manually and save one with each automatic game marker."),284,()=>Toggle("photos"),cfg.On("photos"));
            Row(L.T("容量提醒","Storage alerts"),L.T("达到 90% 和空间不足时提醒。关闭提醒仍会执行容量上限。","Get alerts at 90% and when space runs out. The limit applies even with alerts off."),375,()=>Toggle("warn"),cfg.On("warn"));
            Panel(X,470,W,147);
            Txt(L.T("本机照片文件夹","Local photo folder"),X+21,486,16,ink,true,W-40);
            Txt(test?@"%LOCALAPPDATA%\VisionDesk\Photos":photos.Folder,X+21,520,14,muted,false,W-40);
            Btn(L.T("打开文件夹","Open folder"),X+21,562,123,OpenFolder);
            Btn(L.T("刷新用量","Refresh"),X+155,562,117,()=>{RefreshPhotos();Invalidate();});
            Btn(waiting?L.T("正在拍照…","Capturing…"):L.T("拍一张照片","Take photo"),X+W-162,562,140,Shoot,true,!waiting);
            Txt(L.T("照片使用 JPEG 格式。OBS 游戏录像不计入此容量。","Photos are saved as JPEGs. OBS replays do not count toward this limit."),X,644,14,muted,false,W);
        }
        void Options(){
            Panel(X,84,W,125);
            Txt(L.T("彩色摄像头","Color camera"),X+21,100,17,ink,true,W-170);
            Txt(cfg.CameraName==""?L.T("自动选择 RGB 摄像头","Auto-select RGB camera"):cfg.CameraName,X+21,140,15,green,true,W-206);
            Txt(L.T("仅列出彩色设备，切换时关闭总开关并清除旧设备校准。","Switching color cameras turns Master off and resets calibration."),X+21,171,13,muted,false,W-206);
            Btn(L.T("选择设备","Choose"),X+W-145,128,120,DevicesMenu);
            Row(L.T("低占用模式","Efficiency mode"),L.T("在座检测约每秒 2 次，详细分析约 4 次。关闭后提高至约 3 次和 7 次。","Checks for a face about twice a second and tracks movement 4 times. Turn off for 3 and 7 checks per second."),225,()=>{cfg.Eco=!cfg.Eco;Save();Apply();},cfg.Eco);
            Row(L.T("自动切换模式","Auto mode"),L.T("根据前台程序估计场景。也可从右上角指定办公、游戏或会议模式。","Use the active app to choose a mode, or select Work, Gaming or Meeting at the top right."),318,()=>Toggle("auto"),cfg.On("auto"));
            Panel(X,414,W,208);
            Txt(L.T("远程使用与隐私","Remote access and privacy"),X+21,430,18,ink,true,W-48);
            string[] lines={
                L.T("启动时总开关关闭。关闭总开关会释放摄像头和切屏快捷键。","VisionDesk starts with Master off. Switching it off releases the camera and the pointer shortcut."),
                L.T("离座只暂停计时。不会锁屏、休眠、静音或更改远程连接。","Stepping away only pauses the timer. It won’t lock, mute, suspend or disconnect your PC."),
                L.T("检测到 Windows 远程会话时停止感知。第三方远控请手动关闭总开关。","Windows Remote Desktop turns sensing off. For other remote tools, turn Master off manually."),
                L.T("会议模式会释放摄像头。最小化后在托盘运行，关闭窗口即可退出。","Meeting mode releases the camera. Minimize to the system tray or close the window to quit.")
            };
            for(int i=0;i<lines.Length;i++){Dot(X+27,488+i*34,3,green);Txt(lines[i],X+42,476+i*34,14,muted,false,W-67);}
            Txt(L.T("长时间开会或共享屏幕时，建议手动选择会议模式。","For long calls or screen sharing, select Meeting mode manually."),X,645,14,muted,false,W);
        }
    }
}
