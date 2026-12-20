#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="${DEMO_VIDEO_DIR:-$ROOT/demo-videos}"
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
requested=("$@")
if [[ ${#requested[@]} -eq 0 ]]; then
  requested=(bbb bbb-hfr sintel sintel-teaser tears-of-steel tos-teaser caminandes elephants-dream)
fi
for id in "${requested[@]}"; do
  case "$id" in
    bbb) prepare bbb "https://download.blender.org/demo/movies/BBB/bbb_sunflower_1080p_30fps_normal.mp4.zip" ;;
    bbb-hfr) prepare bbb-hfr "https://download.blender.org/demo/movies/BBB/bbb_sunflower_1080p_60fps_normal.mp4.zip" ;;
    sintel) prepare sintel "https://download.blender.org/demo/movies/Sintel.2010.720p.mkv.zip" ;;
    sintel-teaser) prepare sintel-teaser "https://download.blender.org/demo/movies/sintel-hd.avi.zip" ;;
    tears-of-steel) prepare tears-of-steel "https://download.blender.org/demo/movies/ToS/tears_of_steel_720p.mov" ;;
    tos-teaser) prepare tos-teaser "https://download.blender.org/demo/movies/tears-of-steel_teaser.mp4.zip" ;;
    caminandes) prepare caminandes "https://download.blender.org/demo/movies/caminandes_gran_dillama.mp4.zip" ;;
    elephants-dream) prepare elephants-dream "https://download.blender.org/demo/movies/elephantsdream_teaser.mp4.zip" ;;
    *) echo "Unknown free-video catalog id: $id" >&2; exit 2 ;;
  esac
done

echo "Prepared demo files in $OUT:"
for id in "${requested[@]}"; do printf '  %s.mp4 -> catalog id %s\n' "$id" "$id"; done
echo "All sources are Blender Foundation open-movie releases. Preserve their attribution when redistributing prepared copies."
