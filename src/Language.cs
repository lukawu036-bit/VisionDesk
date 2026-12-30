using System;
using System.IO;

namespace VisionDesk {
    // Resolve the package language before any static menu or feature labels run.
    // Both packages use the same binary, config format and language-neutral keys.
    internal static class L {
        public static readonly bool English=UseEnglish();
        static bool UseEnglish(){
            try {
                var file=new FileInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"language.txt"));
                return file.Exists && file.Length<=64 && File.ReadAllText(file.FullName).Trim().Equals("en-US",StringComparison.OrdinalIgnoreCase);
            }catch{return false;}
        }
        public static string T(string zh,string en){return English?en:zh;}

        // Old and new builds persist the same status strings in history.
        // Localize them at presentation time so changing packages is reversible.
        public static string History(string value){
            if(!English || String.IsNullOrEmpty(value))return value;
            switch(value){
                case "张嘴":return "Mouth open";
                case "笑容":return "Smile";
                case "空间不足":return "Storage full";
                case "未拍摄":return "No photo";
                case "写入失败":return "Save failed";
                case "请先在 OBS 中启动回放缓冲":return "Start the OBS replay buffer first.";
                case "请确认本机 4455 端口使用 OBS WebSocket 5":return "Check OBS WebSocket 5 on local port 4455.";
                case "已取消 OBS 请求":return "OBS request canceled.";
                case "OBS 连接或响应超时，请检查本机 WebSocket 服务":return "OBS timed out. Check the local WebSocket server.";
                case "无法连接本机 OBS，请检查 WebSocket 服务和端口 4455":return "Cannot reach OBS. Check WebSocket on port 4455.";
                case "OBS 连接中断，请检查 WebSocket 服务":return "OBS disconnected. Check the WebSocket server.";
                case "OBS 响应与请求不匹配":return "Unexpected response from OBS.";
                case "请在 OBS 的输出设置中启用回放缓冲":return "Enable Replay Buffer in OBS Output settings.";
                case "已请求保存回放":return "Replay save requested.";
                case "回放缓冲已就绪":return "Replay buffer ready.";
                case "OBS 验证失败，请检查 WebSocket 密码":return "Check the OBS WebSocket password.";
                case "OBS 已关闭连接，请检查 WebSocket 服务":return "OBS closed the connection. Check WebSocket.";
                case "无法连接 OBS":return "Unable to connect to OBS.";
            }
            const string prefix="OBS 请求失败，错误码 ";
            return value.StartsWith(prefix,StringComparison.Ordinal)?"OBS request failed, code "+value.Substring(prefix.Length):value;
        }
    }
}
