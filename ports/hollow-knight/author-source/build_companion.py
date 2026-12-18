# SPDX-License-Identifier: MIT
"""Optional author-source rebuild; uses original retail references locally, never redistributes them."""
import argparse,hashlib,subprocess
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument("owned_managed",type=Path)
p.add_argument("new_output",type=Path)
p.add_argument("--csc",type=Path)
o=p.parse_args()
source=Path(__file__).resolve().parent
sdk=o.csc
if sdk is None:
 rows=subprocess.check_output(["dotnet","--list-sdks"],text=True).splitlines()
 vers,base=rows[-1].split(None,1);sdk=Path(base.strip("[]"))/vers/"Roslyn/bincore/csc.dll"
assert sdk.is_file()
refs=list(o.owned_managed.resolve(strict=True).glob("*.dll"))
assert any(x.name=="Assembly-CSharp.dll" for x in refs) and any(x.name=="mscorlib.dll" for x in refs)
assert o.owned_managed.name=="Managed"
work=o.new_output.resolve();work.mkdir(parents=True,exist_ok=False)
def compile(name,files):
 rsp=work/(name+".rsp")
 cmd=["/nologo","/nostdlib+","/target:library","/optimize+","/deterministic+","/unsafe+","/langversion:latest","/define:SILK_LINUX",'/out:"'+str(work/name)+'"']
 cmd.extend('/reference:"'+str(x)+'"' for x in sorted(refs) if not x.name.startswith("HollowKnightLiveLower"))
 cmd.extend('"'+str(x)+'"' for x in files)
 rsp.write_text("\n".join(cmd)+"\n",encoding="utf-8")
 subprocess.run(["dotnet",str(sdk),"@"+str(rsp)],check=True)
 rsp.unlink()
compile("HollowKnightLiveLowerAddon.dll",[source/f for f in ("HkLiveLowerTabs.cs","HkLowerData.cs","HkLowerLayout.cs","HkLowerTouch.cs","HkLowerWords.cs")])
h=hashlib.sha256((work/"HollowKnightLiveLowerAddon.dll").read_bytes()).hexdigest()
pin=work/"HkLiveTabPin.cs";pin.write_text(f'internal static class HkLiveTabPin {{ internal const string SHA256="{h}"; }}\n',encoding="utf-8")
compile("HollowKnightLowerMap.dll",[source/f for f in ("HollowKnightLowerMap.cs","HollowKnightBananaVolume.cs","HkLiveTabBridge.cs")]+[pin])
print("Authored files only:", work/"HollowKnightLiveLowerAddon.dll",work/"HollowKnightLowerMap.dll")
