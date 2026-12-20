# Demo checklist and 6-minute walkthrough

## Before the demo

1. Install .NET 8 SDK (or use .NET 10 with the configured `DOTNET_ROLL_FORWARD=Major`), Node/npm, Python dependencies, and FFmpeg.
2. Prepare the recommender assets in `Recommender/data/` (they are intentionally gitignored): `svd_model.pkl`, `train.csv`, `test.csv`, `posters.csv`, and `ml-100k/u.item`.
3. Run `DOTNET_ROLL_FORWARD=Major dotnet build P2PStream.slnx` and `npm install` in `src/Web`.
4. Download and prepare the small Blender Big Buck Bunny demo with `scripts/prepare-videos.sh bbb` (or the full sample set with no ids). Confirm `demo-videos/bbb.mp4` exists.
5. Open the repo in VS Code and run **Tasks: Run Task → Start All**. The task starts the tracker, two peers, recommender, and web app.
6. In a terminal, run `DEMO_PASSWORD='your-local-demo-password' scripts/seed-demo.sh`. It creates/reuses the demo account and registers the free-video catalog entries. No password is stored in the repository.
7. Open `http://localhost:5173`; login with `demo-admin@local.test` and the password used above.

## Walkthrough (about 6 minutes)

1. **Landing (30 sec):** show the dark catalog landing and sign-up entry point.
2. **Onboarding (60 sec):** sign in with a new account and rate five MovieLens titles; explain ratings are stored under the authenticated tracker user.
3. **Browse (90 sec):** show hero, horizontal rows, search, list, and ratings. Explain known users get SVD predictions from their saved ratings; unrated users see Popular. Posters are catalog metadata.
4. **Details and playback (120 sec):** open the Big Buck Bunny demo entry and play it. The browser gets HTTP Range data from the local peer at port 8090; the peer downloads and verifies chunks over TCP from port 6881. Show the buffer/chunk and peer status panel and seek.
5. **Peer resilience (60 sec):** with Start All, the browser uses the leecher stream at port 8091 while the seeder serves chunks from port 6881. Point to the `Verified chunk ... from seed-a` log and the measured `Rerouted ... in ... ms` dropout case in `docs/benchmarks.md`. The benchmark script reproduces this by killing a seeder after transfer starts.
6. **Close (30 sec):** note the constraints: a local Peer process is required, catalog entries without `VideoId` have no video, and the saved MovieLens model needs a manual retraining step to learn from newer ratings.

If startup services do not respond, use the exact curl commands in the README troubleshooting section. The browser player has a retry button when its local Peer stream server is not available.
