"""Run the packaged app against a loopback-only model fixture."""
import json
import re
import subprocess
import sys
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path

REPAIR = "That reply was incomplete."
FIRST = "When do we have to cancel to get our deposit back?"
NUMBERED = re.compile(r"^\[(\d+)\] Document ([A-H])(.*?)(?=^\[\d+\] Document|^Question: )", re.M | re.S)
PASSAGE = re.compile(r"^\[(\d+)\] Document ([A-H]) · ([a-zA-Z ]+?)(?: · [^:]+)?: (.*)$", re.M)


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
        messages = request["messages"]
        assert messages[0]["role"] == "system" and "INSUFFICIENT" in messages[0]["content"]
        # Paths, file names and the test directory never leave the PC.
        sent = json.dumps(messages, ensure_ascii=False)
        for private in ("venue.md", "catering.txt", "Sample notes", "anyrag-test-", "Price list.xlsx", "Cleaning contract.pdf"):
            assert private not in sent, private
        repair = messages[-1]["content"].startswith(REPAIR)
        prompt = messages[-3 if repair else -1]["content"]
        question = prompt.rsplit("Question: ", 1)[1]
        passages = {text: (int(n), letter, kind) for n, letter, kind, text in PASSAGE.findall(prompt)}
        assert passages and len(passages) <= 8

        def cite(words):
            return next(n for text, (n, _, _) in passages.items() if words in text)

        self.server.calls += 1
        self.server.questions.append((question, repair))
        if question == FIRST:
            assert len(messages) == 2
            text = f"Cancel by May 12 to get the deposit back [{cite('refund the deposit')}]."
        elif question == "What exactly will they refund?":
            # The follow-up carries the earlier exchange without stale citation numbers.
            assert messages[1] == {"role": "user", "content": FIRST}
            assert messages[2]["role"] == "assistant" and "May 12" in messages[2]["content"]
            assert "[" not in messages[2]["content"]
            assert passages[next(t for t in passages if "refund the deposit" in t)][0] == 1
            text = f"They will refund the deposit [{cite('refund the deposit')}]." if repair else f"[{cite('refund the deposit')}]"
        elif question == "Which deadlines are in May?":
            letters = {letter for _, letter, _ in passages.values()}
            kinds = {kind for _, _, kind in passages.values()}
            assert {"A", "B"} <= letters and {"note", "text file"} <= kinds
            text = (f"The deposit deadline is May 12 [{cite('refund the deposit')}] and the "
                    f"head count is due May 20 [{cite('head count')}].")
        elif question == "When does the caterer need the head count?":
            text = f"[{cite('head count')}]."
        elif question == "What does mat rental cost?":
            # A cell match brings its heading and row. The reply leaves out its citation.
            table = next(text for text, (_, _, kind) in passages.items() if kind == "spreadsheet")
            assert "Item: " in table and "Item: Mat rental, Price: 3" in prompt, prompt
            text = "Mat rental costs $3."
        elif question.startswith("What would cleaning cost per month"):
            text = ("The monthly fee for cleaning is $420. Adding a Sunday clean would add up to $120 per month "
                    f"[{next(n for n, letter, body in NUMBERED.findall(prompt) if 'Sunday clean' in body)}]. "
                    "The total would then be $540 per month.")
        elif question == "Is parking included at the venue?":
            text = "INSUFFICIENT"
        elif "invalid reference" in question:
            text = "A made-up answer [1] [99]."
        elif "refund redirect" in question:
            self.send_response(307)
            self.send_header("Location", "/unexpected")
            self.end_headers()
            return
        else:
            raise AssertionError(question)
        self.send_json({"choices": [{"message": {"content": text}}]})


if __name__ == "__main__":
    with HTTPServer(("127.0.0.1", 1234), Model) as server:
        server.calls = 0
        server.questions = []
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            script = Path(__file__).with_name("test_first_search.ps1")
            subprocess.run(["pwsh", "-NoProfile", "-STA", "-File", str(script),
                            "-Directory", sys.argv[1], "-MockChat"], check=True)
            repairs = [question for question, repair in server.questions if repair]
            assert repairs == ["What exactly will they refund?", "refund with invalid reference",
                               "When does the caterer need the head count?"], repairs
            assert server.calls == 12, server.calls
        finally:
            server.shutdown()
