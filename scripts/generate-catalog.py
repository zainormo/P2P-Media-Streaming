#!/usr/bin/env python3
"""Build the committed tracker seed catalog from MovieLens 100K + poster paths."""
import csv
import json
from collections import defaultdict
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Recommender" / "data"
OUT = ROOT / "src" / "Tracker" / "Seed" / "catalog.json"
GENRE_NAMES = ["unknown", "Action", "Adventure", "Animation", "Children", "Comedy", "Crime",
               "Documentary", "Drama", "Fantasy", "Film-Noir", "Horror", "Musical", "Mystery",
               "Romance", "Sci-Fi", "Thriller", "War", "Western"]

VIDEOS = [
    {"id": "bbb", "title": "Big Buck Bunny", "year": 2008, "genres": ["Animation", "Comedy"], "videoId": "bbb"},
    {"id": "bbb-hfr", "title": "Big Buck Bunny: High Frame Rate", "year": 2014, "genres": ["Animation", "Comedy"], "videoId": "bbb-hfr"},
    {"id": "sintel", "title": "Sintel", "year": 2010, "genres": ["Animation", "Adventure", "Fantasy"], "videoId": "sintel"},
    {"id": "sintel-teaser", "title": "Sintel: Open Movie Preview", "year": 2010, "genres": ["Animation", "Adventure"], "videoId": "sintel-teaser"},
    {"id": "tears-of-steel", "title": "Tears of Steel", "year": 2012, "genres": ["Sci-Fi", "Action"], "videoId": "tears-of-steel"},
    {"id": "tos-teaser", "title": "Tears of Steel: Preview", "year": 2012, "genres": ["Sci-Fi", "Action"], "videoId": "tos-teaser"},
    {"id": "caminandes", "title": "Caminandes: Gran Dillama", "year": 2013, "genres": ["Animation", "Comedy"], "videoId": "caminandes"},
    {"id": "elephants-dream", "title": "Elephants Dream: Preview", "year": 2006, "genres": ["Animation", "Fantasy"], "videoId": "elephants-dream"},
]

def main():
    posters = {}
    with (DATA / "posters.csv").open(encoding="utf-8", newline="") as f:
        posters = {int(row["item_id"]): row["poster_path"] for row in csv.DictReader(f) if row["poster_path"]}
    ratings = defaultdict(list)
    with (DATA / "train.csv").open(encoding="utf-8", newline="") as f:
        for row in csv.DictReader(f):
            ratings[int(row["item_id"])].append(float(row["rating"]))

    items = list(VIDEOS)
    with (DATA / "ml-100k" / "u.item").open(encoding="latin-1") as f:
        for line in f:
            fields = line.rstrip("\n").split("|")
            item_id, title = int(fields[0]), fields[1]
            release = fields[2]
            year = None
            if release:
                try: year = datetime.strptime(release, "%d-%b-%Y").year
                except ValueError: pass
            genres = [name for name, flag in zip(GENRE_NAMES, fields[5:24]) if flag == "1" and name != "unknown"]
            poster = posters.get(item_id)
            scores = ratings[item_id]
            items.append({
                "id": f"ml-{item_id}", "title": title, "description": "MovieLens 100K catalog metadata; demo card has no video.",
                "year": year, "genres": genres,
                "posterUrl": f"https://image.tmdb.org/t/p/w500{poster}" if poster else None,
                "backdropUrl": None, "videoId": None, "movieLensItemId": item_id,
                "ratingAvg": round(sum(scores) / len(scores), 2) if scores else 0,
            })
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(items, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(items)} catalog items to {OUT}")

if __name__ == "__main__": main()
