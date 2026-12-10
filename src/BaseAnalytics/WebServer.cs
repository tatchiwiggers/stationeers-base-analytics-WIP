using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>
    /// Local dashboard at http://localhost:&lt;port&gt;/. Bound to the loopback address only, so other
    /// devices cannot reach it. Read-only: GET requests for the page and two JSON endpoints.
    /// </summary>
    public static class WebServer
    {
        static HttpListener _listener;
        static Thread _thread;
        static byte[] _page;

        public static void Start(int port)
        {
            if (_listener != null) return;
            try
            {
                _page = LoadPage();
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://localhost:{port}/");
                _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                _listener.Start();
                _thread = new Thread(Loop) { IsBackground = true, Name = "BaseAnalytics.Web" };
                _thread.Start();
                Debug.Log($"[BaseAnalytics] dashboard at http://localhost:{port}/");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BaseAnalytics] dashboard could not start on port {port}: {e.Message}");
                try { _listener?.Close(); } catch { }
                _listener = null;
            }
        }

        public static void Stop()
        {
            var l = _listener;
            _listener = null;
            try { l?.Stop(); l?.Close(); } catch { }
        }

        static byte[] LoadPage()
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("BaseAnalytics.web.index.html"))
            {
                if (s == null) return Encoding.UTF8.GetBytes("<h1>Base Analytics</h1><p>Dashboard page missing from the mod build.</p>");
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        static void Loop()
        {
            while (true)
            {
                var l = _listener;
                if (l == null || !l.IsListening) return;
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); }
                catch { return; }
                try { Handle(ctx); }
                catch (Exception e)
                {
                    Debug.LogWarning($"[BaseAnalytics] dashboard request failed: {e.Message}");
                    try { ctx.Response.Abort(); } catch { }
                }
            }
        }

        static void Handle(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            // Loopback only, even if the prefix binding ever changes.
            if (!IPAddress.IsLoopback(req.RemoteEndPoint.Address)) { res.StatusCode = 403; res.Close(); return; }
            if (req.HttpMethod != "GET") { res.StatusCode = 405; res.Close(); return; }

            var path = req.Url.AbsolutePath.TrimEnd('/');
            switch (path)
            {
                case "":
                case "/index.html":
                    Send(res, _page, "text/html; charset=utf-8");
                    break;
                case "/api/state":
                    Send(res, Encoding.UTF8.GetBytes(Shared.StateJson()), "application/json; charset=utf-8");
                    break;
                case "/api/history":
                    Send(res, Encoding.UTF8.GetBytes(Shared.HistoryJson()), "application/json; charset=utf-8");
                    break;
                case "/api/guides":
                    Send(res, Encoding.UTF8.GetBytes(GameKnowledge.GuidesJson()), "application/json; charset=utf-8");
                    break;
                case "/api/topics":
                    Send(res, Encoding.UTF8.GetBytes(GameKnowledge.TopicsJson()), "application/json; charset=utf-8");
                    break;
                case "/api/search":
                    Send(res, Encoding.UTF8.GetBytes(GameKnowledge.SearchJson(req.QueryString["q"])), "application/json; charset=utf-8");
                    break;
                case "/api/diagnostics":
                    Send(res, Encoding.UTF8.GetBytes(Core.GuideJson.Diagnostics(Shared.Latest)), "application/json; charset=utf-8");
                    break;
                case "/api/facts":
                    Send(res, Encoding.UTF8.GetBytes(GameKnowledge.FactsJson()), "application/json; charset=utf-8");
                    break;
                default:
                    res.StatusCode = 404;
                    res.Close();
                    break;
            }
        }

        static void Send(HttpListenerResponse res, byte[] body, string type)
        {
            res.StatusCode = 200;
            res.ContentType = type;
            res.Headers["Cache-Control"] = "no-store";
            res.ContentLength64 = body.Length;
            res.OutputStream.Write(body, 0, body.Length);
            res.Close();
        }
    }
}
