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
    }

    // x64. The first 101 members have stable indices in the public OrtApi C ABI.
    // A session owns its pinned input and all output buffers, reused until disposal.
    internal sealed class Net : IDisposable
    {
        [DllImport("onnxruntime.dll", ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern P OrtGetApiBase();
        delegate P Api(uint version);
        delegate P Env(int level, [MarshalAs(UnmanagedType.LPStr)] string name, out P env);
        delegate P New(out P value);
        delegate P With(P obj, int value);
        delegate P Call(P obj);
        delegate P Get(P obj, out P value);
        delegate P Name(P session, long index, P allocator, out P name);
        delegate P Open(P env, [MarshalAs(UnmanagedType.LPWStr)] string file, P options, out P result);
        delegate P Cpu(int kind,int memory,out P info);
        delegate P Tensor(P cpu,P data,long length,long[] shape,long rank,int kind,out P tensor);
        delegate P Infer(P net,P opts,P[] names,P[] inputs,long count,P[] outNames,long n,[In,Out] P[] outputs);
        delegate P Free(P allocator, P ptr);
        delegate void Release(P obj);
        static readonly P api = ((Api)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(OrtGetApiBase()),typeof(Api)))(12);
        static T Fn<T>(int index) where T:class
        {
            if(api==P.Zero) throw new NotSupportedException(L.T("系统识别组件版本过低","The system inference runtime is too old."));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api, index*8),typeof(T));
        }
        static void Check(P status)
        {
            if(status==P.Zero) return;
            string error = Marshal.PtrToStringAnsi(Fn<Call>(2)(status));
            Fn<Release>(93)(status);
            throw new InvalidOperationException(error);
        }
        static void Drop(int slot,ref P obj)
        {
            if(obj!=P.Zero) {Fn<Release>(slot)(obj); obj=P.Zero;}
        }
        P env,session,allocator;
        readonly P[] inNames = new P[1], inputs = new P[1];
        P[] names,outputs,buffers;
        float[][] output;
        public readonly float[] Input;
        readonly Infer run;
        GCHandle pin;
        public Net(string filename, int side)
        {
            P options=P.Zero, cpu=P.Zero, n;
            try {
                Check(Fn<Env>(3)(3,"VisionDesk",out env));
                Check(Fn<Call>(6)(env)); // No runtime telemetry.
                Check(Fn<New>(10)(out options));
                Check(Fn<With>(24)(options,1)); // Intra-op
                Check(Fn<With>(25)(options,1)); // Inter-op
                Check(Fn<Call>(19)(options));   // No idle CPU arena
                Check(Fn<With>(23)(options,2)); // Extended graph optimization
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models",filename);
                Check(Fn<Open>(7)(env,path,options,out session));
                Check(Fn<New>(78)(out allocator));
                Check(Fn<Name>(36)(session,0,allocator,out inNames[0]));
                Check(Fn<Get>(31)(session,out n));
                int count=n.ToInt32();
                names=new P[count]; outputs=new P[count]; buffers=new P[count];
                output=new float[count][];
                for(int i=0;i<count;i++) Check(Fn<Name>(37)(session,i,allocator,out names[i]));
                Input=new float[3*side*side];
                pin=GCHandle.Alloc(Input,GCHandleType.Pinned);
                Check(Fn<Cpu>(69)(0,0,out cpu));
                Check(Fn<Tensor>(49)(cpu,pin.AddrOfPinnedObject(),Input.Length*4,new long[]{1,3,side,side},4,1,out inputs[0]));
                run=Fn<Infer>(9);
            } catch {Dispose();throw;}
            finally {Drop(100,ref options);Drop(94,ref cpu);}
        }
        public float[][] Run()
        {
            Check(run(session,P.Zero,inNames,inputs,1,names,outputs.Length,outputs));
            for(int i=0;i<outputs.Length;i++) {
                if(output[i]==null) {
                    P shape=P.Zero,n;
                    try {
                        Check(Fn<Get>(65)(outputs[i],out shape));
                        Check(Fn<Get>(64)(shape,out n));
                        output[i]=new float[n.ToInt32()];
                        Check(Fn<Get>(51)(outputs[i],out buffers[i]));
                    } finally {Drop(99,ref shape);}
                }
                Marshal.Copy(buffers[i],output[i],0,output[i].Length);
            }
            return output;
        }
        public void Dispose()
        {
            if(outputs!=null) for(int i=0;i<outputs.Length;i++) Drop(96,ref outputs[i]);
            Drop(96,ref inputs[0]);
            if(pin.IsAllocated) pin.Free();
            if(allocator!=P.Zero) {
                if(inNames[0]!=P.Zero) Check(Fn<Free>(76)(allocator,inNames[0]));
                if(names!=null) foreach(P name in names) if(name!=P.Zero) Check(Fn<Free>(76)(allocator,name));
                allocator=P.Zero;
            }
            Drop(95,ref session);Drop(92,ref env);
        }
    }
}
