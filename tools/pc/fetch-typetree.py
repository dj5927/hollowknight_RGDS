#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Cache the pinned UnityPy class tree for local conversion; never ship game data."""
import hashlib
import io
import json
from pathlib import Path
import sys
import urllib.request
import zipfile

expected = "16f1f8b809d1cd3bc3aeebf0cd43ecd3690b326a7a88b2273e57bcd83f5df608"
out = Path(sys.argv[1])
if out.is_file() and hashlib.sha256(out.read_bytes()).hexdigest() == expected:
    raise SystemExit(0)
with urllib.request.urlopen("https://pypi.org/pypi/UnityPy/1.25.4/json", timeout=30) as r:
    files = json.load(r)["urls"]
artifact = next(f for f in files if "manylinux" in f["filename"] and "x86_64" in f["filename"])
if not artifact["url"].startswith("https://files.pythonhosted.org/"):
    raise SystemExit("Unexpected UnityPy wheel URL")
with urllib.request.urlopen(artifact["url"], timeout=45) as r:
    data = r.read()
if hashlib.sha256(data).hexdigest() != artifact["digests"]["sha256"]:
    raise SystemExit("UnityPy wheel checksum mismatch")
with zipfile.ZipFile(io.BytesIO(data)) as z:
    member = next(n for n in z.namelist() if n.endswith("/resources/lzma.tpk"))
    data = z.read(member)
if hashlib.sha256(data).hexdigest() != expected:
    raise SystemExit("UnityPy class tree checksum mismatch")
temp = out.with_suffix(".partial")
temp.write_bytes(data)
temp.replace(out)
