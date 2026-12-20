#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# PortMaster entry. Preserve BananaOS's supervisor, leases, existing saves,
# and controller configuration; do not install or fetch any copyrighted data.
set -o pipefail

base=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P) || exit 1
port="$base/Hollow Knight"
engine="$port/bin/hk-runtime"
mode=${1:---launch}
case "$mode" in --launch|--check|--prepare) ;; *) printf 'Usage: %s [--check|--prepare]\n' "${0##*/}" >&2; exit 64 ;; esac
if [[ ! -d $port ]]; then printf 'Missing Hollow Knight/ beside the launcher.\n' >&2; exit 66; fi
if [[ ! -x $engine ]]; then printf '할로우 나이트 ARM64 런타임이 설치되지 않았습니다.\nHollow Knight ARM64 runtime missing.\n' >&2; exit 69; fi
export SILKSONG_GAMEDIR="$port" SILKSONG_GAMEDATA="$port/gamedata" SILKSONG_STATE_DIR="$port/userdata"
cd -- "$port" || exit 1
if [[ $mode = --check ]]; then exec "$engine" --check; fi
mkdir -p -- "$SILKSONG_STATE_DIR" || exit 74
if [[ $mode = --prepare ]]; then
  if [[ -z ${SILKSONG_PMU:-} && -x $port/setup/patchscript && $(uname -m) = aarch64 ]]; then
    exec "$port/setup/patchscript"
  fi
  exec "$engine" --prepare
fi

# Decide display ownership before BananaOS can request a retry.
profile=${SILKSONG_PROFILE:-0}
if [[ -f $port/userdata/enable-profiling ]]; then profile=1; fi
profile_upper_only=0
if [[ $profile == 1 && -f $port/userdata/profile-upper-only ]]; then
  profile_upper_only=1
  export SILKSONG_DUALSCREEN=off
fi

# BananaOS 0.8.0.8's supervisor only removes a one-line panel-off marker,
# while run-port's follow mode adds a second line. Convert our session's
# marker back just before the supervisor reclaims the display. Leave the
# actual backlight write and sleep policy to BananaOS.
banana_panel_marker=/run/banana/panel-off
banana_panel_path=''
banana_panel_state() {
  local when=$1 marker=$banana_panel_marker dark=$banana_panel_path current want temp
  [[ -n $dark && -f $marker && ! -L $marker ]] || return 0
  current=$(cat -- "$marker" 2>/dev/null) || return 0
  case $when in
    finish)
      [[ $current == "$dark"$'\n'DSI-1 ]] || return 0
      want=$dark
      ;;
    start)
      [[ ${SILKSONG_DUALSCREEN:-auto} != off && $current == "$dark" ]] || return 0
      want="$dark"$'\n'DSI-1
      ;;
    *) return 0 ;;
  esac
  temp=$(mktemp -- "$marker.silksong.XXXXXX" 2>/dev/null) || return 0
  if printf '%s\n' "$want" > "$temp" &&
     [[ ! -L $marker && $(cat -- "$marker" 2>/dev/null) == "$current" ]] &&
     mv -fT -- "$temp" "$marker"; then
    if [[ $when == finish ]]; then printf '[Hollow Knight] Returning lower panel to BananaOS.\n'; fi
  else
    rm -f -- "$temp"
  fi
}
# The normal game-exit handler replaces this trap after setup.
early_exit() {
  local rc=$?
  banana_panel_state finish
  printf '[Hollow Knight] Setup/launch exit code=%d\n' "$rc"
}
trap early_exit EXIT

# Respect PortMaster's board/controller hooks. Its supervisor already handles
# pause, quit, restart and process-group cleanup on BananaOS.
xdg=${XDG_DATA_HOME:-${HOME:-/tmp}/.local/share}
controlfolder=''
for candidate in '/opt/system/Tools/PortMaster' '/opt/tools/PortMaster' "$xdg/PortMaster" "$base/PortMaster" '/roms/ports/PortMaster'; do
  if [[ -r $candidate/control.txt ]]; then controlfolder=$candidate; break; fi
done
if [[ -n $controlfolder ]]; then
  # shellcheck disable=SC1090
  source "$controlfolder/control.txt"
  case ${CFW_NAME:-} in
    ''|*/*|*\\*) ;;
    *) if [[ -r $controlfolder/mod_${CFW_NAME}.txt ]]; then
      # shellcheck disable=SC1090
      source "$controlfolder/mod_${CFW_NAME}.txt"
    fi ;;
  esac
  if declare -F get_controls >/dev/null; then get_controls; fi
  pm_bound_controller_mappings() {
    # Recent PortMaster dialogs pass the fallback value directly as an env
    # argument. Keep mapping files as-is and bound both inline copies in bytes.
    local LC_ALL=C inline_mapping=${SDL_GAMECONTROLLERCONFIG:-} fallback_mapping=${sdl_controllerconfig:-}
    if (( ${#fallback_mapping} > 100000 )); then sdl_controllerconfig=''; fi
    if (( ${#inline_mapping} > 100000 )); then unset SDL_GAMECONTROLLERCONFIG; fi
    if [[ -z ${SDL_GAMECONTROLLERCONFIG:-} && -n ${sdl_controllerconfig:-} ]]; then
      export SDL_GAMECONTROLLERCONFIG=$sdl_controllerconfig
    fi
  }
  pm_bound_controller_mappings
fi
export SDL_GAMECONTROLLERCONFIG_FILE
# Only the BananaOS supervisor, not an ordinary PortMaster launcher, provides
# this command channel and the exact backlight it darkened on the way in.
if [[ ${CFW_NAME:-} == BananaOS && -n ${BANANA_RA_CMD:-} &&
      -z ${BANANA_DRM_LEASE_FD:-} &&
      ${BANANA_PORT_DARK_BACKLIGHT:-} =~ ^/sys/class/backlight/[[:alnum:]_.-]+$ &&
      ${BANANA_PORT_DARK_BACKLIGHT##*/} != . && ${BANANA_PORT_DARK_BACKLIGHT##*/} != .. ]]; then
  banana_panel_path=$BANANA_PORT_DARK_BACKLIGHT
  # A supervisor RESET starts the shell again without invoking run-port.
  banana_panel_state start
fi
# BananaOS starts many ports with only the upper output leased. Its launcher
# retries a short nonzero exit exactly once with the full DRM device released.
# Request that retry before setup, so no game data or saves are touched.
if [[ ${CFW_NAME:-} == BananaOS && -n ${BANANA_RA_CMD:-} && -n ${BANANA_DRM_LEASE_FD:-} ]] &&
   [[ ${SILKSONG_DUALSCREEN:-auto} != off || $profile_upper_only == 1 ]]; then
  printf '[Hollow Knight] Requesting BananaOS restart without its lower game panel.\n'
  exit 75
fi
# A lease-only probe above must not rotate or overwrite a real game log.
# Keep two local runs and continue on the firmware's stdout/stderr even when
# the SD card is read-only or the logs directory cannot be opened.
diag=''
if [[ ${SILKSONG_LOCAL_LOGS:-1} != 0 && ! -L $port/logs ]] && mkdir -p -- "$port/logs"; then
  diag="$port/logs"
  for entry in launch.log memory.tsv perf.tsv; do
    if [[ -L $diag/$entry || -L $diag/$entry.previous ]]; then diag=''; break; fi
  done
  if [[ -n $diag ]]; then
    for entry in launch.log memory.tsv perf.tsv; do
      if [[ -f $diag/$entry ]]; then mv -f -- "$diag/$entry" "$diag/$entry.previous" || { diag=''; break; }; fi
    done
  fi
  if [[ -n $diag ]] && : >"$diag/launch.log"; then
    exec > >(tee -a "$diag/launch.log") 2>&1
  else
    diag=''
  fi
fi
printf '[Hollow Knight] Launch %s arch=%s kernel=%s\n' "$(date -Iseconds)" "$(uname -m)" "$(uname -r)"
if [[ -r /etc/banana-version ]]; then printf '[Hollow Knight] Firmware: %s\n' "$(head -n 1 /etc/banana-version)"; fi
board=''
if [[ -r /proc/device-tree/model ]]; then
  board=$(tr -d '\000' </proc/device-tree/model)
  printf '[Hollow Knight] Board: %s\n' "$board"
fi
# Keep RG DS at native 640×480 so its HUD text is not blurred by upscaling.
# The higher-resolution 1GB Plus keeps its separate render budget.
case "$board" in
  *'RG DS Plus'*) export UA_GL_MEMO=${UA_GL_MEMO:-0} SILKSONG_FX_PROFILE=${SILKSONG_FX_PROFILE:-blur} SILKSONG_RUMBLE=${SILKSONG_RUMBLE:-0} ;;
  *'RG DS'*) export UA_GL_MEMO=${UA_GL_MEMO:-0} SILKSONG_FX_PROFILE=${SILKSONG_FX_PROFILE:-blur} SILKSONG_RUMBLE=${SILKSONG_RUMBLE:-1} ;;
esac
if [[ -f $port/userdata/stock-fx ]]; then export SILKSONG_FX_PROFILE=stock; fi
if [[ -r .arm64-prepared-v1/.hk-ready ]]; then
  grep -E '^(unity|source_unity)=[A-Za-z0-9._-]+$' .arm64-prepared-v1/.hk-ready | sed 's/^/[Hollow Knight] /'
fi
# Keep setup errors and bounded warnings in normal play; profiling is opt-in.
case $profile in
  1)
    export UA_FPS=${UA_FPS:-5} UA_FPS_LATE_MS=${UA_FPS_LATE_MS:-33.333} UA_HITCH_CAUSES=${UA_HITCH_CAUSES:-1}
    # GL call timing is a separate, opt-in pass. Never stack it on the baseline.
    if [[ -f $port/userdata/enable-gl-timing && $profile_upper_only == 0 ]]; then
      export UA_GL_REC=time UA_GL_REC_LOG=10
    fi
    ;;
  *) export UA_FPS=0 ;;
esac
export SILKSONG_PROFILE=$profile
if [[ -f $port/userdata/inspect-fonts ]]; then export SILKSONG_FONT_TRACE=1; fi
control_error() {
  printf '%s\n' "$1" >&2
  if declare -F pm_show_error >/dev/null; then pm_show_error "$1" --title 'Hollow Knight'; fi
}

if ! "$engine" --is-ready; then
  export GAMEDIR="$port" DEVICE_ARCH=aarch64 controlfolder
  export PATCHER_FILE="$port/setup/patchscript" PATCHER_GAME="Hollow Knight"
  export PATCHER_TIME="처음 한 번만 게임기에서 설치합니다. 완료되면 이어서 실행합니다."
  unset PATCHER_QUESTIONS
  if [[ -n "$controlfolder" && -r "$controlfolder/utils/patcher.txt" && -r "$controlfolder/runtimes/love_11.5/love.txt" ]]; then
    if GPTOKEYB="${GPTOKEYB:-}" /bin/bash "$port/setup/pm-auto-patcher" "$controlfolder" "$PATCHER_FILE" "$PATCHER_GAME" "$PATCHER_TIME"; then
      rc=0
    else
      rc=$?
      if [[ $rc == 78 ]]; then
        # Keep PortMaster's stock confirmation behaviour on unknown versions.
        # Its Lua io.popen treats -f as a shell command, so pass a private
        # no-space wrapper even though the real port directory has spaces.
        if _pmhk=$(mktemp /tmp/pm-hollow-knight.XXXXXXXX); then
          printf '#!/bin/bash\nexec /bin/bash %q\n' "$PATCHER_FILE" >"$_pmhk"
          chmod 700 "$_pmhk"
          PATCHER_FILE="$_pmhk" source "$controlfolder/utils/patcher.txt"
          rm -f -- "$_pmhk"
        else
          /bin/bash "$PATCHER_FILE"
        fi
      fi
    fi
    cd -- "$port" || exit 1
  else
    if declare -F pm_message >/dev/null; then pm_message 'Hollow Knight: preparing the local game. See patchlog.txt.'; fi
    /bin/bash "$PATCHER_FILE"
    if declare -F pm_message_close >/dev/null; then pm_message_close; fi
  fi
  if ! "$engine" --is-ready; then
    control_error '설치가 완료되지 않았어요. Hollow Knight/patchlog.txt에서 확인하세요.'
    if declare -F pm_finish >/dev/null; then pm_finish; fi
    exit 66
  fi
fi
# BananaUI owns the other output if it leased only the game panel. Do not try
# to replace its display or intercept its touchscreen in that case.
# User opt-out works the same on desktop previews and hardware.
case ${SILKSONG_DUALSCREEN:-auto} in
  auto|on|off) export SILKSONG_DUALSCREEN=${SILKSONG_DUALSCREEN:-auto} ;;
  *) control_error 'Invalid SILKSONG_DUALSCREEN: use auto, on, or off.'; exit 64 ;;
esac
if [[ -n ${BANANA_DRM_LEASE_FD:-} ]]; then
  export SILKSONG_DUALSCREEN=off
  printf 'Hollow Knight: lower output is owned by BananaOS; leave it alone.
'
fi
if declare -F pm_platform_helper >/dev/null; then pm_platform_helper "$engine"; fi
printf '[Hollow Knight] launch cfg: cfw=%s driver=%s mesa=%s sdl=%s dual=%s lease=%s fps_seconds=%s render_scale=%s\n' \
  "${CFW_NAME:-unknown}" "${BANANA_PORT_GPU_DRIVER:-auto}" "${MESA_LOADER_DRIVER_OVERRIDE:-auto}" \
  "${SDL_VIDEODRIVER:-auto}" "$SILKSONG_DUALSCREEN" "${BANANA_DRM_LEASE_FD:+yes}" "$UA_FPS" "${UA_RENDER_SCALE:-native}"
# BananaOS already sends exit events to the port's process group. Generic
# PortMaster installations can use the supplied familiar quit hotkey.
keyb_pid=''
if [[ -z ${BANANA_RA_CMD:-} && -n ${GPTOKEYB2:-} ]]; then
  # PortMaster installs GPTOKEYB2 as an argv-style command variable.
  # shellcheck disable=SC2086
  $GPTOKEYB2 "$engine" &
  keyb_pid=$!
fi
game_pid=''
sampler_pid=''
perf_pid=''
t_start=$SECONDS
sample_memory() {
  local pid=$1 started=$SECONDS
  printf 'seconds\trss_kib\tpeak_rss_kib\tswap_kib\tsystem_available_kib\n'
  while [[ -r /proc/$pid/status ]] && kill -0 "$pid" 2>/dev/null; do
    awk -v t="$((SECONDS - started))" '
      /^VmRSS:/ { rss=$2 }
      /^VmHWM:/ { peak=$2 }
      /^VmSwap:/ { swap=$2 }
      /^MemAvailable:/ { available=$2 }
      END { if (rss != "") printf "%s\t%s\t%s\t%s\t%s\n", t, rss, peak, swap, available }
    ' "/proc/$pid/status" /proc/meminfo 2>/dev/null || :
    sleep 5 </dev/null >/dev/null 2>&1
  done
}
sample_perf() {
  local pid=$1 dir load='' freq='' name tid run wait switches elapsed now sec rest prev_ms=0 start_ms=0
  local use_wait=0 groups g rss available scale type gpu_hz gpu_load gpu_file
  local -A prev_run=() prev_wait=() prev_group=() next_run=() next_wait=() next_group=()
  local -a run_sum=(0 0 0 0 0) wait_sum=(0 0 0 0 0)
  local -a cpu=(NA NA NA NA NA) queue=(NA NA NA NA NA)
  if [[ -r /proc/sys/kernel/sched_schedstats ]]; then
    read -r use_wait </proc/sys/kernel/sched_schedstats || use_wait=0
  fi
  for dir in /sys/class/devfreq/*gpu* /sys/class/devfreq/*mali* /sys/class/misc/mali0/device /sys/devices/platform/*gpu*; do
    [[ -d $dir ]] || continue
    for gpu_file in "$dir/utilisation" "$dir/utilization" "$dir/load" "$dir/gpu_busy_percentage"; do
      [[ -n $load || ! -r $gpu_file ]] || load=$gpu_file
    done
    for gpu_file in "$dir/cur_freq" "$dir/clock"; do
      [[ -n $freq || ! -r $gpu_file ]] || freq=$gpu_file
    done
  done
  printf '# clock=kernel_schedstat load_src=%s freq_src=%s scheduler_wait=%s\n' "${load:-unavailable}" "${freq:-unavailable}" "$use_wait"
  printf 'session_elapsed_ms\tinterval_ms\tmain_cpu_pct\trender_cpu_pct\tjobs_cpu_pct\thost_cpu_pct\tother_cpu_pct\tmain_runnable_ms\trender_runnable_ms\tjobs_runnable_ms\thost_runnable_ms\tother_runnable_ms\trss_kib\tsystem_available_kib\tgpu_freq_raw\tgpu_load_raw\n'
  while [[ -r /proc/$pid/status ]] && kill -0 "$pid" 2>/dev/null; do
    read -r now _ </proc/uptime || break
    sec=${now%.*}; rest=${now#*.}000
    [[ $sec =~ ^[0-9]+$ && ${rest:0:3} =~ ^[0-9]{3}$ ]] || break
    now=$((10#$sec * 1000 + 10#${rest:0:3}))
    elapsed=$(( prev_ms > 0 ? now - prev_ms : 0 ))
    if ((start_ms == 0)); then start_ms=$now; fi
    run_sum=(0 0 0 0 0); wait_sum=(0 0 0 0 0)
    cpu=(NA NA NA NA NA); queue=(NA NA NA NA NA)
    next_run=(); next_wait=(); next_group=()
    for dir in /proc/"$pid"/task/[0-9]*; do
      tid=${dir##*/}
      [[ -r $dir/comm && -r $dir/schedstat ]] || continue
      { read -r name <"$dir/comm" && read -r run wait switches <"$dir/schedstat"; } 2>/dev/null || continue
      [[ $run =~ ^[0-9]+$ && $wait =~ ^[0-9]+$ ]] || continue
      case "$name" in
        UnityMain) g=0 ;;
        UnityGfx*|RenderThread|'Render Thread'|GfxDeviceWorker) g=1 ;;
        Job.Worker*) g=2 ;;
        *) if [[ $tid == "$pid" ]]; then g=3; else g=4; fi ;;
      esac
      next_run[$tid]=$run; next_wait[$tid]=$wait; next_group[$tid]=$g
      if [[ -n ${prev_run[$tid]:-} && ${prev_group[$tid]:-} == "$g" && $run -ge ${prev_run[$tid]} && $wait -ge ${prev_wait[$tid]} ]]; then
        run_sum[g]=$((run_sum[g] + run - prev_run[$tid]))
        wait_sum[g]=$((wait_sum[g] + wait - prev_wait[$tid]))
        cpu[g]=0
        if [[ $use_wait == 1 ]]; then queue[g]=0; fi
      fi
    done
    prev_run=(); prev_wait=(); prev_group=()
    for tid in "${!next_run[@]}"; do
      prev_run[$tid]=${next_run[$tid]}; prev_wait[$tid]=${next_wait[$tid]}; prev_group[$tid]=${next_group[$tid]}
    done
    if ((elapsed > 0)); then
      for g in 0 1 2 3 4; do
        if [[ ${cpu[g]} != NA ]]; then cpu[g]=$((run_sum[g] / (elapsed * 10000))); fi
        if [[ ${queue[g]} != NA ]]; then queue[g]=$((wait_sum[g] / 1000000)); fi
      done
    fi
    prev_ms=$now
    rss=NA; available=NA
    read -r rss available < <(awk '/^VmRSS:/{r=$2} /^MemAvailable:/{a=$2} END{print (r?r:"NA"),(a?a:"NA")}'       "/proc/$pid/status" /proc/meminfo 2>/dev/null) || :
    gpu_hz=NA; gpu_load=NA
    if [[ -n $freq && -r $freq ]]; then read -r gpu_hz <"$freq" || gpu_hz=NA; fi
    if [[ -n $load && -r $load ]]; then read -r gpu_load <"$load" || gpu_load=NA; fi
    printf '%s\t' "$((now - start_ms))" "$elapsed" "${cpu[@]}" "${queue[@]}" "$rss" "$available" "${gpu_hz//[[:space:]]/_}"
    printf '%s\n' "${gpu_load//[[:space:]]/_}"
    sleep 2 </dev/null >/dev/null 2>&1
  done
}
cleanup() {
  local rc=$?
  trap - EXIT
  if [[ -n $sampler_pid ]]; then kill "$sampler_pid" 2>/dev/null || :; wait "$sampler_pid" 2>/dev/null || :; fi
  if [[ -n $perf_pid ]]; then kill "$perf_pid" 2>/dev/null || :; wait "$perf_pid" 2>/dev/null || :; fi
  if [[ -n $keyb_pid ]]; then kill "$keyb_pid" 2>/dev/null || :; wait "$keyb_pid" 2>/dev/null || :; fi
  banana_panel_state finish
  printf '[Hollow Knight] Exit code=%d session_seconds=%d\n' "$rc" "$((SECONDS - t_start))"
  if declare -F pm_finish >/dev/null; then pm_finish; fi
  exit "$rc"
}
forward_signal() {
  local sig=$1 rc=$2
  if [[ -n $game_pid ]]; then kill "-$sig" "$game_pid" 2>/dev/null || :; fi
  exit "$rc"
}
trap cleanup EXIT
runtime_errors() {
  # Preserve the first few useful stack lines for each distinct error without
  # flooding the filesystem with the same Unity exception every frame.
  LC_ALL=C awk -v profile="$profile" -v fonttrace="${SILKSONG_FONT_TRACE:-0}" '
    fonttrace == 1 && /^(I\/Unity\([0-9]+\): )?\[font-settings\]/ { print; remaining=0; next }
    profile == 1 && /^\[(fps|hitch|glrec|glopt|panel-perf|silk-panel|DualScreen)\]/ { print; remaining=0; next }
    profile == 1 && /^I\/Unity\([0-9]+\): \[panel-perf\]/ { print; remaining=0; next }
    /^([EW]\/Unity\([0-9]+\):|\[silk-panel\].*(fail|not found|couldn.t)|\[media\].*(error|no decoder)|\[host\].*(fail|error|no display)|.*(Segmentation fault|error while loading shared libraries|GLIBC_[0-9]+.*not found))/ {
      key=$0; sub(/^[EW]\/Unity\([0-9]+\): /,"",key);
      if (!seen[key]++ && count++ < 100) { print; remaining=5; }
      else remaining=0;
      next
    }
    /^\[Silksong\]/ { print; remaining=0; next }
    remaining > 0 && /^[[:space:]]+at / { print; --remaining; next }
    { remaining=0 }
  '
}
trap 'forward_signal TERM 143' TERM
trap 'forward_signal INT 130' INT
"$engine" --run <&0 > >(runtime_errors) 2>&1 &
game_pid=$!
if [[ $profile == 1 && -n $diag && ! -L $diag/memory.tsv ]] && : >"$diag/memory.tsv"; then
  sample_memory "$game_pid" >>"$diag/memory.tsv" 2>/dev/null &
  sampler_pid=$!
fi
if [[ $profile == 1 && -n $diag && ! -L $diag/perf.tsv ]] && : >"$diag/perf.tsv"; then
  sample_perf "$game_pid" >>"$diag/perf.tsv" 2>/dev/null &
  perf_pid=$!
fi
wait "$game_pid"
