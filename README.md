# Stremix — P2P Media Streaming & AI Recommender System

A demo-ready media catalog with account ratings, a MovieLens SVD recommender, and verified peer-to-peer video delivery. The code stays in the existing .NET module, React feature-folder, and FastAPI layout.

## Architecture and limits

The React browser talks to the Tracker API for account, catalog, and ratings data; to FastAPI for recommendation cards; and to the viewer's local Peer HTTP server for video. Each viewer must run the Peer app locally. Browsers cannot use this project's raw TCP chunk protocol, so the local Peer downloads SHA-256-verified chunks from other peers and serves the assembled stream over HTTP Range. Default local stream URL is `http://localhost:8090` and can be changed with `VITE_STREAM_URL`. This is not browser-to-browser WebRTC.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DEMO.md](docs/DEMO.md), and [docs/DSA.md](docs/DSA.md) for diagrams, demo steps, and data structure explanations.

## Prerequisites and one-time setup

- .NET 8 SDK. On the provided .NET 10-only machine, commands below set `DOTNET_ROLL_FORWARD=Major` to run the net8.0 projects.
- Node.js and npm.
- Python 3 with `Recommender/requirements.txt` installed. The recommender also requires local `Recommender/data/` files: `svd_model.pkl`, `train.csv`, `test.csv`, `posters.csv`, and `ml-100k/u.item`.
- `ffmpeg` for preparing demo videos.

```bash
DOTNET_ROLL_FORWARD=Major dotnet restore P2PStream.slnx
DOTNET_ROLL_FORWARD=Major dotnet build P2PStream.slnx
(cd src/Web && npm install)
python -m pip install -r Recommender/requirements.txt
scripts/prepare-videos.sh bbb
```

The catalog metadata is seeded by the tracker into SQLite on first startup. Poster and MovieLens metadata is included in `src/Tracker/Seed/catalog.json`. Video files remain local and are not committed.

## Start every service in VS Code

Open this folder in VS Code and run **Tasks: Run Task → Start All**. The compound task starts:

| Service | Port(s) | Task |
| --- | ---: | --- |
| Tracker API | 5000 | Tracker |
| Seeder Peer | TCP 6881, HTTP stream 8090 | Seeder Peer |
| Leecher Peer | TCP 6882, HTTP stream 8091 | Leecher Peer |
| Recommender | 8000 | Recommender API |
| Web | 5173 | Web |

The seeder task expects the prepared file `demo-videos/bbb.mp4`. The preparation script accepts any of the eight free catalog ids; no arguments downloads the full set. The Start All task sets `VITE_STREAM_URL` to `http://localhost:8091`, so the browser uses the leecher peer and receives chunks from the seeder. The general default is `http://localhost:8090`; both settings are documented in [src/Web/.env.example](src/Web/.env.example).

In a second terminal, create/reuse a local demo account and register the free-video entries:

```bash
DEMO_PASSWORD='choose-a-local-password' scripts/seed-demo.sh
```

The email defaults to `demo-admin@local.test` and must match `Catalog__AdminEmail` in `.vscode/tasks.json` so the login gets the admin role required for catalog seeding. The script does not store the password. Open `http://localhost:5173` and sign in with those credentials.

## Manual service startup

Run commands in separate terminals; the Peer working directory matters because it reads `appsettings.json` there.

```bash
# Tracker
(cd src/Tracker && DOTNET_ROLL_FORWARD=Major dotnet run --no-build -- --urls http://localhost:5000)

# Seeder (after scripts/prepare-videos.sh)
(cd src/Peer && DOTNET_ROLL_FORWARD=Major dotnet run --no-build -- \
  --Peer:Id=seed-a --Peer:Host=127.0.0.1 --Peer:Port=6881 --Peer:StreamPort=8090 \
  --Peer:DataDir=demo-data/seed-a --Peer:Seed:0:Id=bbb \
  --Peer:Seed:0:File="$PWD/../../demo-videos/bbb.mp4")

# Leecher
(cd src/Peer && DOTNET_ROLL_FORWARD=Major dotnet run --no-build -- \
  --Peer:Id=leecher-b --Peer:Host=127.0.0.1 --Peer:Port=6882 --Peer:StreamPort=8091 \
  --Peer:DataDir=demo-data/leecher-b --Peer:Download:0=bbb)

# Recommender and Web
(cd Recommender && python -m uvicorn api:app --host 127.0.0.1 --port 8000)
(cd src/Web && npm run dev -- --host 127.0.0.1)
```

## Verification

```bash
DOTNET_ROLL_FORWARD=Major dotnet build P2PStream.slnx
DOTNET_ROLL_FORWARD=Major dotnet test P2PStream.slnx
(cd src/Web && npm test && npm run build)
pytest -q
python scripts/benchmark.py
python scripts/evaluate_recommender.py
```

The benchmark writes measured local peer/HTTP baseline values to `docs/benchmarks.csv` and `docs/benchmarks.md`. The recommender script writes held-out MovieLens RMSE and Precision@10 to `docs/RECOMMENDER-EVALUATION.md`.

## Troubleshooting

- **.NET runtime says net8.0 is missing:** run commands with `DOTNET_ROLL_FORWARD=Major` as above; `global.json` is not required.
- **Peer settings ignored or seed file missing:** launch from `src/Peer` or pass every setting as a CLI argument. Confirm `demo-videos/bbb.mp4` exists after running `scripts/prepare-videos.sh`.
- **Catalog appears empty:** the tracker seeds SQLite on first startup from `src/Tracker/Seed/catalog.json`. Stop the tracker and remove only its local `stremix.db` if it predates catalog seeding, then restart. Re-run `scripts/seed-demo.sh` for demo video catalog entries.
- **Login works but catalog seeding gets 403:** set `DEMO_EMAIL` to the same value as the tracker's `Catalog__AdminEmail` and restart the tracker before running the script.
- **Player says local Peer is offline:** start the Peer task, check `http://localhost:8090/status/bbb`, then use Retry in the player. Use the leecher stream port only when `VITE_STREAM_URL` points to it.
- **Recommendations unavailable:** check `http://localhost:8000/health` and ensure the local model/data files exist. A user with no ratings gets the Popular fallback.

## Free demo media and catalog rules

Only Blender open movies and other legally free/public-domain sources belong in the video catalog. `scripts/prepare-videos.sh` downloads Blender open movies and remuxes with `ffmpeg -c copy -movflags +faststart`; it documents the `bbb` media ID mapping. MovieLens entries and TMDB poster images are recommendation metadata; entries without a video clearly show “Demo: no video available”. The UI includes the required TMDB attribution.

## Known limitations and future work

- WebRTC would be needed for peers inside browsers; this project currently requires each viewer to run a local Peer process.
- NAT traversal and encrypted peer transport are not implemented.
- The SVD model is trained on MovieLens data. New website ratings are stored, but model retraining is a manual, documented step rather than a nightly pipeline.
- The SQLite-backed catalog and local demo setup target a single-machine course demonstration, not production-scale deployment.
