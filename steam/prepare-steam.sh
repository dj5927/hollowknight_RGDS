#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
set -euo pipefail
umask 077
p=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
f="$p/pc"
if [ "$#" -ne 2 ] || [[ ${1:-} == --help ]]; then
 echo "Usage: bash prepare-steam.sh '/path/Hollow Knight Silksong_Data' '/path/new-output-directory'"
 [ "${1:-}" = --help ] && exit 0 || exit 64
fi
[ "$(uname -m)" = x86_64 ] || { echo 'Use x86_64 Ubuntu 24.04 or WSL2.'; exit 2; }
g=$(realpath -e -- "$1")
out=$(realpath -m -- "$2")
[ ! -e "$out" ] && [ ! -e "$out.work" ] || { echo 'Output and its .work directory must be new.'; exit 2; }
case "$out/" in "$g/"*) echo 'Do not place build output inside game data.'; exit 2;; esac
for x in dotnet curl python3 sha256sum file; do command -v "$x" >/dev/null || { echo "Missing $x"; exit 2; }; done
for n in globalgamemanagers Managed/Assembly-CSharp.dll ScriptingAssemblies.json RuntimeInitializeOnLoads.json StreamingAssets/aa/catalog.bin; do
 [ -s "$g/$n" ] || { echo "Missing Steam Linux game data: $n"; exit 2; }
done
[ -z "$(find "$g" ! -type f ! -type d -print -quit)" ] || { echo 'Game folder must contain only regular files and directories.'; exit 2; }
grep -aq '1\.1\.33404' "$g/globalgamemanagers" || { echo 'Need owned Steam Linux data version 1.1.33404.'; exit 2; }
chmod +x "$f/pmu" "$f/pmhlslcc" "$f/pmspirvcross"
version=$("$f/pmu" version "$g")
[[ "$version" == 6000.0.61f1* ]] || { echo "$version is not the Steam Linux version this build expects."; exit 2; }
work="$out.work"; mkdir -p "$work"
need=$(du -sm "$g"|awk '{print $1*4+1500}')
free=$(df -Pm "$work"|awk 'NR==2{print $4}')
[ "$free" -ge "$need" ] || { echo "Need $need MiB free; available $free"; exit 2; }
game="$work/input/Hollow Knight Silksong_Data"
mkdir -p "$game"
cp -R "$g/." "$game/"
installer="$work/Unity-6000.0.61f1-Android.exe"
if [ -n "${SILKSONG_UNITY_INSTALLER:-}" ]; then cp -- "$SILKSONG_UNITY_INSTALLER" "$installer"; else
curl -fL --retry 2 'https://download.unity3d.com/download_unity/74a0adb02c31/TargetSupportInstaller/UnitySetup-Android-Support-for-Editor-6000.0.61f1.exe' -o "$installer"; fi
echo "0e8304cea9b7d7c1825f62aca52e40544b145122877ad970c6bc97bb4e29da1a  $installer" | sha256sum -c -
export PMU_TPK="$work/lzma.tpk" PMHLSLCC="$f/pmhlslcc" PMSPIRVCROSS="$f/pmspirvcross"
if [ -n "${SILKSONG_TYPETREE:-}" ]; then cp -- "$SILKSONG_TYPETREE" "$PMU_TPK"; fi
python3 "$f/fetch-typetree.py" "$PMU_TPK"
"$f/pmu" player fetch 6000.0.61f1 "$work/player" --backend il2cpp --abi arm64-v8a --managed --installer "$installer"
"$f/pmu" player fetch 6000.0.61f1 "$work/player-mono" --backend mono --abi armeabi-v7a --managed --installer "$installer"
sdk=$(dotnet --list-sdks | awk '$1 ~ /^10\./{v=$1;d=$2}END{print v,d}')
sdkv=${sdk%% *}; sdkd=${sdk#*[};sdkd=${sdkd%]}
[ -s "$sdkd/$sdkv/Roslyn/bincore/csc.dll" ] || { echo 'Install Linux .NET 10 SDK first.'; exit 2; }
csc="$sdkd/$sdkv/Roslyn/bincore/csc.dll"
engine="$work/player-mono/Variations/mono/Managed"
cp -r "$f/src" "$work/src"
python3 - "$f" "$work" "$game" "$engine" "$csc" <<'PY'
import importlib.util,json,sys
from pathlib import Path
f,w,g,e,c=map(Path,sys.argv[1:])
sp=importlib.util.spec_from_file_location("prepare",f/"prepare.py")
m=importlib.util.module_from_spec(sp);sp.loader.exec_module(m)
m.compile_sources(["dotnet",str(c)],w/"src",g/"Managed",e,w/"SilksongDualScreen.dll")
for n,x in m.registration(g).items():
 (g/n).write_text(json.dumps(x,ensure_ascii=False,separators=(",",":")))
PY
ref=$(find "$(dirname "$sdkd")/packs/Microsoft.NETCore.App.Ref" -path '*/10.*/ref/net10.0/System.Runtime.dll' | sort -V | tail -1)
[ -s "$ref" ] || { echo '.NET 10 reference assemblies not found'; exit 2; }
ref=$(dirname "$ref")
mkdir -p "$work/gamefix"
cp "$f/sdk/Mono.Cecil.dll" "$work/gamefix/"
args=()
for n in System.Runtime System.Linq System.Console System.Collections netstandard; do args+=("-r:$ref/$n.dll"); done
dotnet "$csc" /nologo /target:exe /nostdlib+ "/out:$work/gamefix/GameFix.dll" "${args[@]}" "-r:$work/gamefix/Mono.Cecil.dll" "$f/GameFix.cs"
printf '%s\n' '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' > "$work/gamefix/GameFix.runtimeconfig.json"
dotnet "$work/gamefix/GameFix.dll" "$game/Managed/Assembly-CSharp.dll" "$work/gamefix/Assembly-CSharp.patched.dll" "$game/Managed" "$engine"
current="$work/gamefix/Assembly-CSharp.patched.dll"
for patch in StockFontSize PerfOptions PressurePatch; do
 patched="$work/gamefix/$patch.patched.dll"
 dotnet "$csc" /nologo /target:exe /nostdlib+ "/out:$work/gamefix/$patch.dll" "${args[@]}" "-r:$work/gamefix/Mono.Cecil.dll" "$f/patchers/$patch.cs"
 cp "$work/gamefix/GameFix.runtimeconfig.json" "$work/gamefix/$patch.runtimeconfig.json"
 dotnet "$work/gamefix/$patch.dll" "$current" "$patched" "$game/Managed"
 current="$patched"
done
cp "$current" "$game/Managed/Assembly-CSharp.dll"
mkdir -p "$work/input-system"
dotnet "$f/sdk/asmpatch.dll" --only=inputsystem-android "$game/Managed" "$work/input-system"
test -s "$work/input-system/Unity.InputSystem.dll"
cp "$work/input-system/Unity.InputSystem.dll" "$game/Managed/Unity.InputSystem.dll"
"$f/pmu" convert "$game" --config "$f/convert.json"
printf -v asm 'dotnet %q --only=' "$f/sdk/asmpatch.dll"
"$f/pmu" android-data --src "$game" --pkg "$work/player" --mono64 --out "$work/android" \
 --name Silksong --package org.bananaos.silksong --swappy off --verify-bundles 2 --pack all --streaming-assets loose \
 --asmpatch "$asm" --managed-file "$work/SilksongDualScreen.dll"
root="$work/result"; port="$root/silksong-steam"; dest="$port/.arm64-prepared-v1"
mkdir -p "$dest/lib"
cp -a "$p/device/silksong-steam/bin" "$port/"
cp -a "$p/device/Silksong Steam.sh" "$root/"
cp -a "$work/android/zip/." "$dest/"
for n in libmain.so libunity.so; do cp "$work/player/Variations/il2cpp/Release/Libs/arm64-v8a/$n" "$dest/lib/"; done
for n in libil2cpp.so libmonobdwgc-2.0.so libMonoPosixHelper.so libmono-native.so; do cp "$p/device/mono64/$n" "$dest/lib/"; done
printf 'unity=6000.0.61f1\nsource_unity=6000.0.61f1\nstreaming=loose\n' > "$dest/.silksong-ready"
chmod +x "$port/bin/"*
bash "$root/Silksong Steam.sh" --check
python3 "$f/verify-result.py" "$dest"
cp -a "$p/licenses" "$port/"
mv -T "$root" "$out"
echo "Copy Silksong Steam.sh and silksong-steam from $out to roms/ports/."
