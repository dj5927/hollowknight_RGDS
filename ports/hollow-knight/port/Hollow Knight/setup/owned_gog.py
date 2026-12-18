# SPDX-License-Identifier: MIT
"""Read just the original GOG Linux Unity data; this never executes the installer."""
import hashlib, os, shutil, stat, sys, zipfile
from pathlib import Path, PurePosixPath
WANTED = "79db3f5e33924f9e2348bc15762df36d9376c0154e0369a468b8957c2ddc4dcd"
BASE = "data/noarch/game/Hollow Knight_Data/"
def entries(arc):
    files={}; folded=set(); total=0
    for i in arc.infolist():
        if i.is_dir() or not i.filename.startswith(BASE): continue
        rest=i.filename[len(BASE):]; chunks=rest.split("/")
        if any(not a or a in (".","..") or any(c in a for c in "\\:\x00") for a in chunks): raise ValueError("Unsafe data member")
        if stat.S_IFMT(i.external_attr>>16) not in (0,stat.S_IFREG): raise ValueError("Nonregular data member")
        name=PurePosixPath(*chunks).as_posix()
        if name.casefold() in folded: raise ValueError("Duplicate data member")
        folded.add(name.casefold());files[name]=i;total+=i.file_size
    req={"globalgamemanagers","Managed/Assembly-CSharp.dll","ScriptingAssemblies.json","RuntimeInitializeOnLoads.json"}
    if not req.issubset(files) or len(files)<1000 or total>6*2**30: raise ValueError("Expected complete Hollow Knight Linux data")
    return files,total
def probe(src):
    if src.is_symlink() or not src.is_file(): raise ValueError("Use the original regular GOG installer file")
    with zipfile.ZipFile(src) as arc:
        files,total=entries(arc);g=arc.read(files["globalgamemanagers"])
        if b"6000.0.61f1" not in g[:512] or b"1.5.12620" not in g: raise ValueError("Only GOG Linux 1.5.12620 / Unity 6000.0.61f1 is supported")
    return (total+2**20-1)//(2**20)
def extract(src,dest):
    probe(src)
    sha=hashlib.sha256()
    with src.open("rb") as f:
        for block in iter(lambda:f.read(1024*1024),b""): sha.update(block)
    if sha.hexdigest()!=WANTED: raise ValueError("Original GOG Linux installer 1.5.12620/89720 checksum did not match")
    dest.mkdir(mode=0o700)
    with zipfile.ZipFile(src) as z:
        files,_=entries(z)
        for n,e in files.items():
            target=dest.joinpath(*n.split("/"));target.parent.mkdir(mode=0o700,parents=True,exist_ok=True)
            with z.open(e) as a,target.open("xb") as b:shutil.copyfileobj(a,b,length=1024*1024)
    print("Verified and extracted",len(files),"original game data files")
if __name__=="__main__":
    try:
        a=Path(sys.argv[1])
        if sys.argv[2]=="--size": print(probe(a))
        else:extract(a,Path(sys.argv[2]))
    except (ValueError,OSError,EOFError,zipfile.BadZipFile) as e:
        sys.exit(str(e))
