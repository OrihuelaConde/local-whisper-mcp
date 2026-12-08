"""Drives an MCP stdio server through initialize, tools/list, and a list of tool calls.

Usage: python mcp_smoke.py SERVER CALLS_JSON [EXPECTED_TEXT] [-- SERVER_ARGS...]

CALLS_JSON is a file with a list of {"name": ..., "arguments": {...}} objects. An item can
also be {"sleep": SECONDS} to wait, or {"gpu": LABEL} to print the GPU memory in use. When
EXPECTED_TEXT is given, the script fails unless every tool call succeeds and every transcribe call's
text contains EXPECTED_TEXT, ignoring case, punctuation, and SubRip cue numbers and times. Arguments after -- go to the server.
"""
import json
import re
import shutil
import subprocess
import sys
import time

argv = sys.argv[1:]
server_args = argv[argv.index("--") + 1 :] if "--" in argv else []
argv = argv[: argv.index("--")] if "--" in argv else argv
server, calls_path = argv[0], argv[1]
expected = argv[2] if len(argv) > 2 else None
with open(calls_path, encoding="utf-8") as f:
    calls = json.load(f)

proc = subprocess.Popen(
    [server, *server_args],
    stdin=subprocess.PIPE,
    stdout=subprocess.PIPE,
    stderr=subprocess.PIPE,
    text=True,
    encoding="utf-8",
)
next_id = 1


def request(method, params=None):
    global next_id
    message = {"jsonrpc": "2.0", "id": next_id, "method": method}
    if params is not None:
        message["params"] = params
    next_id += 1
    proc.stdin.write(json.dumps(message) + "\n")
    proc.stdin.flush()
    while True:
        line = proc.stdout.readline()
        if not line:
            raise RuntimeError("The server closed stdout:\n" + proc.stderr.read())
        response = json.loads(line)
        if response.get("id") == message["id"]:
            return response


start = time.perf_counter()
init = request(
    "initialize",
    {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "smoke", "version": "0"}},
)
print(f"initialize: {init['result']['serverInfo']} ({(time.perf_counter() - start) * 1000:.0f} ms)")
proc.stdin.write(json.dumps({"jsonrpc": "2.0", "method": "notifications/initialized"}) + "\n")
proc.stdin.flush()
print("tools:", [t["name"] for t in request("tools/list")["result"]["tools"]])

last = None
transcripts = []
failed_calls = []
for call in calls:
    if "sleep" in call:
        time.sleep(call["sleep"])
        continue
    if "gpu" in call:
        if shutil.which("nvidia-smi"):
            used = subprocess.run(
                ["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"],
                capture_output=True,
                text=True,
            ).stdout.strip()
            print(f"gpu {call['gpu']}: {used} MiB used")
        continue
    start = time.perf_counter()
    last = request("tools/call", {"name": call["name"], "arguments": call.get("arguments", {})})
    if "error" in last or last.get("result", {}).get("isError"):
        failed_calls.append(f"{call['name']} with {call.get('arguments', {}).get('model') or 'the default model'}")
    if call["name"] == "transcribe":
        transcripts.append((call.get("arguments", {}), last.get("result", {})))
    elapsed = time.perf_counter() - start
    print(f"call {call['name']} ({elapsed:.2f} s): {json.dumps(last.get('result', last.get('error')))[:4000]}")

proc.stdin.close()
proc.wait(timeout=30)
print("stderr tail:", proc.stderr.read()[-3000:])

if expected is not None:
    if failed_calls:
        sys.exit(f"Tool calls failed: {'; '.join(failed_calls)}.")

    def normalize(s):
        # SubRip puts a cue number and a time line between cues; they aren't words of the transcript.
        lines = [line for line in s.splitlines() if not re.fullmatch(r"\s*\d+\s*", line) and "-->" not in line]
        return " ".join(re.sub(r"[^\w\s]+", "", " ".join(lines).lower()).split())

    missing = [arguments for arguments, result in transcripts if normalize(expected) not in normalize(" ".join(c.get("text", "") for c in result.get("content", [])))]
    if not transcripts or missing:
        sys.exit(f"Expected text not found in {len(missing)} of {len(transcripts)} transcribe calls: {expected!r}; first missing: {missing[:1]}")
    print(f"Expected text found in all {len(transcripts)} transcribe calls.")
