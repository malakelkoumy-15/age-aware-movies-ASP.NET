"""The recommender as a small local web service. The ASP.NET API is its only caller.

It stores nothing and knows no accounts: every request brings the viewer's age and ratings.
The ranking itself is core.py, unchanged. This file does the same as /api/recommendations,
/api/taste, /api/compare, /api/tests, /api/about, the "why" part of /api/movies and the children's part of /api/grid
in the old main.py.

Start it from the AgeAwareMovies folder:
    recommender\\.venv\\Scripts\\python.exe -m uvicorn service:app --app-dir recommender --host 127.0.0.1 --port 8001
"""
import threading
from typing import Literal, Optional

from fastapi import FastAPI
from pydantic import BaseModel

import core
from model_loader import load_labels, load_model

MODEL = load_model()
META = MODEL["meta"]
CLS, LABELS, _, _ = load_labels(MODEL)
POSITION = {int(m): i for i, m in enumerate(META.iid)}          # MovieLens number -> row in the model
GENRES = {g for s in META.genre_set for g in s}

app = FastAPI(title="Age-Aware Movies recommender")


class Rating(BaseModel):
    movieId: int
    action: Literal["like", "dislike"]


class Viewer(BaseModel):
    age: int
    gender: Optional[Literal["F", "M"]] = None    # only sent for viewers under 18
    history: list[Rating] = []                    # oldest first
    shown: list[int] = []                         # posters seen on the children's grid


class RecommendationRequest(Viewer):
    genres: list[str] = []


class FilmRequest(BaseModel):
    movieId: int
    viewer: Viewer


class GridRequest(BaseModel):
    age: int
    gender: Optional[Literal["F", "M"]] = None
    page: int = 0
    pageSize: int = 12


def movie_id(i):
    return int(META.iid[i])


def rows_of(v: Viewer):
    """The viewer's ratings and seen posters as rows of the model."""
    history = [(POSITION[r.movieId], r.action) for r in v.history if r.movieId in POSITION]
    shown = [POSITION[m] for m in v.shown if m in POSITION]
    return history, shown


@app.get("/health")
def health():
    return {"ok": True, "films": len(META)}


@app.post("/recommend")
def recommend(v: RecommendationRequest):
    history, shown = rows_of(v)
    allowed, tier = core.allowed_mask(v.age, CLS, LABELS)
    weights = core.history_weights(history)
    likes = [i for i, a, _ in weights if a == "like"]
    genres = [g for g in v.genres if g in GENRES]

    res = core.recommend_hybrid(MODEL, history, genres, allowed, v.age, v.gender, shown=shown)
    picked, personal = res["picked"], bool(likes)
    best = max([res["score"][i] for i in picked] + [1e-9])
    items = [{
        "movieId": movie_id(i),
        "reason": f"Because you liked {res['why'][i]}" if i in res["why"] else None,
        "shared": res["shared"].get(i, []),
        "match": round(max(res["score"][i], 0) / best * 100) if personal else None,
        "scores": {"collaborative": round(res["cf"][i], 3), "content": round(res["content"][i], 3),
                   "final": round(res["score"][i], 3)},
    } for i in picked]

    # "Because you liked ..." rows for the three newest likes: the most similar allowed films, not rated yet.
    rated = [i for i, _, _ in weights]
    rows = []
    for j in likes[::-1][:3]:
        similar = core.similar_to(MODEL, j, allowed, exclude=rated, k=10)
        if similar:
            rows.append({"title": f"Because you liked {META.name[j]}", "movieIds": [movie_id(i) for i in similar]})

    # What happened, step by step (shown on the "How it works" page)
    trace = [
        {"step": "Viewing history read from the database",
         "value": f"{len(likes)} like(s), {len(rated) - len(likes)} dislike(s), "
                  f"{len(res['skipped'])} poster(s) seen but not chosen"},
        {"step": "Taste profile",
         "value": f"likes add a film's features, dislikes subtract them; each older rating counts ×{core.RECENCY}"},
        {"step": "Adjustments",
         "value": f"posters seen but not chosen −{core.SEEN_PENALTY}; " +
                  (f"under {core.YOUNG_AGE}: films that are not children's or animated films −{core.YOUNG_PENALTY}"
                   if v.age < core.YOUNG_AGE else f"no young-child adjustment (age {core.YOUNG_AGE}+)")},
        {"step": "Ranking", "value": res["how"]},
        {"step": "Age tier", "value": core.TIER_TEXT[tier]},
        {"step": "Films allowed for this tier", "value": f"{res['eligible']:,} of {len(META):,}"},
        {"step": "Higher-ranked films hidden by the age rule", "value": str(res["hidden"])},
        {"step": "Gender used", "value": "yes (starting suggestions only)" if res["gender_used"] else "no"},
    ]
    return {"personal": personal, "note": res["note"], "items": items, "rows": rows, "trace": trace}


# The order of the children's grid takes a moment to calculate, so it is kept per age tier and gender.
_grid_orders = {}
_grid_lock = threading.Lock()


@app.post("/grid")
def grid(r: GridRequest):
    """One page of the varied poster grid for children under 13. After the last page the first one comes again."""
    allowed, tier = core.allowed_mask(r.age, CLS, LABELS)
    with _grid_lock:
        if (tier, r.gender) not in _grid_orders:
            _grid_orders[tier, r.gender] = core.poster_pool_varied(MODEL, allowed, r.age, r.gender)
        order = _grid_orders[tier, r.gender]
    pages = max(1, -(-len(order) // r.pageSize))
    page = r.page % pages
    return {"page": page, "pages": pages,
            "movieIds": [movie_id(i) for i in order[page * r.pageSize:][:r.pageSize]]}


@app.post("/film")
def film(r: FilmRequest):
    """The film window: why this film fits the viewer, and 12 similar films."""
    i = POSITION[r.movieId]
    history, _ = rows_of(r.viewer)
    allowed, _ = core.allowed_mask(r.viewer.age, CLS, LABELS)
    action_of = {j: a for j, a, _ in core.history_weights(history)}
    similar = core.similar_to(MODEL, i, allowed, exclude=list(action_of), k=12)

    why = None
    if "like" in action_of.values() and i not in action_of:      # nothing to explain without a like
        parts = core.hybrid_scores(MODEL, history)
        who, shared = core.explain(MODEL, history, i)
        why = {"because": META.name[who] if who is not None else None, "shared": shared,
               "collaborative": round(float(parts["cf"][i]), 3),
               "content": round(float(parts["content"][i]), 3),
               "score": round(float(parts["score"][i]), 3)}
    return {"why": why, "moreLikeThis": [movie_id(j) for j in similar]}


@app.post("/taste")
def taste(v: Viewer):
    """The strongest features of the viewer's taste profile, liked ones first."""
    history, _ = rows_of(v)
    liked, disliked = core.top_profile_features(MODEL, history)
    return [{"feature": core.pretty_feature(f), "weight": round(float(w), 3)} for f, w in liked + disliked]


@app.post("/compare")
def compare(r: FilmRequest):
    """The recommender run three times: without a rating for this film, with a like, and with a dislike."""
    i = POSITION[r.movieId]
    history, shown = rows_of(r.viewer)
    allowed, _ = core.allowed_mask(r.viewer.age, CLS, LABELS)
    base = [h for h in history if h[0] != i]

    def run(h):
        res = core.recommend_hybrid(MODEL, h, [], allowed, r.viewer.age, r.viewer.gender, shown=shown)
        return [movie_id(j) for j in res["picked"]]

    return {"current": run(base), "ifLike": run(base + [(i, "like")]), "ifDislike": run(base + [(i, "dislike")])}


_test_cases = None
_test_lock = threading.Lock()


@app.get("/tests")
def tests():
    """The 17 test cases of the thesis. They run once (up to a minute); after that the result is kept."""
    global _test_cases
    with _test_lock:
        if _test_cases is None:
            _test_cases = core.run_tests(MODEL, CLS, LABELS).to_dict(orient="records")
    return {"passed": sum(c["Result"] == "PASS" for c in _test_cases), "total": len(_test_cases), "cases": _test_cases}


@app.get("/about")
def about():
    """The settings of the recommender, for the "How it works" page."""
    return {"alpha": core.ALPHA, "beta": core.BETA, "neighbours": core.NEIGHBOURS, "pop_penalty": core.POP_PENALTY,
            "w_cf": core.W_CF, "w_content": core.W_CONTENT, "recency": core.RECENCY,
            "like": core.ACTION_WEIGHT["like"], "dislike": core.ACTION_WEIGHT["dislike"],
            "seen_penalty": core.SEEN_PENALTY, "young_age": core.YOUNG_AGE, "young_penalty": core.YOUNG_PENALTY,
            "tiers": core.TIER_TEXT, "films": len(META)}
