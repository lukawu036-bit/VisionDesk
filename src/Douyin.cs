using System;
using System.Windows.Forms;

namespace VisionDesk
{
    internal partial class Host
    {
        readonly SwipeMotion swipe = new SwipeMotion();
        SwipePreview swipePreview;
        IntPtr swipeWindow, activeSwipeWindow;
        int swipeSession, swipeGeneration;
        bool practicing, practiceFocused;

        bool SwipeEnabled {get{return EnabledFeature("douyin") && Work && !quitting;}}
        bool SetSwipeWindow(IntPtr window)
        {
            if (swipePreview != null) window=IntPtr.Zero;
            if (window==swipeWindow) return false;
            swipeWindow=window;
            return true;
        }

        void SyncSwipe()
        {
            if (!SwipeEnabled)
            {
                swipeWindow=IntPtr.Zero;
                if (swipePreview!=null)
                {
                    var form=swipePreview; swipePreview=null; form.Close();
                }
            }
            bool preview=SwipeEnabled && practiceFocused && swipePreview!=null && !swipePreview.IsDisposed;
            var target=SwipeEnabled && !preview ? swipeWindow : IntPtr.Zero;
            if (preview==practicing && target==activeSwipeWindow) return;
            activeSwipeWindow=target; practicing=preview;
            swipe.Reset();
            swipeGeneration=swipeGeneration==Int32.MaxValue?1:swipeGeneration+1;
            swipeSession=preview || target!=IntPtr.Zero ? swipeGeneration : 0;
        }

        void StartSwipeTest()
        {
            if (!SwipeEnabled)
            {
                Say(L.T("请切换到办公模式，打开总开关和「抖音手势翻视频」。",
                    "Select Work and turn on Master and Douyin gestures."));return;
            }
            if (test || !LocalSession()) return;
            if (swipePreview!=null){swipePreview.Activate();return;}
            swipeWindow=IntPtr.Zero;
            var form=swipePreview=new SwipePreview();
            practiceFocused=false;
            form.FormClosed+=delegate{
                if (swipePreview!=form) return;
                swipePreview=null;practiceFocused=false;
                if (!quitting) Apply();
            };
            form.Activated+=delegate{
                if(swipePreview==form && !quitting){practiceFocused=true;Apply();}
            };
            form.Deactivate+=delegate{
                if(swipePreview!=form || quitting)return;
                practiceFocused=false;
                form.Observe(0,0,0,0,false,0);
                Apply();
            };
            form.Show(this);
            Apply();
        }

        void AcceptSwipe(Sensing source,Sample s)
        {
            if (!SwipeEnabled || swipeSession==0 || s.HandSession!=swipeSession || test) return;
            if (s.HandKind<0)
            {
                // A damaged optional model must not disable unrelated features.
                cfg.Switches["douyin"]=false;
                Apply();
                Say(L.T("手势模型加载或运行失败。请完整解压新版后再试。","Hand model error. Extract the full ZIP and try again."),true);
                return;
            }
            long age=source.HandAge(s);
            if (age<0 || age>350){swipe.Reset();return;}
            if (practicing)
            {
                if (swipePreview==null || !practiceFocused || Form.ActiveForm!=swipePreview){swipe.Reset();return;}
            }
            else if (!DouyinWindow.Ready(activeSwipeWindow))
            {
                SetSwipeWindow(IntPtr.Zero); Apply(); return;
            }
            int step=swipe.Update(s.HandKind,s.HandX*s.Aspect,s.HandY,s.HandSize,s.HandTime);
            if (practicing)
            {
                swipePreview.Observe(s.HandKind,s.HandX,s.HandY,swipe.Progress,swipe.Armed,step);
                return;
            }
            if (step!=0 && LocalSession() && !DouyinWindow.Turn(activeSwipeWindow,step))
                swipe.Reset();
        }
    }
}
