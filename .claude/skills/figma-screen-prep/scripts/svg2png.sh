#!/usr/bin/env bash
# Rasterise every *.svg in a folder to a same-named transparent PNG at 1x with headless Chrome.
# Usage: svg2png.sh <svg-dir> [out-dir]
set -euo pipefail
src="$(cd "$1" && pwd)"
dst="${2:-$src}"
mkdir -p "$dst"
dst="$(cd "$dst" && pwd)"
chrome="${CHROME:-/c/Program Files/Google/Chrome/Application/chrome.exe}"
for f in "$src"/*.svg; do
  name="$(basename "${f%.svg}")"
  head="$(head -c 400 "$f" | tr '\r\n' '  ')"
  w="$(sed -E 's/.*<svg[^>]* width="([0-9.]+)".*/\1/' <<<"$head")"
  h="$(sed -E 's/.*<svg[^>]* height="([0-9.]+)".*/\1/' <<<"$head")"
  w="${w%.*}"; h="${h%.*}"
  page="$src/$name.page.html"
  printf '<html><body style="margin:0;background:transparent"><img src="%s.svg" width="%s" height="%s" style="display:block"></body></html>' "$name" "$w" "$h" > "$page"
  "$chrome" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size="$w,$h" \
    --screenshot="$(cygpath -w "$dst/$name.png")" "file:///$(cygpath -m "$page")" >/dev/null 2>&1
  rm -f "$page"
  echo "$name ${w}x${h}"
done
