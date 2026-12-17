import json
import tempfile
from pathlib import Path
import sys
import unittest
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "managed"))
from prepare import ASSEMBLY, ENTRY, registration
from adapt import boot, presentation, hud

class Registration(unittest.TestCase):
    def test_append_and_idempotence(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d)
            src = {"ScriptingAssemblies.json": {"names": ["Assembly-CSharp.dll"], "types": [16]},
                   "RuntimeInitializeOnLoads.json": {"root": [{"assemblyName":"Game", "className":"First"}]}}
            for k,v in src.items(): (p/k).write_text(json.dumps(v))
            result = registration(p)
            for k,v in src.items(): self.assertEqual(v,json.loads((p/k).read_text()))
            self.assertEqual(result["ScriptingAssemblies.json"]["names"],["Assembly-CSharp.dll", ASSEMBLY])
            self.assertEqual(result["RuntimeInitializeOnLoads.json"]["root"],[src["RuntimeInitializeOnLoads.json"]["root"][0],ENTRY])
            for k,v in result.items(): (p/k).write_text(json.dumps(v))
            self.assertEqual(registration(p),result)

    def test_conflicts(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d)
            (p/"ScriptingAssemblies.json").write_text(json.dumps({"names": [ASSEMBLY], "types": [2]}))
            (p/"RuntimeInitializeOnLoads.json").write_text(json.dumps({"root":[]}))
            with self.assertRaisesRegex(ValueError,"classification"): registration(p)
            (p/"ScriptingAssemblies.json").write_text(json.dumps({"names": [ASSEMBLY], "types": [16]}))
            (p/"RuntimeInitializeOnLoads.json").write_text(json.dumps({"root":[dict(ENTRY,loadTypes=1)]}))
            with self.assertRaisesRegex(ValueError,"startup"): registration(p)

if __name__ == "__main__":
    unittest.main()
