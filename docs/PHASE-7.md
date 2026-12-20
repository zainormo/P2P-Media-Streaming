# Phase 7: Netflix-style web experience

## How it works

After login, accounts with fewer than five saved MovieLens ratings go to onboarding. The user rates five catalog cards and the tracker stores each rating. Browse asks the recommender for fold-in recommendations, popular titles, and genre rows. Ratings on the free video cards can contribute their genres as item-factor prototypes, so those ratings also influence the SVD fold-in without pretending that a Blender film is a MovieLens item.

Browse shows a featured title, horizontal catalog rows, search results, rating details, a local My List, and continue-watching progress in browser storage. Free demo titles open the local Peer HTTP stream. MovieLens-only titles clearly show that the demo has no video. The player polls `/status/{videoId}`, displays chunks, peers, hash mismatches, and Bloom false positives, and lets the user retry when the local Peer app is unavailable.

## What to tell your teacher

The browser talks HTTP to the tracker and recommender. It does not implement raw TCP or WebRTC. The local Peer worker is the bridge: other peers send it chunks over TCP, and the browser's video element requests HTTP Range data from that worker at `http://localhost:8090` by default. This design is limited to viewers who run the Peer app on the same computer; NAT traversal and in-browser peers remain future work.
