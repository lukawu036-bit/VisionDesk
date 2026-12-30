using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace VisionDesk {
    internal partial class Host {
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern IntPtr ILCreateFromPathW(string path);
        [DllImport("shell32.dll")]
        static extern void ILFree(IntPtr pidl);
        [DllImport("shell32.dll")]
        static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,IntPtr items,uint flags);
        void OpenFolder(){
            if(test)return;
            IntPtr id=IntPtr.Zero;
            try{
                photos.Refresh();
                Directory.CreateDirectory(photos.Folder);
                photos.Refresh();
                id=ILCreateFromPathW(photos.Folder);
                if(id==IntPtr.Zero || SHOpenFolderAndSelectItems(id,0,IntPtr.Zero,0)!=0)throw new IOException();
            }catch{Say(L.T("无法打开照片文件夹，请检查权限。","Could not open the photo folder. Check your permissions."));}
            finally{if(id!=IntPtr.Zero)ILFree(id);}
        }
        void MenuAt(string[] items, int selected,float x,float y,Action<int> action){
            var menu=new ContextMenuStrip{ShowCheckMargin=true,ShowImageMargin=false};
            for(int i=0;i<items.Length;i++){
                int j=i;
                var b=new ToolStripMenuItem(items[i],null,delegate{action(j);});
                b.Checked=selected==j;
                menu.Items.Add(b);
            }
            menu.Closed+=delegate{BeginInvoke((Action)(()=>menu.Dispose()));};
            menu.Show(this,(int)(scale*x),(int)(scale*y));
        }
        void SelectMode(){
            string[] modes={"auto","work","game","meeting"};
            MenuAt(new[]{L.T("自动切换","Automatic"),L.T("办公模式","Work mode"),L.T("游戏模式","Gaming mode"),L.T("会议模式","Meeting mode")},cfg.On("auto")?0:Array.IndexOf(modes,mode),
                X+W-(L.English?364:316),65,delegate(int i){
                cfg.Switches["auto"]=i==0;
                if(i!=0)cfg.Mode=mode=modes[i];
                else mode=cfg.Mode;
                if(master && !test)RefreshContext();
                Save();Apply();
            });
        }
        void DevicesMenu(){
            try{
                var a=Camera.Devices();
                string[] choices=new string[a.Length+1];choices[0]=L.T("自动选择 RGB 摄像头","Auto-select RGB camera");Array.Copy(a,0,choices,1,a.Length);
                MenuAt(choices,cfg.CameraName==""?0:Array.IndexOf(choices,cfg.CameraName),X+W-220,167,delegate(int i){
                    string next=i==0?"":choices[i];
                    if(next==cfg.CameraName)return;
                    SetMaster(false);
                    cfg.CameraName=next;cfg.Left=cfg.Right=cfg.LeftPitch=cfg.RightPitch=cfg.Size=null;cfg.Mouth=cfg.Pitch=0;
                    Save();Say(L.T("已更换设备，请手动开启总开关并重新校准。","Camera changed. Turn on the master switch and calibrate again."));
                });
            }catch{Say(L.T("摄像头列表不可用，请检查设备连接。","Could not list cameras. Check your connection."));}
        }
        void AskPassword(){
            if(!EnabledFeature("obs")){Say(L.T("请先开启总开关和 OBS 回放","Turn on the master switch and OBS replay first."));return;}
            string value=Field(L.T("OBS WebSocket 密码","OBS WebSocket password"),L.T("仅在本次开启期间保存在内存中","Kept in memory for this session only."),password,true);
            if(value!=null && EnabledFeature("obs")){password=value;Say(L.T("已更新本次会话密码","Session password updated."));}
        }
        void ChangeLimit(){
            string value=Field(L.T("照片容量上限","Photo storage limit"),L.T("单位为 MB，可设置为 1 至 102400 的整数","Enter a whole number from 1 to 102400 MB."),cfg.Limit.ToString(),false);
            int n;
            if(value==null)return;
            if(!int.TryParse(value,out n) || n<1 || n>102400){Say(L.T("请输入 1 至 102400 之间的整数","Enter a whole number from 1 to 102400."));return;}
            cfg.Limit=n;Save();RefreshPhotos();Apply();
        }
        string Field(string title,string prompt,string value,bool secret){
            using(var d=new Form{Text=title,BackColor=white,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,
                FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.None})
            using(var font=new Font(L.English?"Segoe UI":"Microsoft YaHei UI",14,GraphicsUnit.Pixel)){
                d.Font=font;d.ClientSize=new Size(385,163);
                var label=new Label{Text=prompt,Location=new Point(17,17),Size=new Size(351,30),ForeColor=ink};
                var tb=new TextBox{AccessibleName=title,AccessibleDescription=prompt,Location=new Point(18,52),Width=345,UseSystemPasswordChar=secret,MaxLength=secret?250:6,Text=value};
                var ok=new Button{Text=L.T("确定","OK"),BackColor=green,ForeColor=white,FlatStyle=FlatStyle.Flat,Location=new Point(271,107),Size=new Size(92,35),DialogResult=DialogResult.OK};
                var cancel=new Button{Text=L.T("取消","Cancel"),FlatStyle=FlatStyle.Flat,ForeColor=muted,Location=new Point(166,107),Size=ok.Size,DialogResult=DialogResult.Cancel};
                d.Controls.AddRange(new Control[]{tb,label,ok,cancel});d.AcceptButton=ok;d.CancelButton=cancel;
                if(scale>1.05)d.Scale(new SizeF(scale,scale));
                return d.ShowDialog(this)==DialogResult.OK?tb.Text:null;
            }
        }
    }
}
