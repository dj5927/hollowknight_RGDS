# Silksong ARM64 runtime and local preparation

The runtime is a native AArch64 glibc PortMaster Unity host with a separate
licensed Unity Android engine player and a compatible Unity Mono runtime.
It does not execute a desktop x86-64 binary or the Android companion APK.
The Android project's C# companion is prepared on the PC against the
owner's own copy and bootstrapped by the Unity assembly registry.

## Architecture and paths

- Device: ARM64 glibc >= 2.38, SDL2, zlib and libdrm. Panel support is
  compiled into the host. No network, service or root permission is needed
  to start the binary, although the firmware must give the launcher its
  ordinary display/input access.
- PC preparation: Linux/WSL Bash, Python 3, Roslyn, .NET 8 or newer,
  and the pinned PC build of pmu with the stripped format-8 and x86-64 VP8 patches (`libvpx-dev` on Ubuntu) plus the UnityPy 1.25.4 class database (`PMU_TPK`). Device-side conversion is not included.
- Game: personally owned GOG Linux build 1.0.29315 with Unity 6000.0.50f1-uum-100966-branch1.
  Accept an intact, unpacked Hollow Knight Silksong_Data or GOG .sh.
  The installer is parsed as an embedded ZIP without running it; only
  the Unity data directory is copied and modified in a local staging tree.
  Files from a different Unity version are rejected.
- Unity: the official 6000.0.52f1 Android Support installer, paired with the specified legacy source build.
  Files can be extracted using the pinned `pmu player fetch` with a local
  `--installer` path; don't distribute the installer or extracted files.
  SDK fallback is a local exact IL2CPP arm64 APK donor plus Mono armv7 donor
  created with the same Unity version. Out-of-tree paths are accepted; no
  download is attempted by the preparation adapter.
- Native runtime build: pinned portmaster-unity commit
  `a2db69fb38917a998b29d8c4ec7058f102514bd1`.
  Its dpkg/SDL APIs and stock exports plus bridge are compiled with the
  toolchain in `tools/portmaster-unity/build-cross.sh`. Apply the companion
  patch and copy `silk_panel.{c,h}` to the host source before running it.
  MIT Unity Mono source package identifies its pinned dependencies in SOURCE.txt.
- Persistent user data: `userdata/unity` (or the launcher’s explicit
  SILKSONG_STATE_DIR/unity) remains outside the replaceable prepared player.

## Preparing on a PC

Use `bash tools/pc/prepare-gog.sh /path/to/owned-installer.sh` from the full source checkout, or supply the following paths manually.
Export these absolute paths:
```
SILKSONG_PMU=/path/to/native-pc/pmu
SILKSONG_UNITY_PLAYER=/path/to/extracted/il2cpp-android-player
SILKSONG_UNITY_MONO_PLAYER=/path/to/extracted/mono-android-player
SILKSONG_ANDROID_SOURCE=/path/to/pinned/SilksongAndroid
SILKSONG_GOG_INSTALLER=/path/to/the-owned-linux-installer.sh
## Optional: override the bundled assembly patcher
# SILKSONG_ASMPATCH_DLL=/path/to/compiled/asmpatch.dll
```
On WSL only, the helper defaults to Windows Roslyn at SDK 10.0.400;
use `SILKSONG_CSC` (shell-quoted command) and `SILKSONG_DOTNET`
(executable path) to select your local tools. Set `SILKSONG_MONO_RUNTIME`
if the ARM64 bridge and Mono libraries are not in setup/mono64/6000.0:
`libil2cpp.so`, `libmonobdwgc-2.0.so`, `libMonoPosixHelper.so`,
`libmono-native.so`. The installed ARM64 host is bin/ua_host64. Run
`bin/silksong-runtime --check` to validate inputs, then
`bin/silksong-runtime --prepare` with enough free scratch storage.
Replace or move only the port's private `.arm64-prepared-v1` directory
to intentionally rebuild later. Keep `userdata` when updating the port.
The prepared tree (including owned data and licensed engine binary) is
personal only and should not be repackaged for distribution.

## Gates
Host startup, compiled symbols, fake JNI/Mono bridge tests and safe fixture
archive extraction do not prove that real game scenes boot or that lower
panel touch works on a physical unit. Validate legal games on the intended
hardware before calling it release-ready. Android/Unity runtime, controller,
audio, saves and the actual map can only be verified with an intact game.
