using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace VisionDesk
{
    // OpenCV Zoo MediaPipe palm model. Only one frame and one candidate cluster
    // are needed. The session, its tensor buffers and the keypoints are reused.
    internal sealed class Palm : IDisposable
    {
        const int Side=192, Count=2016, Width=18;
        readonly Net detector=new Net("palm_detection_mediapipe_2023feb.onnx",Side,true);
        // Seven (x,y) landmarks in source pixels, valid after a successful Read.
        public readonly double[] Points=new double[14];

        // Sample a square directly into the NHWC input, without creating an RGB
        // bitmap. The first local axis is (cos,sin), the second is (-sin,cos).
        internal static unsafe void Fill(Bitmap frame,Net net,double cx,double cy,double side,double cos,double sin)
        {
            if(net.Input==IntPtr.Zero)throw new ObjectDisposedException("Net");
            int n=net.Side,w=frame.Width,h=frame.Height;
            var fmt=frame.PixelFormat==PixelFormat.Format24bppRgb?PixelFormat.Format24bppRgb:PixelFormat.Format32bppArgb;
            int bpp=fmt==PixelFormat.Format24bppRgb?3:4;
            var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,fmt);
            try {
                int stride=data.Stride;
                byte* start=(byte*)data.Scan0;
                float* dest=(float*)net.Input;
                double a=side*cos/n,b=side*sin/n,mid=(n-1)*0.5;
                const float norm=1f/255f;
                for(int row=0;row<n;row++){
                    double x=cx-0.5-a*mid-b*(row-mid);
                    double y=cy-0.5-b*mid+a*(row-mid);
                    for(int col=0;col<n;col++,x+=a,y+=b,dest+=3){
                        if(!(x>=0 && y>=0 && x<w && y<h)){
                            dest[0]=dest[1]=dest[2]=0;
                            continue;
                        }
                        int ix=(int)x,iy=(int)y;
                        float fx=(float)(x-ix),fy=(float)(y-iy);
                        byte* top=start+iy*stride+ix*bpp;
                        byte* bottom=iy+1<h?top+stride:top;
                        int right=ix+1<w?bpp:0;
                        for(int c=0;c<3;c++){
                            float u=top[c]+fx*(top[c+right]-top[c]);
                            float v=bottom[c]+fx*(bottom[c+right]-bottom[c]);
                            dest[2-c]=(u+fy*(v-u))*norm;
                        }
                    }
                }
            } finally {frame.UnlockBits(data);}
        }

        struct Box
        {
            public double AX,AY,X,Y,W,H;
            public Box(float[] data,int i)
            {
                // Two anchors per cell at stride 8, then six at stride 16.
                int stride=i<1152?8:16,cell=i<1152?i/2:(i-1152)/6;
                AX=(cell%(Side/stride)+0.5)*stride;
                AY=(cell/(Side/stride)+0.5)*stride;
                int k=i*Width;
                X=AX+data[k];Y=AY+data[k+1];W=data[k+2];H=data[k+3];
            }
            public bool Overlaps(Box b)
            {
                double w=Math.Min(Math.Min(W,b.W),(W+b.W)*0.5-Math.Abs(X-b.X));
                double h=Math.Min(Math.Min(H,b.H),(H+b.H)*0.5-Math.Abs(Y-b.Y));
                return w>0 && h>0 && w*h>0.3*(W*H+b.W*b.H-w*h);
            }
        }

        // Coordinates and height are fractions of the original image dimensions.
        internal static bool Decode(float[][] output,int w,int h,double[] points,
            out double x,out double y,out double size)
        {
            x=y=size=0;
            if(output.Length!=2 || output[0].Length!=Count*Width || output[1].Length!=Count)
                throw new InvalidDataException(L.T("手掌模型输出格式不匹配。","Unexpected palm model output."));
            var boxes=output[0];var scores=output[1];
            int best=-1;
            double high=0.405465; // sigmoid(logit) >= 0.60
            for(int i=0;i<Count;i++){
                if(scores[i]>high){high=scores[i];best=i;}
            }
            if(best<0)return false;
            var top=new Box(boxes,best);
            double scale=Math.Max(w,h)/(double)Side;
            double padX=(Side*scale-w)*0.5,padY=(Side*scale-h)*0.5;
            double total=0,sx=0,sy=0,sh=0;
            Array.Clear(points,0,points.Length);
            for(int i=0;i<Count;i++){
                if(!(scores[i]>0))continue;
                var b=new Box(boxes,i);
                // A second plausible palm makes the direction ambiguous.
                if(!top.Overlaps(b))return false;
                double weight=1.0/(1+Math.Exp(-scores[i]));
                total+=weight;sx+=weight*b.X;sy+=weight*b.Y;sh+=weight*b.H;
                int k=i*Width+4;
                for(int j=0;j<14;j+=2){
                    points[j]+=weight*(b.AX+boxes[k+j]);
                    points[j+1]+=weight*(b.AY+boxes[k+j+1]);
                }
            }
            if(!(total>0))return false;
            double mul=scale/total;
            sx=(sx*mul-padX)/w;sy=(sy*mul-padY)/h;sh=sh*mul/h;
            if(!(sx>0 && sx<1 && sy>0 && sy<1 && sh>=0.04 && sh<=1))return false;
            for(int j=0;j<14;j+=2){
                points[j]=points[j]*mul-padX;
                points[j+1]=points[j+1]*mul-padY;
                if(!(Math.Abs(points[j])<2*w && Math.Abs(points[j+1])<2*h))return false;
            }
            x=sx;y=sy;size=sh;
            return true;
        }
        public bool Read(Bitmap frame,out double x,out double y,out double size)
        {
            if(frame==null)throw new ArgumentNullException("frame");
            int w=frame.Width,h=frame.Height;
            Fill(frame,detector,w*0.5,h*0.5,Math.Max(w,h),1,0);
            return Decode(detector.Run(),w,h,Points,out x,out y,out size);
        }
        public void Dispose(){detector.Dispose();}
    }
}
