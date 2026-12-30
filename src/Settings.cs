using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace VisionDesk
{
    internal class Feature
    {
        public readonly string Key, Name, Hint, Glyph;
        public readonly int Color;
        public readonly bool Default;
        public Feature(string key,string name,string hint,string glyph,int color,bool enabled=false)
        { Key=key;Name=name;Hint=hint;Glyph=glyph;Color=color;Default=enabled; }

        // The dashboard, persisted preferences and keyboard controls share this registry.
        public static readonly Feature[] All = {
            new Feature("timer",L.T("在座计时","Desk timer"),L.T("离座后仅暂停计时","Pause the timer when you leave"),"clock",0,true),
            new Feature("posture",L.T("坐姿提醒","Posture alerts"),L.T("持续低头或靠近时提醒","Flag prolonged leaning or slouching"),"posture",1),
            new Feature("jump",L.T("转头切屏","Move pointer"),L.T("按 Ctrl + Alt + J 移动指针","Press Ctrl + Alt + J to move"),"screen",2),
            new Feature("scroll",L.T("双屏智能滚动","Smart scrolling"),L.T("转头后滚动另一屏的文档","Scroll the display you face"),"wheel",0),
            new Feature("guide",L.T("副屏攻略助手","Game guides"),L.T("自动匹配游戏和攻略卡","Show a guide on the other screen"),"book",1),
            new Feature("auto",L.T("自动切换模式","Auto mode"),L.T("跟随前台应用调整模式","Follow the active app"),"auto",3,true),
            new Feature("moments",L.T("游戏时刻","Game highlights"),L.T("标记大笑或张嘴的瞬间","Mark smiles and open-mouth reactions"),"game",4),
            new Feature("obs",L.T("OBS 回放","OBS replay"),L.T("标记时请求保存游戏片段","Request a replay for each highlight"),"play",5),
            new Feature("photos",L.T("保存照片","Save photos"),L.T("手动拍照或随游戏标记保存","Take photos or save with highlights"),"camera",1),
            new Feature("warn",L.T("容量提醒","Storage alerts"),L.T("接近上限时提醒清理","Warn when storage is nearly full"),"drive",0,true),
            new Feature("douyin",L.T("抖音手势翻视频","Douyin gestures"),L.T("抖音电脑版在前台时，手掌或单指上划看下一条，下划看上一条。","In Douyin, swipe a hand or finger up for next, down for previous."),"swipe",4)
        };
    }
    internal class Mark {
        public DateTime Time {get;set;}
        public string Label {get;set;}
        public string Photo {get;set;}
        public string Replay {get;set;}
    }
    internal class Settings
    {
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VisionDesk");
        static readonly string FileName = Path.Combine(Home,"preferences.json");
        public int Version {get;set;}
        public Dictionary<string,bool> Switches {get;set;}
        public List<Mark> History {get;set;}
        public int Limit {get;set;}
        public string CameraName {get;set;}
        public string Mode {get;set;}
        public bool Eco {get;set;}
        public double? Left {get;set;}
        public double? Right {get;set;}
        public double? LeftPitch {get;set;}
        public double? RightPitch {get;set;}
        public string GuideId {get;set;}
        public bool GuideMotion {get;set;}
        public int GuideTilt {get;set;}
        public Dictionary<string,int> GuidePages {get;set;}
        public double? Size {get;set;}
        public double Pitch {get;set;}
        public double Mouth {get;set;}
        public Settings(){
            Version=2; Limit=100; CameraName=""; Mode="work"; Eco=true;
            GuideId=""; GuideMotion=true; GuideTilt=8; GuidePages=new Dictionary<string,int>();
            Switches=new Dictionary<string,bool>();
            History=new List<Mark>();
        }
        public bool On(string key) {bool e;return Switches.TryGetValue(key,out e)&&e;}
        public bool Calibrated {get{return Left.HasValue && Right.HasValue && Math.Abs(Left.Value-Right.Value)>=6;}}
        public void Normalize(){
            if(Version<2)Version=2;
            if(GuideTilt!=6 && GuideTilt!=8 && GuideTilt!=10 && GuideTilt!=13)GuideTilt=8;
            if(GuideId==null || GuideId.Length>100)GuideId="";
            if(GuidePages==null)GuidePages=new Dictionary<string,int>();
            if(Switches==null) Switches=new Dictionary<string,bool>();
            foreach(var item in Feature.All) if(!Switches.ContainsKey(item.Key))Switches[item.Key]=item.Default;
            if(History==null)History=new List<Mark>();
            History.RemoveAll(m=>m==null);
            if(History.Count>100)History.RemoveRange(100,History.Count-100);
            if(Mode!="game" && Mode!="meeting")Mode="work";
            if(Limit<1 || Limit>102400)Limit=100;
            if(CameraName==null)CameraName="";
        }
        public static Settings Load(){
            Settings s=null;
            try {if(File.Exists(FileName))s=new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FileName));}
            catch { }
            if(s==null)s=new Settings();
            s.Normalize();
            return s;
        }
        public bool Save(){
            try {
                Directory.CreateDirectory(Home);
                string tmp=FileName+".writing";
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this),new UTF8Encoding(false));
                if(File.Exists(FileName)) File.Replace(tmp,FileName,null);
                else File.Move(tmp,FileName);
                return true;
            }catch{return false;}
        }
    }

    // All times use a monotonic clock. No desktop actions are attached to absence.
    internal class Tracking
    {
        public long Elapsed, Seen=-10000, Last=-10000, Since=-1, BadSince=-1, LastWarn=-600000;
        long excited=-1, lastMark=-30000;
        bool armed=true;
        // Marking always needs a second observation. Only that next frame can
        // become a saved photo, even if the expression lasts through cooldown.
        // A gap of 1.4 s breaks the sequence. Earlier frames during the
        // 25 s cooldown therefore cannot lead to a photo on the next sample.
        public bool PendingMark {get{return armed && excited>=0 && Last-lastMark>=25000-1400;}}
        public double Yaw,Pitch,Size,Smile;
        public bool Valid(long now) {return now>=Seen && now-Seen<1350 && Last==Seen && Smile>0;}
        public bool Present(long now) {return now-Seen<2400;}
        public bool Bad(Settings s) {return s.Size.HasValue && (Size>s.Size.Value*1.28 || Pitch<s.Pitch-17);}
        public int Target(Settings s,long now){
            if(!s.Calibrated || !Valid(now) || Since<0 || now-Since<300) return -1;
            double a=Math.Abs(Yaw-s.Left.Value),b=Math.Abs(Yaw-s.Right.Value);
            if(Math.Abs(a-b)<3 || Math.Min(a,b)>25)return -1;
            return a<b?0:1;
        }
        public void Pause(){
            Seen=Last=-10000;Since=BadSince=excited=-1;armed=true;
        }
        public void ResetTrigger(){excited=-1;armed=true;}
        public bool Update(Sample x,long now,Settings s,bool work,bool game){
            long gap=now-Last;
            bool connected=gap>=0 && gap<1400 && Last==Seen && Since>=0;
            Last=now;
            if(!x.Present){Since=BadSince=excited=-1;return false;}
            if(connected && s.On("timer"))Elapsed+=gap;
            if(x.Smile<=0){Seen=now;Since=now;Smile=0;BadSince=excited=-1;return false;}
            if(!connected) Since=now;
            Seen=now;
            double w=connected && Smile>0?0.55:1;
            Yaw+=w*(x.Yaw-Yaw);Pitch+=w*(x.Pitch-Pitch);
            Size+=w*(x.Size-Size);Smile+=w*(x.Smile-Smile);
            if(work && s.On("posture") && Bad(s)){
                if(BadSince<0 || !connected) BadSince=now;
            }else BadSince=-1;
            if(!game || !s.On("moments")){ResetTrigger();return false;}
            var wide=s.Mouth>0.5 ? s.Mouth+0.15 : 0.99;
            if(x.Jaw<0.24 && x.Smile<wide-0.04)armed=true;
            if(!armed || !connected || (x.Jaw<0.29 && x.Smile<wide)) {excited=-1;return false;}
            if(excited<0)excited=now;
            if(now-excited>=160 && now-lastMark>=25000) {
                lastMark=now;excited=-1;armed=false;return true;
            }
            return false;
        }
    }
}
