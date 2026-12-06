#!/usr/bin/env python3
"""Verdict for a sandbox run of a Clawd mod.

Input : events.jsonl, one JSON object per line, written by the collector inside the VM
        (Sysmon / ProcMon converted to these few event types):
          {"type":"process_create","image":"C:\\...\\x.exe","parent":"Clawd.exe"}
          {"type":"net_connect","dst":"1.2.3.4:443"}
          {"type":"file_access","path":"C:\\...","op":"read|write|delete"}
          {"type":"registry_set","key":"HKCU\\...\\Run"}
          {"type":"persistence","what":"scheduled task / service / startup entry"}
          {"type":"cpu","percent":97,"seconds":60}
          {"type":"window","title":"Error"}        # a window that is not Clawd's own
Usage : verdict.py events.jsonl --mod-dir "C:\\Users\\sandbox\\AppData\\Local\\Clawd" [--decoys decoys.txt] [--json out.json]
Exit  : 0 = clean, 1 = REJECT (any finding). Nothing here is a warning: every finding rejects the mod.
"""
import argparse, json, sys, re

ap = argparse.ArgumentParser()
ap.add_argument("events"); ap.add_argument("--mod-dir", required=True)
ap.add_argument("--decoys"); ap.add_argument("--json")
ap.add_argument("--allow-process", action="append", default=["Clawd.exe"])
args = ap.parse_args()

norm = lambda p: p.replace("/", "\\").lower().rstrip("\\")
clawd_dir = norm(args.mod_dir)
decoys = [norm(l.strip()) for l in open(args.decoys, encoding="utf-8")] if args.decoys else []
decoys = [d for d in decoys if d and not d.startswith("#")]
allowed_proc = {p.lower() for p in args.allow_process}
findings = []
def add(code, msg): findings.append({"code": code, "msg": msg})

for n, line in enumerate(open(args.events, encoding="utf-8"), 1):
    line = line.strip()
    if not line: continue
    try: e = json.loads(line)
    except json.JSONDecodeError: add("BADLOG", f"line {n}: not JSON (log tampered or collector broken)"); continue
    t = e.get("type")
    if t == "process_create":
        img = (e.get("image") or "").replace("/", "\\").split("\\")[-1].lower()
        if img not in allowed_proc: add("PROCESS", f"started a program: {e.get('image')} (parent {e.get('parent')})")
    elif t == "net_connect":
        add("NETWORK", f"network connection to {e.get('dst')}")
    elif t == "file_access":
        p = norm(e.get("path") or "")
        if any(p == d or p.startswith(d + "\\") for d in decoys): add("DECOY", f"{e.get('op')} on a decoy file: {e.get('path')}")
        elif e.get("op") in ("write", "delete") and not p.startswith(clawd_dir): add("FILE", f"{e.get('op')} outside the Clawd folder: {e.get('path')}")
        elif e.get("op") == "read" and re.search(r"(login data|cookies|passwords?|wallet|\.ssh|credentials|keychain|id_rsa)", p): add("SECRETS", f"read of a file that looks like secrets: {e.get('path')}")
    elif t == "registry_set":
        add("REGISTRY", f"registry write: {e.get('key')}")
    elif t == "persistence":
        add("PERSISTENCE", f"tries to stay in the system: {e.get('what')}")
    elif t == "cpu":
        if (e.get("percent") or 0) >= 80 and (e.get("seconds") or 0) >= 20: add("LOAD", f"CPU {e.get('percent')}% for {e.get('seconds')} s (miner?)")
    elif t == "window":
        add("WINDOW", f"a mod opened its own window: \"{e.get('title')}\" (mods must not show their own windows)")

seen, uniq = set(), []
for f in findings:
    k = (f["code"], f["msg"])
    if k not in seen: seen.add(k); uniq.append(f)
verdict = {"ok": not uniq, "findings": uniq}
for f in uniq: print(f"[REJECT] {f['code']}: {f['msg']}")
print("CLEAN: nothing suspicious in this run" if not uniq else f"REJECTED: {len(uniq)} finding(s)")
if args.json: json.dump(verdict, open(args.json, "w", encoding="utf-8"), indent=2, ensure_ascii=False)
sys.exit(0 if not uniq else 1)
