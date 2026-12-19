# Stremix — P2P Media Streaming & AI Recommender System

A university semester project combining peer-to-peer chunk streaming (C# / ASP.NET Core / raw TCP sockets), custom data structures (Bloom filter, Min-Heap, rarest-first scheduler), a React web client, and a MovieLens-based SVD recommender (Python / FastAPI).

## Architecture Overview

```text
+------------------+       HTTP /api proxy        +--------------------+
|   Web (React)    | ---------------------------> |  Tracker (ASP.NET) |
|   Port 5173      |                              |  Port 5000         |
+--------+---------+                              |  - Auth (JWT/SQLite|
         |                                        |  - PeerRegistry    |
         |  HTTP /recommend, /popular, /similar   |  - SwarmService    |
         v                                        |  - MediaService    |
+------------------+                              |  - SignalR PeerHub |
| Recommender API  |                              +---------+----------+
| (FastAPI + SVD)  |                                        ^
| Port 8000        |                                        | Register /
+------------------+                                        | Heartbeat /
                                                            | Announce / Swarm
+------------------+   HTTP video stream (8090)   +---------+----------+
|  <video> player  | <--------------------------- |    Peer Worker     |
+------------------+                              |  TCP: 6881         |
                                                  |  Stream HTTP: 8090 |
                                                  +---------+----------+
                                                            ^
                                                            | Raw TCP chunks
                                                            | (512 KB, framed)
                                                            v
                                                  +--------------------+
                                                  |   Other Peers      |
                                                  |   TCP: 6882, ...   |
                                                  +--------------------+
```

### Repository Layout

- `src/Common` — shared DTO contracts (`Auth`, `Media`, `Peers`) and protocol constants (`ChunkSize = 524288` / 512 KB, `MessageType`).
- `src/Tracker` — ASP.NET Core minimal API tracker (SQLite + JWT auth, peer registry, swarm coordination, media catalog, SignalR hub).
- `src/Peer` — .NET worker host (`PeerListener` TCP server, `PeerConnection` TCP client, `ChunkStore`, `ChunkDownloader`, `SeedService`, `HeartbeatService`, HTTP `StreamServer`).
- `src/Web` — React + Vite frontend (`Landing`, `Login`, `Signup`, `Browse`, `Player`).
- `Recommender/` — Python FastAPI service backed by a trained Surprise SVD model and MovieLens 100K data (`Recommender/data`, gitignored).
- `tests/Peer.Tests`, `tests/Tracker.Tests` — xUnit test projects.

## Service Ports

| Service | Default Port | Notes |
| --- | ---: | --- |
| Tracker API + SignalR | `5000` | `http://localhost:5000` (proxied at `/api` by Vite) |
| Peer TCP chunk server | `6881` | Use `6882`, `6883`, ... for additional local peers |
| Peer HTTP StreamServer | `8090` | Use `8091`, `8092`, ... for additional local peers |
| Recommender API (FastAPI) | `8000` | `http://localhost:8000` (Swagger UI at `/docs`) |
| Web app (Vite dev server) | `5173` | `http://localhost:5173` |

## Prerequisites

- .NET SDK (targets `net8.0`; on machines with only .NET 9/10 runtimes installed, prefix `dotnet run` / `dotnet test` with `DOTNET_ROLL_FORWARD=Major`)
- Node.js + npm
- Python 3 (with `uvicorn`, `fastapi`, `joblib`, `numpy`, `pandas`, `scikit-surprise` in `.venv` or system Python)
- FFmpeg (for preparing sample videos)

## Running Every Service

### 1. Build & test the .NET solution
```bash
dotnet restore P2PStream.slnx
dotnet build P2PStream.slnx
DOTNET_ROLL_FORWARD=Major dotnet test P2PStream.slnx
```

### 2. Start the Tracker (port 5000)
```bash
DOTNET_ROLL_FORWARD=Major dotnet run --project src/Tracker
```

### 3. Start Peers (seeder on 6881/8090, leecher on 6882/8091)
```bash
# Terminal A — Seeder (peer-1)
DOTNET_ROLL_FORWARD=Major dotnet run --project src/Peer -- \
  --Peer:Id=peer-1 --Peer:Port=6881 --Peer:StreamPort=8090 --Peer:DataDir=data1 \
  --Peer:Seed:0:Id=sample --Peer:Seed:0:File=/path/to/sample.mp4

# Terminal B — Leecher (peer-2)
DOTNET_ROLL_FORWARD=Major dotnet run --project src/Peer -- \
  --Peer:Id=peer-2 --Peer:Port=6882 --Peer:StreamPort=8091 --Peer:DataDir=data2 \
  --Peer:Download:0=sample
```

### 4. Start the Recommender API (port 8000)
Requires `Recommender/data/` containing `svd_model.pkl`, `train.csv`, `posters.csv`, and `ml-100k/u.item`.
```bash
cd Recommender
python -m uvicorn api:app --reload
```

### 5. Start the Web Frontend (port 5173)
```bash
cd src/Web
npm install
npm run dev
```

To create a production build:
```bash
cd src/Web
npm run build
```

## Supported Media Format (Progressive Streaming)

HTML5 `<video>` can only start playback before the full file finishes downloading if the MP4 metadata (`moov` atom) is placed at the beginning of the file (`faststart`). Prepare sample MP4s with FFmpeg:

```bash
ffmpeg -i in.mp4 -c copy -movflags +faststart out.mp4
```

To generate a small test clip from scratch:

```bash
ffmpeg -f lavfi -i testsrc=duration=15:size=640x360:rate=30 \
  -c:v libopenh264 -b:v 1000k -pix_fmt yuv420p -movflags +faststart sample.mp4
```
*(Use `-c:v libx264` instead of `libopenh264` if your FFmpeg build includes x264.)*

`StreamServer` supports HTTP `Range` requests (`206 Partial Content`, `Accept-Ranges: bytes`, `Content-Range`, `Content-Length`, `416` for invalid ranges, and `503` + `Retry-After: 1` if a requested chunk has not arrived within `Peer:ChunkWaitSeconds`). Live buffering and peer stats are exposed at `GET http://localhost:8090/status/{mediaId}`.

## Notes

- Chunk size is standardized at **512 KB (`524288` bytes)** in `src/Common/Protocol/Constants.cs`.
- Do not commit secrets, API keys (set `TMDB_KEY` as an environment variable when running `Recommender/fetch_posters.py`), `.venv/`, `node_modules/`, `bin/`, `obj/`, or `Recommender/data/`.
