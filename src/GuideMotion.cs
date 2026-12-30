using System;
namespace VisionDesk {
    // Monotonic milliseconds. A page turn requires a steady look, a deliberate
    // tilt held across samples and a return to neutral before the next gesture.
    internal sealed class GuideMotion {
        long enter=-1, last=-1, seen=-1, hold=-1, cooldown;
        double baseline;
        bool armed;
        int direction;
        public bool Bright {get;private set;}
        public void Reset(){
            enter=last=seen=hold=-1;cooldown=0;armed=Bright=false;direction=0;
        }
        public int Sample(bool facing,double pitch,double? neutral,long now){
            if(last>=0 && (now-last>800 || now<last))Reset();
            last=now;
            if(!facing || double.IsNaN(pitch) || double.IsInfinity(pitch)){
                if(seen<0 || now-seen>=1100)Bright=false;
                enter=hold=-1;armed=false;direction=0;
                return 0;
            }
            seen=now;
            if(enter<0){enter=now;baseline=neutral??pitch;return 0;}
            if(now-enter<300)return 0;
            Bright=true;
            double change=pitch-baseline;
            if(Math.Abs(change)<7){
                if(!neutral.HasValue)baseline=0.8*baseline+0.2*pitch;
                hold=-1;direction=0;armed=true;return 0;
            }
            if(!armed || now<cooldown || Math.Abs(change)<13){hold=-1;return 0;}
            int d=change<0?1:-1;
            if(hold<0 || direction!=d){hold=now;direction=d;return 0;}
            if(now-hold<350)return 0;
            armed=false;cooldown=now+1000;hold=-1;return d;
        }
    }
}
