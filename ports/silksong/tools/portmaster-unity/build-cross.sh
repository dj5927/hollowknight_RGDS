#!/usr/bin/env bash
# Cross-build the open PortMaster Unity host and Mono bridge without Android/Games.
set -euo pipefail
repo=$1
out=$2
prefix=${CROSS_COMPILE:-aarch64-linux-gnu-}
cc=${prefix}gcc
cxx=${prefix}g++
ar=${prefix}ar
strip=${prefix}strip
out=$(realpath -m "$out"); mkdir -p "$out"
cd "$repo/runtime"
test -f thirdparty/libhybris/hybris/common/hooks.c
if [ "${WITH_PANEL:-1}" = 1 ]; then
  test -f host/silk_panel.c
  grep -q silk_panel host/exports.list
fi
libdir=${CROSS_LIBDIR:-/usr/lib/aarch64-linux-gnu}
includedrm=${DRM_INCDIR:-/usr/include/libdrm}
common=(-O2 -g -fPIC -ffunction-sections -Wall)
uopts=(-std=gnu11 -Wextra -Wno-unused-parameter -D_FILE_OFFSET_BITS=64)
(
 cd loader
 mkdir -p out/arm64
 for f in so_loader.c relayout.c eglproc.c fastclock.c bionic_setjmp.S; do
   "$cc" "${common[@]}" -c "$f" -o "out/arm64/${f%.*}.o"
 done
 h=../thirdparty/libhybris/hybris
 hh=(-D_GNU_SOURCE -D_LARGEFILE64_SOURCE -w -Ihybris "-I$h/include" "-I$h/common")
 "$cc" "${common[@]}" "${hh[@]}" -c hybris_compat.c -o out/arm64/hybris_compat.o
 for f in sysconf hooks_shm logging strlcpy strlcat legacy_properties/properties legacy_properties/cache legacy_properties/runtime_cache; do
   "$cc" "${common[@]}" "${hh[@]}" -c "$h/common/$f.c" -o "out/arm64/hybris_${f##*/}.o"
 done
 "$cc" "${common[@]}" "${hh[@]}" -c "$h/properties/hybris_properties.c" -o out/arm64/hybris_hybris_properties.o
 "$cxx" "${common[@]}" "${hh[@]}" -c "$h/common/dso_handle_counters.cpp" -o out/arm64/hybris_dso.o
 "$ar" rcs out/arm64/libsoloader.a out/arm64/{so_loader,relayout,eglproc,fastclock,bionic_setjmp,hybris_*}.o
)
(
 cd android
 mkdir -p out/arm64/obj
 for f in log_shim native_window asset_manager looper_input_sensor choreographer ndk_newer opensles media_ndk egl_glue shim_tables; do
   "$cc" "${common[@]}" "${uopts[@]}" -c "$f.c" -o "out/arm64/obj/$f.o"
 done
 "$ar" rcs out/arm64/libandroidshims.a out/arm64/obj/*.o
)
make -C jni ARCH=arm64 CROSS="$prefix" -j"${BUILD_JOBS:-6}" all
(
 cd media
 mkdir -p out/arm64/obj
 defs=(-DUM_HAVE_VORBIS -DUM_HAVE_OPUS -DUM_HAVE_MP4 -DUM_HAVE_FFMPEG)
 codecs=("$libdir/libvorbis.a" "$libdir/libogg.a" "$libdir/libopus.a")
 if [ -f "$libdir/libvpx.a" ]; then defs+=(-DUM_HAVE_VPX); codecs+=("$libdir/libvpx.a"); fi
 if [ -f "$libdir/libopenh264.a" ]; then defs+=(-DUM_HAVE_H264); codecs+=("$libdir/libopenh264.a"); fi
 for f in um_format um_extractor um_webm um_mp4 um_codec um_surface um_vpx um_audio um_h264 um_ffmpeg um_pmhwdec um_stubs um_compat; do
   "$cc" "${common[@]}" "${uopts[@]}" "${defs[@]}" -c "$f.c" -o "out/arm64/obj/$f.o"
 done
 "$ar" rcs out/arm64/libuamedia.a out/arm64/obj/*.o
 printf '%s\n' "${codecs[@]}" > out/arm64/codecs.txt
)
(
 cd host
 mkdir -p out/arm64/objects
 mapfile -t fsrc < <(sed -n 's/^  for f in \([^;]*\); do gcc.*$/\1/p' build.sh | tr ' ' '\n' | grep -E '^[a-z0-9_]+$')
 fsrc+=(wwise_tramp wwplay wwplay_vorbis fmplay)
 if [ "${WITH_PANEL:-1}" = 1 ]; then
   if [[ " ${fsrc[*]} " != *" silk_panel "* ]]; then fsrc+=(silk_panel); fi
 fi
 cflags=("${common[@]}" -I../jni/include -I../jni "-I$includedrm" -DUA_NO_STEAMSTUB)
 export cc; printf '%s\0' "${cflags[@]}" > out/arm64/objects/cflags
 printf '%s\0' "${fsrc[@]}" | xargs -0 -n1 -P "${BUILD_JOBS:-6}" bash -c '
   set -e; m=$1; mapfile -d "" -t flags < out/arm64/objects/cflags
   case "$m" in wwise_tramp) ext=S;; *) ext=c;; esac
   case "$m" in wwplay_vorbis) flags+=(-O3 -ffast-math -w);; wwplay|fmplay) flags+=(-O3);; esac
   "$cc" "${flags[@]}" -c "$m.$ext" -o "out/arm64/objects/$m.o"
 ' script
 objs=(); for f in "${fsrc[@]}"; do objs+=("out/arm64/objects/$f.o"); done
 mapfile -t codecs < ../media/out/arm64/codecs.txt
 "$cxx" -o "$out/ua_host64" "${objs[@]}" ../loader/out/arm64/libsoloader.a ../android/out/arm64/libandroidshims.a \
     ../jni/out/arm64/libfakejni.a ../media/out/arm64/libuamedia.a "${codecs[@]}" \
     -Wl,--dynamic-list=exports.list -lSDL2 -lz -ldl -lpthread -lm -lrt -ldrm
 "$strip" "$out/ua_host64"
)
(
 cd mono64
 "$cc" -O2 -g -Wall -Wextra -Wno-unused-parameter -Wno-format-truncation -fPIC -fvisibility=hidden \
   -shared -Wl,-soname,libil2cpp.so -o "$out/libil2cpp.so" il2cpp_mono.c -ldl -lpthread
 "$cc" -O1 -g -Wall -fPIC -shared -o "$out/fake-mono-qa.so" test/fake_mono.c
 "$cc" -O1 -g -Wall -o "$out/test_il2cpp_mono" test/test_il2cpp_mono.c -ldl -lpthread
 "$strip" "$out/libil2cpp.so"
)
