using System;
using System.Drawing;
using System.Windows.Forms;

namespace VisionDesk {
    internal partial class Host {
        void GuidePanel(){
            LoadGuides(false);
            GameGuide data=SelectedGuide();
            bool autoGuide=string.IsNullOrEmpty(cfg.GuideId);
            bool running=card!=null && card.Visible;
            string status=(!master || !cfg.On("guide"))?L.T("打开总开关和本项后，攻略卡会在游戏模式显示。","In Gaming mode, turn on Master and Game guides to show a guide on your other screen."):
                secondary<0?L.T("需要两台水平排列的显示器。","Connect two side-by-side screens."):!Game?L.T("等待游戏进入前台，也可以在右上角手动切到游戏模式。","Waiting for a game. You can also select Gaming mode at the top right."):
                running?(secondary==0?L.T("左屏","Left screen"):L.T("右屏","Right screen"))+L.T("显示中 · 可在卡片上滚轮翻页，游戏继续接收输入。"," · Scroll over the guide to turn pages while the game keeps focus."):L.T("没有可用的攻略，请检查攻略目录。","No guides available. Check the guide folder.");
            Row(L.T("副屏攻略助手","Second-screen game guides"),status,83,()=>Toggle("guide"),cfg.On("guide"));

            Panel(X,175,W,276);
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
                Box(X+21,292,W-45,140,11,C("103F40"));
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
            Row(L.T("转头提亮与点头翻页","Guide gestures"),L.T("看向副屏后，低头看下一页，抬头看上一页。每次保持约半秒再回正。","Face the guide to brighten it. Tilt down to advance or up to go back. Hold for half a second, then level your head."),464,delegate{
                cfg.GuideMotion=!cfg.GuideMotion;motion.Reset();
                Save();Apply();
            },cfg.GuideMotion);
            string sub=!cfg.GuideMotion?L.T("手动阅读不额外调用摄像头。","Reading manually requires no camera access."):!cfg.Calibrated?L.T("完成左右屏幕校准后可使用体感翻页。","Calibrate both screens to turn pages with head movements."):L.T("已使用双屏校准结果，切换座位后可重新记录。","Both screens are calibrated. Recalibrate if you change seats.");
            Txt(sub,X+2,567,14,green,true,W-207);
            Btn(L.T("前往双屏校准","Calibrate screens"),right-154,560,153,()=>Go(1));
            Ln(X,615,X+W,615,line);
            Txt(L.T("每款游戏单独记住页码。攻略卡显示时会自动读取本机攻略目录中的更新。","VisionDesk remembers your page for each game and checks for local updates while the guide is open."),X,632,14,muted,false,W);
            Txt(L.T("只调整攻略卡的明暗。点击资料链接会打开默认浏览器。","Only the guide changes brightness. Open a source link to view it in your default browser."),X,660,13,muted,false,W);
        }
    }
}
