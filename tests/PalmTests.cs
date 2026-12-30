using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace VisionDesk
{
    internal static class PalmTests
    {
        static void Verify(bool valid,string label)
        {
            if(!valid)throw new Exception(label);
        }

        static bool Near(double actual,double expected)
        {
            return Math.Abs(actual-expected)<1e-6;
        }

        static void Locations()
        {
            double x,y,size;
            var points=new double[14];
            var boxes=new float[2016*18];
            var scores=new float[2016];
            var output=new[]{boxes,scores};
            Verify(!Palm.Decode(output,640,360,points,out x,out y,out size),"no hand");
            // Stride 8, cell (10,9). Anchor (84,76), center (96,96).
            int i=(9*24+10)*2;
            boxes[i*18]=12;boxes[i*18+1]=20;
            boxes[i*18+2]=boxes[i*18+3]=27;
            scores[i]=0.3f;
            Verify(!Palm.Decode(output,640,360,points,out x,out y,out size),"low confidence");
            scores[i]=1;
            Verify(Palm.Decode(output,640,360,points,out x,out y,out size) &&
                Near(x,0.5) && Near(y,0.5) && Near(size,0.25),"landscape letterbox");
            Verify(Near(points[0],280) && Near(points[1],180-20*640.0/192),"landmark pixels");
            Array.Copy(boxes,i*18,boxes,(i+1)*18,18);
            scores[i+1]=1;
            boxes[(i+1)*18+1]=24;
            Verify(Palm.Decode(output,640,360,points,out x,out y,out size) &&
                Near(y,0.5+2*640.0/192/360),"same palm blended");
            // Stride 16, final cell and final anchor. Shift to (128,144).
            int j=2015;
            scores[j]=2;
            boxes[j*18]=-56;boxes[j*18+1]=-40;
            boxes[j*18+2]=boxes[j*18+3]=24;
            Verify(!Palm.Decode(output,360,640,points,out x,out y,out size) &&
                x==0 && y==0 && size==0,"two hands");
            scores[i]=scores[i+1]=0;
            Verify(Palm.Decode(output,360,640,points,out x,out y,out size) &&
                Near(x,0.5+32*640.0/192/360) && Near(y,0.75) && Near(size,0.125),"portrait letterbox");
            boxes[j*18+4]=float.NaN;
            Verify(!Palm.Decode(output,360,640,points,out x,out y,out size),"bad landmark");
            boxes[j*18+4]=0;boxes[j*18]=0;
            Verify(!Palm.Decode(output,360,640,points,out x,out y,out size),"center in padding");
        }

        // No camera, sample photograph, or network access needed.
        static void Pixels()
        {
            if(!File.Exists(Path.Combine(Environment.SystemDirectory,"onnxruntime.dll"))){
                Console.WriteLine("SKIP palm inference: no system runtime");
                return;
            }
            using(var b=new Bitmap(192,192,PixelFormat.Format24bppRgb)){
                using(var net=new Net("palm_detection_mediapipe_2023feb.onnx",192,true)){
                    var rgb=new float[3];
                    b.SetPixel(0,0,Color.FromArgb(255,128,0));
                    b.SetPixel(191,0,Color.Blue);
                    Palm.Fill(b,net,96,96,192,1,0);
                    Marshal.Copy(net.Input,rgb,0,3);
                    Verify(Near(rgb[0],1) && Near(rgb[1],128.0/255) && rgb[2]==0,"RGB packing");
                    Palm.Fill(b,net,96,96,192,0,1);
                    Marshal.Copy(net.Input,rgb,0,3);
                    Verify(rgb[0]==0 && rgb[1]==0 && Near(rgb[2],1),"rotated crop");
                    Palm.Fill(b,net,96,96,384,1,0);
                    Marshal.Copy(net.Input,rgb,0,3);
                    Verify(rgb[0]==0 && rgb[1]==0 && rgb[2]==0,"black border");
                }
                using(var p=new Palm()){
                    double x,y,size;
                    Verify(!p.Read(b,out x,out y,out size),"no detections on blank frame");
                    p.Dispose();
                    bool rejected=false;
                    try {p.Read(b,out x,out y,out size);}
                    catch(ObjectDisposedException){rejected=true;}
                    Verify(rejected,"disposed detector accepted frame");
                }
            }
        }
        public static void Main()
        {
            Locations();
            Pixels();
            Console.WriteLine("PASS palm anchors, letterbox geometry, landmarks and ambiguity checks.");
        }
    }
}
