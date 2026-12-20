#!/usr/bin/env python3
"""Reproduce MovieLens 100K held-out RMSE and Precision@10 for three models."""
import argparse
from pathlib import Path

import joblib
import pandas as pd
from surprise import Dataset, KNNWithMeans, Reader
from surprise.accuracy import rmse

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Recommender" / "data"


def precision_at_10(actual, predictions):
    """Macro-averaged P@10; held-out ratings >=4 count as relevant."""
    users = {}
    for uid, iid, rating, estimate in predictions:
        bucket = users.setdefault(uid, {"truth": set(), "scored": []})
        if rating >= 4:
            bucket["truth"].add(iid)
        bucket["scored"].append((estimate, iid))
    values = []
    for bucket in users.values():
        top = {iid for _, iid in sorted(bucket["scored"], reverse=True)[:10]}
        values.append(len(top & bucket["truth"]) / 10)
    return sum(values) / len(values) if values else 0.0


def evaluate(name, values):
    error = rmse([(uid, iid, truth, estimate, None) for uid, iid, truth, estimate in values], verbose=False)
    return name, error, precision_at_10(None, values)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", default=str(ROOT / "docs" / "RECOMMENDER-EVALUATION.md"))
    args = parser.parse_args()
    train = pd.read_csv(DATA / "train.csv")
    test = pd.read_csv(DATA / "test.csv")
    model = joblib.load(DATA / "svd_model.pkl")
    trainset = Dataset.load_from_df(train[["user_id", "item_id", "rating"]], Reader(rating_scale=(1, 5))).build_full_trainset()
    knn = KNNWithMeans(k=40, sim_options={"name": "cosine", "user_based": False, "min_support": 2}, verbose=False)
    knn.fit(trainset)
    rows = []
    for row in test.itertuples(index=False):
        uid, iid, truth = int(row.user_id), int(row.item_id), float(row.rating)
        # IDs used by the existing serialized SVD model are the MovieLens IDs.
        svd_est = model.predict(uid, iid).est
        knn_est = knn.predict(uid, iid).est
        rows.append((uid, iid, truth, svd_est, knn_est))
    global_mean = float(train["rating"].mean())
    item_mean = train.groupby("item_id")["rating"].mean().to_dict()
    results = []
    results.append(evaluate("Global mean", [(u, i, r, global_mean) for u, i, r, _, _ in rows]))
    results.append(evaluate("Item mean", [(u, i, r, item_mean.get(i, global_mean)) for u, i, r, _, _ in rows]))
    results.append(evaluate("Item-based KNN (k=40)", [(u, i, r, k) for u, i, r, _, k in rows]))
    results.append(evaluate("SVD", [(u, i, r, s) for u, i, r, s, _ in rows]))
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    lines = ["# Recommender evaluation", "", "Reproduced on the checked-in MovieLens 100K train/test split with the local `train.csv`, `test.csv`, and serialized Surprise SVD model. RMSE uses every held-out rating. Precision@10 is macro-averaged over users on the held-out candidate set; a rating of 4 or 5 is relevant and the denominator is always 10. This is a reproducible offline comparison, not a claim about production recommendations or free-video matches.", "", f"Training ratings: {len(train)}; held-out ratings: {len(test)}; users evaluated: {test.user_id.nunique()}; relevant threshold: >= 4.", "", "| Model | RMSE | Precision@10 |", "|---|---:|---:"]
    lines += [f"| {name} | {error:.4f} | {precision:.4f} |" for name, error, precision in results]
    lines += ["", "Run `python scripts/evaluate_recommender.py` after installing `Recommender/requirements.txt`. The evaluation data and model are excluded from Git, so the local MovieLens data directory must be prepared first.", ""]
    output.write_text("\n".join(lines), encoding="utf-8")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
