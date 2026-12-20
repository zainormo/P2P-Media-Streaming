# Architecture

## Runtime layout

```mermaid
flowchart LR
  Browser[React browser :5173] -->|JWT catalog, ratings, progress| Tracker[ASP.NET Core tracker :5000]
  Browser -->|HTTP recommend/search| Rec[FastAPI + Surprise SVD :8000]
  Browser -->|HTTP Range video| Local[Viewer's local Peer HTTP :8090]
  Local -->|manifest, heartbeat, swarm| Tracker
  Local -->|framed TCP chunks| Seed[Seeder Peer TCP :6881]
  Local -->|verified chunks| Store[Local ChunkStore]
  Seed -->|manifest + heartbeat| Tracker
  Admin[seed-demo.sh] -->|register, login, seed catalog| Tracker
```

Browsers cannot open the project's raw TCP peer protocol. A viewer must run the Peer application locally; the browser's `<video>` element requests an HTTP Range stream from `http://localhost:8090` (configurable through `VITE_STREAM_URL`). The peer obtains chunks from remote peers over TCP and serves verified bytes locally. This is a localhost desktop demo architecture, not a browser-only P2P product.

## Join and announce

```mermaid
sequenceDiagram
  participant Peer
  participant Tracker
  participant DB as SQLite
  Peer->>Peer: Read settings and import configured seed files
  Peer->>Tracker: POST manifest (SHA-256 chunk hashes)
  Peer->>Tracker: POST peer heartbeat (every 30 s)
  Peer->>Tracker: POST swarm announce (Bloom filter)
  Tracker->>DB: Load catalog/ratings as needed
  Tracker-->>Peer: Manifest and current peer list
```

## Request and verify a chunk

```mermaid
sequenceDiagram
  participant L as Leecher
  participant T as Tracker
  participant S as Seeder
  participant C as ChunkStore
  L->>T: GET manifest and swarm
  L->>L: Scheduler chooses rarest chunk in playback window
  L->>S: TCP ChunkRequest(mediaId, index)
  S-->>L: ChunkResponse(length, bytes)
  L->>L: SHA-256 bytes and compare with manifest
  alt Hash matches
    L->>C: Persist chunk
  else Hash differs
    L->>L: Discard and request another peer
  end
```

## Failover

```mermaid
sequenceDiagram
  participant L as Leecher
  participant A as Seeder A
  participant B as Seeder B
  L->>A: Request selected chunk
  A--xL: timeout or connection failure
  L->>L: Cool A down for 10 s
  L->>B: Retry the same chunk
  B-->>L: Chunk bytes
  L->>L: Verify SHA-256 and log reroute duration
```

## Recommendation request

```mermaid
sequenceDiagram
  participant UI as Browser
  participant T as Tracker
  participant R as Recommender
  UI->>T: GET /api/ratings/me (JWT)
  T-->>UI: This user's saved ratings
  UI->>R: POST /recommend/from-ratings (MovieLens IDs and ratings)
  R-->>UI: Ranked unseen MovieLens cards
  Note over UI,R: Free demo videos can supply genres as a cold-start hint
  UI->>R: GET /popular when a user has no saved ratings
  R-->>UI: Popular MovieLens cards
```

## Main classes

```mermaid
classDiagram
  class PeerListener
  class SeedService
  class ChunkDownloader
  class ChunkStore
  class ChunkScheduler
  class BloomFilter
  class MinHeap
  class TrackerClient
  class SwarmService
  class PeerRegistry
  class MediaService
  class RatingService
  class AppDbContext
  PeerListener --> ChunkStore
  SeedService --> ChunkStore
  SeedService --> TrackerClient
  ChunkDownloader --> TrackerClient
  ChunkDownloader --> ChunkStore
  ChunkDownloader --> ChunkScheduler
  ChunkDownloader --> BloomFilter
  ChunkScheduler --> MinHeap
  TrackerClient --> SwarmService
  SwarmService --> PeerRegistry
  MediaService --> AppDbContext
  RatingService --> AppDbContext
```

## Use cases

```mermaid
flowchart LR
  Viewer((Viewer))
  Admin((Demo admin))
  LocalPeer((Local Peer process))
  Viewer --> Browse[Browse catalog]
  Viewer --> Rate[Rate titles]
  Viewer --> Recommend[Get recommendations]
  Viewer --> Watch[Watch and seek]
  LocalPeer --> Watch
  Admin --> Seed[Register free demo catalog]
  Admin --> Manage[Seed catalog entries]
```

## Service responsibilities

- **Tracker** owns JWT identity, persistent media metadata and ratings, in-memory manifests, and expiring peer swarms.
- **Peer** owns local chunks, chunk hashing, scheduling, TCP upload/download, and the HTTP Range stream endpoint.
- **Recommender** loads MovieLens data and the saved SVD model, then returns recommendation cards. Website ratings are not automatically used to retrain that model.
- **Web** stores auth token, local watch progress, and My List in browser storage; it calls the tracker for account-scoped ratings and the recommender for cards.
