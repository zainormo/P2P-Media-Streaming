#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="${1:-$ROOT/demo-videos}"
mkdir -p "$OUT"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

prepare() {
  local id="$1" url="$2" archive="$TMP/$1.download" source
  echo "Preparing $id"
  curl -fL --retry 3 "$url" -o "$archive"
  if [[ "$url" == *.zip ]]; then
    unzip -oq "$archive" -d "$TMP/$id"
    source="$(find "$TMP/$id" -type f \( -iname '*.mp4' -o -iname '*.mkv' -o -iname '*.mov' -o -iname '*.avi' \) -print -quit)"
  else
    source="$archive"
  fi
  if [[ -z "${source:-}" || ! -f "$source" ]]; then
    echo "No supported movie file found in download for $id" >&2
    return 1
  fi
  ffmpeg -nostdin -y -i "$source" -c copy -movflags +faststart "$OUT/$id.mp4"
}

# Blender Foundation open-movie downloads. Item ids match Tracker/Seed/catalog.json.
prepare bbb "https://download.blender.org/peach/bigbuckbunny_movies/BigBuckBunny_320x180.mp4"
prepare bbb-hfr "https://download.blender.org/demo/movies/BBB/bbb_sunflower_1080p_30fps_normal.mp4.zip"
prepare sintel "https://download.blender.org/demo/movies/Sintel.2010.720p.mkv.zip"
prepare sintel-teaser "https://download.blender.org/demo/movies/sintel-hd.avi.zip"
prepare tears-of-steel "https://download.blender.org/demo/movies/ToS/tears_of_steel_720p.mov"
prepare tos-teaser "https://download.blender.org/demo/movies/tears-of-steel_teaser.mp4.zip"
prepare caminandes "https://download.blender.org/demo/movies/caminandes_gran_dillama.mp4.zip"
prepare elephants-dream "https://download.blender.org/demo/movies/elephantsdream_teaser.mp4.zip"

cat <<EOF
Prepared demo files in $OUT:
  bbb.mp4                 -> catalog id bbb
  bbb-hfr.mp4             -> catalog id bbb-hfr
  sintel.mp4              -> catalog id sintel
  sintel-teaser.mp4       -> catalog id sintel-teaser
  tears-of-steel.mp4      -> catalog id tears-of-steel
  tos-teaser.mp4          -> catalog id tos-teaser
  caminandes.mp4          -> catalog id caminandes
  elephants-dream.mp4     -> catalog id elephants-dream

All sources are Blender Foundation open-movie releases. Review each source's
license and preserve its attribution when redistributing prepared copies.
EOF
