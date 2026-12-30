using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VisionDesk {
    // Practice only. The host supplies normalized observations on the UI thread.
    // No camera image, desktop window handle or input command enters this form.
    internal sealed class SwipePreview : Form {
        const int W=664,H=410;
        static readonly Color ink=Color.FromArgb(22,45,50),muted=Color.FromArgb(83,108,115),
            green=Color.FromArgb(8,121,104),pale=Color.FromArgb(220,242,235),
            line=Color.FromArgb(216,228,227),mint=Color.FromArgb(156,245,213),
            sun=Color.FromArgb(255,229,157),field=Color.FromArgb(14,63,64);
        static Font Face(int size,bool bold=false){
            return new Font(L.English?"Segoe UI":"Microsoft YaHei UI",size,
                bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        readonly Font title=Face(23,true),status=Face(19,true),label=Face(15,true),body=Face(14);
        readonly SolidBrush brush=new SolidBrush(ink);
        readonly Pen pen=new Pen(ink){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        readonly StringFormat format=new StringFormat(StringFormatFlags.NoWrap){
            LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter};
        readonly Timer confirmation=new Timer{Interval=1100};
        readonly Button done=new Button();
        Font scaledButton;
        readonly GraphicsPath pad=Rounded(24,87,320,230),up=Rounded(362,138,278,84),down=Rounded(362,233,278,84);
        float scale=1;
        int kind,px,py,travel,confirmed,next,previous;
        bool ready;
        string nextText="0",previousText="0";

        public SwipePreview(){
            Text=L.T("VisionDesk · 手势练习","VisionDesk · Gesture practice");
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            ShowInTaskbar=ShowIcon=MinimizeBox=MaximizeBox=false;
            ClientSize=new Size(W,H);
            BackColor=Color.FromArgb(244,247,247);
            DoubleBuffered=true;
            done.Text=L.T("关闭","Close");
            done.FlatStyle=FlatStyle.Flat;
            done.FlatAppearance.BorderSize=0;
            done.BackColor=green;
            done.ForeColor=Color.White;
            done.Font=label;
            done.Bounds=new Rectangle(526,346,114,40);
            done.Click+=delegate{Close();};
            Controls.Add(done);
            CancelButton=done;
            confirmation.Tick+=delegate{confirmation.Stop();confirmed=0;Invalidate();};
        }

        protected override void OnLoad(EventArgs e){
            var area=Screen.FromControl(Owner??this).WorkingArea;
            using(var g=CreateGraphics())scale=Math.Min(Math.Max(1,g.DpiX/96f),
                Math.Min((area.Width-24f)/W,(area.Height-64f)/H));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            if(scale!=1){
                done.Bounds=new Rectangle((int)(526*scale),(int)(346*scale),(int)(114*scale),(int)(40*scale));
                done.Font=scaledButton=Face((int)(15*scale),true);
            }
            base.OnLoad(e);
        }

        public void Observe(int kind,double x,double y,double progress,bool armed,int step){
            if(IsDisposed || Disposing)return;
            int hand=kind<=0?0:Math.Min(2,kind);
            // The marker follows the user's hand like a mirror. Round to visible pixels.
            int left=hand==0?0:Clamp((1-x)*248,0,248);
            int top=hand==0?0:Clamp(y*134,0,134);
            int movement=hand==0?0:Clamp(progress*236,-236,236);
            armed=hand>0 && armed;
            if(step!=0){
                confirmed=Math.Sign(step);
                if(step>0)nextText=(++next).ToString();
                else previousText=(++previous).ToString();
                confirmation.Stop();confirmation.Start();
            }else if(this.kind==hand && px==left && py==top && movement==travel && ready==armed)return;
            this.kind=hand;px=left;py=top;travel=movement;ready=armed;
            Invalidate();
        }
        static int Clamp(double value,int min,int max){
            return Double.IsNaN(value)?0:(int)Math.Round(Math.Min(max,Math.Max(min,value)));
        }
        static GraphicsPath Rounded(int x,int y,int w,int h){
            var p=new GraphicsPath();
            p.AddArc(x,y,28,28,180,90);p.AddArc(x+w-28,y,28,28,270,90);
            p.AddArc(x+w-28,y+h-28,28,28,0,90);p.AddArc(x,y+h-28,28,28,90,90);
            p.CloseFigure();return p;
        }
        void Write(Graphics g,string text,Font font,Color color,int x,int y,int width,bool right=false){
            brush.Color=color;format.Alignment=right?StringAlignment.Far:StringAlignment.Near;
            g.DrawString(text,font,brush,new RectangleF(x,y-20,width,40),format);
        }
        void Disk(Graphics g,Color color,int x,int y,int r){
            brush.Color=color;g.FillEllipse(brush,x-r,y-r,r*2,r*2);
        }
        void Stroke(Color color,float width){
            pen.Color=color;pen.Width=width;
        }
        void Tracker(Graphics g){
            brush.Color=field;g.FillPath(brush,pad);
            Disk(g,kind==0?Color.FromArgb(152,182,182):mint,47,113,4);
            string name=kind==0?L.T("等待手势","Waiting for a hand"):kind==1?L.T("手掌","Open hand"):L.T("单指","One finger");
            Write(g,name,label,Color.White,58,112,180);
            Write(g,L.T("镜像位置","Mirrored"),body,mint,238,112,89,true);
            Stroke(Color.FromArgb(37,Color.White),1);
            for(int i=1;i<4;i++){
                g.DrawLine(pen,48+i*68,136,48+i*68,294);
                g.DrawLine(pen,48,136+i*39,320,136+i*39);
            }
            Stroke(Color.FromArgb(166,mint),2);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                int x=184+136*i,y=215+79*j;
                g.DrawLine(pen,x,y,x-15*i,y);g.DrawLine(pen,x,y,x,y-15*j);
            }
            if(kind==0){
                // Raised-hand outline in place of a missing marker.
                Stroke(mint,3);
                for(int i=0;i<4;i++){
                    int x=168+i*12,y=i==1?174:i==3?191:181;
                    g.DrawLine(pen,x,212,x,y);
                    g.DrawArc(pen,x,y-6,12,12,180,180);
                    g.DrawLine(pen,x+12,y,x+12,212);
                }
                g.DrawLine(pen,216,191,216,227);
                g.DrawBezier(pen,216,227,216,256,183,266,164,239);
                g.DrawLine(pen,164,239,149,217);
                g.DrawBezier(pen,149,217,143,207,154,203,160,210);
                g.DrawLine(pen,160,210,168,219);g.DrawLine(pen,168,219,168,212);
            }else{
                int x=60+px,y=148+py;
                Color marker=ready || confirmed!=0?mint:sun;
                Disk(g,Color.FromArgb(42,marker),x,y,19);
                Disk(g,marker,x,y,10);Disk(g,field,x,y,4);
            }
        }
        void Direction(Graphics g,bool upward){
            int sign=upward?1:-1,y=upward?180:275;
            bool hit=confirmed==sign;
            int length=hit?236:confirmed!=0?0:Math.Max(0,travel*sign);
            var panel=upward?up:down;
            brush.Color=hit?green:Color.White;g.FillPath(brush,panel);
            Stroke(hit || length>0?green:line,1);g.DrawPath(pen,panel);
            Disk(g,hit?Color.White:pale,400,y-5,18);
            Stroke(green,2.3f);
            g.DrawLine(pen,400,y-5+8*sign,400,y-5-8*sign);
            g.DrawLine(pen,393,y-5-sign,400,y-5-8*sign);
            g.DrawLine(pen,407,y-5-sign,400,y-5-8*sign);
            Write(g,upward?L.T("上划 · 下一条","Up · Next"):L.T("下划 · 上一条","Down · Previous"),
                label,hit?Color.White:ink,424,y-6,161);
            Write(g,upward?nextText:previousText,status,hit?Color.White:green,585,y-6,40,true);
            Stroke(hit?mint:line,4);g.DrawLine(pen,383,y+25,619,y+25);
            if(length>0){Stroke(hit?mint:green,4);g.DrawLine(pen,383,y+25,383+length,y+25);}
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            Write(g,L.T("抖音手势练习","Try Douyin gestures"),title,ink,24,32,616);
            Write(g,L.T("这里只预览手势，不会切换抖音视频。","Practice only. Your gestures won’t change the video in Douyin."),body,muted,24,62,616);
            Tracker(g);
            string cue=confirmed>0?L.T("已识别 · 下一条","Swipe up · Next video"):
                confirmed<0?L.T("已识别 · 上一条","Swipe down · Previous video"):
                kind==0?L.T("请举起手","Raise your hand"):
                ready?L.T("已就绪，可以划动","Ready to swipe"):L.T("请短暂停稳","Hold still briefly");
            Write(g,cue,status,ready || confirmed!=0?green:ink,362,110,278);
            Direction(g,true);Direction(g,false);
            Write(g,L.T("举起一根手指或张开手掌，停稳后向上或向下划。","Hold one finger or an open hand still, then swipe up or down."),body,ink,24,352,487);
            Write(g,L.T("收手，或回到原位停稳，再做下一次手势。","Lower your hand or return to the start and pause before repeating."),body,muted,24,379,487);
        }
        protected override void Dispose(bool disposing){
            if(disposing && !IsDisposed){
                confirmation.Dispose();
                if(scaledButton!=null)scaledButton.Dispose();
                title.Dispose();status.Dispose();label.Dispose();body.Dispose();
                pen.Dispose();brush.Dispose();format.Dispose();
                pad.Dispose();up.Dispose();down.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
