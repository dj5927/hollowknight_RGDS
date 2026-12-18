# SPDX-License-Identifier: MIT
"""Validate and copy owned Steam Linux data without running it."""
import hashlib
import json
import os
import re
import shutil
import stat
import sys
from pathlib import Path

REQUIRED = {"globalgamemanagers", "Managed/Assembly-CSharp.dll",
            "ScriptingAssemblies.json", "RuntimeInitializeOnLoads.json"}

def walk_error(error):
    raise error

def inventory(src):
    if src.is_symlink() or not src.is_dir():
        raise ValueError("Expected Steam Linux hollow_knight_Data")
    files, seen, total = [], set(), 0
    for root, dirs, names in os.walk(src, onerror=walk_error):
        for name in dirs + names:
            path = Path(root) / name
            key = path.relative_to(src).as_posix()
            st = path.lstat()
            if key.casefold() in seen or any(c in key for c in "\\:\r\n"):
                raise ValueError("Conflicting or invalid data path")
            seen.add(key.casefold())
            if stat.S_ISDIR(st.st_mode):
                continue
            if not stat.S_ISREG(st.st_mode):
                raise ValueError("Nonregular data file or symlink")
            files.append((key, st.st_size, st.st_mtime_ns, st.st_ctime_ns))
            total += st.st_size
    if not REQUIRED.issubset({row[0] for row in files if row[1]}) or len(files) < 1000 or total > 6 * 2**30:
        raise ValueError("Incomplete Hollow Knight game data")
    with (src / "globalgamemanagers").open("rb") as fp:
        data = fp.read(16 * 2**20 + 1)
    if len(data) > 16 * 2**20 or b"6000.0.61f1" not in data[:512] or not re.search(
        rb"(?<![0-9.])1\.5\.12620(?![0-9.])", data
    ):
        raise ValueError("Expected Hollow Knight 1.5.12620 and Unity 6000.0.61f1")
    files.sort()
    key = hashlib.sha256(json.dumps(files, separators=(",", ":")).encode()).hexdigest()
    return files, (total + 2**20 - 1) // 2**20, key

def stage(src, dest, expected):
    files, _, key = inventory(src)
    if key != expected:
        raise ValueError("Steam input changed after validation")
    dest.mkdir(mode=0o700)
    for rel, size, mtime, ctime in files:
        target = dest / rel
        target.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
        with os.fdopen(os.open(src / rel, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK), "rb") as f:
            st = os.fstat(f.fileno())
            if not stat.S_ISREG(st.st_mode) or (st.st_size, st.st_mtime_ns, st.st_ctime_ns) != (size, mtime, ctime):
                raise ValueError("Steam input changed during staging")
            with target.open("xb") as output:
                shutil.copyfileobj(f, output, length=1024*1024)
            st = os.fstat(f.fileno())
            if (st.st_size, st.st_mtime_ns, st.st_ctime_ns) != (size, mtime, ctime):
                raise ValueError("Steam input changed during staging")
    print(f"Staged {len(files)} Steam Linux game data files")

if __name__ == "__main__":
    try:
        source = Path(sys.argv[1])
        if sys.argv[2] == "--probe":
            _, mib, key = inventory(source)
            print(mib, key)
        else:
            stage(source, Path(sys.argv[2]), sys.argv[3])
    except (OSError, ValueError, IndexError) as error:
        sys.exit(str(error))
