#!/usr/bin/env bash
# Run PortMaster Unity's pinned-source Mono 6000.0 build recipe with an
# AArch64 glibc cross toolchain on a Linux PC (not on the handheld).
set -euo pipefail
[ "$#" = 2 ] || { echo "usage: $0 PMUNITY_CHECKOUT WORK_DIR" >&2; exit 2; }
repo=$(realpath "$1")
w=$(realpath -m "$2")
mkdir -p "$w" "$w/cross-docker" "$w/native-build"
export CROSS_TRIPLET=${CROSS_TRIPLET:-aarch64-linux-gnu}
export MONO64_RUNTIME_VOLUME="$w/native-build"
export MONO_REF=${MONO_REF:-$(git ls-remote https://github.com/Unity-Technologies/mono refs/heads/unity-6000.0-mbe | awk 'NR==1{print $1}')}
[[ "$MONO_REF" =~ ^[0-9a-f]{40}$ ]] || { echo "No pinned Unity Mono 6000.0 source revision" >&2; exit 3; }
cat > "$w/cross-docker/docker" <<'SHIM'
#!/usr/bin/env bash
set -euo pipefail
# Adapt only known signatures from build-mono.sh. No Docker/container install.
if [[ "${1:-} ${2:-}" = "image inspect" ]]; then exit 0; fi
[ "${1:-}" = run ] || { echo "unexpected docker command" >&2; exit 2; }
shift
declare -A map
while (($#)); do
  case "$1" in
    --rm) shift ;;
    --platform) [ "$2" = linux/arm64 ]; shift 2 ;;
    -v)
      v=$2
      case "$v" in
        *:/b) map[b]=${v%:/b} ;;
        *:/src:ro) map[src]=${v%:/src:ro} ;;
        *:/out) map[out]=${v%:/out} ;;
        *) echo "unexpected build bind mount $v" >&2; exit 2 ;;
      esac
      shift 2 ;;
    ua-mono64-build) shift; break ;;
    *) exit 2 ;;
  esac
done
[ "$#" = 3 ] && [ "$1" = bash ] && [ "$2" = -c ]
for v in src b out; do [[ "${map[$v]}" =~ ^/[a-zA-Z0-9._/-]+$ ]]; done
script=$3
script=${script//\/src\//${map[src]}\/}; script=${script//\/out\//${map[out]}\/}; script=${script//\/b\//${map[b]}\/}
script=${script//--host=aarch64-pc-linux-gnu/--build=x86_64-pc-linux-gnu --host=$CROSS_TRIPLET}
script=${script//nm -D/$CROSS_TRIPLET-nm -D}; script=${script//strip -o/$CROSS_TRIPLET-strip -o}
export CC="$CROSS_TRIPLET-gcc" CXX="$CROSS_TRIPLET-g++" AR="$CROSS_TRIPLET-ar" RANLIB="$CROSS_TRIPLET-ranlib" STRIP="$CROSS_TRIPLET-strip"
# Avoid exhausting build VM memory while preserving upstream subdirectory ordering.
nproc() { printf '%s\n' "${BUILD_JOBS:-6}"; }
export -f nproc
bash -c "$script"
SHIM
chmod +x "$w/cross-docker/docker"
PATH="$w/cross-docker:$PATH" bash "$repo/tools/mono64/build-mono.sh" 6000.0.61f1 "$w"
