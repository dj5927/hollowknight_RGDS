#!/usr/bin/env bash
set -euo pipefail
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
t=$(mktemp -d)
trap 'rm -rf -- "$t"' EXIT
p="$t/ports with spaces"
mkdir -p "$p"/{silksong/{bin,gamedata},PortMaster}
install -m755 "$here/port/Silksong.sh" "$p/Silksong.sh"
export TEST_LOG="$t/traced" HOME="$t" XDG_DATA_HOME="$t/absent"
cd "$t"
if "$p/Silksong.sh" --check 2>/dev/null; then echo 'missing runtime passed'; exit 1; else test "$?" = 69; fi
cat > "$p/silksong/bin/silksong-runtime" <<'BIN'
#!/usr/bin/env bash
set -eu
test "$PWD" = "$SILKSONG_GAMEDIR"
test "$SILKSONG_GAMEDATA" = "$PWD/gamedata"
test "$SILKSONG_STATE_DIR" = "$PWD/userdata"
printf '%s %s %s\n' "$1" "${SILKSONG_DUALSCREEN:-unset}" "${SDL_GAMECONTROLLERCONFIG:-unset}" >> "$TEST_LOG"
case "$1" in
  --check) [[ ! -e "$PWD/gamedata/no-game" ]] ;;
  --prepare) [[ ! -e "$PWD/gamedata/fail-setup" ]] ;;
  --run) test -d "$SILKSONG_STATE_DIR" ;;
  *) exit 1 ;;
esac
BIN
chmod +x "$p/silksong/bin/silksong-runtime"
cat > "$p/PortMaster/control.txt" <<'PM'
CFW_NAME=BananaOS
get_controls() { sdl_controllerconfig=fixture-pad; }
pm_platform_helper() { printf 'platform\n' >> "$TEST_LOG"; }
pm_finish() { printf 'finish\n' >> "$TEST_LOG"; }
PM
"$p/Silksong.sh" --check
printf '%s\n' '--check unset unset' > "$t/expected"
cmp "$TEST_LOG" "$t/expected"
: > "$TEST_LOG"
"$p/Silksong.sh"
printf '%s\n' '--check unset fixture-pad' '--prepare auto fixture-pad' platform '--run auto fixture-pad' finish > "$t/expected"
cmp "$TEST_LOG" "$t/expected"
: > "$TEST_LOG"
BANANA_DRM_LEASE_FD=19 "$p/Silksong.sh"
grep -Fxq -- '--run off fixture-pad' "$TEST_LOG"
: > "$TEST_LOG"
touch "$p/silksong/gamedata/fail-setup"
if "$p/Silksong.sh" 2>/dev/null; then exit 1; else test "$?" = 1; fi
! grep -Fq -- '--run' "$TEST_LOG"
: > "$TEST_LOG"
touch "$p/silksong/gamedata/no-game"
if "$p/Silksong.sh" 2>/dev/null; then exit 1; else test "$?" = 66; fi
! grep -Fq -- '--prepare' "$TEST_LOG"
test -f "$p/silksong/gamedata/no-game"
echo 'PASS missing runtime / relocation with spaces / PortMaster hooks / DRM lease isolation / failed setup / no game'
