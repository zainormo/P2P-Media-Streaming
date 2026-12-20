# Phase 8: tests

The xUnit suite covers Bloom filter false negatives and false positives, MinHeap order, the playback window and rarest-first scheduler, SHA-256 rejection, chunk-store import/read, protocol framing, transfer retry after a corrupt chunk, fake-clock swarm expiry, SQLite catalog search/detail, endpoint mapping, and per-user rating upserts.

The Web project uses Node's built-in test runner rather than adding a second UI test framework. Its five focused tests cover recommender-card mapping, live search, continue-watching progress, rating-to-recommender mapping, and onboarding count logic. Run `dotnet test P2PStream.slnx`, `pytest`, and `npm test` from their relevant directories; `npm run build` checks the UI bundle.
