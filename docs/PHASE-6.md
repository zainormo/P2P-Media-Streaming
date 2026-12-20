# Phase 6: recommender and user ratings

## How it works

The recommender loads the SVD model and MovieLens data lazily. `/health` returns a clear 503 listing missing files when the ignored local model/data are absent. Known MovieLens users keep the existing personalized route. Unknown users receive the popular list. The new `POST /recommend/from-ratings` folds a new user vector from supplied MovieLens ratings and the saved SVD item factors, then ranks unseen items. Similar items continue to exclude titles with fewer than 20 training ratings.

Each response card includes MovieLens ID, title, year, genres, average training rating, predicted score when available, and poster URL. The tracker stores website ratings in SQLite, keyed to the authenticated account and catalog item. The web app can fetch only the current user's ratings and convert those with MovieLens IDs into the recommender request shape.

Website ratings are not automatically added to the Surprise model. Retraining is a manual on-demand step: export current ratings to the training input, run the model training workflow, and restart the recommender. This avoids silently changing a model during a demo.

## What to tell your teacher

The recommender uses the saved MovieLens SVD item vectors to estimate a new user's preferences from five ratings without retraining. Ratings persist in the tracker's SQLite database and are scoped to the JWT user. MovieLens cards map through `MovieLensItemId`; free Blender video entries are separate and do not pretend to be MovieLens movies.
