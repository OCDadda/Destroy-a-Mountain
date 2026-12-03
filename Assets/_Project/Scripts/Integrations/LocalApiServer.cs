using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using DestroyAMountain.Streamer;

namespace DestroyAMountain.Integrations
{
    /// <summary>
    /// Local HTTP endpoint for live-platform adapters (bots, TikTok/Twitch/YouTube bridges) and the OBS overlay.
    /// Security model:
    /// - listens on 127.0.0.1 only and refuses non-loopback clients and foreign Host headers (DNS rebinding);
    /// - every call except /health needs the random local token (header for POST, query string allowed for GET);
    /// - rate limited, body size limited, JSON depth limited, events sanitised and de-duplicated;
    /// - events become DATA in a bounded queue; only whitelisted actions can run, on the game thread.
    /// Nothing received here is ever executed as code or as a command.
    /// Endpoints: POST /api/v1/events · GET /api/v1/state · GET /overlay · GET /api/v1/health
    /// </summary>
    public sealed class LocalApiServer : IDisposable
    {
        private readonly int _port;
        private readonly string _token;
        private readonly StreamerEventQueue _queue;
        private readonly EventDeduplicator _dedup;
        private readonly Func<double> _clock;
        private readonly RateLimiter _limiter = new RateLimiter(perSecond: 40, burst: 120);
        private HttpListener _listener;
        private Thread _thread;
        private volatile bool _running;

        /// <summary>Latest overlay state, written by the game thread.</summary>
        public volatile string StateJson = "{}";
        public long Requests;
        public long Rejected;
        public long EventsAccepted;
        public string LastError { get; private set; }

        public bool IsRunning => _running;
        public int Port => _port;
        public string BaseUrl => "http://127.0.0.1:" + _port + "/";

        public LocalApiServer(int port, string token, StreamerEventQueue queue, EventDeduplicator dedup, Func<double> threadSafeClock)
        {
            _port = port;
            _token = token;
            _queue = queue;
            _dedup = dedup;
            _clock = threadSafeClock;
        }

        public bool Start(out string error)
        {
            error = null;
            if (_running) return true;
            if (string.IsNullOrEmpty(_token) || _token.Length < 16)
            {
                error = "token missing";
                return false;
            }
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add(BaseUrl);
                _listener.Start();
            }
            catch (Exception e)
            {
                error = e.Message;
                LastError = error;
                try { _listener?.Close(); } catch { /* ignored */ }
                _listener = null;
                return false;
            }
            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "DAM Local API" };
            _thread.Start();
            return true;
        }

        public void Stop()
        {
            _running = false;
            try { _listener?.Stop(); } catch { /* ignored */ }
            try { _listener?.Close(); } catch { /* ignored */ }
            _listener = null;
            if (_thread != null && _thread.IsAlive) _thread.Join(500);
            _thread = null;
        }

        public void Dispose() => Stop();

        private void Loop()
        {
            while (_running)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = _listener.GetContext();
                }
                catch (Exception)
                {
                    if (!_running) return;
                    continue;
                }
                try
                {
                    Handle(ctx);
                }
                catch (Exception e)
                {
                    LastError = e.Message;
                    TryRespond(ctx, 500, "application/json", "{\"error\":\"internal\"}");
                }
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            Interlocked.Increment(ref Requests);
            var req = ctx.Request;
            if (req.RemoteEndPoint == null || !IPAddress.IsLoopback(req.RemoteEndPoint.Address) || !HostAllowed(req))
            {
                Reject(ctx, 403, "forbidden");
                return;
            }
            string path = req.Url.AbsolutePath.TrimEnd('/');
            if (path == "/api/v1/health" && req.HttpMethod == "GET")
            {
                Respond(ctx, 200, "application/json", "{\"ok\":true}");
                return;
            }
            if (!_limiter.TryTake(_clock()))
            {
                Reject(ctx, 429, "rate limited");
                return;
            }
            switch (path)
            {
                case "/api/v1/events" when req.HttpMethod == "POST":
                    if (!Authorized(req, allowQuery: false))
                    {
                        Reject(ctx, 401, "unauthorized");
                        return;
                    }
                    HandleEvents(ctx);
                    return;
                case "/api/v1/state" when req.HttpMethod == "GET":
                    if (!Authorized(req, allowQuery: true))
                    {
                        Reject(ctx, 401, "unauthorized");
                        return;
                    }
                    Respond(ctx, 200, "application/json", StateJson);
                    return;
                case "/overlay" when req.HttpMethod == "GET":
                    if (!Authorized(req, allowQuery: true))
                    {
                        Reject(ctx, 401, "unauthorized");
                        return;
                    }
                    ctx.Response.AddHeader("Content-Security-Policy",
                        "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'");
                    Respond(ctx, 200, "text/html; charset=utf-8", OverlayPage.Html);
                    return;
                default:
                    Reject(ctx, 404, "not found");
                    return;
            }
        }

        private void HandleEvents(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            if (req.ContentLength64 > StreamerJson.MaxRequestChars * 4L)
            {
                Reject(ctx, 413, "body too large");
                return;
            }
            string body = ReadLimited(req.InputStream, req.ContentEncoding ?? Encoding.UTF8, StreamerJson.MaxRequestChars + 1);
            if (body.Length > StreamerJson.MaxRequestChars)
            {
                Reject(ctx, 413, "body too large");
                return;
            }
            var events = new List<StreamerEvent>();
            if (!StreamerJson.TryParseEvents(body, events, out int invalid, out string error))
            {
                Reject(ctx, 400, error);
                return;
            }
            int accepted = 0, duplicates = 0, dropped = 0;
            double now = _clock();
            foreach (var e in events)
            {
                if (_dedup.IsDuplicate(e.EventId, now))
                {
                    duplicates++;
                    continue;
                }
                if (_queue.TryEnqueue(e)) accepted++;
                else dropped++;
            }
            Interlocked.Add(ref EventsAccepted, accepted);
            Respond(ctx, dropped > 0 && accepted == 0 ? 503 : 202, "application/json",
                "{\"accepted\":" + accepted + ",\"duplicates\":" + duplicates + ",\"invalid\":" + invalid + ",\"dropped\":" + dropped + "}");
        }

        private bool Authorized(HttpListenerRequest req, bool allowQuery)
        {
            string given = req.Headers["X-DAM-Token"];
            string auth = req.Headers["Authorization"];
            if (given == null && auth != null && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) given = auth.Substring(7).Trim();
            if (given == null && allowQuery) given = req.QueryString["token"];
            return StreamerJson.TokenEquals(_token, given);
        }

        private bool HostAllowed(HttpListenerRequest req)
        {
            string host = req.UserHostName ?? "";
            return host == "127.0.0.1:" + _port || host == "localhost:" + _port || host == "127.0.0.1" || host == "localhost";
        }

        private static string ReadLimited(Stream stream, Encoding encoding, int maxChars)
        {
            using (var reader = new StreamReader(stream, encoding))
            {
                var buffer = new char[4096];
                var sb = new StringBuilder();
                int n;
                while ((n = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sb.Append(buffer, 0, n);
                    if (sb.Length >= maxChars) break;
                }
                return sb.ToString();
            }
        }

        private void Reject(HttpListenerContext ctx, int status, string reason)
        {
            Interlocked.Increment(ref Rejected);
            Respond(ctx, status, "application/json", "{\"error\":\"" + (reason ?? "error").Replace("\"", "'") + "\"}");
        }

        private static void Respond(HttpListenerContext ctx, int status, string contentType, string body)
        {
            var res = ctx.Response;
            res.StatusCode = status;
            res.ContentType = contentType;
            res.AddHeader("Cache-Control", "no-store");
            res.AddHeader("X-Content-Type-Options", "nosniff");
            var bytes = Encoding.UTF8.GetBytes(body ?? "");
            res.ContentLength64 = bytes.Length;
            res.OutputStream.Write(bytes, 0, bytes.Length);
            res.OutputStream.Close();
        }

        private static void TryRespond(HttpListenerContext ctx, int status, string contentType, string body)
        {
            try { Respond(ctx, status, contentType, body); } catch { /* client gone */ }
        }
    }
}
