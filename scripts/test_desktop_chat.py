"""Run the packaged app against a loopback-only model fixture."""
import json
import subprocess
import sys
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path


class Model(BaseHTTPRequestHandler):
    def send_json(self, value):
        body = json.dumps(value).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        assert self.path == "/v1/models"
        self.send_json({"data": [{"id": "test-chat"}]})

    def do_POST(self):
        assert self.path == "/v1/chat/completions"
        request = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        assert request["model"] == "test-chat" and not request["stream"]
        prompt = request["messages"][1]["content"]
        assert "venue.md" not in prompt and "anyrag-test-" not in prompt
        assert "refund the deposit" in prompt
        if 0 < self.server.calls < 3:
            assert "Earlier question: When do we have to cancel" in prompt
        citation = 1 if "[1] The venue" in prompt else 2
        text = f"Cancel by May 12 to get the deposit back [{citation}]."
        if "invalid reference" in prompt:
            text = "A made-up answer [1] [99]."
        self.server.calls += 1
        if "refund redirect" in prompt:
            self.send_response(307)
            self.send_header("Location", "/unexpected")
            self.end_headers()
            return
        self.send_json({"choices": [{"message": {"content": text}}]})


if __name__ == "__main__":
    with HTTPServer(("127.0.0.1", 1234), Model) as server:
        server.calls = 0
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            script = Path(__file__).with_name("test_first_search.ps1")
            subprocess.run(["pwsh", "-NoProfile", "-STA", "-File", str(script),
                            "-Directory", sys.argv[1], "-MockChat"], check=True)
            assert server.calls == 4
        finally:
            server.shutdown()
