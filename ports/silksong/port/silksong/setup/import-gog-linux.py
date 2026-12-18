#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Extract only the owned Silksong Unity data from the ZIP embedded in a GOG .sh."""
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import sys
import zipfile

GAME = "Hollow Knight Silksong_Data"
REQUIRED = ("Managed/Assembly-CSharp.dll", "globalgamemanagers", "StreamingAssets/aa/catalog.bin")
VERSION = re.compile(rb"(?<![0-9.])1\.1\.33404(?![0-9.])")

def verify_version(archive, info):
    tail, match, kept_all = b"", False, True
    with archive.open(info) as data:
        while True:
            block = data.read(65536)
            if not block:
                break
            buf = tail + block
            # Do not match against an artificial end at a chunk boundary.
            match = match or any((kept_all or m.start() > 0) and m.end() < len(buf) for m in VERSION.finditer(buf))
            kept_all = kept_all and len(buf) <= 32
            tail = buf[-32:]
    if not (match or any(kept_all or m.start() > 0 for m in VERSION.finditer(tail))):
        raise ValueError("expected GOG Linux Silksong 1.1.33404")

def members(archive):
    found, total, roots = {}, 0, set()
    for item in archive.infolist():
        raw = item.filename
        path = PurePosixPath(raw)
        if GAME not in path.parts:
            continue
        i = path.parts.index(GAME)
        rest = path.parts[i + 1:]
        if path.is_absolute() or ".." in path.parts or "\\" in raw or ":" in raw or "\x00" in item.orig_filename:
            raise ValueError(f"unsafe installer member: {raw!r}")
        kind = stat.S_IFMT(item.external_attr >> 16)
        if item.is_dir():
            if kind not in (0, stat.S_IFDIR):
                raise ValueError(f"special directory in installer: {raw!r}")
            continue
        if not rest or kind not in (0, stat.S_IFREG):
            raise ValueError(f"special file in installer: {raw!r}")
        key = PurePosixPath(*rest).as_posix()
        if key in found:
            raise ValueError(f"duplicate installer member: {key!r}")
        found[key] = item
        roots.add(path.parts[:i])
        total += item.file_size
    if len(roots) != 1 or any(not found.get(name) or not found[name].file_size for name in REQUIRED):
        raise ValueError("expected one complete GOG Linux Silksong data folder with globalgamemanagers, managed code and StreamingAssets catalog")
    # SD cards may be case insensitive, even though ZIP names are not.
    seen = {}
    for name in found:
        leaf = PurePosixPath(name)
        for path in (leaf, *leaf.parents):
            if path == PurePosixPath("."):
                continue
            if path.name.endswith((" ", ".")):
                raise ValueError(f"ambiguous SD card filename in installer: {path!s}")
            raw = path.as_posix()
            folded = raw.casefold()
            existing = seen.setdefault(folded, raw)
            if existing != raw:
                raise ValueError(f"case-insensitive path collision in installer: {raw!r}")
            if path != leaf and raw in found:
                raise ValueError(f"file/directory collision in installer: {name!r}")
    verify_version(archive, found["globalgamemanagers"])
    return found, total

def main():
    if len(sys.argv) != 3:
        raise ValueError("usage: import-gog-linux.py installer.sh --size|destination")
    source = Path(sys.argv[1])
    if source.suffix.lower() != ".sh" or source.is_symlink() or not source.is_file():
        raise ValueError("expected the GOG Linux .sh installer")
    # GOG's installer prepends a shell stub. zipfile reads its central directory
    # and adjusts the local offsets; we never execute, import or source the stub.
    with source.open("rb") as raw:
        if raw.read(2) != b"#!":
            raise ValueError("expected the original GOG Linux shell installer, not a renamed ZIP")
    with zipfile.ZipFile(source) as archive:
        selected, size = members(archive)
        if sys.argv[2] == "--size":
            print((size + (1 << 20) - 1) // (1 << 20))
            return
        target = Path(sys.argv[2]).resolve()
        target.mkdir(mode=0o700, parents=True, exist_ok=False)
        for name, obj in selected.items():
            leaf = target / name
            leaf.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
            # Reading each entry to EOF verifies its ZIP CRC.
            with archive.open(obj) as zru, leaf.open("xb") as out:
                shutil.copyfileobj(zru, out, length=1024 * 1024)
    print(f"Extracted {len(selected)} game data files from {source.name}; installer was not executed")

if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, RuntimeError, zipfile.BadZipFile) as error:
        sys.exit(str(error))
