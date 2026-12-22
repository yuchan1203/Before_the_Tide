"""Builds/Web을 http://localhost:8123 에서 연다. Gzip 빌드는 Content-Encoding 헤더가 있어야 열린다."""
import functools
import http.server

PORT = 8123
TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream"}


class Handler(http.server.SimpleHTTPRequestHandler):
    def guess_type(self, path):
        bare = path[:-3] if path.endswith(".gz") else path
        for ext, kind in TYPES.items():
            if bare.endswith(ext):
                return kind
        return super().guess_type(bare)

    def end_headers(self):
        if self.path.split("?")[0].endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


if __name__ == "__main__":
    handler = functools.partial(Handler, directory="Builds/Web")
    http.server.ThreadingHTTPServer(("127.0.0.1", PORT), handler).serve_forever()
