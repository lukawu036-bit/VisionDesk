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
        static void Run(){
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
