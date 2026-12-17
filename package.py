#!/usr/bin/env python3
"""Create local PortMaster zip; reject game data and Unity donors."""
import argparse
import hashlib
import shutil
import stat
import json
from pathlib import Path
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument("output", type=Path)
parser.add_argument("--scaffold", action="store_true", help="development package, not a verified playable port")
args = parser.parse_args()
root = Path(__file__).resolve().parent / "port"
package = root / "silksong"
allowed = {"bin", "licenses", "patches", "gamedata", "setup"}
mono_libs = {
    "libil2cpp.so", "libmonobdwgc-2.0.so",
    "libMonoPosixHelper.so", "libmono-native.so",
}
pc_tools = {"Mono.Cecil.dll", "Mono.Cecil.Rocks.dll", "asmpatch.dll"}
reserved = {"libunity.so","libmain.so","assembly-csharp.dll","globalgamemanagers","resources.assets","silksong.x86_64","unityplayer.so"}
if args.output.exists():
    raise SystemExit("Refusing to overwrite existing artifact")
if not args.scaffold:
    for name in ("bin/silksong-runtime", "bin/ua_host64", "setup/prepare-companion", "setup/asmpatch"):
        p = package / name
        if not p.is_file() or p.is_symlink() or not p.stat().st_mode & 0o111:
            raise SystemExit(f"Incomplete executable package: missing {name}")
    for name in sorted(mono_libs):
        with (package / "setup/mono64/6000.0" / name).open("rb") as stream:
            header = stream.read(20)
        if header[:5] != b"\x7fELF\x02" or header[18:20] != b"\xb7\x00":
            raise SystemExit(f"{name} must be an AArch64 ELF")
    for name in sorted(pc_tools):
        if not (package / "setup/pc-asmpatch" / name).stat().st_size:
            raise SystemExit(f"Missing PC preparation assembly: {name}")
    with (package / "bin/ua_host64").open("rb") as stream:
        header = stream.read(20)
    if header[:5] != b"\x7fELF\x02" or header[18:20] != b"\xb7\x00":
        raise SystemExit("ua_host64 must be an AArch64 ELF, not an x86 fixture")
items = []
for p in sorted(root.rglob("*")):
    rel = p.relative_to(root)
    if p.is_symlink():
        raise SystemExit(f"No symlinks permitted: {rel}")
    if p.is_dir():
        continue
    if not p.is_file() or rel.parts[0] not in {"Silksong.sh","silksong"}:
        raise SystemExit(f"Unexpected package entry: {rel}")
    if rel.parts[0] == "silksong":
        if rel.parts[1] in {"gamedata","userdata"} and rel.as_posix() != "silksong/gamedata/PUT_GAME_FILES_HERE.txt":
            raise SystemExit(f"Game/user data must never be bundled: {rel}")
        if len(rel.parts)>2 and rel.parts[1] not in allowed:
            raise SystemExit(f"Unexpected subtree: {rel}")
    if p.suffix.lower() in {".apk",".obb",".bundle"} or p.name.lower() in reserved:
        raise SystemExit(f"Donor/player/game content forbidden: {rel}")
    if p.suffix.lower() == ".so" and rel.as_posix() not in {
        f"silksong/setup/mono64/6000.0/{name}" for name in mono_libs
    }:
        raise SystemExit(f"Unexpected shared library: {rel}")
    if p.suffix.lower() == ".dll" and rel.as_posix() not in {
        f"silksong/setup/pc-asmpatch/{name}" for name in pc_tools
    }:
        raise SystemExit(f"Unexpected managed assembly: {rel}")
    items.append((rel,p))
manifest = json.loads((package/"port.json").read_text())
if manifest["items"] != ["Silksong.sh","silksong"] or manifest["attr"]["rtr"]:
    raise SystemExit("Incorrect PortMaster metadata")
args.output.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(args.output,"x",compression=zipfile.ZIP_DEFLATED,compresslevel=3) as archive:
    executables = {"Silksong.sh", "silksong/bin/silksong-runtime", "silksong/bin/ua_host64",
                   "silksong/setup/prepare-companion", "silksong/setup/asmpatch"}
    for rel, p in items:
        name = rel.as_posix()
        info = zipfile.ZipInfo.from_file(p, name)
        info.create_system = 3
        info.external_attr = (stat.S_IFREG | (0o755 if name in executables else 0o644)) << 16
        info.compress_type = zipfile.ZIP_DEFLATED
        with p.open("rb") as source, archive.open(info, "w") as target:
            shutil.copyfileobj(source, target)
with zipfile.ZipFile(args.output) as archive:
    if archive.testzip() is not None:
        raise SystemExit("Archive CRC failure")
with args.output.open("rb") as stream:
    print(hashlib.file_digest(stream,"sha256").hexdigest(),args.output.name)
