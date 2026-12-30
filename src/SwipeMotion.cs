using System;

namespace VisionDesk
{
    // Screen Y grows downwards. A positive command moves on to the next video.
    // All distances are in camera image heights, independent of the resolution.
    internal sealed class SwipeMotion
    {
        const int GapMs=330, SettleMs=115, MaxSwipeMs=850, CooldownMs=850;
        long last=-1, anchorAt=-1, blockedUntil=-1;
        double anchorX, anchorY, anchorSize, prevX, prevY, peak;
        int pose, count;
        public bool Armed { get; private set; }
        public double Progress { get; private set; }

        void Lose()
        {
            pose=count=0; last=-1; peak=Progress=0; Armed=false;
        }
        public void Reset() { Lose(); blockedUntil=-1; }

        void Begin(int kind,double x,double y,double size,long now)
        {
            pose=kind; count=1; anchorAt=last=now;
            anchorX=prevX=x; anchorY=prevY=y; anchorSize=size;
            peak=Progress=0; Armed=false;
        }
        public int Update(int kind,double x,double y,double size,long now)
        {
            if (now<0 || now<blockedUntil || kind<1 || kind>6 || !(x>=0 && x<=5) ||
                !(y>=0 && y<=1 && size>=.05 && size<=.9))
            {
                Lose(); return 0;
            }
            if (last<0 || kind!=pose || now<=last || now-last>GapMs ||
                Math.Abs(x-prevX)>.19 || Math.Abs(y-prevY)>.36 ||
                size>anchorSize*1.65 || size<anchorSize*.60)
            {
                Begin(kind,x,y,size,now); return 0;
            }
            double rise=anchorY-y, sideways=Math.Abs(x-anchorX);
            double distance=Math.Abs(rise);
            double threshold=kind==1 ? Math.Max(.135,Math.Min(.23,anchorSize*.75))
                                      : Math.Max(.095,Math.Min(.18,anchorSize*.53));
            last=now; prevX=x; prevY=y;
            if (!Armed)
            {
                // Seeing a hand enter or leave the image is not a swipe.
                if (sideways>.052 || distance>.05) Begin(kind,x,y,size,now);
                else if (now-anchorAt>=SettleMs)
                {
                    Armed=true; anchorAt=now; count=0;
                    anchorX=x;anchorY=y;anchorSize=size;
                }
                return 0;
            }
            if (distance<.029 && sideways<.045)
            {
                anchorAt=now;count=0;peak=Progress=0;
                anchorX=.7*anchorX+.3*x; anchorY=.7*anchorY+.3*y;
                return 0;
            }
            if (now-anchorAt>MaxSwipeMs || sideways>Math.Max(.074,distance*.78) ||
                (peak!=0 && (rise*peak<0 || distance<Math.Abs(peak)-.045)))
            {
                Begin(kind,x,y,size,now);return 0;
            }
            if (distance>Math.Abs(peak)) peak=rise;
            Progress=Math.Max(-1,Math.Min(1,rise/threshold));
            if (distance>=.03) count++;
            if (distance<threshold || count<2 || now-anchorAt<115) return 0;
            int step=rise>0?1:-1;
            Lose();blockedUntil=now+CooldownMs;
            return step;
        }
    }
}
