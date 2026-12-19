# SPDX-License-Identifier: MIT
"""Dry-run the actual Bash launch/setup code; mock only game conversion and platform."""
from io import BytesIO
import hashlib
import importlib.util
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import tempfile
import unittest

port_source = Path(__file__).resolve().parents[1] / "port"
source = port_source / "Hollow Knight"
setup_text = (source / "setup/patchscript").read_text()
loader = importlib.util.spec_from_file_location("owned_steam", source / "setup/owned_steam.py")
steam = importlib.util.module_from_spec(loader)
loader.loader.exec_module(steam)


def executable(path, text):
    path.parent.mkdir(exist_ok=True, parents=True)
    path.write_text(text)
    path.chmod(0o755)


class FirstRunTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(prefix="Hollow Knight first run ")
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)
        self.port = self.base / "Hollow Knight"
        self.stage = self.port / ".hk-first-run"
        self.setup = self.port / "setup"
        self.setup.mkdir(parents=True)
        self.command = self.base / "Hollow Knight.sh"
        shutil.copy2(port_source / self.command.name, self.command)
        shutil.copy2(source / "setup/owned_steam.py", self.setup / "owned_steam.py")
        for file in ("bin/hk-runtime", "port.env", "flipbooks.txt"):
            dest = self.port / file
            dest.parent.mkdir(exist_ok=True, parents=True)
            shutil.copy2(source / file, dest)
            if file == "bin/hk-runtime":
                dest.chmod(0o755)  # Published ZIP supplies executable modes.
        executable(self.port / "bin/ua_host64", '#!/bin/bash\nset -e\ntest -f "$1/.hk-ready"\nprintf "launch\n" >>"$TRACE"\n')
        self.trace = self.base / "fixture-trace"
        mockbin = self.base / "mock-tools"
        mockbin.mkdir()
        executable(mockbin / "uname", '#!/bin/bash\nif [ "$1" = "-m" ]; then echo aarch64; else exec /bin/uname "$@"; fi\n')
        executable(mockbin / "df", "#!/bin/bash\nprintf 'Filesystem 1048576-blocks Used Available Capacity Mounted on\\nfixture 25000 6000 19000 24%%%% /fixture\\n'\n")
        executable(mockbin / "curl", '#!/bin/bash\nprintf "network\n" >>"$TRACE"\nexit 99\n')
        busybox = os.environ.get("HK_TEST_BUSYBOX")
        if busybox:
            executable(mockbin / "sha256sum", '#!/bin/bash\nexec "$HK_TEST_BUSYBOX" sha256sum "$@"\n')
        self.env = {
            "PATH": f"{mockbin}:{os.environ['PATH']}", "HOME": str(self.base),
            "LC_ALL": "C", "TRACE": str(self.trace), "SILKSONG_LOCAL_LOGS": "0",
        }
        if busybox:
            self.env["HK_TEST_BUSYBOX"] = busybox
        for folder in ("userdata/hk-live-tabs-v4", "gamedata/hollow_knight_Data", "setup/mono64", "setup/downloads"):
            (self.port / folder).mkdir(parents=True)
        self.original = self.port / "gamedata/hollow_knight_Data"
        for name in steam.REQUIRED:
            file = self.original / name
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(b"synthetic")
        (self.original / "globalgamemanagers").write_bytes(b"header\0" + b"6000.0.61f1\0" + b"1.5.12620\0")
        for i in range(1000):
            (self.original / f"asset{i}").touch()
        self.gamedata_marker = self.original / "globalgamemanagers"
        self.save = self.port / "userdata/user1.dat"
        self.save.write_bytes(b"keep existing save")
        for name in ("libil2cpp.so", "libmonobdwgc-2.0.so", "libMonoPosixHelper.so", "libmono-native.so"):
            (self.setup / "mono64" / name).write_bytes(b"synthetic Mono library")
        stub = b'#!/bin/bash\ntest "$1" = --list-runtimes\necho "Microsoft.NETCore.App 8.0.34"\n'
        self.runtime = self.setup / "downloads/dotnet-runtime-8.0.34-linux-arm64.tar.gz"
        with tarfile.open(self.runtime, "w:gz") as archive:
            entry = tarfile.TarInfo("dotnet")
            entry.mode, entry.size = 0o755, len(stub)
            archive.addfile(entry, BytesIO(stub))
        self.unity = self.setup / "downloads/UnitySetup-Android-Support-for-Editor-6000.0.61f1.exe"
        self.unity.write_bytes(b"synthetic original tool cache fixture")
        self.install = re.sub(
            r"[a-f0-9]{128}(?= sha512sum\n)",
            hashlib.sha512(self.runtime.read_bytes()).hexdigest(), setup_text, count=1
        )
        self.install = re.sub(
            r"[a-f0-9]{64}(?= sha256sum\n)",
            hashlib.sha256(self.unity.read_bytes()).hexdigest(), self.install, count=1
        )
        executable(self.setup / "patchscript", self.install)
        executable(self.setup / "pmu-device", r"""#!/bin/bash
set -eu
case $1 in
player)
 printf 'player\n' >>"$TRACE"
 d="$4/Variations/il2cpp/Release/Libs/arm64-v8a"
 mkdir -p -- "$d"
 printf 'main fixture' >"$d/libmain.so"
 printf 'unity fixture' >"$d/libunity.so"
 ;;
version) echo '6000.0.61f1 (supported)' ;;
convert)
 printf 'convert\n' >>"$TRACE"
 test "${FAIL_STAGE:-}" != convert
 printf 'GLES staging output' > "$2/converted"
 ;;
android-data)
 printf 'pack\n' >>"$TRACE"
 shift
 while [ "$1" != --out ]; do shift; done
 d="$2/zip"
 mkdir -p -- "$d"
 printf 'synthetic APK for path testing' > "$d/HollowKnight.apk"
 printf '{}' > "$d/android_package.json"
 test "${FAIL_STAGE:-}" != pack
 ;;
*) exit 90 ;;
esac
""")
        registration = self.setup / "managed_registration.py"
        registration.write_text("import os, sys\nwith open(os.environ['TRACE'], 'a') as out: out.write(sys.argv[1] + '\\n')\n")
        self.payload = self.setup / "payload.sha256"
        self.payload.write_text("".join(
            f"{hashlib.sha256((self.port / name).read_bytes()).hexdigest()}  {name}\n"
            for name in ["bin/ua_host64", "setup/pmu-device", "setup/owned_steam.py", "setup/managed_registration.py"]
        ))
        self.manifest("lf")
        self.prepared = self.port / ".arm64-prepared-v1"

    def manifest(self, fmt):
        entries = [(b"main fixture", "libmain.so"), (b"unity fixture", "libunity.so")]
        if fmt == "bad":
            entries[0] = (b"wrong digest target", entries[0][1])
        br = "\r\n" if fmt == "crlf" else "\n"
        (self.setup / "engine-player.sha256").write_bytes("".join(
            hashlib.sha256(data).hexdigest() + "  " + name + br for data, name in entries
        ).encode())

    def run_port(self, *args, **values):
        return subprocess.run(["/bin/bash", str(self.command), *args], env=self.env | values,
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              text=True, cwd=self.base.parent, timeout=35)

    def events(self):
        return self.trace.read_text().splitlines() if self.trace.exists() else []

    def test_crlf_first_run_and_ready_second_launch(self):
        self.manifest("crlf")
        self.payload.write_bytes(self.payload.read_bytes().replace(b"\n", b"\r\n"))
        p = self.run_port()
        self.assertEqual(p.returncode, 0, p.stdout)
        self.assertEqual(self.events(), ["player", "convert", "register", "pack", "verify", "launch"])
        p = self.run_port()
        self.assertEqual(p.returncode, 0, p.stdout)
        self.assertEqual(self.events()[-2:], ["launch", "launch"])
        self.assertFalse(self.stage.exists())
        self.assertEqual(self.save.read_bytes(), b"keep existing save")
        self.assertNotIn("network", self.events())

    @unittest.skipUnless(os.environ.get("HK_TEST_BUSYBOX"), "set HK_TEST_BUSYBOX to reproduce the applet-specific CRLF failure")
    def test_original_crlf_failure_then_replace_only_checksum_list(self):
        self.manifest("crlf")
        startup = self.install
        # Restore only the original upstream check lines in the fixture, preserving
        # the independent fixture package digests.
        for home in ('"$player/Variations/il2cpp/Release/Libs/arm64-v8a"', '"$t/lib"'):
            use = f'verify_manifest {home} "$S/engine-player.sha256"'
            assert startup.count(use) == 1, use
            startup = startup.replace(use, f'(cd {home}; sha256sum -c "$S/engine-player.sha256")', 1)
        executable(self.setup / "patchscript", startup)
        p = self.run_port()
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertEqual(self.events(), ["player"])
        self.assertTrue((self.stage / ".runtime-ready").exists())
        key = (self.stage / ".key").read_bytes()
        self.assertTrue((self.stage / "downloads" / self.runtime.name).exists())
        self.assertTrue((self.stage / "downloads" / self.unity.name).exists())
        self.manifest("lf")
        p = self.run_port(FAIL_STAGE="pack")
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertEqual((self.stage / ".key").read_bytes(), key)
        self.assertTrue((self.stage / ".player-ready").exists())
        self.assertTrue((self.stage / ".convert-ready").exists())
        self.assertNotIn("network", self.events())

    def test_pack_retry_reuses_stage_and_rejects_changed_original(self):
        p = self.run_port(FAIL_STAGE="pack")
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertTrue((self.stage / ".convert-ready").is_file())
        self.assertTrue((self.stage / "Hollow Knight_Data/converted").is_file())
        self.assertFalse(self.prepared.exists())
        self.gamedata_marker.with_suffix(".new").write_bytes(b"changed source")
        p = self.run_port()
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertIn("Source/build has changed", p.stdout)
        self.gamedata_marker.with_suffix(".new").unlink()
        p = self.run_port()
        self.assertEqual(p.returncode, 0, p.stdout)
        self.assertEqual(self.events().count("convert"), 1)
        self.assertEqual(self.events().count("player"), 1)
        self.assertEqual(self.events().count("pack"), 2)

    def test_bad_real_sha_never_marks_player_ready(self):
        self.manifest("bad")
        p = self.run_port()
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertFalse((self.stage / ".player-ready").exists())
        self.assertNotIn("convert", self.events())
        self.assertNotIn("launch", self.events())

    def test_missing_installed_libraries_rejected(self):
        p = self.run_port()
        self.assertEqual(p.returncode, 0, p.stdout)
        (self.prepared / "lib/libmain.so").unlink()
        p = self.run_port()
        self.assertNotEqual(p.returncode, 0, p.stdout)
        self.assertIn("An incomplete prebuilt folder is present", p.stdout)
        self.assertEqual(self.events().count("launch"), 1)


if __name__ == "__main__":
    unittest.main()
