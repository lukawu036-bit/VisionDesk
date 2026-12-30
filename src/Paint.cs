using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
namespace VisionDesk {
    internal partial class Host {
        static readonly Color white=Color.White,ink=C("162D32"), muted=C("63747B"),line=C("E1E7E7"),
            green=C("087968"),pale=C("DCF2EB"),bg=C("F4F7F7"),amber=C("AE5226");
        static readonly string[] tints={"DDF4EB","E4EFFC","EAE6FC","F9EDCD","FCE5DC","E6EBF3"};
        static readonly string[] tones={"077763","316FB5","6952B2","936519","B24D2D","4A6385"};
        static Color C(string s){return Color.FromArgb(255,Color.FromArgb(Convert.ToInt32(s,16)));}
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            var path=new GraphicsPath();
            r=Math.Min(Math.Min(w,h)/2,r);
            float d=r*2;
            if(d<1){path.AddRectangle(new RectangleF(x,y,w,h));return path;}
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();return path;
        }
        Graphics g;
        void Box(float x,float y,float w,float h,float r,Color fill,Color? border=null){
            if(w<=0||h<=0)return;
            using(var path=Round(x,y,w,h,r)){
                using(var b=new SolidBrush(fill))g.FillPath(b,path);
                if(border!=null)using(var p=new Pen(border.Value,1))g.DrawPath(p,path);
            }
        }
        void Txt(string text,float x,float y,float size,Color color,bool bold=false,float width=750,int align=0,string family=null){
            if(string.IsNullOrEmpty(text)||width<1)return;
            using(var font=new Font(family??(L.English?"Segoe UI":"Microsoft YaHei UI"),size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(color))
            using(var fmt=new StringFormat(StringFormatFlags.NoWrap)){
                fmt.Trimming=StringTrimming.EllipsisCharacter;
                fmt.LineAlignment=StringAlignment.Center;
                fmt.Alignment=(StringAlignment)align;
                g.DrawString(text,font,b,new RectangleF(x-1,y-1,width+2,size*1.65f+2),fmt);
            }
        }
        void Dot(float x,float y,float r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);}
        void Ln(float x,float y,float X,float Y,Color color,float stroke=1){using(var p=new Pen(color,stroke))g.DrawLine(p,x,y,X,Y);}
        void PathLine(Pen p,params float[] a){
            PointF[] points=new PointF[a.Length/2];
            for(int i=0;i<points.Length;i++)points[i]=new PointF(a[i*2],a[i*2+1]);
            g.DrawLines(p,points);
        }
        void Glyph(string name,float x,float y,float size,Color c){
            var saved=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
            using(var p=new Pen(c,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                switch(name){
                    case "home":for(int i=0;i<4;i++)using(var z=Round(3+i%2*10,3+i/2*10,7.7f,7.7f,2))g.DrawPath(p,z);break;
                    case "screen":using(var z=Round(2,4,20,13,2))g.DrawPath(p,z);PathLine(p,8,21,16,21);PathLine(p,12,18,12,21);break;
                    case "wheel":using(var z=Round(5,2,14,20,7))g.DrawPath(p,z);PathLine(p,12,6,12,10);break;
                    case "book":PathLine(p,12,6,9,4,3,4,3,19,9,19,12,21,15,19,21,19,21,4,15,4,12,6,12,21);break;
                    case "clock":g.DrawEllipse(p,2.5f,2.5f,19,19);PathLine(p,12,6,12,12,16,14);break;
                    case "posture":g.DrawEllipse(p,9,2,6,6);g.DrawArc(p,5,11,14,13,185,170);PathLine(p,4,14,4,20,20,20,20,14);break;
                    case "auto":g.DrawArc(p,3,3,18,18,198,122);g.DrawArc(p,3,3,18,18,18,122);PathLine(p,19,3,19,7,15,7);PathLine(p,5,21,5,17,9,17);Dot(12,12,2.1f,c);break;
                    case "game":g.DrawBeziers(p,new PointF[]{new PointF(12,6),new PointF(8,6),new PointF(5,3),new PointF(3,11),new PointF(0,23),new PointF(5,21),new PointF(9,16),new PointF(11,16),new PointF(13,16),new PointF(15,16),new PointF(19,21),new PointF(24,23),new PointF(21,11),new PointF(19,3),new PointF(16,6),new PointF(12,6)});PathLine(p,6,11,10,11);PathLine(p,8,9,8,13);Dot(17,10,1.2f,c);Dot(15,12,1.2f,c);break;
                    case "camera": PathLine(p,4,7,7,7,9,4,15,4,17,7,20,7,22,9,22,18,20,20,4,20,2,18,2,9,4,7);g.DrawEllipse(p,8.3f,9.3f,7.4f,7.4f);break;
                    case "play":using(var z=Round(2,4,20,16,4))g.DrawPath(p,z);PathLine(p,10,8.5f,15,12,10,15.5f,10,8.5f);break;
                    case "swipe":
                        using(var z=Round(3,6,18,12,3))g.DrawPath(p,z);
                        PathLine(p,10,9.5f,14.5f,12,10,14.5f,10,9.5f);
                        PathLine(p,9,3,12,1,15,3);PathLine(p,9,21,12,23,15,21);break;
                    case "drive":PathLine(p,2,14,5,5,19,5,22,14);using(var z=Round(2,13,20,7,2))g.DrawPath(p,z);Dot(17,16.5f,1,c);Dot(14,16.5f,1,c);break;
                    case "photos":using(var z=Round(3,3,18,18,3))g.DrawPath(p,z);g.DrawEllipse(p,7,7,3.5f,3.5f);PathLine(p,4,18,9,13,12,16,17,11,21,15);break;
                    case "settings":for(int i=0;i<3;i++){float a=i==1?8:16,j=5+i*7;PathLine(p,3,j,a-2.5f,j);g.DrawEllipse(p,a-2.5f,j-2.5f,5,5);PathLine(p,a+2.5f,j,21,j);}break;
                    case "shield":PathLine(p,12,2,20,5,20,12,18,17,12,22,6,17,4,12,4,5,12,2);PathLine(p,8,11,11,14,16,9);break;
                    case "down":PathLine(p,6,9,12,15,18,9);break;
                    case "check":PathLine(p,4,13,9,18,20,6);break;
                }
            }
            g.Restore(saved);
        }
        Bitmap brand;
        void Logo(float x,float y,float size){
            int pixels=Math.Max(16,Math.Min(256,(int)Math.Round(size*scale)));
            if(brand==null || brand.Width!=pixels){
                if(brand!=null)brand.Dispose();
                brand=BrandMark.Render(pixels);
            }
            var state=g.Save();
            g.ResetTransform();
            g.DrawImageUnscaled(brand,(int)Math.Round(x*scale),(int)Math.Round(y*scale));
            g.Restore(state);
        }
        void Sky(float x,float y,float w,float h){
            var state=g.Save();
            using(var crop=Round(x,y,w,h,18))g.SetClip(crop,CombineMode.Intersect);
            g.TranslateTransform(x,y);g.ScaleTransform(w/810f,h/180f);
            using(var sky=new LinearGradientBrush(new PointF(0,30),new PointF(790,135),C("0A383A"),C("529784")))g.FillRectangle(sky,-1,-1,812,182);
            using(var glow=new GraphicsPath()){
                glow.AddEllipse(350,-115,560,450);
                using(var b=new PathGradientBrush(glow){CenterColor=C("ACCF9C"),SurroundColors=new[]{Color.Transparent}})g.FillPath(b,glow);
            }
            var rand=new Random(23);
            for(int i=0;i<56;i++)Dot(rand.Next(335,810),rand.Next(3,97),.45f+(float)rand.NextDouble()*.8f,Color.FromArgb(105,white));
            Dot(632,66,41,Color.FromArgb(22,255,246,179));
            Dot(632,66,33,C("FFE7A2"));
            using(var p=new Pen(Color.FromArgb(65,255,255,210),.9f))g.DrawEllipse(p,584,18,96,96);
            // Descending ridges, calm water and concentric sun reflections.
            Ridge("659E87",new int[]{306,135,435,83,460,92,513,70,543,77,589,57,639,84,661,79,725,43,823,60},2);
            Ridge("3C8076",new int[]{290,128,414,83,442,75,516,107,579,91,595,95,637,102,690,67,713,73,777,28,820,52},5);
            Ridge("26645E",new int[]{271,112,377,68,425,92,471,86,502,101,539,110,576,116,671,107,733,89,794,49,825,65},2);
            using(var b=new LinearGradientBrush(new PointF(0,111),new PointF(0,180),C("72AA92"),C("276B63")))g.FillRectangle(b,281,110,530,71);
            for(int i=0;i<58;i++){
                float yy=rand.Next(112,180),xx=rand.Next(443,780);
                Ln(xx,yy,xx+rand.Next(3,42),yy,Color.FromArgb(60,C("B2D6B9")),.8f);
            }
            for(int i=0;i<25;i++){
                float yy=112+i*2.4f,a=rand.Next(4,22)+i*.38f;
                Ln(632-a+rand.Next(-12,8),yy,632+a+rand.Next(-8,14),yy,Color.FromArgb(150-4*i,C("FFE9AB")),1.3f);
            }
            Ridge("15514E",new int[]{222,88,320,83,444,111,497,129,554,133,576,145,635,182,670,139,710,124,770,87,814,81},3);
            Ridge("0C403F",new int[]{226,82,321,94,412,118,507,151,589,163,633,183,687,157,750,143,811,98},2);
            for(int i=0;i<106;i++){
                int xx=rand.Next(320,544),yy=98+(xx-320)*65/223;
                Pine(xx,yy,rand.Next(11,46)*(552-xx)/201+6,C("0C403F"));
            }
            for(int i=0;i<60;i++){int xx=rand.Next(687,817);Pine(xx,174-(xx-687)/3,rand.Next(12,60)*(xx-670)/118+8,C("0C403F"));}
            Pine(780,156,101,C("0A3637"));Pine(751,168,73,C("0A3637"));Pine(418,159,68,C("0A3838"));
            using(var p=new Pen(C("154540"),1.5f)){
                foreach(var point in new[]{new PointF(522,40),new PointF(545,54),new PointF(553,33)}){
                    float a=point.X,b=point.Y;g.DrawBezier(p,a-7,b-2,a-3,b-3,a-1,b,a,b+2);g.DrawBezier(p,a,b+2,a+1,b-2,a+4,b-4,a+7,b-4);
                }
            }
            using(var shade=new LinearGradientBrush(new RectangleF(145,0,339,180),C("0A383A"),Color.Transparent,0f)){
                Box(-2,-1,149,182,0,C("0A383A"));g.FillRectangle(shade,146,-1,337,182);
            }
            g.Restore(state);
        }
        void Ridge(string hex,int[] a,int noise){
            var points=new System.Collections.Generic.List<PointF>();var rand=new Random(a[0]);
            for(int i=0;i<a.Length-2;i+=2){
                for(int j=a[i];j<a[i+2];j+=4)points.Add(new PointF(j,a[i+1]+(a[i+3]-a[i+1])*(j-a[i])/(float)(a[i+2]-a[i])+rand.Next(-noise,noise)));
            }
            points.Add(new PointF(a[a.Length-2],183));points.Add(new PointF(a[0],183));
            using(var b=new SolidBrush(C(hex)))g.FillPolygon(b,points.ToArray());
        }
        void Pine(float x,float y,float h,Color c){
            using(var b=new SolidBrush(c)){
                g.FillRectangle(b,x-h*.017f,y-h*.7f,h*.034f,h*.7f);
                for(int i=0;i<5;i++){
                    float w=h*(.06f+i*.024f),z=y-h+i*h*.143f;
                    g.FillPolygon(b,new[]{new PointF(x,z),new PointF(x-w,z+.34f*h),new PointF(x,z+.29f*h),new PointF(x+w,z+.34f*h)});
                }
            }
        }
    }
}
