# Phase 4: peer failover and swarm expiry

## How it works

The tracker timestamps each peer announcement and removes entries older than `Swarm:ExpirySeconds` (90 seconds by default). A hosted cleanup task checks both swarm announcements and the peer registry every 30 seconds. Peers heartbeat every 30 seconds.

The downloader gives each TCP connection a configurable connect timeout and read timeout (`Peer:ConnectTimeoutMs` and `Peer:ReadTimeoutMs`, both 1500 ms by default). A failed peer is skipped for 10 seconds. The current chunk stays pending and is tried from another advertised peer; successful fallback is logged with the failed peer, next peer, and elapsed milliseconds. Every accepted chunk is still checked against its SHA-256 manifest hash.

## What to tell your teacher

The tracker is a small in-memory directory, so it expires stale availability records rather than storing peer liveness in the media database. The leecher asks the tracker for peers, then connects directly to a peer over TCP. If a peer disappears, bounded timeouts let the leecher switch sources without waiting for the old socket indefinitely. SHA-256 verification means a fallback peer cannot silently supply corrupted data.

The appsettings seed list is empty by default. Pass `Peer:Seed` and `Peer:Download` through command-line configuration when starting demo peers.
