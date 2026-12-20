from pathlib import Path
import os

import joblib
import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException, Query
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel, Field

DATA = Path(__file__).parent / "data"
MIN_RATINGS = 20
GENRES = ["unknown", "Action", "Adventure", "Animation", "Children", "Comedy", "Crime",
          "Documentary", "Drama", "Fantasy", "Film-Noir", "Horror", "Musical", "Mystery",
          "Romance", "Sci-Fi", "Thriller", "War", "Western"]
assets = None
asset_error = None


def load_assets():
    global assets, asset_error
    if assets is not None:
        return assets
    required = [DATA / "svd_model.pkl", DATA / "train.csv", DATA / "posters.csv", DATA / "ml-100k" / "u.item"]
    missing = [str(path) for path in required if not path.is_file()]
    if missing:
        asset_error = "Missing recommender files: " + ", ".join(missing)
        raise HTTPException(503, asset_error)
    try:
        model = joblib.load(required[0])
        train = pd.read_csv(required[1])
        raw = pd.read_csv(required[3], sep="|", encoding="latin-1", header=None)
        movies = raw[[0, 1, 2] + list(range(5, 24))].copy()
        movies.columns = ["item_id", "title", "release", *GENRES]
        movies["year"] = pd.to_datetime(movies["release"], format="%d-%b-%Y", errors="coerce").dt.year
        movies["genres"] = movies[GENRES[1:]].apply(
            lambda row: [genre for genre, flag in zip(GENRES[1:], row) if flag == 1], axis=1)
        movies = movies.set_index("item_id")
        posters = pd.read_csv(required[2]).set_index("item_id")["poster_path"]
        stats = train.groupby("item_id")["rating"].agg(["mean", "count"])
        seen = train.groupby("user_id")["item_id"].apply(set).to_dict()
        popular = (stats[stats["count"] >= 20].sort_values("mean", ascending=False).index.tolist())
        assets = {"model": model, "train": train, "movies": movies, "posters": posters,
                  "stats": stats, "seen": seen, "popular": popular, "items": list(movies.index)}
        asset_error = None
        return assets
    except HTTPException:
        raise
    except Exception as exc:
        asset_error = f"Could not load recommender model or data: {exc}"
        raise HTTPException(503, asset_error) from exc


def card(data, item_id, predicted=None):
    movie = data["movies"].loc[item_id]
    path = data["posters"].get(item_id)
    rating = data["stats"].loc[item_id, "mean"] if item_id in data["stats"].index else None
    return {
        "item_id": int(item_id),
        "title": movie["title"],
        "year": int(movie["year"]) if pd.notna(movie["year"]) else None,
        "genres": movie["genres"],
        "avg_rating": round(float(rating), 2) if pd.notna(rating) else None,
        "predicted": round(float(predicted), 2) if predicted is not None else None,
        "poster_url": f"https://image.tmdb.org/t/p/w342{path}" if pd.notna(path) else None,
    }


def valid_n(n):
    if n < 1 or n > 50:
        raise HTTPException(400, "n must be between 1 and 50")


class UserRating(BaseModel):
    item_id: int | None = Field(default=None, ge=1)
    rating: float = Field(ge=1, le=5)
    genres: list[str] = Field(default_factory=list, max_length=20)


class RatingsRequest(BaseModel):
    ratings: list[UserRating] = Field(min_length=1, max_length=500)
    n: int = Field(default=10, ge=1, le=50)


app = FastAPI(title="P2P Recommender API")
origins = [origin.strip() for origin in os.getenv("WEB_ORIGINS", "http://localhost:5173,http://127.0.0.1:5173").split(",") if origin.strip()]
app.add_middleware(CORSMiddleware, allow_origins=origins, allow_methods=["GET", "POST"], allow_headers=["Content-Type"])


@app.get("/")
def root():
    return {"message": "P2P Recommender API is running", "docs": "/docs"}


@app.get("/health")
def health():
    data = load_assets()
    return {"status": "ok", "movies": len(data["items"]), "users": len(data["seen"])}


@app.get("/popular")
def popular(n: int = Query(default=10, ge=1, le=50)):
    data = load_assets()
    return [card(data, item_id) for item_id in data["popular"][:n]]


@app.get("/recommend/{user_id}")
def recommend(user_id: int, n: int = Query(default=10, ge=1, le=50)):
    data = load_assets()
    if user_id not in data["seen"]:
        return {"user_id": user_id, "type": "popular (new user)", "items": [card(data, item_id) for item_id in data["popular"][:n]]}
    seen = data["seen"][user_id]
    scored = [(data["model"].predict(user_id, item_id).est, item_id)
              for item_id in data["items"] if item_id not in seen]
    scored.sort(reverse=True)
    return {"user_id": user_id, "type": "personalized", "items": [card(data, item_id, score) for score, item_id in scored[:n]]}


@app.post("/recommend/from-ratings")
def recommend_from_ratings(request: RatingsRequest):
    data = load_assets()
    ts = data["model"].trainset
    known = {}
    factor_rows = []
    for rating in request.ratings:
        if rating.item_id is not None:
            if rating.item_id not in data["movies"].index:
                raise HTTPException(400, f"Unknown MovieLens item_id: {rating.item_id}")
            known[rating.item_id] = rating.rating
            try:
                inner = ts.to_inner_iid(rating.item_id)
            except ValueError:
                continue
            factor_rows.append((data["model"].qi[inner], rating.rating - ts.global_mean - data["model"].bi[inner]))
        elif rating.genres:
            matching = [item_id for item_id in data["items"]
                        if any(g.casefold() == wanted.casefold() for wanted in rating.genres
                               for g in data["movies"].loc[item_id, "genres"])]
            inners = []
            for item_id in matching:
                try: inners.append(ts.to_inner_iid(item_id))
                except ValueError: continue
            if inners:
                factor = np.mean(data["model"].qi[inners], axis=0)
                item_bias = float(np.mean(data["model"].bi[inners]))
                factor_rows.append((factor, rating.rating - ts.global_mean - item_bias))
        else:
            raise HTTPException(400, "Each rating needs an item_id or a genre list")
    factors = [row[0] for row in factor_rows]
    residuals = [row[1] for row in factor_rows]
    if len(factors) < 1:
        raise HTTPException(400, "At least one rated item must exist in the SVD training data")
    q = np.asarray(factors)
    y = np.asarray(residuals)
    user_vector = np.linalg.solve(q.T @ q + np.eye(q.shape[1]) * 5.0, q.T @ y)
    predictions = []
    for item_id in data["items"]:
        if item_id in known:
            continue
        try:
            inner = ts.to_inner_iid(item_id)
        except ValueError:
            continue
        score = ts.global_mean + data["model"].bi[inner] + user_vector @ data["model"].qi[inner]
        predictions.append((float(score), item_id))
    predictions.sort(reverse=True)
    return {"type": "from-ratings", "items": [card(data, item_id, score) for score, item_id in predictions[:request.n]]}


@app.get("/similar/{item_id}")
def similar(item_id: int, n: int = Query(default=10, ge=1, le=50)):
    data = load_assets()
    ts = data["model"].trainset
    try:
        inner = ts.to_inner_iid(item_id)
    except ValueError:
        raise HTTPException(404, "Movie not in the training data")
    q = data["model"].qi
    norms = np.linalg.norm(q, axis=1) + 1e-9
    sims = (q @ q[inner]) / (norms * norms[inner])
    results = []
    for j in sims.argsort()[::-1]:
        raw_id = int(ts.to_raw_iid(int(j)))
        if raw_id == item_id or raw_id not in data["stats"].index:
            continue
        if data["stats"].loc[raw_id, "count"] < MIN_RATINGS:
            continue
        results.append(card(data, raw_id))
        if len(results) == n:
            break
    return results


@app.get("/genres/{genre}/top")
def genre_top(genre: str, n: int = Query(default=10, ge=1, le=50)):
    data = load_assets()
    genre = genre.strip().casefold()
    rows = [item_id for item_id in data["popular"]
            if any(value.casefold() == genre for value in data["movies"].loc[item_id, "genres"])]
    return [card(data, item_id) for item_id in rows[:n]]


@app.get("/search")
def search(q: str = Query(min_length=1, max_length=100), n: int = Query(default=20, ge=1, le=50)):
    data = load_assets()
    q = q.strip()
    if not q:
        raise HTTPException(400, "q must not be blank")
    ids = [item_id for item_id in data["items"] if q.casefold() in data["movies"].loc[item_id, "title"].casefold()]
    return [card(data, item_id) for item_id in ids[:n]]


@app.get("/catalog/{item_id}")
def catalog(item_id: int):
    data = load_assets()
    if item_id not in data["movies"].index:
        raise HTTPException(404, "Movie not found")
    return card(data, item_id)
