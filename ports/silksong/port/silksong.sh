#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# PortMaster entry. Preserve BananaOS's supervisor, leases, existing saves,
# and controller configuration; do not install or fetch any copyrighted data.
set -o pipefail

base=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P) || exit 1
port="$base/silksong"
engine="$port/bin/silksong-runtime"
mode=${1:---launch}
case "$mode" in --launch|--check|--prepare) ;; *) printf 'Usage: %s [--check|--prepare]\n' "${0##*/}" >&2; exit 64 ;; esac
if [[ ! -d $port ]]; then printf 'Missing silksong/ beside the launcher.\n' >&2; exit 66; fi
if [[ ! -x $engine ]]; then printf '실크송 ARM64 런타임이 설치되지 않았습니다.\nSilksong ARM64 runtime missing.\n' >&2; exit 69; fi
state="$port/userdata"
legacy_state="$base/silksong-steam/userdata"
if [[ ! -e $state && ! -L $state && -d $base/silksong-steam && ! -L $base/silksong-steam &&
      -d $legacy_state && ! -L $legacy_state ]]; then
  state="$legacy_state"
fi
export SILKSONG_GAMEDIR="$port" SILKSONG_GAMEDATA="$port/gamedata" SILKSONG_STATE_DIR="$state"
cd -- "$port" || exit 1
if [[ $mode = --check ]]; then
  if "$engine" --is-ready; then exit 0; fi
  [[ -x $port/setup/patchscript ]] && { printf '%s\n' 'First launch prepares your Linux game data.'; exit 0; }
  exit 1
fi
mkdir -p -- "$SILKSONG_STATE_DIR" || exit 74
if [[ $mode = --prepare ]]; then
  if [[ -z ${SILKSONG_PMU:-} && -x $port/setup/patchscript && $(uname -m) = aarch64 ]]; then
    exec "$port/setup/patchscript"
  fi
  exec "$engine" --prepare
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
    if [[ $when == finish ]]; then printf '[Silksong] Returning lower panel to BananaOS.\n'; fi
  else
    rm -f -- "$temp"
  fi
}
# The normal game-exit handler replaces this trap after setup.
early_exit() {
  local rc=$?
  banana_panel_state finish
  printf '[Silksong] Setup/launch exit code=%d\n' "$rc"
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
   [[ ${SILKSONG_DUALSCREEN:-auto} != off ]]; then
  printf '[Silksong] Requesting BananaOS restart without its lower game panel.\n'
  exit 75
fi
# Log only startup and exit; no persistent gameplay sampling.
startup_log=''
if [[ "${SILKSONG_LOCAL_LOGS:-1}" != 0 && ! -L $port/logs ]] && mkdir -p -- "$port/logs"; then
  if [[ ! -L $port/logs/launch.log ]] && : >"$port/logs/launch.log"; then
    startup_log="$port/logs/launch.log"
  fi
fi
startup() {
  printf "$@"
  if [[ -n $startup_log ]]; then printf "$@" >>"$startup_log" || :; fi
}
startup '[Silksong] Launch %s arch=%s kernel=%s\n' "$(date -Iseconds)" "$(uname -m)" "$(uname -r)"
if [[ -r /etc/banana-version ]]; then startup '[Silksong] Firmware: %s\n' "$(head -n 1 /etc/banana-version)"; fi
board=''
if [[ -r /proc/device-tree/model ]]; then
  board=$(tr -d '\000' </proc/device-tree/model)
  startup '[Silksong] Board: %s\n' "$board"
fi
# Release defaults: native dimensions and no visual experiment.
export SILKSONG_FX_PROFILE=background-sharp UA_AUDIO_RATE=24000 UA_GL_MEMO="${UA_GL_MEMO:-0}" SILKSONG_RUMBLE="${SILKSONG_RUMBLE:-1}"
if [[ -f $state/stock-fx ]]; then export SILKSONG_FX_PROFILE=stock; fi
if [[ -f $state/rgds-audio-stock.txt && ! -L $state/rgds-audio-stock.txt ]]; then unset UA_AUDIO_RATE; fi
unset UA_RENDER_SIZE UA_RENDER_SIZE_VAR UA_RENDER_SCALE UA_RENDER_PIXELS UA_RENDER_RAM UA_ASPECT UA_ASPECT_COPY UA_PRESENT_THREAD UA_PRESENT_LETTERBOX SILKSONG_WORLD_SIZE SILKSONG_ROOM_LOOKUP_CLEAN
unset UA_HITCH_TRACE UA_HITCH_TIMELINE UA_ROOM_TAIL_IP UA_PROF UA_PROF_EVERY UA_PROF_START UA_PROF_LOG SILKSONG_TUTORIAL_GC SILKSONG_ROOM_TAIL_TIMELINE SILKSONG_SCENE_STALL_TIMELINE SILKSONG_COMBAT_TIMELINE
unset UA_GL_REC UA_GL_REC_LOG UA_FPS_LATE_MS
export UA_HITCH_CAUSES=0
export UA_FPS=0 SILKSONG_PROFILE=0 SILKSONG_FONT_TRACE=0
if [[ -r .arm64-prepared-v1/.silksong-ready ]]; then
  while IFS= read -r info; do
    case "$info" in unity=*|source_unity=*) startup '[Silksong] %s\n' "$info";; esac
  done <.arm64-prepared-v1/.silksong-ready
fi
control_error() {
  startup '%s\n' "$1" >&2
  if declare -F pm_show_error >/dev/null; then pm_show_error "$1" --title 'Silksong'; fi
}

if [[ -x $port/setup/patchscript && -x $port/setup/pmu.arm64 && $(uname -m) = aarch64 && -z ${SILKSONG_PMU:-} && ${SILKSONG_NO_AUTOPREPARE:-0} != 1 ]]; then
  if ! "$engine" --is-ready; then
    export GAMEDIR="$port" DEVICE_ARCH=aarch64 controlfolder
    export PATCHER_FILE="$port/setup/patchscript" PATCHER_GAME="Hollow Knight: Silksong"
    export PATCHER_TIME="첫 실행만 오래 걸립니다. Wi-Fi와 충전기를 연결하세요."
    unset PATCHER_QUESTIONS
    if [[ -n $controlfolder && -r $controlfolder/utils/patcher.txt && -r $controlfolder/runtimes/love_11.5/love.txt ]]; then
      auto_rc=78
      if [[ -x $port/setup/pm-auto-patcher ]]; then
        GPTOKEYB="${GPTOKEYB:-}" "$port/setup/pm-auto-patcher" "$controlfolder" "$PATCHER_FILE" "$PATCHER_GAME" "$PATCHER_TIME"
        auto_rc=$?
      fi
      if (( auto_rc == 78 )); then source "$controlfolder/utils/patcher.txt"; fi
      cd -- "$port" || exit 1
    else
      if declare -F pm_message >/dev/null; then pm_message 'Silksong: preparing game files. See silksong/patchlog.txt.'; fi
      "$PATCHER_FILE"
      if declare -F pm_message_close >/dev/null; then pm_message_close; fi
    fi
    if ! "$engine" --is-ready; then
      control_error '설치가 끝나지 않았습니다. silksong/patchlog.txt를 확인하고 다시 실행하세요.'
      if declare -F pm_finish >/dev/null; then pm_finish; fi
      exit 1
    fi
  fi
elif ! "$engine" --check; then
  control_error '실크송 준비 파일을 찾지 못했습니다. silksong/README-KO.md를 확인하세요.'
  exit 66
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
  printf 'Silksong: lower output is owned by BananaOS; leave it alone.
'
fi
if ! "$engine" --is-ready; then
  if [[ ${SILKSONG_NO_AUTOPREPARE:-0} == 1 ]]; then control_error 'Silksong preparation is not ready.'; exit 66; fi
  "$engine" --prepare
  rc=$?
  if (( rc != 0 )); then control_error 'Silksong setup did not complete. See silksong/patchlog.txt.'; exit "$rc"; fi
  if ! "$engine" --is-ready; then control_error 'Silksong preparation is incomplete.'; exit 66; fi
fi
if declare -F pm_platform_helper >/dev/null; then pm_platform_helper "$engine"; fi
if [[ $board == 'Anbernic RG DS' && -z ${BANANA_DRM_LEASE_FD:-} && $SILKSONG_DUALSCREEN != off &&
      ! -f $state/rgds-native-world-off.txt && -r /proc/meminfo ]]; then
  memtotal=$(LC_ALL=C awk '$1=="MemTotal:" && $2~/^[0-9]+$/ && $3=="kB" {print $2; exit}' /proc/meminfo 2>/dev/null) || memtotal=''
  if [[ $memtotal =~ ^[1-9][0-9]{6}$ ]] && (( memtotal >= 2359296 && memtotal <= 3407872 )); then
    export UA_ASPECT=8:5 UA_RENDER_SIZE=416x260 UA_RENDER_SIZE_VAR=SILKSONG_WORLD_SIZE UA_GLES_POOL=0
    export SILKSONG_ROOM_LOOKUP_CLEAN=1
  fi
fi
startup '[Silksong] launch cfg: cfw=%s driver=%s mesa=%s sdl=%s dual=%s lease=%s fps_seconds=%s render_scale=%s\n' \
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
t_start=$SECONDS
cleanup() {
  local rc=$?
  trap - EXIT
  if [[ -n $keyb_pid ]]; then kill "$keyb_pid" 2>/dev/null || :; wait "$keyb_pid" 2>/dev/null || :; fi
  banana_panel_state finish
  startup '[Silksong] Exit code=%d session_seconds=%d\n' "$rc" "$((SECONDS - t_start))"
  if declare -F pm_finish >/dev/null; then pm_finish; fi
  exit "$rc"
}
forward_signal() {
  local sig=$1 rc=$2
  if [[ -n $game_pid ]]; then kill "-$sig" "$game_pid" 2>/dev/null || :; fi
  exit "$rc"
}
trap cleanup EXIT
trap 'forward_signal TERM 143' TERM
trap 'forward_signal INT 130' INT
"$engine" --run <&0 >/dev/null 2>&1 &
game_pid=$!
wait "$game_pid"
