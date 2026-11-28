# -*- coding: utf-8 -*-
"""Optional AI bridge for Los Santos Talk V1.
Local-only HTTP server. Start manually after setting OPENAI_API_KEY in your own shell.
Never stores the API key or conversation text in files.
"""
import json
import os
import sys
import time
import threading
import urllib.error
import urllib.request
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HOST = "127.0.0.1"
PORT = 38987
ENDPOINT = "https://api.openai.com/v1/chat/completions"
ROLES = {"Passerby", "Police officer", "Firefighter", "Paramedic", "Shopkeeper"}
REQUEST_TIMES = deque()
LOCK = threading.Lock()
MAX_REQUESTS_PER_MINUTE = 12


def clean_input(value, max_length):
    if not isinstance(value, str):
        return ""
    return "".join(c for c in value if c.isprintable())[:max_length].strip()


def make_messages(payload):
    role = clean_input(payload.get("role"), 32)
    if role not in ROLES:
        role = "Passerby"
    message = clean_input(payload.get("message"), 160)
    history = clean_input(payload.get("previous"), 1100)
    wanted = payload.get("wanted", 0)
    if not isinstance(wanted, int):
        wanted = 0
    wanted = min(5, max(0, wanted))
    system = (
        "You play a non-player character of GTA V in Los Santos. "
        "Your role is: " + role + ". You are in a fictional video game, "
        "not in a real situation. Natural English dialogue, "
        "one or two short sentences, 200 characters maximum. "
        "Stay consistent with your job, your personality and the context. "
        "You have no precise information about the map or the missions. "
        "Do not pretend to see events that the system did not provide. "
        "Do not give any violent, dangerous or explicit instruction. "
        "You can be friendly, rushed, curious or professional. "
        "Do not talk about AI models, prompts or programming."
    )
    user = "Recent history of this encounter:\n" + history + (
        "\nPlayer's wanted level: " + str(wanted) +
        "\nPlayer's last message: " + message +
        "\nAnswer only as the NPC."
    )
    return [{"role": "system", "content": system}, {"role": "user", "content": user}]


def ask_model(payload):
    key = os.environ.get("OPENAI_API_KEY", "").strip()
    if not key:
        raise RuntimeError("OPENAI_API_KEY is not configured")
    model = os.environ.get("LOS_SANTOS_TALK_MODEL", "gpt-4.1-mini").strip()
    if not model or len(model) > 80:
        raise RuntimeError("Invalid AI model")
    data = json.dumps({
        "model": model,
        "messages": make_messages(payload),
        "max_tokens": 115,
        "temperature": 0.8,
    }).encode("utf-8")
    request = urllib.request.Request(
        ENDPOINT, data=data, method="POST",
        headers={
            "Content-Type": "application/json",
            "Authorization": "Bearer " + key,
        },
    )
    with urllib.request.urlopen(request, timeout=9) as response:
        answer = json.loads(response.read(20000).decode("utf-8"))
    choices = answer.get("choices") or []
    if not choices:
        raise RuntimeError("Empty AI response")
    reply = clean_input((choices[0].get("message") or {}).get("content"), 235)
    if not reply:
        raise RuntimeError("Empty AI text")
    return reply


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        # Do not log dialogue messages, headers, or tokens.
        print(time.strftime("%H:%M:%S"), fmt % args)

    def do_POST(self):
        if self.path != "/reply":
            self.send_error(404)
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if length <= 0 or length > 5000:
                self.send_error(413)
                return
            payload = json.loads(self.rfile.read(length).decode("utf-8"))
            if not isinstance(payload, dict) or not clean_input(payload.get("message"), 160):
                self.send_error(400)
                return
            with LOCK:
                now = time.monotonic()
                while REQUEST_TIMES and now - REQUEST_TIMES[0] > 60:
                    REQUEST_TIMES.popleft()
                if len(REQUEST_TIMES) >= MAX_REQUESTS_PER_MINUTE:
                    self.send_error(429, "Conversation rate limit")
                    return
                REQUEST_TIMES.append(now)
            reply = ask_model(payload)
            output = json.dumps({"reply": reply}, ensure_ascii=False).encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(output)))
            self.end_headers()
            self.wfile.write(output)
        except urllib.error.HTTPError as exc:
            print("Provider error:", exc.code)
            self.send_error(502, "AI provider request failed")
        except Exception as exc:
            print("Bridge error:", type(exc).__name__)
            self.send_error(503, "AI temporarily unavailable")


def self_test():
    m = make_messages({"role": "Firefighter", "message": "Are you ok?", "previous": "", "wanted": 0})
    assert len(m) == 2
    assert "Firefighter" in m[0]["content"]
    assert "Are you ok" in m[1]["content"]
    assert clean_input("ok\n ~ hi", 3) == "ok"
    assert "Passerby" in make_messages({"role": "invalid", "message": "hello"})[0]["content"]
    print("BRIDGE_SELF_TEST_OK (no external API request)")


if __name__ == "__main__":
    if "--self-test" in sys.argv:
        self_test()
    else:
        if not os.environ.get("OPENAI_API_KEY"):
            print("OPENAI_API_KEY is absent. AI bridge not started. Offline mod works without it.")
            sys.exit(2)
        print("Los Santos Talk AI bridge: http://127.0.0.1:38987/reply")
        print("Local access only. API messages are sent to OpenAI. Ctrl+C to quit.")
        ThreadingHTTPServer((HOST, PORT), Handler).serve_forever()
