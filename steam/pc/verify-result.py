#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Validate the local result without executing the game or uploading any data."""
import hashlib
import struct
import sys
import zipfile
from pathlib import Path

root = Path(sys.argv[1])
p = "assets/bin/Data/Managed/"
with zipfile.ZipFile(root / "Silksong.apk") as apk:
    if (bad := apk.testzip()) is not None:
        raise SystemExit("Bad APK member: " + bad)
    expected = {
        "Assembly-CSharp.dll": (b"SilksongPressureCheck", b"SilksongPressureMarked", b"SilksongAuthoredScale"),
        "SilksongDualScreen.dll": (b"SilkRoomPressure", b"DsCycleRow", b"ExtraRowClearance"),
        "Unity.InputSystem.dll": (b"AndroidGamepadForPlayer", b"AndroidXboxGamepadForPlayer"),
    }
    for dll, signatures in expected.items():
        data = apk.read(p + dll)
        if any(sig not in data and sig.decode("ascii").encode("utf-16le") not in data for sig in signatures):
            raise SystemExit("Required patches missing: " + dll)
        print(dll, hashlib.sha256(data).hexdigest())
stream = root / "Game_Data" / "StreamingAssets"
if not (stream / "aa" / "catalog.bin").is_file() or len(list(stream.rglob("*.bundle"))) <= 2000:
    raise SystemExit("Loose Steam content missing.")
for file in root.rglob("*"):
    if file.is_file() and file.stat().st_size >= 2**32:
        raise SystemExit("File exceeds FAT32 limit: " + str(file))
for n in ("libunity", "libmain", "libil2cpp", "libmono-native", "libmonobdwgc-2.0", "libMonoPosixHelper"):
    with (root / "lib" / (n + ".so")).open("rb") as f:
        h = f.read(64)
    if h[:6] != b"\x7fELF\x02\x01" or struct.unpack_from("<H", h, 18)[0] != 183:
        raise SystemExit("Invalid ARM64 library: " + n)
print("APK CRC, patch markers, loose bundles and ARM64 libraries verified.")
