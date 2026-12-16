#!/usr/bin/env python3
"""Local server for the interactive Stationeers base blueprints.

- Serves index.html at /         (live base dashboard + interactive blueprint)
- Serves any local .html page    (e.g. /beginner.html, the multi-planet guide)
- Proxies /api/* to the Base Analytics mod on http://localhost:8780
  (so the browser fetches same-origin and there is no CORS issue).
- If the mod isn't running, /api/* returns {"offline": true} and the page
  falls back to clearly-marked demo data.

Run:  python serve.py [port]      (default 8781)
Then open  http://localhost:<port>/  and  http://localhost:<port>/beginner.html
"""
import sys, os, json, urllib.request, urllib.error
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
PAGE = os.path.join(HERE, "index.html")
MOD = "http://localhost:8780"          # Base Analytics dashboard (default port)
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8781


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):          # keep the console quiet
        pass

    def _send(self, code, body, ctype):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        path = self.path.split("?")[0].rstrip("/")
        if path in ("", "/index.html"):
            try:
                with open(PAGE, "rb") as f:
                    self._send(200, f.read(), "text/html; charset=utf-8")
            except OSError:
                self._send(500, b"index.html missing", "text/plain")
            return
        if path.endswith(".html"):
            # serve any local .html page (e.g. beginner.html); basename only, no traversal
            name = os.path.basename(path)
            fp = os.path.join(HERE, name)
            if os.path.isfile(fp):
                with open(fp, "rb") as f:
                    self._send(200, f.read(), "text/html; charset=utf-8")
                return
            self._send(404, b"not found", "text/plain")
            return
        if path.startswith("/api/"):
            # proxy to the mod; on any failure report offline
            try:
                with urllib.request.urlopen(MOD + self.path, timeout=1.5) as r:
                    data = r.read()
                    ctype = r.headers.get("Content-Type", "application/json; charset=utf-8")
                    self._send(200, data, ctype)
            except Exception:
                self._send(200, json.dumps({"offline": True}).encode(),
                           "application/json; charset=utf-8")
            return
        self._send(404, b"not found", "text/plain")


if __name__ == "__main__":
    # loopback only: the dashboard stays on this PC
    srv = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
    print(f"Mars base blueprint:  http://localhost:{PORT}/")
    print(f"Proxying live data from Base Analytics at {MOD}")
    print("Ctrl+C to stop.")
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        srv.shutdown()
