# Phase 5: persistent catalog

## How it works

The tracker stores catalog items in SQLite. The seed file contains eight Blender open-movie entries and the MovieLens 100K titles, genre flags, release years, average training ratings, and precomputed poster URLs. `scripts/generate-catalog.py` regenerates that file from the local recommender data. On first startup, the tracker creates the table and loads the seed only when the table is empty.

The authenticated catalog supports list, title search, genre filtering, and item lookup. Writes require an Admin role; the login token receives that role only when the email matches the explicitly configured `Catalog:AdminEmail`. Manifests remain in their original anonymous endpoints and are kept in memory. They still provide verified chunk metadata, while the catalog metadata survives restarts.

Run `scripts/prepare-videos.sh` to download the eight Blender Foundation demo sources and remux them with streamable MP4 metadata. The script creates local files under `demo-videos/`, which is ignored by Git. Each output basename matches the catalog `VideoId` and can be passed to a Peer seed command. The metadata cards have no `VideoId` and should be labeled as having no demo video.

## What to tell your teacher

SQLite holds the browseable title catalog so metadata does not disappear when the tracker restarts. MovieLens gives the recommendation model stable numeric item IDs, while Blender open movies provide legal demo media for actual peer streaming. Posters are prepared from the local poster mapping, so the tracker never needs a TMDB key or a runtime TMDB request. The raw manifest endpoint remains separate from catalog metadata because the peer protocol needs exact file hashes and chunk sizes.
