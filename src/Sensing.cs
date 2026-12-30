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
        readonly Action deliver;
        readonly Stopwatch time=Stopwatch.StartNew();
        Face face;
        HandTracker hands;
        int currentHandSession;
        long nextHand, followUntil;
        public volatile int HandSession;
        public long HandAge(Sample frame){return time.ElapsedMilliseconds-frame.HandTime;}
        Sample sample;
        Bitmap photo;
        bool requested;
        long next,previous=-1000,burstUntil=-1,absent=-1;
        int pending,shoot;
        volatile bool stopped;
        public volatile bool Detail, Analyze, Candidate, Eco;
        public volatile float Wide=0.99f;
        public Sensing(Control ui, Action<Sensing,Sample,Bitmap,bool> accept, Action<Sensing,string> fail) {
            this.ui=ui;this.accept=accept;this.fail=fail;deliver=Deliver;
        }
        public void Start(string name) {
            Task.Run(delegate {
                if(stopped)return;
                try {camera.Start(name,Receive,Error);}
                catch(Exception){Error(L.T("无法启动彩色摄像头，请检查设备连接。","Cannot start the RGB camera. Check the device connection."));}
            });
        }
        public void Request(bool value){Interlocked.Exchange(ref shoot,value?1:0);}
        // One short burst per nod. The UI can request it after the worker has
        // already scheduled the next normal frame. No extra thread or timer.
        public void SampleGesture(){Interlocked.Exchange(ref burstUntil,time.ElapsedMilliseconds+480);}
        void Error(string reason){
            if(stopped)return;
            try {ui.BeginInvoke((Action)(()=>{if(!stopped)fail(this,reason);}));}
            catch(InvalidOperationException){}
        }
        // The queued delegate holds no bitmap. Either the UI or Stop takes
        // ownership, including when the UI handle is destroyed before delivery.
        void DropPhoto(){
            Bitmap copy=Interlocked.Exchange(ref photo,null);
            if(copy!=null)copy.Dispose();
        }
        void Deliver(){
            Bitmap copy=Interlocked.Exchange(ref photo,null);
            try {if(!stopped)accept(this,sample,copy,requested);}
            finally {
                if(copy!=null)copy.Dispose();
                Interlocked.Exchange(ref pending,0);
            }
        }
        void Receive(Bitmap frame) {
            long at=time.ElapsedMilliseconds;
            int session=HandSession;
            bool handDue=session!=currentHandSession || (session!=0 && at>=nextHand);
            bool faceDue=at>=next || Volatile.Read(ref shoot)!=0 ||
                (Detail && at-previous>=105 && at<=Interlocked.Read(ref burstUntil));
            if(stopped || (!handDue && !faceDue) || Interlocked.Exchange(ref pending,1)!=0) return;
            lock(gate){
                if(stopped)return;
                long t=time.ElapsedMilliseconds;
                bool manual=Interlocked.Exchange(ref shoot,0)!=0;
                Sample s;
                bool detail=Detail;
                if(!faceDue && !manual){
                    s=new Sample{HandOnly=true};
                }else if(Analyze){
                    if(face==null)face=new Face();
                    s=face.Read(frame,detail);
                }else{
                    if(face!=null){face.Dispose();face=null;}
                    s=new Sample();
                }
                if(stopped)return;
                if(!s.HandOnly){
                    if(s.Present)absent=-1;
                    else if(absent<0)absent=t;
                    int rate=detail?(Eco?240:135):(Eco?550:350);
                    bool idle=absent>=0 && t-absent>5000;
                    if(idle && face!=null)face.ReleaseMesh();
                    previous=t;
                    next=t+(idle?1000:rate);
                }
                // A single camera feeds independent schedules. Extra hand
                // observations never repeat face inference or update timers.
                if(handDue && session==HandSession){
                    if(session!=currentHandSession){currentHandSession=session;followUntil=0;}
                    if(session==0){
                        if(hands!=null){hands.Dispose();hands=null;}
                    }else{
                        s.HandSession=session;s.HandTime=t;
                        try{
                            if(hands==null)hands=new HandTracker();
                            hands.Read(frame,s,t);
                            if(s.HandKind>0)followUntil=t+650;
                        }catch(Exception){
                            if(hands!=null){hands.Dispose();hands=null;}
                            s.HandKind=-1;
                        }
                        nextHand=t+(t<followUntil?(Eco?85:65):(Eco?220:150));
                    }
                }
                if(stopped)return;
                sample=s;
                requested=manual;
                if(manual || (Candidate && s.Present && (s.Jaw>0.28 || s.Smile>=Wide-0.01)))
                    photo=(Bitmap)frame.Clone();
                try {ui.BeginInvoke(deliver);}
                catch(InvalidOperationException){DropPhoto();Interlocked.Exchange(ref pending,0);}
            }
        }
        public Task Stop(){
            stopped=true;
            HandSession=0;
            Candidate=false;
            Request(false);
            DropPhoto();
            return Task.Run(delegate {
                try {camera.Dispose();}
                finally {
                    lock(gate){
                        DropPhoto();
                        try{if(hands!=null){hands.Dispose();hands=null;}}
                        finally{if(face!=null){face.Dispose();face=null;}}
                    }
                }
            });
        }
    }
}
