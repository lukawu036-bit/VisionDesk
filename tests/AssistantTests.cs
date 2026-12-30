using System;
using System.IO;
using System.Threading;
namespace VisionDesk {
    internal static class AssistantTests {
        static int n;
        static void Verify(bool b,string msg){if(!b)throw new Exception(msg);n++;}
        static void Main(){
            try{Run();}
            catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.Message);Environment.ExitCode=1;}
        }
        // Reproducible 4 Hz observations. Looking down decreases the measured
        // pitch. Primary and guide yaw can be reversed by camera orientation.
        static int Pose(GuideMotion m,long now,double tilt,int target=0,double yaw=-21,
            bool valid=true,int threshold=8,int side=0){
            int result=m.Update(target,side,valid,yaw,-5-tilt,-21,5,-5,threshold,now);
            Verify(m.Progress>=0 && m.Progress<=100 && (!m.Armed || (m.Bright && m.Tracking)),"feedback bounds");
            Verify(result==0 || (valid && m.Tracking && m.Bright && !m.Armed && m.Progress==100),"turn requires measured pose");
            return result;
        }
        static GuideMotion Enter(int threshold=8,int side=0){
            var m=new GuideMotion();
            Verify(Pose(m,0,0,side,-21,true,threshold,side)==0 && m.Tracking && !m.Bright,"entry");
            Verify(Pose(m,250,0,side,-21,true,threshold,side)==0 && !m.Armed,"brief look");
            Verify(Pose(m,500,0,side,-21,true,threshold,side)==0 && m.Armed,"neutral on guide");
            return m;
        }
        static void EntryAndCadence(){
            foreach(int threshold in new[]{6,8,10,13}){
                foreach(int sign in new[]{-1,1}){
                    var m=new GuideMotion();
                    Pose(m,0,sign*4.8,threshold:threshold);
                    Pose(m,250,sign*4.3,threshold:threshold);
                    Verify(Pose(m,500,sign*5,threshold:threshold)==0 && m.Armed && Math.Abs(m.Tilt)<1,
                        "stable seating offset is corrected once");
                    Verify(Pose(m,750,sign*5+threshold+1,threshold:threshold)==0 &&
                        Pose(m,1000,sign*5+threshold+1,threshold:threshold)==1,"turn relative to corrected pitch");
                    for(int t=1250;t<3500;t+=250)
                        Verify(Pose(m,t,sign*5+threshold+1,threshold:threshold)==0 && !m.Armed,"no drift into re-arm");
                }
            }
            var held=new GuideMotion();
            for(int t=0;t<=3000;t+=250)
                Verify(Pose(held,t,9)==0 && !held.Armed,"look begins with head already lowered");
            for(int t=3250;t<=4250;t+=250)
                Verify(Pose(held,t,4.8)==0 && !held.Armed,"late offset cannot redefine neutral");
            Verify(Pose(held,4500,0)==0 && held.Armed,"real neutral restores readiness");
            var drifting=new GuideMotion();
            Pose(drifting,0,0);Pose(drifting,250,2.5);
            Verify(Pose(drifting,500,5)==0 && !drifting.Armed && drifting.Tilt==5,"unstable entry is not learned");
            foreach(int period in new[]{143,250}){
                foreach(bool drop in new[]{false,true}){
                    var m=new GuideMotion();
                    int turns=0;
                    for(int i=0;i<27;i++){
                        bool good=!drop || i!=6;
                        int step=Pose(m,i*period,i<5?4.5:13.5,good?0:-1,-21,good);
                        if(step!=0)Verify(step==1 && i>=5 && i<=7 && good,"turn timing at "+period+" ms");
                        turns+=step;
                    }
                    Verify(turns==1 && !m.Armed,"one sustained nod at "+period+" ms with dropout="+drop);
                    Verify(Pose(m,27*period,4.5)==0 && m.Armed,"neutral after long hold");
                }
            }
        }
        static void Motion(){
            var m=new GuideMotion();
            for(int t=0;t<1250;t+=250)
                Verify(Pose(m,t,t<500?0:10,-1)==0 && !m.Bright,"unconfirmed yaw cannot establish a look");
            m=Enter();
            Verify(Pose(m,750,9)==0 && m.Tilt==9 && m.Progress>0 && m.Progress<100,"measured tilt");
            Verify(Pose(m,1000,7.2)==1,"4 Hz peak below ten degrees with noise");
            Verify(Pose(m,1250,9)==0 && !m.Armed,"held after turn");
            Verify(Pose(m,1500,0)==0 && !m.Armed,"cooldown blocks early neutral");
            Verify(Pose(m,1750,-9)==0 && Pose(m,2000,-9)==0 && Pose(m,2250,-9)==0,"no repeat without fresh neutral");
            Verify(Pose(m,2500,0)==0 && m.Armed,"return to neutral after cooldown");
            Verify(Pose(m,2750,-8)==0 && m.Tilt==-8 && Pose(m,3000,-10)==-1,"up is previous");

            m=Enter();
            Verify(Pose(m,750,5.5)==0 && m.RequestBurst,"begin a short sample burst near the threshold");
            Verify(Pose(m,875,8.9)==0 && !m.RequestBurst && Pose(m,1000,7)==0 &&
                Pose(m,1125,5.6)==1,"shallow nod with a single full peak and two supporting readings");
            Verify(Pose(m,1250,0)==0 && Pose(m,1375,-10)==0 && Pose(m,1625,-10)==0,
                "return overshoot cannot undo a successful turn");
            m=Enter();
            Verify(Pose(m,750,8.9)==0 && Pose(m,1000,0)==0 && Pose(m,1250,-10)==0 &&
                Pose(m,1500,-10)==0 && Pose(m,1750,-10)==0 && !m.Armed,
                "one short peak and a rebound cannot turn backwards");
            Verify(Pose(m,2000,0)==0 && Pose(m,2250,-10)==0 && Pose(m,2500,-9)==-1,
                "deliberate upward tilt after the rebound");
            m=Enter();
            Verify(Pose(m,750,5.5)==0 && m.RequestBurst && Pose(m,1000,7)==0 && !m.RequestBurst &&
                Pose(m,1500,7)==0 && !m.RequestBurst,"quiet reading does not keep requesting faster sampling");
            Verify(Pose(m,1750,0)==0 && Pose(m,2000,6)==0 && m.RequestBurst,"neutral permits another burst");

            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1000,12,0,-21,false)==0 && !m.Tracking &&
                !m.Armed && m.Bright && m.Progress==0,"missing pose never commits");
            Verify(Pose(m,1250,8.5)==1,"recover one dropped frame");
            m=Enter();
            Verify(Pose(m,750,10)==0 && Pose(m,1000,8,-1,-8)==0 && !m.Tracking && m.Bright,
                "ambiguous midpoint cannot turn");
            Verify(Pose(m,1250,9)==1,"recover from one ambiguous angle");
            m=Enter();
            Verify(Pose(m,750,10)==0 && Pose(m,1000,9,-1,-16)==1,"brief target loss with clear secondary yaw");
            m=Enter();
            Verify(Pose(m,750,0,-1)==0 && Pose(m,1000,9,-1)==0 &&
                Pose(m,1250,9,-1)==0 && !m.Bright,"uncertain target cannot extend grace");
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1000,9,0,4)==0 && !m.Bright && !m.Tracking,
                "filtered target lags a turn to the primary");
            Verify(Pose(m,1250,9)==0 && Pose(m,1500,9)==0 && Pose(m,1750,9)==0 && !m.Armed,
                "already tilted on reentry");
            Verify(Pose(m,2000,1)==0 && m.Armed && Pose(m,2250,9)==0 && Pose(m,2500,9)==1,
                "reentry followed by deliberate nod");
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1000,10,1,-19)==0 && !m.Bright,
                "explicit other-screen target vetoes old yaw");
            m=Enter();
            Verify(Pose(m,750,10)==0 && Pose(m,1000,-10)==0 && Pose(m,1250,0)==0,
                "direction change and short spikes");
            Verify(Pose(m,1500,9)==0 && Pose(m,1600,9)==0 && m.Progress<100 && Pose(m,1720,9)==1,
                "high frame rate still needs hold time");

            foreach(int threshold in new[]{6,8,10,13}){
                m=Enter(threshold,1);
                Verify(Pose(m,750,threshold-0.25,1,-21,true,threshold,1)==0 &&
                    Pose(m,1000,threshold-0.25,1,-21,true,threshold,1)==0,"below threshold "+threshold);
                Verify(Pose(m,1250,threshold,1,-21,true,threshold,1)==0 &&
                    Pose(m,1500,threshold,1,-21,true,threshold,1)==1,"right display threshold "+threshold);
            }
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1000,9,0,-21,true,6)==0 && !m.Bright,"sensitivity change resets hold");
            m=Enter();
            Verify(Pose(m,750,9)==0 && m.Expire(1501) && !m.Bright && !m.Tracking && !m.Armed &&
                m.Tilt==0 && m.Progress==0 && !m.Expire(1502),"timer expiration without samples");
            Verify(Pose(m,1750,9)==0 && !m.Bright,"no turn across a camera stall");
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1600,9)==0 && !m.Bright,"expiration without timer tick");
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,20,9)==0 && !m.Bright,"clock rolled back");
            m=Enter();
            Verify(Pose(m,750,9)==0 && Pose(m,1000,Double.NaN)==0 && !m.Tracking &&
                Pose(m,1250,9,0,Double.PositiveInfinity)==0 && !m.Tracking,"invalid pose");
            Verify(m.Update(0,0,true,-21,-14,-21,-16,-5,8,1500)==0 && !m.Bright,"weak calibration");
            Verify(m.Update(0,0,true,-21,-14,-21,5,Double.NaN,8,1750)==0 && !m.Bright,"invalid calibration");
            m=Enter();
            m.Reset();
            Verify(!m.Bright && !m.Armed && !m.Tracking && m.Tilt==0 && m.Progress==0,"reset feedback");
        }
        static void Run(){
            Motion();
            EntryAndCadence();
            var m=new GuideMotion();
            Verify(!m.Bright,"initial");
            Verify(m.Sample(true,-10,-10,0)==0 && !m.Bright,"single look");
            Verify(m.Sample(true,-9,-10,305)==0 && m.Bright,"steady look");
            Verify(m.Sample(true,-26,-10,500)==0 && m.Sample(true,-8,-10,750)==0,"short bob ignored");
            Verify(m.Sample(true,-25,-10,1000)==0 && m.Sample(true,-25,-10,1500)==1,"down");
            Verify(m.Sample(true,-30,-10,2040)==0 && m.Sample(true,-30,-10,2660)==0,"one step per tilt");
            m.Sample(true,-9,-10,2860);
            Verify(m.Sample(true,7,-10,3120)==0 && m.Sample(true,8,-10,3600)==-1,"up");
            Verify(m.Sample(false,0,null,3800)==0 && m.Bright,"brief glance away");
            Verify(m.Sample(false,0,null,4350)==0 && m.Sample(false,0,null,4810)==0 && !m.Bright,"dim after leaving");
            m.Sample(true,0,null,4900);m.Sample(true,0,null,5300);
            Verify(m.Sample(true,-15,null,5700)==0 && m.Sample(true,-18,null,6240)==1,"old calibration");
            Verify(m.Sample(true,-18,null,7400)==0 && !m.Bright,"stale");
            foreach(string bad in new[]{"",null,"http://example.org","file:///bad","https://127.0.0.1","javascript:alert()","https://localhost","https://example.org:444","https://pw@example.org/"}){
                Verify(GuideLink.Check(bad)==null,"rejected url");
            }
            Verify(GuideLink.Check("https://zh.stardewvalleywiki.com/草莓")!=null,"valid link");
            string dir=Path.Combine(Path.GetTempPath(),"VisionDeskUpdates-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(dir,"local.json"),temp=Path.Combine(dir,"data.tmp");
            try{
                using(var w=new GuideUpdates(dir)){
                    Verify(w.Active && !w.Consume(0),"watch");
                    File.WriteAllText(temp,"{}");
                    Thread.Sleep(60);Verify(!w.Consume(40),"temp ignored");
                    File.Move(temp,file);
                    Verify(SpinWait.SpinUntil(()=>w.Consume(100),2000),"publish");
                    File.AppendAllText(file,"\n");Thread.Sleep(60);
                    Verify(!w.Consume(1100),"coalesce");
                    Verify(SpinWait.SpinUntil(()=>w.Consume(2800),2000),"refresh");
                    w.Dispose();Verify(!w.Active,"turn off");
                }
            }finally{
                if(File.Exists(file))File.Delete(file);
                if(File.Exists(temp))File.Delete(temp);
                if(Directory.Exists(dir))Directory.Delete(dir);
            }
            Console.WriteLine("PASS: {0} gesture, link and data handoff checks.",n);
        }
    }
}
