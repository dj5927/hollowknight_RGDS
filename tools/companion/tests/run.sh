#!/bin/sh
# SPDX-License-Identifier: MIT
set -eu
cd "$(dirname "$0")/.."
tmp="$(mktemp -d)"
trap 'rm -f "$tmp/panel_test" "$tmp/choose_kms_test"; rmdir "$tmp"' EXIT
for test in panel_test choose_kms_test; do
    "${CC:-cc}" -Wall -Wextra -Werror -O2 $(pkg-config --cflags sdl2 libdrm) "tests/$test.c" -o "$tmp/$test" $(pkg-config --libs sdl2 libdrm) -pthread
    "$tmp/$test"
done
PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests -v
