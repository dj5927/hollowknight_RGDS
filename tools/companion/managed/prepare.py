#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Compile game-local SilksongDualScreen.dll and copy modified Unity registration JSON to OUTPUT."""
import argparse
import json
from pathlib import Path
import shlex
import subprocess
import tempfile

TOOLS = Path(__file__).resolve().parent
ASSEMBLY = "SilksongDualScreen.dll"
ENTRY = {
    "assemblyName": "SilksongDualScreen",
    "nameSpace": "",
    "className": "DualScreenV2",
    "methodName": "Bootstrap",
    "loadTypes": 0,
    "isUnityClass": False,
}

def registration(game_data: Path):
    with (game_data / "ScriptingAssemblies.json").open(encoding="utf-8-sig") as f:
        assemblies = json.load(f)
    with (game_data / "RuntimeInitializeOnLoads.json").open(encoding="utf-8-sig") as f:
        loads = json.load(f)
    names, types = assemblies["names"], assemblies["types"]
    if (not isinstance(names, list) or not isinstance(types, list)
            or len(names) != len(types) or names.count(ASSEMBLY) > 1):
        raise ValueError("invalid ScriptingAssemblies arrays")
    if ASSEMBLY not in names:
        names.append(ASSEMBLY)
        types.append(16)
    elif types[names.index(ASSEMBLY)] != 16:
        raise ValueError("conflicting SilksongDualScreen assembly classification")
    rows = loads["root"]
    key = ("assemblyName", "className", "methodName", "nameSpace")
    same = [r for r in rows if isinstance(r, dict) and all(r.get(k, "") == ENTRY[k] for k in key)]
    if not same:
        rows.append(dict(ENTRY))
    elif len(same) != 1 or same[0] != ENTRY:
        raise ValueError("conflicting SilksongDualScreen runtime startup entry")
    return {"ScriptingAssemblies.json": assemblies, "RuntimeInitializeOnLoads.json": loads}

def compile_sources(compiler, sources, managed, engine_managed, out):
    # Use the selected Android Mono donor's engine APIs and platform libraries rather than
    # .NET Core or Windows Unity APIs, but always use the owner's own game assemblies.
    game = {p.name: p for p in managed.glob("*.dll")}
    donor = {p.name: p for p in engine_managed.glob("*.dll")}
    for name, value in donor.items():
        if name.startswith(("UnityEngine", "System", "Mono.")) or name in {"mscorlib.dll", "netstandard.dll"}:
            game[name] = value
    for p in ("Assembly-CSharp.dll", "mscorlib.dll", "UnityEngine.CoreModule.dll", "UnityEngine.UI.dll"):
        if p not in game:
            raise ValueError(f"missing managed assembly {p}")
    if ASSEMBLY in game:
        game.pop(ASSEMBLY)
    # Windows Roslyn can also be used from WSL, with native paths in the response file.
    windows = Path(compiler[0]).name.lower().endswith(".exe")
    def path(p):
        value = str(p.resolve())
        if windows:
            value = subprocess.check_output(["wslpath", "-w", value], text=True).rstrip("\r\n")
        if any(x in value for x in ('"', "\r", "\n")):
            raise ValueError(f"unrepresentable compiler path {value!r}")
        return f'"{value}"'
    rsp = sources / "build.rsp"
    args = ["/noconfig", "/nostdlib+", "/target:library", "/optimize+",
            "/deterministic+", "/unsafe+", "/langversion:latest", "/define:SILK_LINUX",
            "/out:" + path(out)]
    args.extend("/reference:" + path(game[n]) for n in sorted(game))
    args.extend(path(p) for p in sorted(sources.glob("*.cs")))
    # Roslyn only honors noconfig on its direct command line.
    rsp.write_text("\n".join(args[1:]) + "\n", encoding="utf-8")
    subprocess.run(compiler + [args[0], "@" + path(rsp).strip('"')], check=True)

def main():
    p = argparse.ArgumentParser()
    p.add_argument("upstream", type=Path, help="pinned SilksongAndroid checkout")
    p.add_argument("game_data", type=Path, help="original Silksong_Data (read only)")
    p.add_argument("out", type=Path, help="new work directory, never inside original game data")
    p.add_argument("--engine-managed", type=Path, required=True, help="matching Mono managed player/donor")
    p.add_argument("--compiler", required=True, help="Roslyn command, e.g. 'dotnet /path/csc.dll'")
    p.add_argument("--verify-git", action="store_true")
    args = p.parse_args()
    original, out = args.game_data.resolve(), args.out.resolve()
    if out == original or original in out.parents:
        p.error("output must not be inside the supplied game data")
    registry = registration(original)
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".silk-build-", dir=out) as tmp:
        tmp = Path(tmp)
        src = tmp / "src"
        subprocess.run(["python3", str(TOOLS / "adapt.py")] + (["--verify-git"] if args.verify_git else [])
                       + [str(args.upstream), str(src)], check=True)
        compile_sources(shlex.split(args.compiler), src, original / "Managed", args.engine_managed, tmp / ASSEMBLY)
        for filename, data in registry.items():
            (tmp / filename).write_text(json.dumps(data, separators=(",", ":")) + "\n", encoding="utf-8")
        for filename in (ASSEMBLY, *registry):
            (tmp / filename).replace(out / filename)
    print(f"Built {out / ASSEMBLY} and patched two local metadata files")

if __name__ == "__main__":
    main()
