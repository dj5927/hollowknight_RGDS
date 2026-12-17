#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Works on x86_64 Linux/WSL2; writes only to .pc-cache and a personal port copy.
set -euo pipefail
umask 077
usage() { echo "usage: bash tools/pc/prepare-gog.sh /path/to/owned-gog-linux-installer.sh"; }
if [ "${1:-}" = --help ]; then usage; exit 0; fi
[ "$#" -eq 1 ] || { usage >&2; exit 2; }
[ "$(uname -m)" = x86_64 ] || { echo "Use x86_64 Linux or x86_64 WSL2." >&2; exit 2; }
src=$(realpath -e -- "$1")
repo=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd -P)
port="$repo/port"
cache="$repo/.pc-cache"
mkdir -p "$cache"
for program in git python3 curl cargo sha256sum flock pkg-config; do
 command -v "$program" >/dev/null || { echo "Missing PC tool: $program" >&2; exit 2; }
done
python3 "$port/silksong/setup/import-gog-linux.py" "$src" --size >/dev/null
exec 9>"$cache/prepare.lock"
flock -n 9 || { echo "Another preparation is running." >&2; exit 2; }

installer="$cache/UnitySetup-Android-Support-for-Editor-6000.0.52f1.exe"
unity_sha=033ff7a8ce9183dd31a1654e561402ffedddd03bbcca8020f5fcfb5ffd2e6f22
valid_unity() { printf '%s  %s\n' "$unity_sha" "$1" | sha256sum --status -c; }
if ! valid_unity "$installer"; then
 url=https://download.unity3d.com/download_unity/9e4086222921/TargetSupportInstaller/UnitySetup-Android-Support-for-Editor-6000.0.52f1.exe
 curl -fL --retry 2 --output "$installer.partial" "$url"
 valid_unity "$installer.partial" || { echo "Unity installer checksum mismatch." >&2; exit 2; }
 mv -T -- "$installer.partial" "$installer"
fi

checkout() {
 local url="$1" ref="$2" dest="$3"
 if [ ! -d "$dest/.git" ]; then
   mkdir "$dest"
   git -C "$dest" init -q
   git -C "$dest" remote add origin "$url"
   git -C "$dest" fetch -q --depth=1 origin "$ref"
   git -C "$dest" checkout -q --detach FETCH_HEAD
 fi
 [ "$(git -C "$dest" rev-parse HEAD)" = "$ref" ] || { echo "Unexpected commit in $dest" >&2; exit 2; }
 [ "$(git -C "$dest" remote get-url origin)" = "$url" ] || { echo "Unexpected origin in $dest" >&2; exit 2; }
}
checkout https://github.com/wild1walker/portmaster-unity.git a2db69fb38917a998b29d8c4ec7058f102514bd1 "$cache/portmaster-unity"
checkout https://github.com/jakobkhansen/SilksongAndroid.git b15d4a32948c301de4f802bd1cd5c5ebe583b771 "$cache/SilksongAndroid"
export PMU_TPK="$cache/lzma.tpk"
python3 "$repo/tools/pc/fetch-typetree.py" "$PMU_TPK"
u="$cache/portmaster-unity"
for name in portmaster-unity-stripped-v8.patch portmaster-unity-x64-vp8.patch; do
 patch="$repo/patches/$name"
 if git -C "$u" apply --check "$patch" 2>/dev/null; then
   git -C "$u" apply "$patch"
 else
   git -C "$u" apply --check -R "$patch" || { echo "Unexpected converter changes." >&2; exit 2; }
 fi
done
export PMU_VPX_INCLUDE="${PMU_VPX_INCLUDE:-$(pkg-config --variable=includedir vpx 2>/dev/null || true)}"
export PMU_VPX_LIBDIR="${PMU_VPX_LIBDIR:-$(pkg-config --variable=libdir vpx 2>/dev/null || true)}"
[ -n "$PMU_VPX_INCLUDE" ] && [ -n "$PMU_VPX_LIBDIR" ] &&
 [ -s "$PMU_VPX_INCLUDE/vpx/vpx_encoder.h" ] && [ -s "$PMU_VPX_LIBDIR/libvpx.a" ] ||
 { echo "Install the PC libvpx development package (Ubuntu: libvpx-dev) or point PMU_VPX_INCLUDE and PMU_VPX_LIBDIR at it." >&2; exit 2; }
cargo build --manifest-path "$u/setup-rs/Cargo.toml" --release --locked -p pmu
pmu="$u/setup-rs/target/release/pmu"
if [ ! -s "$cache/player/Variations/il2cpp/Release/Libs/arm64-v8a/libunity.so" ]; then
 "$pmu" player fetch 6000.0.52f1 "$cache/player" --backend il2cpp --abi arm64-v8a --managed --installer "$installer"
fi
if [ ! -s "$cache/player-mono/Variations/mono/Managed/UnityEngine.CoreModule.dll" ]; then
 "$pmu" player fetch 6000.0.52f1 "$cache/player-mono" --backend mono --abi armeabi-v7a --managed --installer "$installer"
fi

if [ -z "${SILKSONG_CSC:-}" ]; then
 dotnet=$(command -v dotnet || true)
 win_dotnet='/mnt/c/Program Files/dotnet/dotnet.exe'
 if [ -z "$dotnet" ] && [ -x "$win_dotnet" ]; then dotnet=$win_dotnet; fi
 [ -n "$dotnet" ] || { echo "Install .NET 8+ SDK on Linux or Windows first." >&2; exit 2; }
 sdk=$("$dotnet" --list-sdks | tr -d '\r' | tail -1)
 sdk_version=${sdk%% *}
 sdk_path=${sdk#*[}; sdk_path=${sdk_path%]}
 [ -n "$sdk_version" ] && [ -n "$sdk_path" ] || { echo "The .NET SDK (not just runtime) is required." >&2; exit 2; }
 if [[ "$dotnet" = *.exe ]]; then
   csc="${sdk_path}\\${sdk_version}\\Roslyn\\bincore\\csc.dll"
 else
   csc="$sdk_path/$sdk_version/Roslyn/bincore/csc.dll"
 fi
 printf -v SILKSONG_CSC '%q %q' "$dotnet" "$csc"
 export SILKSONG_CSC SILKSONG_DOTNET="$dotnet"
fi

export SILKSONG_PMU="$pmu" SILKSONG_GOG_INSTALLER="$src"
export SILKSONG_UNITY_PLAYER="$cache/player" SILKSONG_UNITY_MONO_PLAYER="$cache/player-mono"
export SILKSONG_ANDROID_SOURCE="$cache/SilksongAndroid"
exec bash "$port/Silksong.sh" --prepare
