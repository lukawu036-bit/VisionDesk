// Run with the .NET Framework C# compiler from VisionDesk:
// csc /nologo /r:System.Web.Extensions.dll /out:tests\ReplayTests.exe src\Replay.cs tests\ReplayTests.cs
// tests\ReplayTests.exe
// All traffic stays in memory. These tests never contact a real OBS instance.
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace VisionDesk
{
    internal sealed class ReplayTests : WebSocket
    {
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private int sent, offset;
        private byte[] pending;
        private bool save, wrongId, requiresAuth, active = true;
        private int code = 100;
        private WebSocketCloseStatus? closing;
        private CancellationTokenSource cancelOnAccepted;

        private static void Check(bool ok)
        {
            if (!ok) throw new Exception("Unexpected OBS message or client result");
        }

        private void Queue(object data)
        {
            offset = 0;
            pending = Encoding.UTF8.GetBytes(json.Serialize(data));
        }

        public override Task SendAsync(ArraySegment<byte> data, WebSocketMessageType type, bool end, CancellationToken token)
        {
            Check(type == WebSocketMessageType.Text && end && offset == pending.Length);
            string message = Encoding.UTF8.GetString(data.Array, data.Offset, data.Count);
            Check(!message.Contains("example!"));
            Map packet = json.Deserialize<Map>(message);
            Map body = (Map)packet["d"];
            if (++sent == 1)
            {
                Check((int)packet["op"] == 1 && (int)body["rpcVersion"] == 1 && (int)body["eventSubscriptions"] == 0);
                if (requiresAuth)
                    Check((string)body["authentication"] == "Vls4nr/iEe5krsYvNCKUMXTGDJrKPztRU1idgSvquaM=");
                else Check(!body.ContainsKey("authentication"));
                Queue(new { op = 2, d = new { negotiatedRpcVersion = 1 } });
            }
            else
            {
                Check(sent == 2 && (int)packet["op"] == 6);
                var requestType = save ? "SaveReplayBuffer" : "GetReplayBufferStatus";
                Check((string)body["requestType"] == requestType);
                var requestId = wrongId ? "other" : (string)body["requestId"];
                var requestStatus = new { result = code == 100, code = code, comment = "Never show this" };
                Queue(new { op = 7, d = new { requestType, requestId, requestStatus, responseData = new { outputActive = active } } });
            }
            return Task.FromResult(0);
        }

        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> data, CancellationToken token)
        {
            if (sent == 1 && closing.HasValue)
                return Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true, closing, "Do not echo"));
            int count = Math.Min(9, pending.Length - offset);
            Check(count > 0);
            Buffer.BlockCopy(pending, offset, data.Array, data.Offset, count);
            offset += count;
            if (sent == 1 && offset == pending.Length && cancelOnAccepted != null)
                cancelOnAccepted.Cancel();
            return Task.FromResult(new WebSocketReceiveResult(count, WebSocketMessageType.Text, offset == pending.Length));
        }

        private void Expect(string text)
        {
            var hello = new Map { { "rpcVersion", 1 } };
            if (requiresAuth) hello.Add("authentication", new { salt = "salt", challenge = "challenge" });
            Queue(new { op = 0, d = hello });
            string result = Replay.ExchangeAsync(this, requiresAuth ? "测试example!" : "", save, CancellationToken.None)
                .GetAwaiter().GetResult();
            Check(result.Contains(text) && !result.Contains("Never") && !result.Contains("echo"));
            Check(sent == (closing.HasValue ? 1 : 2));
        }

        public static void Main()
        {
            new ReplayTests().Expect("回放缓冲已就绪");
            new ReplayTests { requiresAuth = true, save = true }.Expect("已请求保存回放");
            new ReplayTests { active = false }.Expect("启动回放缓冲");
            new ReplayTests { save = true, code = 501 }.Expect("启动回放缓冲");
            new ReplayTests { code = 504 }.Expect("启用回放缓冲");
            new ReplayTests { code = 701 }.Expect("701");
            new ReplayTests { wrongId = true }.Expect("不匹配");
            new ReplayTests { requiresAuth = true, closing = (WebSocketCloseStatus)4009 }.Expect("密码");
            try
            {
                Replay.ExchangeAsync(new ReplayTests(), "", false, new CancellationToken(true)).GetAwaiter().GetResult();
                throw new Exception("Cancellation was ignored");
            }
            catch (OperationCanceledException) { }
            Check(Replay.RunAsync("", true, new CancellationToken(true)).GetAwaiter().GetResult() == "已取消 OBS 请求");
            using (var cancel = new CancellationTokenSource())
            {
                var peer = new ReplayTests { save = true, cancelOnAccepted = cancel };
                peer.Queue(new { op = 0, d = new { rpcVersion = 1 } });
                try
                {
                    Replay.ExchangeAsync(peer, "", true, cancel.Token).GetAwaiter().GetResult();
                    throw new Exception("Cancellation was ignored after Identify");
                }
                catch (OperationCanceledException) { Check(peer.sent == 1); }
            }
            Console.WriteLine("Replay: 11 in-memory tests passed");
        }

        public override WebSocketCloseStatus? CloseStatus { get { return closing; } }
        public override string CloseStatusDescription { get { return null; } }
        public override WebSocketState State { get { return WebSocketState.Open; } }
        public override string SubProtocol { get { return null; } }
        public override void Dispose() { }
        public override void Abort() { }
        public override Task CloseAsync(WebSocketCloseStatus code, string reason, CancellationToken token) { throw new NotSupportedException(); }
        public override Task CloseOutputAsync(WebSocketCloseStatus code, string reason, CancellationToken token) { throw new NotSupportedException(); }
    }
}
