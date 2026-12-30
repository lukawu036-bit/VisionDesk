using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace VisionDesk
{
    // At most one pending UI delivery. Never buffer a stream, even during a modal dialog.
    internal sealed class Sensing
    {
        readonly Control ui;
        readonly Camera camera=new Camera();
        readonly object gate=new object();
        readonly Action<Sensing,Sample,Bitmap,bool> accept;
        readonly Action<Sensing,string> fail;
        readonly Stopwatch time=Stopwatch.StartNew();
        Face face;
        long next,absent=-1;
        int pending,shoot;
        volatile bool stopped;
        public volatile bool Detail, Analyze, Candidate, Eco;
        public volatile float Wide=0.99f;
        public Sensing(Control ui, Action<Sensing,Sample,Bitmap,bool> accept, Action<Sensing,string> fail) {
            this.ui=ui;this.accept=accept;this.fail=fail;
        }
        public void Start(string name) {
            Task.Run(delegate {
                if(stopped)return;
                try {camera.Start(name,Receive,Error);}
                catch(Exception){Error(L.T("无法启动彩色摄像头，请检查设备连接。","Cannot start the RGB camera. Check the device connection."));}
            });
        }
        public void Request(bool value){Interlocked.Exchange(ref shoot,value?1:0);}
        void Error(string reason){
            if(stopped)return;
            try {ui.BeginInvoke((Action)(()=>{if(!stopped)fail(this,reason);}));}
            catch(InvalidOperationException){}
        }
        void Receive(Bitmap frame) {
            if(stopped || (time.ElapsedMilliseconds<next && Volatile.Read(ref shoot)==0) ||
                Interlocked.Exchange(ref pending,1)!=0) return;
            lock(gate){
                if(stopped)return;
                long t=time.ElapsedMilliseconds;
                bool manual=Interlocked.Exchange(ref shoot,0)!=0;
                Sample s=new Sample();
                bool detail=Detail;
                if(Analyze){
                    if(face==null)face=new Face();
                    s=face.Read(frame,detail);
                }else if(face!=null){face.Dispose();face=null;}
                if(s.Present)absent=-1;
                else if(absent<0)absent=t;
                int rate=detail?(Eco?240:135):(Eco?550:350);
                next=t+((absent>=0 && t-absent>5000)?1000:rate);
                Bitmap copy=(manual || (Candidate && s.Present && (s.Jaw>0.28 || s.Smile>=Wide-0.01))) ? (Bitmap)frame.Clone():null;
                try {
                    ui.BeginInvoke((Action)delegate {
                        try {if(!stopped)accept(this,s,copy,manual);}
                        finally{if(copy!=null)copy.Dispose();Interlocked.Exchange(ref pending,0);}
                    });
                } catch(InvalidOperationException){if(copy!=null)copy.Dispose();Interlocked.Exchange(ref pending,0);}
            }
        }
        public Task Stop(){
            stopped=true;
            Candidate=false;
            Request(false);
            return Task.Run(delegate {
                try {camera.Dispose();}
                finally {
                    lock(gate){ if(face!=null){face.Dispose();face=null;} }
                }
            });
        }
    }
}
