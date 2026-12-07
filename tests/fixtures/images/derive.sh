#!/bin/bash
# Rebuilds every file in this folder from the four CC0 originals described in SOURCES.md.
# macOS only (uses /usr/bin/sips). Usage: derive.sh <folder holding pasta.jpg creamy-pasta.jpg salad.jpg noodle-soup.jpg>
set -euo pipefail

SRC="$1"
HERE="$(cd "$(dirname "$0")" && pwd)"
SIPS=/usr/bin/sips
P3="/System/Library/ColorSync/Profiles/Display P3.icc"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

strip() { python3 -I "$HERE/jpegmeta.py" "$@"; }
sips_quiet() { "$SIPS" "$@" >/dev/null; }

for name in pasta creamy-pasta salad noodle-soup; do
  strip "$SRC/$name.jpg" "$WORK/$name.jpg"
done

# 12 megapixel JPEG as shot, metadata removed
cp "$WORK/pasta.jpg" "$HERE/photo-12mp.jpg"

# Large JPEG whose stored pixels are landscape and whose EXIF orientation says "rotate 90 degrees clockwise"
strip "$WORK/salad.jpg" "$HERE/rotated-6-12mp.jpg" 6

# All eight EXIF orientations of one small photo, stored pixels identical in every file
sips_quiet -Z 960 "$WORK/creamy-pasta.jpg" --out "$WORK/orientation-base.jpg"
for n in 1 2 3 4 5 6 7 8; do
  strip "$WORK/orientation-base.jpg" "$HERE/orientation-$n.jpg" "$n"
done

# Portrait JPEG, 24 megapixels, upright pixels
sips_quiet -Z 5760 "$WORK/noodle-soup.jpg" --out "$WORK/portrait-24mp.jpg"
strip "$WORK/portrait-24mp.jpg" "$HERE/portrait-24mp.jpg"

# HEIC made by Apple's encoder from stripped JPEGs. Landscape, then portrait with upright pixels.
sips_quiet -Z 2016 "$WORK/pasta.jpg" --out "$WORK/land.jpg"
strip "$WORK/land.jpg" "$WORK/land-clean.jpg"
sips_quiet -s format heic "$WORK/land-clean.jpg" --out "$HERE/heic-landscape.heic"

sips_quiet -Z 2040 "$WORK/noodle-soup.jpg" --out "$WORK/port.jpg"
strip "$WORK/port.jpg" "$HERE/portrait-1536.jpg"
sips_quiet -s format heic "$HERE/portrait-1536.jpg" --out "$HERE/heic-portrait.heic"

# Portrait that is stored as landscape pixels with a 90 degree clockwise rotation box, as a phone held upright writes it.
# The pixels are turned counter-clockwise first and the JPEG's orientation 6 is what makes sips write the rotation box.
sips_quiet -r 270 "$HERE/portrait-1536.jpg" --out "$WORK/stored-landscape.jpg"
strip "$WORK/stored-landscape.jpg" "$WORK/stored-landscape-o6.jpg" 6
sips_quiet -s format heic "$WORK/stored-landscape-o6.jpg" --out "$HERE/heic-portrait-rotated.heic"

# 12 megapixel HEIC
sips_quiet -s format heic "$WORK/pasta.jpg" --out "$HERE/heic-12mp.heic"

# Display P3 and the sRGB image it was converted from
sips_quiet -Z 1200 "$WORK/salad.jpg" --out "$WORK/salad-small.jpg"
strip "$WORK/salad-small.jpg" "$HERE/wide-gamut-srgb.jpg"
sips_quiet --matchTo "$P3" "$HERE/wide-gamut-srgb.jpg" --out "$WORK/salad-p3.jpg"
strip "$WORK/salad-p3.jpg" "$HERE/wide-gamut-p3.jpg"
