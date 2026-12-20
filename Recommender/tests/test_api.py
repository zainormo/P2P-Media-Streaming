import sys
from pathlib import Path

import pytest
from fastapi import HTTPException

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import api
from api import MIN_RATINGS, RatingsRequest, UserRating, health, load_assets, recommend, recommend_from_ratings, similar


def test_health_reports_loaded_model_and_data():
    assert health()["movies"] == 1682


def test_known_user_gets_personalized_cards():
    result = recommend(1, n=7)
    assert result["type"] == "personalized"
    assert len(result["items"]) == 7
    assert {"poster_url", "genres", "year"} <= result["items"][0].keys()


def test_unknown_user_falls_back_to_popular():
    result = recommend(9999, n=6)
    assert result["type"] == "popular (new user)"
    assert len(result["items"]) == 6


def test_from_ratings_folds_in_five_items():
    request = RatingsRequest(
        ratings=[UserRating(item_id=i, rating=5 if i % 2 else 2) for i in range(1, 6)], n=8)
    result = recommend_from_ratings(request)["items"]
    assert len(result) == 8
    assert not ({1, 2, 3, 4, 5} & {row["item_id"] for row in result})


def test_free_video_genre_ratings_can_fold_in():
    request = RatingsRequest(ratings=[UserRating(genres=["Animation", "Comedy"], rating=5) for _ in range(5)], n=4)
    assert len(recommend_from_ratings(request)["items"]) == 4


def test_similar_keeps_minimum_rating_filter():
    data = load_assets()
    for item in similar(1, n=50):
        assert data["stats"].loc[item["item_id"], "count"] >= MIN_RATINGS


def test_health_explains_missing_model_files(monkeypatch, tmp_path):
    monkeypatch.setattr(api, "assets", None)
    monkeypatch.setattr(api, "DATA", tmp_path)
    with pytest.raises(HTTPException) as error:
        health()
    assert error.value.status_code == 503
    assert "Missing recommender files" in error.value.detail
