import os, re, time, requests, pandas as pd

API_KEY = os.environ["TMDB_KEY"]
movies = pd.read_csv("data/ml-100k/u.item", sep="|", encoding="latin-1",
                     usecols=[0, 1], names=["item_id", "title"])

def clean(title):
    m = re.match(r"(.*)\s\((\d{4})\)$", title)
    name, year = (m.group(1), m.group(2)) if m else (title, None)
    name = re.sub(r"\s\(.*?\)", "", name)                  # drop "(a.k.a. ...)"
    m2 = re.match(r"(.*), (The|A|An)$", name)              # "Usual Suspects, The"
    return (f"{m2.group(2)} {m2.group(1)}" if m2 else name), year

rows = []
for n, (item_id, title) in enumerate(zip(movies.item_id, movies.title), 1):
    name, year = clean(title)
    params = {"api_key": API_KEY, "query": name}
    if year:
        params["year"] = year
    try:
        r = requests.get("https://api.themoviedb.org/3/search/movie", params=params, timeout=10).json()
        path = r["results"][0].get("poster_path") if r.get("results") else None
    except Exception:
        path = None
    rows.append({"item_id": item_id, "poster_path": path})
    if n % 100 == 0:
        print(f"{n}/{len(movies)} done")
    time.sleep(0.05)

pd.DataFrame(rows).to_csv("data/posters.csv", index=False)
print("found posters for", sum(r["poster_path"] is not None for r in rows), "of", len(rows))