# SPDX-License-Identifier: MIT
"""Register our authored lower-screen MonoBehaviour in the locally-owned data only."""
import hashlib,json,sys,zipfile
from pathlib import Path
NAME="HollowKnightLowerMap"
DLL=NAME+".dll"
RULE={"assemblyName":NAME,"nameSpace":"","className":NAME,"methodName":"Bootstrap","loadTypes":0,"isUnityClass":False}
def register(root):
 p=root/"ScriptingAssemblies.json";d=json.loads(p.read_text(encoding="utf-8-sig"))
 if len(d["names"])!=len(d["types"]):raise ValueError("Malformed ScriptingAssemblies")
 if DLL not in d["names"]:d["names"].append(DLL);d["types"].append(16)
 if d["names"].count(DLL)!=1 or d["types"][d["names"].index(DLL)]!=16:raise ValueError("Ambiguous authored sidecar")
 p.write_text(json.dumps(d,separators=(",",":")),encoding="utf-8")
 p=root/"RuntimeInitializeOnLoads.json";d=json.loads(p.read_text(encoding="utf-8-sig"))
 if RULE not in d["root"]:d["root"].append(RULE)
 p.write_text(json.dumps(d,separators=(",",":")),encoding="utf-8")
def verify(root,authored):
 d=json.loads((root/"android_package.json").read_text(encoding="utf-8"))
 assert (d["unity_version"],d["abi"],d["scripting"],d["apk"])==("6000.0.61f1","arm64-v8a","mono","HollowKnight.apk")
 p=root/"HollowKnight.apk"
 assert p.stat().st_size>2**20
 seen=set()
 for f in [p,*sorted(root.glob("*.obb"))]:
  with zipfile.ZipFile(f) as z:
   assert z.testzip() is None, "Output ZIP CRC"
   names={n for n in z.namelist()}
   for n in ("assets/bin/Data/Managed/"+DLL,"assets/bin/Data/RuntimeInitializeOnLoads.json","assets/bin/Data/boot.config"):
    if n not in names:continue
    seen.add(n)
    if n.endswith(DLL): assert z.read(n)==authored.read_bytes()
    if n.endswith("RuntimeInitializeOnLoads.json"): assert RULE in json.loads(z.read(n))["root"]
 assert len(seen)==3, seen
 print("Local game APK, launch metadata and authored companion verified")
if __name__=="__main__":
 root=Path(sys.argv[2])
 if sys.argv[1]=="register":register(root)
 elif sys.argv[1]=="verify":verify(root,Path(sys.argv[3]))
 else:sys.exit(2)
