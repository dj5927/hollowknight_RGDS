#!/usr/bin/env python3
"""Extract only the owned Silksong Unity data from the ZIP embedded in a GOG .sh."""
from pathlib import Path, PurePosixPath
import os
import shutil
import stat
import sys
import zipfile

GAME = "Hollow Knight Silksong_Data"

def members(archive):
    found, total, roots = {}, 0, set()
    for item in archive.infolist():
        raw = item.filename
        path = PurePosixPath(raw)
        if GAME not in path.parts:
            continue
        i = path.parts.index(GAME)
        rest = path.parts[i + 1:]
        if not rest or item.is_dir():
            continue
        if path.is_absolute() or ".." in path.parts or "\\" in raw or ":" in raw:
            raise ValueError(f"unsafe installer member: {raw!r}")
        if stat.S_IFMT(item.external_attr >> 16) not in (0, stat.S_IFREG):
            raise ValueError(f"special file in installer: {raw!r}")
        key = PurePosixPath(*rest).as_posix()
        if key in found:
            raise ValueError(f"duplicate installer member: {key!r}")
        found[key] = item
        roots.add(path.parts[:i])
        total += item.file_size
    if len(roots) != 1 or "Managed/Assembly-CSharp.dll" not in found:
        raise ValueError("expected one complete GOG Linux Hollow Knight Silksong_Data folder")
    if not ({"globalgamemanagers", "data.unity3d"} & found.keys()):
        raise ValueError("missing Unity player data")
    if not any(name.startswith("StreamingAssets/") for name in found):
        raise ValueError("missing StreamingAssets")
    return found, total

def main():
    if len(sys.argv) != 3:
        raise ValueError("usage: import-gog-linux.py installer.sh --size|destination")
    source = Path(sys.argv[1]).resolve(strict=True)
    if source.suffix.lower() != ".sh" or not source.is_file():
        raise ValueError("expected the GOG Linux .sh installer")
    # GOG's installer prepends a shell stub. zipfile reads its central directory
    # and adjusts the local offsets; we never execute, import or source the stub.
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
