# Recommender evaluation

Reproduced on the checked-in MovieLens 100K train/test split with the local `train.csv`, `test.csv`, and serialized Surprise SVD model. RMSE uses every held-out rating. Precision@10 is macro-averaged over users on the held-out candidate set; a rating of 4 or 5 is relevant and the denominator is always 10. This is a reproducible offline comparison, not a claim about production recommendations or free-video matches.

Training ratings: 80000; held-out ratings: 20000; users evaluated: 940; relevant threshold: >= 4.

| Model | RMSE | Precision@10 |
|---|---:|---:
| Global mean | 1.1239 | 0.4370 |
| Item mean | 1.0210 | 0.5682 |
| Item-based KNN (k=40) | 0.9393 | 0.5759 |
| SVD | 0.9346 | 0.5718 |

Run `python scripts/evaluate_recommender.py` after installing `Recommender/requirements.txt`. The evaluation data and model are excluded from Git, so the local MovieLens data directory must be prepared first.
