# SPDX-License-Identifier: MIT
import importlib.util
import tempfile
import unittest
from pathlib import Path

path = Path(__file__).resolve().parents[1] / "port/Hollow Knight/setup/owned_steam.py"
spec = importlib.util.spec_from_file_location("owned_steam", path)
steam = importlib.util.module_from_spec(spec)
spec.loader.exec_module(steam)

class SteamInputTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.src = Path(self.tmp.name) / "hollow_knight_Data"
        self.dst = Path(self.tmp.name) / "stage"
        self.src.mkdir()
        for name in steam.REQUIRED:
            file = self.src / name
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(b"synthetic")
        self.metadata = self.src / "globalgamemanagers"
        self.metadata.write_bytes(b"header\0" + b"6000.0.61f1\0" + b"1.5.12620\0")
        for i in range(1000):
            (self.src / f"asset{i}").touch()

    def test_stage_only_local_copy(self):
        _, _, key = steam.inventory(self.src)
        steam.stage(self.src, self.dst, key)
        self.assertEqual(self.metadata.read_bytes(), (self.dst / self.metadata.name).read_bytes())
        (self.dst / self.metadata.name).write_text("local edit")
        self.assertNotEqual(self.metadata.read_bytes(), b"local edit")

    def test_wrong_version_or_incomplete(self):
        self.metadata.write_bytes(b"6000.0.61f1\0" + b"1.5.126200\0")
        with self.assertRaisesRegex(ValueError, "12620"):
            steam.inventory(self.src)
        (self.src / "Managed/Assembly-CSharp.dll").unlink()
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            steam.inventory(self.src)

    def test_symlink_conflict_and_changed_fingerprint(self):
        _, _, key = steam.inventory(self.src)
        extra = self.src / "extra"
        extra.symlink_to(self.metadata)
        with self.assertRaisesRegex(ValueError, "symlink"):
            steam.inventory(self.src)
        extra.unlink()
        extra.write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "changed"):
            steam.stage(self.src, self.dst, key)
        self.assertFalse(self.dst.exists())
        (self.src / "EXTRA").touch()
        with self.assertRaisesRegex(ValueError, "Conflicting"):
            steam.inventory(self.src)

if __name__ == "__main__":
    unittest.main()
