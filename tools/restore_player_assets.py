#!/usr/bin/env python3
"""Restore the binary MakeHuman player assets from their base64 copies.

Why this exists: the GitHub connector used to publish this project only
carries UTF-8 text, so the 4 FBX models + 6 PNG textures in
Assets/Resources/Players never reached GitHub (only .meta files did) and
a clean checkout silently fell back to procedural players. The exact
bytes are stored as base64 text in Assets/EncodedPlayerAssets/ and this
script (or the Unity editor hook in Assets/Editor/PlayerAssetRestore.cs,
which runs automatically on first open) restores them, verifying
SHA-256 against Assets/EncodedPlayerAssets/manifest.json.

Usage: python3 tools/restore_player_assets.py [--check]
  --check  verify only; exit 1 if any asset is missing or mismatched.
"""
import base64
import hashlib
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENCODED = os.path.join(ROOT, "Assets", "EncodedPlayerAssets")
TARGET = os.path.join(ROOT, "Assets", "Resources", "Players")


def main() -> int:
    check_only = "--check" in sys.argv
    with open(os.path.join(ENCODED, "manifest.json")) as f:
        manifest = json.load(f)["assets"]
    os.makedirs(TARGET, exist_ok=True)
    bad = 0
    for entry in manifest:
        name = entry["file"]
        target = os.path.join(TARGET, name)
        if os.path.exists(target):
            data = open(target, "rb").read()
            if hashlib.sha256(data).hexdigest() == entry["sha256"]:
                meta_src = os.path.join(ENCODED, name + ".meta.txt")
                if not check_only and os.path.exists(meta_src) and not os.path.exists(target + ".meta"):
                    with open(target + ".meta", "w") as f:
                        f.write(open(meta_src).read())
                print(f"OK      {name} ({len(data)} bytes)")
                continue
        if check_only:
            print(f"MISSING {name}")
            bad += 1
            continue
        raw = open(os.path.join(ENCODED, entry["encoded"])).read()
        data = base64.b64decode(raw)
        digest = hashlib.sha256(data).hexdigest()
        assert digest == entry["sha256"], f"hash mismatch for {name}"
        assert len(data) == entry["bytes"], f"size mismatch for {name}"
        with open(target, "wb") as f:
            f.write(data)
        meta_src = os.path.join(ENCODED, name + ".meta.txt")
        if os.path.exists(meta_src):
            with open(target + ".meta", "w") as f:
                f.write(open(meta_src).read())
        print(f"RESTORED {name} ({len(data)} bytes, sha256 {digest[:16]}...)")
    if bad:
        print(f"{bad} asset(s) missing/mismatched")
        return 1
    print("All player assets present and hash-verified.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
