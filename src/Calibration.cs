using System;
namespace VisionDesk {
    // Only three recent numeric observations are retained. A missing face, a
    // sampling gap or movement invalidates the group, never the saved profile.
    internal sealed class CalibrationWindow {
        struct Pose {
            public long At;
            public double Yaw,Pitch,Size,Smile;
        }
        readonly Pose[] recent=new Pose[3];
        int count;
        bool moved;
        internal const int FreshMs=650;
        public void Reset(){count=0;moved=false;}
        public int Count(long now){
            if(count==0)return 0;
            long age=now-recent[count-1].At;
            return age>=0 && age<=FreshMs?count:0;
        }
        public bool Unsteady(long now){return Count(now)>0 && moved;}
        static bool Finite(double n){return !Double.IsNaN(n) && !Double.IsInfinity(n);}
        static double Mid(double a,double b,double c){return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));}
        public void Add(Sample s,long now){
            if(!s.Present || !(s.Smile>0) || !(s.Size>0) || !Finite(s.Smile) || !Finite(s.Size)
               || !Finite(s.Yaw) || !Finite(s.Pitch)){Reset();return;}
            if(Count(now)==0)Reset();
            if(count>0 && now-recent[count-1].At<110)return;
            if(count==3){recent[0]=recent[1];recent[1]=recent[2];count=2;}
            for(int i=0;i<count;i++){
                if(Math.Abs(s.Yaw-recent[i].Yaw)>4 || Math.Abs(s.Pitch-recent[i].Pitch)>4 ||
                    Math.Abs(s.Size-recent[i].Size)>s.Size*.14){
                    count=0;moved=true;break;
                }
            }
            recent[count++]=new Pose{At=now,Yaw=s.Yaw,Pitch=s.Pitch,Size=s.Size,Smile=s.Smile};
            if(count==3)moved=false;
        }
        public bool Commit(Settings settings,int side,long now){
            if(Count(now)!=3 || side<0 || side>2)return false;
            var a=recent[0];var b=recent[1];var c=recent[2];
            double yaw=Mid(a.Yaw,b.Yaw,c.Yaw),pitch=Mid(a.Pitch,b.Pitch,c.Pitch);
            if(side!=2){
                double? other=side==0?settings.Right:settings.Left;
                if(other.HasValue && Math.Abs(other.Value-yaw)<6)return false;
                if(side==0){settings.Left=yaw;settings.LeftPitch=pitch;}
                else {settings.Right=yaw;settings.RightPitch=pitch;}
            }else{
                settings.Pitch=pitch;settings.Size=Mid(a.Size,b.Size,c.Size);
                settings.Mouth=Mid(a.Smile,b.Smile,c.Smile);
            }
            return true;
        }
    }
    internal partial class Host {
        readonly CalibrationWindow calibration=new CalibrationWindow();
        int CalibrationSamples {get{return calibrating<0?0:calibration.Count(Now);}}
        bool CalibrationUnsteady {get{return calibrating>=0 && calibration.Unsteady(Now);}}
        double? PreviewTilt {
            get{
                long now=Now;
                if(!ForCalibration || now-track.Last>CalibrationWindow.FreshMs)return null;
                int target=track.Target(cfg,now);
                return target<0?null:(target==0?cfg.LeftPitch:cfg.RightPitch)-track.Pitch;
            }
        }
        void Calibrate(int side){
            calibration.Reset();
            if(calibrating>=0){calibrating=-1;Invalidate();return;}
            if(!master || !Work || (side==2?!cfg.On("posture"):!CanCalibrate)){
                Say(L.T("请开启总开关和对应功能，并切换至办公模式","Enable VisionDesk and the feature, then select Work mode."));return;
            }
            noticeUntil=0;calibrating=side;captureAt=Now+3000;Invalidate();
        }
        void FinishCalibration(int side){
            calibrating=-1;
            long now=Now;
            if(!master || !Work || !track.Valid(now) || calibration.Count(now)!=3 ||
                (side==2?!cfg.On("posture"):!CanCalibrate)){
                calibration.Reset();
                Say(L.T("未取得稳定样本，请保持面部可见并重试。原记录已保留。","Hold steady with your face in view and retry. Previous settings kept."));return;
            }
            bool saved=calibration.Commit(cfg,side,now);
            calibration.Reset();
            if(!saved){
                Say(L.T("左右方向至少要相差 6°，请转头重试。原记录已保留。","Angles must differ by at least 6°. Retry. Previous settings kept."));return;
            }
            motion.Reset();
            Apply();
            if(test || cfg.Save())Say(L.T("校准完成，已取 3 次稳定读数的中位数。","Calibration saved from three steady samples."));
            else Say(L.T("仅本次生效，无法将校准写入本机。","Calibration is active but could not be saved."));
        }
    }
}
