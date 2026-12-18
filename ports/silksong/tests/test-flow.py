#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Mock PortMaster display/helper and game runtime; exercise the real launcher shell."""
from pathlib import Path
import os, shutil, subprocess, tempfile

HERE=Path(__file__).resolve().parent
TREE=HERE.parent/'port'
def put(p, value, executable=False):
    p.parent.mkdir(parents=True,exist_ok=True)
    p.write_text(value,'utf-8')
    if executable:p.chmod(0o755)
def run_case(*,match=True,fail=False,love=True,old=False,both=False,ram=3000000,board='Anbernic RG DS'):
    with tempfile.TemporaryDirectory(prefix='Silksong device fixture ') as folder:
        base=Path(folder); port=base/'silksong'; tool=port/'setup'
        launch=base/'silksong.sh'; legacy=base/'silksong-steam'/'userdata'
        log=base/'trace'; env={**os.environ,'FLOW_LOG':str(log),'CFW_NAME':'TestCFW','SILKSONG_TUTORIAL_GC':'defer','UA_PROF':'999','FAIL_BUILD':'1' if fail else '0'}
        model=base/'model'; memory=base/'memory'; put(model,board); put(memory,f'MemTotal: {ram} kB\n')
        original=(TREE/'silksong.sh').read_text()
        put(launch,original.replace('/proc/device-tree/model',f'"{model}"').replace('/proc/meminfo',f'"{memory}"'),True)
        if old:put(legacy/'owner.sav','existing legacy save')
        if both:put(port/'userdata'/'owner.sav','new save takes priority')
        pm=base/'PortMaster'
        put(pm/'control.txt','get_controls(){ :; }\npm_platform_helper(){ :; }\npm_message(){ :; }\npm_message_close(){ :; }\npm_finish(){ :; }\n')
        put(pm/'utils'/'patcher.txt','printf "stock-patcher\\n" >>"$FLOW_LOG"\n"$PATCHER_FILE"\n')
        if love:
            put(pm/'runtimes'/'love_11.5'/'love.txt','LOVE_RUN=fixture-love\n')
        lua='\n        showInitialTalkiesDialog()\n                    PatchComplete()\n' if match else '\n        showInitialTalkiesDialogV2()\n                   PatchComplete()\n'
        put(pm/'utils'/'patcher'/'main.lua',lua)
        put(base/'bin'/'uname','#!/bin/sh\nif [ "$1" = "-m" ]; then echo aarch64; else exec /usr/bin/uname "$@"; fi\n',True)
        put(base/'bin'/'fixture-love',"""#!/bin/bash
set -e
grep -q '^        startPatchThread()' "$1/main.lua"
grep -q '^                    love.event.quit()' "$1/main.lua"
[ "$2" = -f ]
printf 'progress-auto\\n' >>"$FLOW_LOG"
sh -c "$3"
""",True)
        env['PATH']=str(base/'bin')+':'+env['PATH']
        put(tool/'patchscript',"""#!/bin/bash
set -e
printf 'prepare\\n' >>"$FLOW_LOG"
if [[ $FAIL_BUILD == 1 ]]; then exit 1; fi
touch "$SILKSONG_GAMEDIR/.fixture-ready"
""",True)
        put(tool/'pmu.arm64','#!/bin/sh\nexit 1\n',True)
        put(tool/'pm-auto-patcher',(TREE/'silksong'/'setup'/'pm-auto-patcher').read_text(),True)
        put(port/'bin'/'silksong-runtime',"""#!/bin/bash
case $1 in
 --is-ready) [[ -f .fixture-ready ]];;
 --check) exit 0;;
 --prepare) printf 'direct-prepare\\n' >>"$FLOW_LOG";;
 --run)
  printf 'run:%s:%s:%s:%s:%s\\n' "$UA_RENDER_SIZE" "$SILKSONG_ROOM_LOOKUP_CLEAN" "$SILKSONG_TUTORIAL_GC" "$UA_PROF" "$SILKSONG_STATE_DIR" >>"$FLOW_LOG";;
 *) exit 64;;
esac
""",True)
        result=subprocess.run(['bash',str(launch)],env=env,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True)
        trace=log.read_text().splitlines()
        expect=['progress-auto','prepare'] if love and match else ['stock-patcher','prepare'] if love else ['prepare']
        if fail:
            assert result.returncode and trace==expect,(trace,result.stdout,result.stderr)
        else:
            assert result.returncode==0,(trace,result.stdout,result.stderr)
            state=legacy if old and not both else port/'userdata'
            geometry='416x260:1' if 2359296<=ram<=3407872 and board=='Anbernic RG DS' else ':'
            call=f'run:{geometry}:::{state}'
            assert trace==expect+[call],(trace,expect,call)
            again=subprocess.run(['bash',str(launch)],env=env,stdout=subprocess.DEVNULL,check=True)
            assert log.read_text().splitlines()==expect+[call,call]
            assert (pm/'utils'/'patcher'/'main.lua').read_text()==lua
            if old:assert (legacy/'owner.sav').read_text()=='existing legacy save'
            if both:assert (port/'userdata'/'owner.sav').read_text()=='new save takes priority'
        print('PASS',match,fail,love,old,both,ram,board)
for row in [{},{'fail':True},{'match':False},{'love':False},{'old':True},{'old':True,'both':True},{'ram':1000000,'board':'Anbernic RG DS Plus'}]:
    run_case(**row)
