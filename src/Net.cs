using System;
using System.IO;
using System.Runtime.InteropServices;
using P = System.IntPtr;
namespace VisionDesk
{
    internal sealed class Sample
    {
        public bool Present;
        public double Size,Yaw,Pitch,Jaw,Smile;
        public int HandSession {get;set;}
        public int HandKind {get;set;}
        public double HandX {get;set;}
        public double HandY {get;set;}
        public double HandSize {get;set;}
        public double Aspect {get;set;}
        public long HandTime {get;set;}
        public bool HandOnly {get;set;}
    }

    // x64, single inference owner. Each session holds one OS loader reference.
    // No function pointer may outlive the last reference to onnxruntime.dll.
    internal sealed class Net : IDisposable
    {
        // Zero-based indices in struct OrtApi (vendor/onnxruntime_c_api.h).
        enum Slot {
            GetErrorMessage=2, CreateEnv=3, DisableTelemetryEvents=6, CreateSession=7, Run=9,
            CreateSessionOptions=10, DisableCpuMemArena=19, SetSessionGraphOptimizationLevel=23,
            SetIntraOpNumThreads=24, SetInterOpNumThreads=25, SessionGetOutputCount=31,
            SessionGetInputName=36, SessionGetOutputName=37, CreateTensorAsOrtValue=48,
            GetTensorMutableData=51, GetTensorElementType=60, GetTensorShapeElementCount=64, GetTensorTypeAndShape=65,
            AllocatorFree=76, GetAllocatorWithDefaultOptions=78, ReleaseEnv=92, ReleaseStatus=93,
            ReleaseSession=95, ReleaseValue=96, ReleaseTensorTypeAndShapeInfo=99, ReleaseSessionOptions=100
        }
        const uint LOAD_LIBRARY_SEARCH_SYSTEM32=0x800;
        [DllImport("kernel32.dll", ExactSpelling=true, CharSet=CharSet.Unicode, SetLastError=true)]
        static extern P LoadLibraryExW(string path, P file, uint flags);
        [DllImport("kernel32.dll", ExactSpelling=true, CharSet=CharSet.Ansi)]
        static extern P GetProcAddress(P module,string name);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern bool FreeLibrary(P module);
        delegate P ApiBase();
        delegate P Api(uint version);
        delegate P Env(int level, [MarshalAs(UnmanagedType.LPStr)] string name, out P env);
        delegate P New(out P value);
        delegate P With(P obj, int value);
        delegate P Call(P obj);
        delegate P Get(P obj, out P value);
        delegate P GetTypeCode(P obj, out int value);
        delegate P Name(P session, long index, P allocator, out P name);
        delegate P Open(P env, [MarshalAs(UnmanagedType.LPWStr)] string file, P options, out P result);
        delegate P Tensor(P allocator,long[] shape,long rank,int kind,out P tensor);
        delegate P Infer(P net,P opts,P[] names,P[] inputs,long count,P[] outNames,long n,[In,Out] P[] outputs);
        delegate P Free(P allocator, P ptr);
        delegate void Release(P obj);
        P module,api;
        void LoadRuntime()
        {
            module=LoadLibraryExW(Path.Combine(Environment.SystemDirectory,"onnxruntime.dll"),P.Zero,LOAD_LIBRARY_SEARCH_SYSTEM32);
            if(module==P.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            P entry=GetProcAddress(module,"OrtGetApiBase");
            if(entry!=P.Zero) {
                P table=((ApiBase)Marshal.GetDelegateForFunctionPointer(entry,typeof(ApiBase)))();
                api=((Api)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table),typeof(Api)))(12);
            }
            if(api==P.Zero) throw new NotSupportedException(L.T("系统识别组件版本过低","The system inference runtime is too old."));
        }
        T Fn<T>(Slot slot) where T:class
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api, (int)slot*P.Size),typeof(T));
        }
        void Check(P status)
        {
            if(status==P.Zero) return;
            string error = Marshal.PtrToStringAnsi(Fn<Call>(Slot.GetErrorMessage)(status));
            Fn<Release>(Slot.ReleaseStatus)(status);
            throw new InvalidOperationException(error);
        }
        void Drop(Slot slot,ref P obj)
        {
            if(obj!=P.Zero) {Fn<Release>(slot)(obj); obj=P.Zero;}
        }
        P env,session,allocator;
        readonly P[] inNames = new P[1], inputs = new P[1];
        P[] names,outputs,buffers;
        float[][] output;
        public readonly int Side;
        public P Input {get;private set;}
        Infer run;
        public Net(string filename, int side, bool channelsLast=false)
        {
            if(side<1) throw new ArgumentOutOfRangeException("side");
            int elements=checked(3*side*side);
            Side=side;
            P options=P.Zero, n;
            try {
                LoadRuntime();
                Check(Fn<Env>(Slot.CreateEnv)(3,"VisionDesk",out env));
                Check(Fn<Call>(Slot.DisableTelemetryEvents)(env));
                try {
                    Check(Fn<New>(Slot.CreateSessionOptions)(out options));
                    Check(Fn<With>(Slot.SetIntraOpNumThreads)(options,1));
                    Check(Fn<With>(Slot.SetInterOpNumThreads)(options,1));
                    Check(Fn<Call>(Slot.DisableCpuMemArena)(options));
                    Check(Fn<With>(Slot.SetSessionGraphOptimizationLevel)(options,99)); // ORT_ENABLE_ALL
                    var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models",filename);
                    Check(Fn<Open>(Slot.CreateSession)(env,path,options,out session));
                } finally { Drop(Slot.ReleaseSessionOptions,ref options); }
                Check(Fn<New>(Slot.GetAllocatorWithDefaultOptions)(out allocator));
                Check(Fn<Name>(Slot.SessionGetInputName)(session,0,allocator,out inNames[0]));
                Check(Fn<Get>(Slot.SessionGetOutputCount)(session,out n));
                int count=n.ToInt32();
                names=new P[count]; outputs=new P[count]; buffers=new P[count];
                output=new float[count][];
                for(int i=0;i<count;i++) Check(Fn<Name>(Slot.SessionGetOutputName)(session,i,allocator,out names[i]));
                // Allocate the input in the tensor, so ReleaseValue frees it immediately.
                long[] shape=channelsLast?new long[]{1,side,side,3}:new long[]{1,3,side,side};
                Check(Fn<Tensor>(Slot.CreateTensorAsOrtValue)(allocator,shape,4,1,out inputs[0]));
                Check(Fn<Get>(Slot.GetTensorMutableData)(inputs[0],out n));
                Input=n;
                // Preserve the zero input of a newly constructed Net for standalone runs.
                unsafe { float* p=(float*)Input; for(int i=0;i<elements;i++) p[i]=0; }
                run=Fn<Infer>(Slot.Run);
            } catch {Dispose();throw;}
        }
        public float[][] Run()
        {
            if(run==null) throw new ObjectDisposedException("Net");
            Check(run(session,P.Zero,inNames,inputs,1,names,outputs.Length,outputs));
            for(int i=0;i<outputs.Length;i++) {
                if(output[i]==null) {
                    P shape=P.Zero,n;
                    int kind;
                    try {
                        Check(Fn<Get>(Slot.GetTensorTypeAndShape)(outputs[i],out shape));
                        Check(Fn<GetTypeCode>(Slot.GetTensorElementType)(shape,out kind));
                        if(kind!=1) throw new InvalidDataException("Expected a float32 output tensor.");
                        Check(Fn<Get>(Slot.GetTensorShapeElementCount)(shape,out n));
                        Check(Fn<Get>(Slot.GetTensorMutableData)(outputs[i],out buffers[i]));
                        output[i]=new float[n.ToInt32()];
                    } finally {Drop(Slot.ReleaseTensorTypeAndShapeInfo,ref shape);}
                }
                Marshal.Copy(buffers[i],output[i],0,output[i].Length);
            }
            return output;
        }
        public void Dispose()
        {
            if(module==P.Zero) return;
            run=null;
            Input=P.Zero;
            output=null;
            if(outputs!=null) for(int i=0;i<outputs.Length;i++) Drop(Slot.ReleaseValue,ref outputs[i]);
            Drop(Slot.ReleaseValue,ref inputs[0]);
            try {
                if(allocator!=P.Zero) {
                    var free=Fn<Free>(Slot.AllocatorFree);
                    if(inNames[0]!=P.Zero) Check(free(allocator,inNames[0]));
                    if(names!=null) foreach(P name in names) if(name!=P.Zero) Check(free(allocator,name));
                    allocator=P.Zero;
                }
            } finally {
                Drop(Slot.ReleaseSession,ref session);
                Drop(Slot.ReleaseEnv,ref env);
                api=P.Zero;
                FreeLibrary(module);
                module=P.Zero;
            }
        }
    }
}
