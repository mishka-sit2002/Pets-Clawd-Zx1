#!/usr/bin/env python3
"""Run on YOUR OWN PC (the private key never goes to the bot's server or to GitHub).
  sign.py keygen                      -> mod-signing.pem (private, keep safe) and the public key to put into Clawd
  sign.py sign approved.unsigned.json -> approved.json (signed)
  sign.py verify approved.json <public-key-base64>
"""
import json, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "bot"))
import registry

def main(a):
    if len(a) >= 1 and a[0] == "keygen":
        if Path("mod-signing.pem").exists(): sys.exit("mod-signing.pem already exists: not overwriting")
        priv, pub = registry.keygen()
        Path("mod-signing.pem").write_bytes(priv)
        print("private key saved to mod-signing.pem (do NOT share it)\npublic key (goes into Clawd):", pub)
    elif len(a) == 2 and a[0] == "sign":
        out = registry.sign(registry.load(a[1]), Path("mod-signing.pem").read_bytes())
        Path("approved.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
        print("approved.json written,", len(out["mods"]), "mods,", len(out["revoked"]), "revoked")
    elif len(a) == 3 and a[0] == "verify":
        ok = registry.verify(registry.load(a[1]), a[2]); print("signature OK" if ok else "signature INVALID"); sys.exit(0 if ok else 1)
    else:
        sys.exit(__doc__)

main(sys.argv[1:])
