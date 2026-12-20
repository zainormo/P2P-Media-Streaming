# Phase 9: evaluation and benchmarks

`scripts/benchmark.py` creates isolated local tracker and peer groups, measures the tracker start-to-ready delay, direct peer chunk round-trip latency, transfer completion time, tracker HTTP request count, and verified bytes read from seeders. It runs one seeder with 1, 3, and 5 concurrent leechers over the same 20-chunk file. A local HTTP Range server serves the identical payload as the client-server baseline. A separate 120-chunk run kills one of two seeders after the first verified chunk and records the peer's reroute log duration. The script writes raw values to `docs/benchmarks.csv` and a readable table to `docs/benchmarks.md`.

Run after building the solution:

```sh
DOTNET_ROLL_FORWARD=Major dotnet build P2PStream.slnx
python scripts/benchmark.py
```

The benchmark is local-loopback and measures this machine's process and storage costs. The HTTP baseline is intentionally a small plain Range server; it does not model a production CDN. Values in `benchmarks.md` are measurements, not theoretical speedup claims.

`scripts/evaluate_recommender.py` compares global-mean, item-mean, item-based KNN, and the saved SVD model on the MovieLens 100K train/test split. It reports held-out RMSE and macro Precision@10 (rating >=4, denominator 10, held-out candidates only) in `docs/RECOMMENDER-EVALUATION.md`. The local data and model are ignored by Git, so results require those files from the documented setup.
