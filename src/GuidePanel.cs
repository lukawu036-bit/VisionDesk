using System;
using System.Drawing;
using System.Windows.Forms;

namespace VisionDesk {
    internal partial class Host {
        static readonly int[] GuideAngles={6,8,10,13};
        void SetGuideAngle(int degrees){
            if(cfg.GuideTilt==degrees)return;
            cfg.GuideTilt=degrees;
            motion.Reset();
            Save();Apply();
        }
        void GuidePanel(){
            LoadGuides(false);
            GameGuide data=SelectedGuide();
            bool autoGuide=string.IsNullOrEmpty(cfg.GuideId);
            bool running=card!=null && card.Visible;
            string status=(!master || !cfg.On("guide"))?L.T("打开总开关和本项后，攻略卡会在游戏模式显示。","In Gaming mode, turn on Master and Game guides to show a guide on your other screen."):
                secondary<0?L.T("需要两台水平排列的显示器。","Connect two side-by-side screens."):!Game?L.T("等待游戏进入前台，也可以在右上角手动切到游戏模式。","Waiting for a game. You can also select Gaming mode at the top right."):
                running?(secondary==0?L.T("左屏","Left screen"):L.T("右屏","Right screen"))+L.T("显示中 · 可在卡片上滚轮翻页，游戏继续接收输入。"," · Scroll over the guide to turn pages while the game keeps focus."):L.T("没有可用的攻略，请检查攻略目录。","No guides available. Check the guide folder.");
            Row(L.T("副屏攻略助手","Second-screen game guides"),status,83,()=>Toggle("guide"),cfg.On("guide"));

            Panel(X,175,W,264);
            Txt(L.T("攻略来源","Guide source"),X+21,191,16,ink,true,156);
            string selection=autoGuide?L.T("自动匹配前台游戏","Match active game"):data!=null && data.Id==cfg.GuideId?data.Name:L.T("攻略已移除 · 使用通用卡","Guide missing · General guide");
            float right=X+W;
            Box(X+21,228,W-360,46,10,hover==hits.Count?pale:bg,line);
            Glyph("book",X+35,241,20,green);
            Txt(selection,X+65,238,15,ink,true,W-450);
            Glyph("down",right-372,242,18,muted);
            Zone(X+21,228,W-360,46,L.T("选择攻略","Choose guide"),ChooseGuide);
            Btn(L.T("攻略目录","Guide folder"),right-311,233,135,GuideFolder);
            Btn(L.T("重新加载","Reload"),right-164,233,140,ReloadGuides);
            string count=guides.All.Length+L.T(" 份本机攻略",guides.All.Length==1?" local guide":" local guides")+(guides.Errors>0?" · "+guides.Errors+L.T(" 个文件无效",guides.Errors==1?" invalid file":" invalid files"):"");
            Txt(count,X+195,193,13,guides.Errors>0?amber:muted,false,W-218,2);
            if(data!=null){
                int i=PageOf(data);
                GuidePage p=data.Pages[i];
                Box(X+21,292,W-45,128,11,C("103F40"));
                Glyph("book",X+40,308,20,C("BCEBDA"));
                Txt(data.Name,X+68,306,14,C("BCEBDA"),true,W-285);
                Txt((i+1)+" / "+data.Pages.Length,right-220,306,14,C("BCEBDA"),true,172,2,"Segoe UI");
                Txt(p.Title,X+39,336,19,white,true,W-250);
                Txt(p.Text.Split('\n')[0],X+39,376,14,C("DEEFE9"),false,W-262);
                bool change=data.Pages.Length>1;
                Btn(L.T("上一页","Previous"),right-226,364,86,()=>StepGuide(-1),false,change);
                Btn(L.T("下一页","Next"),right-131,364,86,()=>StepGuide(1),false,change);
            }else{
                Txt(L.T("暂无可用攻略，请添加 JSON 文件后重新加载。","No guides found. Add a JSON file to the guide folder and reload."),X+28,335,15,muted,false,W-56);
            }
            Panel(X,452,W,157);
            string gestureTitle=L.T("转头提亮与点头翻页","Guide gestures");
            Txt(gestureTitle,X+20,464,16,ink,true,W-104);
            Txt(L.T("转向攻略卡时卡片提亮。低头看下一页，抬头看上一页。保持约半秒，再回正。",
                "Face the guide to brighten it. Tilt down for next or up for previous. Hold briefly, then return to neutral."),
                X+20,492,13,muted,false,W-100);
            Switch(right-64,478,cfg.GuideMotion);
            Zone(X,452,W,75,gestureTitle,delegate{
                cfg.GuideMotion=!cfg.GuideMotion;motion.Reset();
                Save();Apply();
            });
            Ln(X+21,527,right-21,527,line);
            Txt(L.T("翻页灵敏度","Page turn sensitivity"),X+20,538,16,ink,true,W-349);
            Txt(L.T("角度越小，抬头或低头翻页越灵敏。默认 8°。","Smaller angles need less movement in either direction. Default 8°."),
                X+20,568,13,muted,false,W-349);
            for(int j=0;j<GuideAngles.Length;j++){
                int degrees=GuideAngles[j];
                Btn(degrees+"°",right-303+j*72,550,63,()=>SetGuideAngle(degrees),cfg.GuideTilt==degrees);
            }
            string sub=!cfg.GuideMotion?L.T("手动阅读无需摄像头。","Manual reading needs no camera."):
                !cfg.Calibrated?L.T("校准左右屏幕后，即可预览翻页动作。","Calibrate both screens to preview page turns."):
                L.T("已校准。可在「屏幕与坐姿」预览翻页角度。","Both screens are set. Preview the tilt in Calibration.");
            Txt(sub,X+2,629,14,green,true,W-174);
            Btn(L.T("前往双屏校准","Calibrate screens"),right-154,622,153,()=>Go(1));
            Txt(L.T("每款游戏分别记住页码。卡片显示时会读取本地更新，点击资料链接会打开浏览器。",
                "Page positions are saved per game. Open guides refresh locally. Links open in your browser."),X+1,669,13,muted,false,W);
        }
    }
}
