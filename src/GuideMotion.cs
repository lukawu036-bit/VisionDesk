using System;
namespace VisionDesk {
    // All timestamps are monotonic milliseconds. Neither a timer nor a missed
    // sample can turn a page. A gesture needs two fresh, compatible poses.
    internal sealed class GuideMotion {
        const int EntryMs=300, HoldMs=220, GraceMs=620, StaleMs=700, CooldownMs=1000;
        long enter=-1, last=-1, seen=-1, hold=-1, turned=-1, peak=-1;
        double baseline, center, other, minPitch, maxPitch;
        double? calibratedPitch;
        bool ready;
        int direction, side=-1, sensitivity, settling, peakDirection;
        bool sampled;
        public bool RequestBurst {get;private set;}
        public bool Bright {get;private set;}
        public bool Tracking {get;private set;}
        public bool Armed {get{return Tracking && ready;}}
        public double Tilt {get;private set;}
        public int Progress {get;private set;}

        void StopHold(){
            hold=-1;direction=0;Progress=0;
        }
        void Leave(){
            enter=seen=peak=-1;
            sampled=RequestBurst=false;
            side=-1;
            ready=Bright=Tracking=false;
            Tilt=0;
            StopHold();
        }
        public void Reset(){
            last=turned=-1;
            Leave();
        }
        // Call from a UI timer as well as Update so a stalled camera leaves no
        // stale "ready" indication. Do not re-arm merely because time passed.
        public bool Expire(long now){
            bool active=Bright || Tracking || enter>=0;
            if(now<0 || (last>=0 && now<last))Reset();
            else if((last>=0 && now-last>StaleMs) || (seen>=0 && now-seen>GraceMs))Leave();
            else return false;
            return active;
        }
        static bool Angle(double x){return x>=-90 && x<=90;}
        // A small change in seating height can shift the resting pitch. Only
        // adjust at entry, using a stable cluster close to the stored baseline.
        // A tilted entry or an ongoing gesture must never train the baseline.
        void Settle(double pitch,long now){
            if(settling<0)return;
            minPitch=Math.Min(minPitch,pitch);
            maxPitch=Math.Max(maxPitch,pitch);
            if(Math.Abs(pitch-baseline)>5.25 || maxPitch-minPitch>1.5){
                settling=-1;return;
            }
            settling++;
            if(settling<3 || now-enter<EntryMs)return;
            double limit=Math.Min(5.0,sensitivity-1.5);
            double offset=(minPitch+maxPitch)*0.5-baseline;
            baseline+=Math.Max(-limit,Math.Min(limit,offset));
            settling=-1;
        }
        public int Sample(bool facing,double pitch,double? neutral,long now){
            return Update(facing?0:-1,0,facing,0,pitch,0,30,neutral,8,now);
        }
        public int Update(int target,int secondary,bool valid,double yaw,double pitch,
            double yawCenter,double otherYaw,double? neutral,int threshold,long now){
            Expire(now);
            RequestBurst=false;
            if(now<0)return 0;
            if(threshold!=6 && threshold!=8 && threshold!=10 && threshold!=13)threshold=8;
            if((secondary!=0 && secondary!=1) || !Angle(yawCenter) || !Angle(otherYaw) ||
                Math.Abs(yawCenter-otherYaw)<6 || (neutral.HasValue && !Angle(neutral.Value))){
                Leave();return 0;
            }
            last=now;
            Tracking=false;Tilt=0;Progress=0;
            if(!valid || !Angle(yaw) || !Angle(pitch)){
                if(!Bright)Leave();
                return 0; // Keep an established look through a single dropped frame.
            }
            if(side>=0 && (side!=secondary || center!=yawCenter || other!=otherYaw ||
                sensitivity!=threshold || calibratedPitch!=neutral))Leave();
            double here=Math.Abs(yaw-yawCenter), there=Math.Abs(yaw-otherYaw);
            // The filtered target can lag a real turn. A clear turn to the game
            // screen cancels pending motion even if the old target still says guide.
            if(target==1-secondary || there+3<=here || (target!=-1 && target!=secondary)){
                Leave();return 0;
            }
            // A neutral target can bridge a brief classification dropout only if
            // the raw pose still points to the guide. It cannot establish a look
            // or prolong the deadline. Near the midpoint, freeze without firing.
            if(here>25 || here+1>=there || (target==-1 && !Bright)){
                if(!Bright)Leave();
                return 0;
            }
            if(target==secondary)seen=now;
            if(enter<0){
                enter=now;baseline=neutral??pitch;
                side=secondary;center=yawCenter;other=otherYaw;
                calibratedPitch=neutral;sensitivity=threshold;
                minPitch=maxPitch=pitch;
                settling=neutral.HasValue?0:-1;
            }
            if(target==secondary)Settle(pitch,now);
            Tracking=true;
            Tilt=baseline-pitch; // Positive means looking down.
            if(now-enter<EntryMs)return 0;
            Bright=true;
            double magnitude=Math.Abs(Tilt), restsAt=Math.Min(4.0,threshold*0.45);
            bool cooling=turned>=0 && now-turned<CooldownMs;
            if(magnitude<=restsAt){
                sampled=false;
                if(!neutral.HasValue)baseline=0.85*baseline+0.15*pitch;
                StopHold();
                if(!cooling && target==secondary){ready=true;settling=-1;}
                return 0;
            }
            if(!ready || cooling){StopHold();return 0;}
            int d=Tilt>0?1:-1;
            // Do not count an overshoot on the way back as the opposite command,
            // even if a brief first peak failed to qualify for a turn.
            if(peak>=0 && d!=peakDirection && now-peak<700){
                StopHold();ready=false;return 0;
            }
            // Ask for a few closer samples only at the beginning of a gesture.
            // A sustained reading below the threshold must not keep boosting.
            double shoulder=Math.Max(restsAt+1,threshold*.65);
            if(!sampled && magnitude>=shoulder){sampled=RequestBurst=true;}
            if(direction!=d || magnitude<shoulder)StopHold();
            if(hold<0){
                Progress=(int)Math.Min(45,45*(magnitude-restsAt)/(threshold-restsAt));
                if(magnitude<threshold)return 0;
                peak=hold=now;peakDirection=direction=d;return 0;
            }
            Progress=(int)Math.Min(100,45+55*(now-hold)/HoldMs);
            if(now-hold<HoldMs)return 0;
            ready=false;turned=now;StopHold();Progress=100;
            return d;
        }
    }
}
