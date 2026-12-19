#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Run the real setup engine with synthetic inputs and fail each durable boundary."""
import os, shutil, subprocess, tempfile
from pathlib import Path

SOURCE = Path(__file__).resolve().parents[1] / 'port' / 'silksong' / 'bin' / 'silksong-runtime'
def write(path, text='fixture', exe=False):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text)
    if exe:
        path.chmod(0o755)

with tempfile.TemporaryDirectory(prefix='silksong first run resume ') as tmp:
    port=Path(tmp)
    engine=port/'bin/silksong-runtime'
    write(engine,SOURCE.read_text(),True)
    setup=port/'setup'
    work=port/'.silksong-first-run'
    work.mkdir()
    owned=port/'gamedata/Hollow Knight Silksong_Data'
    write(owned/'Managed/Assembly-CSharp.dll')
    write(owned/'globalgamemanagers','fixture 1.1.33404')
    write(owned/'StreamingAssets/aa/catalog.bin')
    write(port/'userdata/save','keep')
    player=work/'player'
    mono=work/'player-mono'
    (player/'Variations/il2cpp/Managed').mkdir(parents=True)
    (mono/'Variations/mono/Managed').mkdir(parents=True)
    write(player/'player.json')
    write(mono/'player.json')
    from hashlib import sha256
    libs=player/'Variations/il2cpp/Release/Libs/arm64-v8a'
    for lib in ('libmain.so','libunity.so'): write(libs/lib)
    write(setup/'unity-6000.0.61f1-arm64.sha256',''.join(
        f'{sha256((libs/lib).read_bytes()).hexdigest()}  {lib}\n' for lib in ('libmain.so','libunity.so')))
    for lib in ('libmonobdwgc-2.0.so','libMonoPosixHelper.so','libmono-native.so','libil2cpp.so'): write(setup/'mono64/6000.0'/lib)
    write(setup/'convert.json','{}')
    write(setup/'asmpatch','#!/bin/sh\nexit 0\n',True)
    write(setup/'prepare-companion', '''#!/bin/sh
set -eu
echo companion >>"$FLOW_LOG"
for f in SilksongDualScreen.dll RuntimeInitializeOnLoads.json ScriptingAssemblies.json; do echo fixture >"$3/$f"; done
''',True)
    write(setup/'pmu','''#!/bin/bash
set -eu
case $1 in
 version) echo "6000.0.61f1 fixture";;
 convert) echo convert >>"$FLOW_LOG";;
 android-data)
  echo pack >>"$FLOW_LOG"
  if [[ ${FAIL_STEP:-} = pack ]]; then echo "injected pack error" >&2; exit 1; fi
  shift
  while [[ $1 != --out ]]; do shift; done
  d="$2/zip"; mkdir -p "$d/Game_Data/StreamingAssets/aa"
  echo synthetic >"$d/Silksong.apk"; echo synthetic >"$d/Game_Data/StreamingAssets/aa/catalog.bin";;
 *) exit 9;;
esac
''',True)
    write(setup/'game-fix','''#!/bin/bash
set -eu
echo patch >>"$FLOW_LOG"
if [[ ${FAIL_STEP:-} = patch ]]; then echo "injected camera output error" >&2; exit 1; fi
echo patched >"$1/Assembly-CSharp.dll"
''',True)
    write(port/'bin/ua_host64','''#!/bin/sh
set -eu
echo run >>"$FLOW_LOG"
test -f "$HOME/save"
test -s "$1/Silksong.apk"
''',True)
    log=port/'calls.log'
    env={**os.environ,'SILKSONG_GAMEDIR':str(port),'SILKSONG_DEVICE_WORK':str(work),
         'FLOW_LOG':str(log),'SILKSONG_UNITY_PLAYER':str(player),'SILKSONG_UNITY_MONO_PLAYER':str(mono)}
    target=port/'.arm64-prepared-v1'
    def cmd(arg, fail=''):
        return subprocess.run(['bash',str(engine),arg],text=True,capture_output=True,env={**env,'FAIL_STEP':fail})
    def check(ok,arg='--prepare',fail=''):
        r=cmd(arg,fail)
        assert (r.returncode==0)==ok,(r.stdout,r.stderr)
        return r
    check(False,fail='patch')
    assert (work/'game/.converted').is_file() and not (work/'game/.patched-clean416-v1').exists()
    assert not target.exists()
    assert log.read_text().splitlines()==['companion','convert','patch']
    check(False,fail='pack')
    assert (work/'game/.patched-clean416-v1').is_file() and not target.exists()
    assert log.read_text().splitlines()==['companion','convert','patch','patch','pack']
    check(True)
    check(True,'--is-ready')
    check(True,'--prepare')
    check(True,'--run')
    check(True,'--run')
    assert log.read_text().splitlines()==['companion','convert','patch','patch','pack','pack','run','run']
    assert (owned/'Managed/Assembly-CSharp.dll').read_text()=='fixture'
    assert (port/'userdata/save').read_text()=='keep'
    print('PASS actual engine: first run, camera fail/resume, pack fail/resume, ready/relaunch, original and save preserved')
