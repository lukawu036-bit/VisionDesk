using System;
namespace VisionDesk
{
    internal static class SwipeTests
    {
        static int count;
        static void Check(bool ok,string msg){if (!ok) throw new Exception(msg); count++;}
        static SwipeMotion Ready(int kind,int rate)
        {
            var m=new SwipeMotion();
            for(int i=0;i<=3;i++)Check(m.Update(kind,.7,.5,.21,rate*i)==0,"rest");
            Check(m.Armed,"settled"); return m;
        }
        static void Main()
        {
            foreach (int rate in new[]{66,100,135})
            foreach (int direction in new[]{1,-1})
            foreach (int kind in new[]{1,2,3,4,5,6})
            {
                var m=Ready(kind,rate);
                int turns=0;
                for(int i=1;i<=6;i++){
                    int step=m.Update(kind,.7+.005*i,.5-direction*.05*i,.21,(i+3)*rate);
                    if(step!=0){Check(direction==step,"wrong direction");turns++;}
                    Check(Math.Abs(m.Progress)<=1,"progress");
                }
                Check(turns==1,"missing or repeated swipe");
                for(int i=0;i<=6;i++)
                    Check(m.Update(kind,.7,.5-direction*(6-i)*.05,.21,(i+10)*rate)==0,"rebound");
            }
            var a=Ready(1,100);
            Check(a.Update(1,.7,.4,.2,400)==0 && a.Update(1,.7,.31,.2,500)==1,"up is next");
            for(int t=600;t<=1800;t+=100)Check(a.Update(1,.7,.38,.2,t)==0,"hold");
            Check(a.Armed && a.Update(1,.7,.47,.2,1900)==0 && a.Update(1,.7,.59,.2,2000)==-1,"down is previous");
            a=Ready(1,100);
            Check(a.Update(1,.7,.4,.2,400)==0 && a.Update(0,0,0,0,500)==0 &&
                  a.Update(1,.7,.2,.2,600)==0 && !a.Armed,"loss must disarm");
            a=Ready(1,100);
            Check(a.Update(1,.7,.42,.2,400)==0 && a.Update(3,.7,.20,.2,500)==0 &&
                  a.Update(3,.7,.11,.2,600)==0 && !a.Armed,"mode change");
            a=Ready(3,100);
            for(int i=1;i<9;i++)Check(a.Update(3,.7+i*.08,.5-i*.04,.2,(3+i)*100)==0,"diagonal");
            a=Ready(1,100);
            for(int i=1;i<=30;i++)Check(a.Update(1,.7,.5-i*.009,.2,(3+i)*100)==0,"slow drift");
            a=Ready(1,100);
            Check(a.Update(1,.7,.35,.2,400)==0 && a.Update(1,.7,.29,.2,900)==0 && !a.Armed,"stale");
            a=Ready(1,100);
            Check(a.Update(1,.7,.40,.2,400)==0 && a.Update(1,.7,.2,.51,500)==0 && !a.Armed,"size jump");
            a=Ready(3,100);
            Check(a.Update(3,.7,.42,.2,400)==0 && a.Update(3,.7,Double.NaN,.2,500)==0 && !a.Armed,"non-finite");
            a=Ready(3,100);
            a.Update(3,.7,.44,.2,400); a.Reset();
            Check(!a.Armed && a.Update(3,.7,.24,.2,500)==0,"window change");
            Console.WriteLine("PASS {0} hand, finger, direction, dropout and repeat checks.",count);
        }
    }
}
