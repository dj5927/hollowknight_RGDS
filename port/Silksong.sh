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
export SILKSONG_GAMEDIR="$port" SILKSONG_GAMEDATA="$port/gamedata" SILKSONG_STATE_DIR="$port/userdata"
cd -- "$port" || exit 1
if [[ $mode = --check ]]; then exec "$engine" --check; fi
mkdir -p -- "$SILKSONG_STATE_DIR" || exit 74
if [[ $mode = --prepare ]]; then exec "$engine" --prepare; fi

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
  if [[ -z ${SDL_GAMECONTROLLERCONFIG:-} && ${#sdl_controllerconfig} -le 100000 ]]; then
    export SDL_GAMECONTROLLERCONFIG=${sdl_controllerconfig:-}
  fi
fi
export SDL_GAMECONTROLLERCONFIG_FILE
control_error() {
  printf '%s\n' "$1" >&2
  if declare -F pm_show_error >/dev/null; then pm_show_error "$1" --title 'Silksong'; fi
}

if ! "$engine" --check; then
  control_error '실크송 준비 파일을 찾지 못했습니다. silksong/README-KO.md를 확인하세요. / See silksong/README-KO.md for the locally supplied game and player files.'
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
if [[ ${SILKSONG_NO_AUTOPREPARE:-0} != 1 ]]; then
  "$engine" --prepare
  rc=$?
  if (( rc != 0 )); then control_error '실크송 준비가 중단됐습니다. 로그를 확인하세요. / Silksong setup did not complete. Check the log.'; exit "$rc"; fi
fi
if declare -F pm_platform_helper >/dev/null; then pm_platform_helper "$engine"; fi
# BananaOS already sends exit events to the port's process group. Generic
# PortMaster installations can use the supplied familiar quit hotkey.
keyb_pid=''
if [[ -z ${BANANA_RA_CMD:-} && -n ${GPTOKEYB2:-} ]]; then
  # PortMaster installs GPTOKEYB2 as an argv-style command variable.
  # shellcheck disable=SC2086
  $GPTOKEYB2 "$engine" &
  keyb_pid=$!
fi
cleanup() {
  local rc=$?
  trap - EXIT
  if [[ -n $keyb_pid ]]; then kill "$keyb_pid" 2>/dev/null || :; wait "$keyb_pid" 2>/dev/null || :; fi
  if declare -F pm_finish >/dev/null; then pm_finish; fi
  exit "$rc"
}
trap cleanup EXIT
"$engine" --run
