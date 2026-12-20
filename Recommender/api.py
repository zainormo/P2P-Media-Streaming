from pathlib import Path
import joblib
import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware

DATA = Path(__file__).parent / "data"
MIN_RATINGS = 20  # ignore movies with too few ratings (unreliable vectors)

# ---- load everything once, when the server starts ----
model = joblib.load(DATA / "svd_model.pkl")
train = pd.read_csv(DATA / "train.csv")
movies = pd.read_csv(DATA / "ml-100k" / "u.item", sep="|", encoding="latin-1",
                     usecols=[0, 1], names=["item_id", "title"]).set_index("item_id")

all_items = list(movies.index)
seen_by_user = train.groupby("user_id")["item_id"].apply(set).to_dict()

stats = train.groupby("item_id")["rating"].agg(["mean", "count"])
popular_ids = (stats[stats["count"] >= 50]
               .sort_values("mean", ascending=False).index.tolist())
posters = pd.read_csv(DATA / "posters.csv").set_index("item_id")["poster_path"]

stats = train.groupby("item_id")["rating"].agg(["mean", "count"])
popular_ids = (stats[stats["count"] >= 50]
               .sort_values("mean", ascending=False).index.tolist())

posters = pd.read_csv(DATA / "posters.csv").set_index("item_id")["poster_path"]


def card(item_id, predicted=None):
    ...

def card(item_id, predicted=None):
    path = posters.get(item_id)
    return {
        "item_id": int(item_id),
        "title": movies.loc[item_id, "title"],
        "avg_rating": round(float(stats.loc[item_id, "mean"]), 2) if item_id in stats.index else None,
        "predicted": round(float(predicted), 2) if predicted is not None else None,
        "poster_url": f"https://image.tmdb.org/t/p/w342{path}" if pd.notna(path) else None,
    }


app = FastAPI(title="P2P Recommender API")

# lets your website (different port) call this API
app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"])


@app.get("/")
def root():
    return {"message": "P2P Recommender API is running", "docs": "/docs"}


@app.get("/health")
def health():
    return {"status": "ok", "movies": len(all_items), "users": len(seen_by_user)}


@app.get("/popular")
def popular(n: int = 10):
    return [card(i) for i in popular_ids[:n]]


@app.get("/recommend/{user_id}")
def recommend(user_id: int, n: int = 10):
    if n < 1 or n > 50:
        raise HTTPException(400, "n must be between 1 and 50")

    # cold start: unknown user -> popular movies
    if user_id not in seen_by_user:
        return {"user_id": user_id, "type": "popular (new user)",
                "items": [card(i) for i in popular_ids[:n]]}

    seen = seen_by_user[user_id]
    scored = [(model.predict(user_id, i).est, i) for i in all_items if i not in seen]
    scored.sort(reverse=True)
    return {"user_id": user_id, "type": "personalized",
            "items": [card(i, p) for p, i in scored[:n]]}


@app.get("/similar/{item_id}")
def similar(item_id: int, n: int = 10):
    """Movies whose SVD item vector is closest to this movie (cosine similarity)."""
    ts = model.trainset
    try:
        inner = ts.to_inner_iid(item_id)
    except ValueError:
        raise HTTPException(404, "Movie not in the training data")

    q = model.qi
    norms = np.linalg.norm(q, axis=1) + 1e-9
    sims = (q @ q[inner]) / (norms * norms[inner])

    results = []
    for j in sims.argsort()[::-1][1:]:
        raw = int(ts.to_raw_iid(j))
        if raw in stats.index and stats.loc[raw, "count"] >= MIN_RATINGS:
            results.append(card(raw))
        if len(results) == n:
            break
    return results