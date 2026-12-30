using System;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace VisionDesk
{
    // One OBS WebSocket v5 request per connection. No recorder control or subscriptions.
    internal static class Replay
    {
        private static readonly Uri Endpoint = new Uri("ws://127.0.0.1:4455/");
        private const string Inactive = "请先在 OBS 中启动回放缓冲";
        private const string Incompatible = "请确认本机 4455 端口使用 OBS WebSocket 5";

        // Do not use a system proxy or follow a redirect to a different server.
        private sealed class LocalOnly : IWebProxy
        {
            public ICredentials Credentials { get; set; }
            public bool IsBypassed(Uri destination)
            {
                if (destination.Host != Endpoint.Host || destination.Port != Endpoint.Port)
                    throw new WebException();
                return true;
            }
            public Uri GetProxy(Uri destination) { IsBypassed(destination); return destination; }
        }

        public static Task<string> RunAsync(string password, bool save)
        {
            return RunAsync(password, save, CancellationToken.None);
        }

        public static async Task<string> RunAsync(string password, bool save, CancellationToken stop)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop, CancellationToken.None))
            {
                timeout.CancelAfter(5000);
                bool connected = false;
                try
                {
                    stop.ThrowIfCancellationRequested();
                    using (var socket = new ClientWebSocket())
                    {
                        socket.Options.Proxy = new LocalOnly();
                        var token = timeout.Token;
                        await socket.ConnectAsync(Endpoint, token).ConfigureAwait(false);
                        connected = true;
                        var result = await ExchangeAsync(socket, password, save, token).ConfigureAwait(false);
                        if (socket.State == WebSocketState.Open)
                        {
                            // A close failure does not invalidate the response already received.
                            try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token).ConfigureAwait(false); }
                            catch (WebSocketException) { }
                            catch (OperationCanceledException) { }
                        }
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    if (stop.IsCancellationRequested) return "已取消 OBS 请求";
                    if (timeout.IsCancellationRequested) return "OBS 连接或响应超时，请检查本机 WebSocket 服务";
                    if (!connected) return "无法连接本机 OBS，请检查 WebSocket 服务和端口 4455";
                    if (ex is WebSocketException) return "OBS 连接中断，请检查 WebSocket 服务";
                    // Never display arbitrary server messages or exception details.
                    return Incompatible;
                }
            }
        }

        private static string Digest(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            try
            {
                using (var hash = SHA256.Create())
                    return Convert.ToBase64String(hash.ComputeHash(bytes));
            }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }

        internal static async Task<string> ExchangeAsync(WebSocket socket, string password, bool save, CancellationToken token)
        {
            try
            {
                var hello = await Receive(socket, 0, token).ConfigureAwait(false);
                if ((int)hello["rpcVersion"] < 1) return Incompatible;
                var identify = new Map { { "rpcVersion", 1 }, { "eventSubscriptions", 0 } };
                if (hello.ContainsKey("authentication"))
                {
                    var auth = (Map)hello["authentication"];
                    var secret = Digest((password ?? "") + (string)auth["salt"]);
                    identify.Add("authentication", Digest(secret + (string)auth["challenge"]));
                }
                await Send(socket, new { op = 1, d = identify }, token).ConfigureAwait(false);
                var accepted = await Receive(socket, 2, token).ConfigureAwait(false);
                if ((int)accepted["negotiatedRpcVersion"] != 1) return Incompatible;

                var request = new
                {
                    requestType = save ? "SaveReplayBuffer" : "GetReplayBufferStatus",
                    requestId = Guid.NewGuid().ToString("N")
                };
                token.ThrowIfCancellationRequested();
                await Send(socket, new { op = 6, d = request }, token).ConfigureAwait(false);
                var reply = await Receive(socket, 7, token).ConfigureAwait(false);
                if ((string)reply["requestId"] != request.requestId || (string)reply["requestType"] != request.requestType)
                    return "OBS 响应与请求不匹配";
                var status = (Map)reply["requestStatus"];
                if (!(bool)status["result"])
                {
                    var code = (int)status["code"];
                    if (code == 501) return Inactive;
                    if (code == 504) return "请在 OBS 的输出设置中启用回放缓冲";
                    if (code == 204) return Incompatible;
                    return "OBS 请求失败，错误码 " + code;
                }
                if (save) return "已请求保存回放";
                return (bool)((Map)reply["responseData"])["outputActive"] ? "回放缓冲已就绪" : Inactive;
            }
            catch (EndOfStreamException)
            {
                switch ((int)(socket.CloseStatus ?? WebSocketCloseStatus.Empty))
                {
                    case 4009: return "OBS 验证失败，请检查 WebSocket 密码";
                    case 4010: return Incompatible;
                    default: return "OBS 已关闭连接，请检查 WebSocket 服务";
                }
            }
        }

        private static Task Send(WebSocket socket, object message, CancellationToken token)
        {
            var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(message));
            token.ThrowIfCancellationRequested();
            return socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        private static async Task<Map> Receive(WebSocket socket, int op, CancellationToken token)
        {
            var buffer = new byte[16384];
            int offset = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (offset == buffer.Length) throw new InvalidDataException();
                var span = new ArraySegment<byte>(buffer, offset, buffer.Length - offset);
                var part = await socket.ReceiveAsync(span, token).ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close) throw new EndOfStreamException();
                if (part.MessageType != WebSocketMessageType.Text) throw new InvalidDataException();
                offset += part.Count;
                if (part.EndOfMessage) break;
            }
            var json = new JavaScriptSerializer { RecursionLimit = 12 };
            var message = json.Deserialize<Map>(Encoding.UTF8.GetString(buffer, 0, offset));
            if ((int)message["op"] != op) throw new InvalidDataException();
            return (Map)message["d"];
        }
    }
}
