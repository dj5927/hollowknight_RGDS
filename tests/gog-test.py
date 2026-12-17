#!/usr/bin/env python3
"""An inert GOG-like shell plus ZIP fixture, no proprietary or executable game data."""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess
import sys
import zipfile

extractor=Path(__file__).resolve().parents[1]/"port/silksong/setup/import-gog-linux.py"
with TemporaryDirectory() as td:
    t=Path(td)
    archive=t/"owned-test.sh"
    archive.write_text("#!/bin/sh\nprintf 'Do not run the fixture prefix.\n'\nexit 99\n")
    prefix="data/noarch/game/Hollow Knight Silksong_Data/"
    expected={"Managed/Assembly-CSharp.dll":b"fixture managed",
              "globalgamemanagers":b"fixture unity data",
              "StreamingAssets/intro.bin":b"fixture asset"}
    with zipfile.ZipFile(archive,"a",compression=zipfile.ZIP_DEFLATED) as z:
        for name,data in expected.items():
            z.writestr(prefix+name,data)
        z.writestr("data/noarch/game/other-file.bin",b"ignore")
    sha=archive.read_bytes()
    assert subprocess.check_output([sys.executable,str(extractor),str(archive),"--size"],text=True).strip()=="1"
    out=t/"extracted"
    subprocess.run([sys.executable,str(extractor),str(archive),str(out)],check=True)
    assert {f.relative_to(out).as_posix():f.read_bytes() for f in out.rglob("*") if f.is_file()}==expected
    assert archive.read_bytes()==sha
    for invalid in ("duplicate","incomplete"):
        f=t/(invalid+".sh")
        f.write_text("#!/bin/sh\nexit 99\n")
        with zipfile.ZipFile(f,"a") as z:
            for name,data in expected.items():
                if invalid=="incomplete" and name.startswith("StreamingAssets"):
                    continue
                z.writestr(prefix+name,data)
            if invalid=="duplicate":
                z.writestr(prefix+"./Managed/Assembly-CSharp.dll",b"conflicting duplicate")
        result=subprocess.run([sys.executable,str(extractor),str(f),str(t/invalid)],capture_output=True)
        assert result.returncode!=0 and not (t/invalid).exists()
print("PASS GOG shell prefix not executed, CRC read, data-only extraction, duplicate and missing files rejected")
