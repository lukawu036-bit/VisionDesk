using System;
using System.Linq;
using System.Diagnostics;
namespace VisionDesk {
    class NetTest {
        public static void Main() {
            using(var d=new Net("face_detection_short_range.onnx",128))
            using(var m=new Net("face_mesh_Nx3x192x192.onnx",192))
            {
                foreach(var net in new[]{d,m}) {
                    var x=net.Run();
                    Console.WriteLine(string.Join(" ",x.Select(t=>t.Length + " ["+t[0]+"]")));
                    var sw=Stopwatch.StartNew();
                    for(int i=0;i<100;i++) net.Run();
                    Console.WriteLine(sw.Elapsed.TotalMilliseconds/100+" ms/frame");
                }
            }
        }
    }
}
