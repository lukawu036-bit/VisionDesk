using System;
using System.Diagnostics;
using System.Text;

namespace VisionDesk {
    internal static class GuideLink {
        internal static Uri Check(string text){
            Uri result;
            if(string.IsNullOrWhiteSpace(text) || text.Length>2048)return null;
            // Escape non-ASCII path/query bytes for the desktop Framework URI parser.
            int start=text.IndexOfAny(new[]{'/','?','#'},Math.Min(8,text.Length));
            if(start>=0){
                for(int i=start;i<text.Length;i++)if(text[i]>127) {
                    var encoded=new StringBuilder(text.Substring(0,i));
                    foreach(byte b in Encoding.UTF8.GetBytes(text.Substring(i)))
                        if(b>127)encoded.Append('%').Append(b.ToString("X2"));else encoded.Append((char)b);
                    text=encoded.ToString();break;
                }
            }
            if(text.Length>2048 ||
                !Uri.TryCreate(text,UriKind.Absolute,out result) ||
                result.Scheme!=Uri.UriSchemeHttps || string.IsNullOrEmpty(result.Host) ||
                result.UserInfo.Length!=0 || result.IsLoopback || result.HostNameType!=UriHostNameType.Dns ||
                !result.Host.Contains(".") || !result.IsDefaultPort || !result.IsWellFormedOriginalString() ||
                !text.StartsWith("https://",StringComparison.OrdinalIgnoreCase))return null;
            return result;
        }
        // This is only called by the user's reference button on the guide card.
        internal static bool OpenOnClick(string text){
            Uri valid=Check(text);
            if(valid==null)return false;
            try{using(Process browser=Process.Start(valid.AbsoluteUri)){} return true;}
            catch{return false;}
        }
    }
}
