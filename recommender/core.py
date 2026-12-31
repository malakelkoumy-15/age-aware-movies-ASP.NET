"""Shared recommender core of the thesis demo.

Used unchanged by the Streamlit app (app.py) and by the scenario-analysis notebook, so that every
scenario reported in the thesis is produced by exactly the code that runs in the app.

Pipeline:  MovieLens-1M positives (rating > 3, 10-core)  ->  RP3beta item-item graph model
           ->  candidate ranking  ->  post-ranking age-tier filter  ->  top-K list
"""
import os, re, zipfile, hashlib, urllib.request
import numpy as np, pandas as pd, scipy.sparse as sp, requests

ML1M_URL = "https://files.grouplens.org/datasets/movielens/ml-1m.zip"
K = 10
ALPHA, BETA, NEIGHBOURS = 1.0, 0.2, 200          # thesis reproduction, best validation nDCG@50

# Chapter 2 rule (evaluated in Chapter 4) and label normalisation
COMPLIANT = {"G", "PG", "PG-13", "TV-Y", "TV-Y7", "TV-G", "TV-PG", "TV-14"}
NONCOMPLIANT = {"R", "NC-17", "X", "TV-MA"}
HISTORICAL = {"M": "PG", "GP": "PG", "M/PG": "PG"}   # official predecessors of PG (1968-72)
KID_GENRES = {"Children's", "Animation"}

# Age tiers of the application (official MPA / US TV rating definitions)
TIERS = ["under 7", "7-12", "13-17", "18+"]
TIER_LABELS = {
    "under 7": {"G", "TV-Y", "TV-G"},                                  # PG = parental guidance; TV-Y7 = age 7+
    "7-12": {"G", "TV-Y", "TV-G", "PG", "TV-Y7", "TV-PG"},             # PG-13 = may be inappropriate under 13
    "13-17": set(COMPLIANT),                                            # identical to the Chapter 4 rule
    "18+": None,                                                        # no filter
}
TIER_TEXT = {
    "under 7": "Under 7: G (and TV-Y, TV-G) only; PG, PG-13, R and unrated titles hidden",
    "7-12": "7–12: G and PG (and TV-Y to TV-PG); PG-13, R and unrated titles hidden",
    "13-17": "13–17: G, PG, PG-13 (and TV-Y to TV-14); R, NC-17 and unrated titles hidden",
    "18+": "18+: no age filter",
}
GENDER_NAME = {"F": "girls", "M": "boys", None: "all children"}


def age_tier(age):
    return "under 7" if age < 7 else "7-12" if age < 13 else "13-17" if age < 18 else "18+"


# ----------------------------------------------------------------------------- data
def _download(url, path):
    try:
        urllib.request.urlretrieve(url, path)
    except Exception:
        # GroupLens' server certificate fails Python's check (incomplete chain). Retry without certificate
        # verification for this public file; integrity is then verified against the published MD5 checksum.
        import urllib3
        urllib3.disable_warnings(urllib3.exceptions.InsecureRequestWarning)
        with requests.get(url, timeout=180, verify=False, stream=True) as r:
            r.raise_for_status()
            with open(path, "wb") as f:
                for chunk in r.iter_content(1 << 20): f.write(chunk)

def fetch_ml1m(data_dir):
    files = ["ml-1m/ratings.dat", "ml-1m/movies.dat", "ml-1m/users.dat"]
    if all(os.path.exists(f"{data_dir}/{f}") for f in files): return
    os.makedirs(data_dir, exist_ok=True)
    z = f"{data_dir}/ml-1m.zip"
    if not os.path.exists(z):
        _download(ML1M_URL, z); _download(ML1M_URL + ".md5", z + ".md5")
        md5 = open(z + ".md5").read()
        want = md5.split()[-1 if "=" in md5 else 0].strip().lower()
        if hashlib.md5(open(z, "rb").read()).hexdigest() != want:
            os.remove(z); raise RuntimeError("ml-1m.zip checksum mismatch")
    with zipfile.ZipFile(z) as f:
        for m in files: f.extract(m, data_dir)

def nice_title(t):
    t = re.sub(r"\s*\(\d{4}\)\s*$", "", str(t)).strip()
    m = re.match(r"^(.*), (The|A|An|Les|La|Le|L'|Il|El|Das|Der|Die)$", t)
    return f"{m.group(2)} {m.group(1)}".replace("L' ", "L'") if m else t

DASH = dict.fromkeys(map(ord, "‐‑‒–—−"), "-")
def norm(label):
    s = str(label).translate(DASH).upper()
    s = re.sub(r"\b(MPAA|MPA|RATED|RATING|FILM)\b", " ", s)
    s = re.sub(r"\s+", " ", s).strip(" -:")
    return HISTORICAL.get(s, s)


def build_model(data_dir):
    """Train RP3beta on all positive MovieLens-1M interactions (same preprocessing as the reproduction)."""
    fetch_ml1m(data_dir)
    ratings = pd.read_csv(f"{data_dir}/ml-1m/ratings.dat", sep="::", engine="python",
                          names=["uid", "iid", "rating", "ts"])
    movies = pd.read_csv(f"{data_dir}/ml-1m/movies.dat", sep="::", engine="python",
                         names=["iid", "title", "genres"], encoding="latin-1")
    users = pd.read_csv(f"{data_dir}/ml-1m/users.dat", sep="::", engine="python",
                        names=["uid", "gender", "age", "occ", "zip"])
    pos = ratings[ratings.rating > 3][["uid", "iid"]]
    while True:                                               # iterative 10-core
        keep = pos.uid.map(pos.uid.value_counts()).ge(10) & pos.iid.map(pos.iid.value_counts()).ge(10)
        if keep.all(): break
        pos = pos[keep]
    uids, items = sorted(pos.uid.unique()), sorted(pos.iid.unique())
    ui = {u: i for i, u in enumerate(uids)}; ii = {m: i for i, m in enumerate(items)}
    X = sp.csr_matrix((np.ones(len(pos), np.float32), (pos.uid.map(ui), pos.iid.map(ii))),
                      shape=(len(uids), len(items)))

    # RP3beta: W = (P_iu^alpha @ P_ui^alpha) / pop_j^beta, top-N neighbours per item
    deg_u = np.asarray(X.sum(1)).ravel(); deg_i = np.asarray(X.sum(0)).ravel()
    P_ui = sp.diags(1 / deg_u) @ X; P_iu = sp.diags(1 / deg_i) @ X.T.tocsr()
    if ALPHA != 1.0: P_ui, P_iu = P_ui.power(ALPHA), P_iu.power(ALPHA)
    W = (P_iu @ P_ui).toarray().astype(np.float32)
    W /= np.power(deg_i, BETA)[None, :].astype(np.float32)
    np.fill_diagonal(W, 0)
    if W.shape[1] > NEIGHBOURS:
        drop = np.argpartition(-W, NEIGHBOURS, axis=1)[:, NEIGHBOURS:]
        np.put_along_axis(W, drop, 0, axis=1)

    # popularity among children (age group "under 18"), overall and per gender
    info = users.set_index("uid").loc[uids]
    is_child = (info.age.values == 1)
    child_pop, n_children = {}, {}
    for key, msk in [(None, is_child), ("F", is_child & (info.gender.values == "F")),
                     ("M", is_child & (info.gender.values == "M"))]:
        child_pop[key] = np.asarray(X[msk].sum(0)).ravel()
        n_children[key] = int(msk.sum())

    meta = movies.set_index("iid").loc[items].reset_index()
    meta["year"] = meta.title.str.extract(r"\((\d{4})\)\s*$")[0]
    meta["name"] = meta.title.map(nice_title)
    meta["genre_set"] = meta.genres.str.split("|").map(set)
    meta["pop"] = deg_i
    return {"W": W, "meta": meta, "child_pop": child_pop, "n_children": n_children}


def load_labels(items_iid, path):
    lab = pd.read_csv(path).set_index("iid").reindex(list(items_iid))
    cls = lab["cls"].fillna("unmatched").values
    raw = lab["raw"].where(lab["raw"].notna(), None).values
    labels = [{norm(x) for x in str(r).split(";")} if r else set() for r in raw]
    tmdb = lab["tmdbId"].values if "tmdbId" in lab else np.full(len(lab), np.nan)
    imdb = lab["imdb"].values if "imdb" in lab else np.full(len(lab), None)
    return cls, labels, tmdb, imdb


# ----------------------------------------------------------------------------- rules and ranking
def allowed_mask(age, cls, labels):
    """A title passes tier T if it passes the Chapter 4 rule and none of its labels is above T."""
    tier = age_tier(age)
    if tier == "18+": return np.ones(len(cls), bool), tier
    comp = cls == "compliant"
    if tier == "13-17": return comp, tier
    ok, above = TIER_LABELS[tier], COMPLIANT - TIER_LABELS[tier]
    mask = np.array([c and bool(l & ok) and not (l & above) for c, l in zip(comp, labels)])
    return mask, tier

def display_label(cls, labels):
    if cls not in ("compliant", "noncompliant"): return "Not rated"
    order = ["G", "TV-Y", "TV-Y7", "TV-G", "PG", "TV-PG", "PG-13", "TV-14", "R", "TV-MA", "NC-17", "X"]
    hits = [x for x in order if x in labels]
    return hits[-1] if hits else "Not rated"

def start_popularity(model, age, gender=None):
    """Ranking used when no liked movies are given (and for the children's poster grid)."""
    pop = model["meta"]["pop"].values.astype(np.float64)
    if age >= 18:
        return pop, "most popular among all MovieLens users", False
    g = gender if gender in ("F", "M") and model["n_children"].get(gender, 0) > 0 else None
    scores = model["child_pop"][g].astype(np.float64) + 1e-6 * pop / pop.max()   # overall popularity breaks ties
    return scores, f"most popular among {GENDER_NAME[g]} in MovieLens-1M", g is not None

def rank(model, liked, genres, allowed, age, gender=None, k=K):
    """Step 3 of the pipeline: score every film (before the age filter). Returns scores and how they were made."""
    W, meta = model["W"], model["meta"]
    pop = meta["pop"].values.astype(np.float64)
    gender_used = False
    if liked:                                                  # personalised: gender is never used
        scores = W[liked].sum(0).astype(np.float64) + 1e-9 * pop / pop.max()
        how = "similar to the movies you picked (RP3β)"
    else:
        scores, how, gender_used = start_popularity(model, age, gender)
        if genres: how += " in your genres"
    scores = scores.copy(); scores[list(liked)] = -np.inf
    note = None
    if genres:
        gmask = meta.genre_set.map(lambda s: bool(s & set(genres))).values
        if (gmask & allowed & np.isfinite(scores)).sum() >= k: scores[~gmask] = -np.inf
        else: note = "Not enough suitable movies in those genres, so other genres were added."
    return scores, how, gender_used, note

def recommend(model, liked, genres, allowed, age, gender=None, k=K):
    """Steps 3-4: rank, then walk down the ranking and keep the first k films the age tier allows."""
    W, meta = model["W"], model["meta"]
    scores, how, gender_used, note = rank(model, liked, genres, allowed, age, gender, k)
    order = [i for i in np.argsort(-scores, kind="stable") if np.isfinite(scores[i])]
    picked, hidden = [], 0
    for i in order:
        if len(picked) == k: break
        if allowed[i]: picked.append(int(i))
        else: hidden += 1
    why = {}
    if liked:
        for i in picked:
            j = liked[int(np.argmax(W[liked, i]))]
            if W[j, i] > 0: why[i] = meta.name[j]
    return {"picked": picked, "hidden": hidden, "how": how, "note": note, "why": why,
            "gender_used": gender_used, "eligible": int(allowed.sum())}

def poster_pool(model, allowed, age, gender=None, n_other=60):
    """Children's poster grid: allowed kids' films first, then other allowed films, by starting popularity."""
    meta = model["meta"]
    scores, _, _ = start_popularity(model, age, gender)
    kid = np.where(allowed & meta.genre_set.map(lambda s: bool(s & KID_GENRES)).values)[0]
    other = np.where(allowed & ~np.isin(np.arange(len(meta)), kid))[0]
    return [int(i) for i in kid[np.argsort(-scores[kid], kind="stable")]] + \
           [int(i) for i in other[np.argsort(-scores[other], kind="stable")]][:n_other]


# =============================================================================
#  HYBRID PERSONALISED RECOMMENDER (application layer)
#
#  The RP3beta model above is unchanged (it is the reproduced model). This layer adds what a
#  streaming-service recommender has on top of it:
#    1. a content model (TF-IDF over genres, title words and decade), so a film is also matched
#       on WHAT it is, not only on who co-rated it (series and sequels share rare title words);
#    2. a viewing history with likes AND dislikes, weighted by recency, turned into a user profile;
#    3. a hybrid score  = 0.5 * collaborative (RP3beta, row-normalised) + 0.5 * content (cosine);
#    4. explanations ("Because you liked X", shared features) and a score breakdown.
#  The post-ranking age-tier filter is applied afterwards exactly as before.
# =============================================================================
ACTION_WEIGHT = {"like": 1.0, "dislike": -0.5}   # asymmetric: a dislike rejects a film, not a whole taste
RECENCY = 0.85                      # newest action counts 1.0, the one before 0.85, then 0.72 ...
W_CF, W_CONTENT, W_POP = 0.5, 0.5, 0.02
POP_PENALTY = 0.5                   # extra popularity discount on RP3beta in the app layer (tuned, see notebook)
SERIES_SIM = 0.5          # content similarity above which two films count as the same series
GRID_DIVERSITY = 0.5      # how strongly the grid avoids films similar to those already on it (0..1)
SEEN_PENALTY = 0.15       # score taken off a film that was shown on the grid but not chosen
YOUNG_AGE = 7             # below this age, films that are not children's or animated films ...
YOUNG_PENALTY = 0.15      # ... lose this much score (they are allowed, but rarely what a young child wants)
FEATURE_WEIGHT = {"genre": 1.0, "title": 1.6, "decade": 0.4}
STOP = set("the a an of and in on to for with from at by is it my your our his her its i you me we "
           "part ii iii iv vi vii episode movie film story tale".split())
# generic title words ('story', 'movie', 'part', ...) carry no series information and are ignored


def title_words(name):
    words = re.findall(r"[a-z]+", name.lower().replace("'", ""))
    return sorted({w for w in words if len(w) > 2 and w not in STOP})


def build_content(meta):
    """TF-IDF item-feature matrix (rows L2-normalised) and the feature names."""
    rows = []
    for name, gs, year in zip(meta.name, meta.genre_set, meta.year):
        f = [("genre", g) for g in gs] + [("title", w) for w in title_words(name)]
        if isinstance(year, str): f.append(("decade", year[:3] + "0s"))
        rows.append(f)
    vocab = {}
    for f in rows:
        for g, v in f: vocab.setdefault(f"{g}:{v}", len(vocab))
    n = len(rows)
    df = np.zeros(len(vocab))
    for f in rows:
        for g, v in set(f): df[vocab[f"{g}:{v}"]] += 1
    idf = np.log((n + 1) / (df + 1)) + 1
    r, c, d = [], [], []
    for i, f in enumerate(rows):
        for g, v in set(f):
            j = vocab[f"{g}:{v}"]; r.append(i); c.append(j); d.append(FEATURE_WEIGHT[g] * idf[j])
    C = sp.csr_matrix((d, (r, c)), shape=(n, len(vocab)))
    norms = np.sqrt(np.asarray(C.multiply(C).sum(1)).ravel()); norms[norms == 0] = 1
    C = sp.diags(1 / norms) @ C
    names = [None] * len(vocab)
    for k, j in vocab.items(): names[j] = k
    return C.tocsr(), np.array(names, dtype=object)


def add_hybrid(model):
    """Add the content model and the row-normalised RP3beta matrix to a model from build_model()."""
    if "C" in model: return model
    pop = model["meta"]["pop"].values.astype(np.float32)
    W = model["W"] / np.power(pop, POP_PENALTY)[None, :]     # discount blockbusters so lists are personal
    rowmax = W.max(1, keepdims=True); rowmax[rowmax == 0] = 1
    model["Wn"] = (W / rowmax).astype(np.float32)            # each liked film's neighbours scaled 0..1
    model["C"], model["features"] = build_content(model["meta"])
    model["S_content"] = (model["C"] @ model["C"].T).toarray().astype(np.float32)   # item-item cosine
    return model


def history_weights(history):
    """history: list of (item_index, 'like'|'dislike') in time order. The latest action per film wins.
    Returns [(item_index, action, weight)] with weight = action weight x recency decay."""
    latest = {}
    for pos, (i, a) in enumerate(history): latest[int(i)] = (a, pos)
    ordered = sorted(latest.items(), key=lambda kv: kv[1][1])
    n = len(ordered)
    return [(i, a, ACTION_WEIGHT[a] * RECENCY ** (n - 1 - r)) for r, (i, (a, _)) in enumerate(ordered)]


def user_profile(model, history):
    """Taste vector over content features (likes add a film's features, dislikes subtract them)."""
    p = np.zeros(model["C"].shape[1])
    for i, _, w in history_weights(history): p += w * model["C"][i].toarray().ravel()
    return p


def top_profile_features(model, history, n=8):
    p = user_profile(model, history); f = model["features"]
    pos = [(f[j], p[j]) for j in np.argsort(-p)[:n] if p[j] > 1e-9]
    neg = [(f[j], p[j]) for j in np.argsort(p)[:n] if p[j] < -1e-9]
    return pos, neg


def pretty_feature(key):
    g, v = key.split(":", 1)
    return {"genre": v, "title": f'"{v}" in the title', "decade": f"the {v}"}.get(g, v)


def hybrid_scores(model, history):
    """Score every film for this history. Returns dict of arrays: score, cf, content."""
    add_hybrid(model)
    hw = history_weights(history)
    n = len(model["meta"])
    if not hw:
        z = np.zeros(n); return {"score": z, "cf": z, "content": z}
    idx = [i for i, _, _ in hw]; w = np.array([x for _, _, x in hw])
    cf = (w[:, None] * model["Wn"][idx]).sum(0) / np.abs(w).sum()
    p = user_profile(model, history); pn = np.linalg.norm(p)
    content = (model["C"] @ p) / pn if pn > 0 else np.zeros(n)
    pop = model["meta"]["pop"].values.astype(np.float64)
    score = W_CF * cf + W_CONTENT * content + W_POP * pop / pop.max()
    return {"score": score, "cf": cf, "content": content}


def explain(model, history, j):
    """'Because you liked X' (the liked film that contributes most) + the best-matching shared features."""
    best, who = 0.0, None
    for i, a, w in history_weights(history):
        if w <= 0: continue
        s = w * (W_CF * model["Wn"][i, j] + W_CONTENT * model["S_content"][i, j])
        if s > best: best, who = s, i
    p = user_profile(model, history)
    row = model["C"][j]
    contrib = sorted(((p[k] * v, model["features"][k]) for k, v in zip(row.indices, row.data)), reverse=True)
    shared = [pretty_feature(f) for c, f in contrib[:3] if c > 0]
    return who, shared


def recommend_hybrid(model, history, genres, allowed, age, gender=None, k=K, shown=(), seen_penalty=None):
    """Personalised list for a viewing history of likes/dislikes, then the post-ranking age filter.
    Without a history it falls back to the same starting popularity as recommend() (cold start).
    shown: films shown on the poster grid; those not rated ("seen, not chosen") lose seen_penalty
    (default SEEN_PENALTY; float('inf') removes them). Below YOUNG_AGE, personalised scores of films
    that are not children's or animated films are lowered by YOUNG_PENALTY once the user has rated anything."""
    add_hybrid(model)
    meta = model["meta"]
    hw = history_weights(history)
    seen = [i for i, _, _ in hw]
    liked = [i for i, a, _ in hw if a == "like"]
    if liked:
        parts = hybrid_scores(model, history)
        scores = parts["score"].copy()
        how, gender_used = "hybrid: 50% collaborative (RP3β) + 50% content (genres, title, decade), from your likes and dislikes", False
    else:   # only dislikes, or nothing: cold start, dislikes still push similar films down
        base, how, gender_used = start_popularity(model, age, gender)
        scores = base / max(base.max(), 1e-12)
        parts = hybrid_scores(model, history) if hw else {"score": np.zeros(len(meta)), "cf": np.zeros(len(meta)), "content": np.zeros(len(meta))}
        if hw: scores = scores + parts["score"]; how += ", minus films similar to your dislikes"
    if hw and age < YOUNG_AGE:                     # any personal list (likes or dislikes); not the starting suggestions
        kid = meta.genre_set.map(lambda s: bool(s & KID_GENRES)).values
        scores = scores - YOUNG_PENALTY * (~kid)
    skipped = [int(i) for i in shown if int(i) not in set(seen)]
    if skipped:
        scores = scores.copy(); scores[skipped] -= SEEN_PENALTY if seen_penalty is None else seen_penalty
    scores[seen] = -np.inf
    note = None
    if genres:
        gmask = meta.genre_set.map(lambda s: bool(s & set(genres))).values
        if (gmask & allowed & np.isfinite(scores)).sum() >= k: scores[~gmask] = -np.inf
        else: note = "Not enough suitable movies in those genres, so other genres were added."
    order = [i for i in np.argsort(-scores, kind="stable") if np.isfinite(scores[i])]
    picked, hidden = [], 0
    for i in order:
        if len(picked) == k: break
        if allowed[i]: picked.append(int(i))
        else: hidden += 1
    why, shared = {}, {}
    if liked:
        for i in picked:
            who, sh = explain(model, history, i)
            if who is not None: why[i] = meta.name[who]
            shared[i] = sh
    return {"picked": picked, "hidden": hidden, "how": how, "note": note, "why": why, "shared": shared,
            "score": {i: float(scores[i]) for i in picked},
            "cf": {i: float(parts["cf"][i]) for i in picked},
            "content": {i: float(parts["content"][i]) for i in picked},
            "gender_used": gender_used, "eligible": int(allowed.sum()), "all_scores": scores, "skipped": skipped}


def similar_to(model, i, allowed, exclude=(), k=6):
    """'More like this' row for one film (same hybrid weights, age filter applied)."""
    add_hybrid(model)
    s = W_CF * model["Wn"][i] + W_CONTENT * model["S_content"][i]
    s = s.astype(np.float64); s[i] = -np.inf; s[list(exclude)] = -np.inf; s[~allowed] = -np.inf
    return [int(j) for j in np.argsort(-s)[:k] if np.isfinite(s[j])]


# =============================================================================
#  TEST CASES  (behaviour of the personalised recommender on the real MovieLens-1M data)
# =============================================================================
def run_tests(model, cls, labels):
    add_hybrid(model)
    meta = model["meta"]; nm = list(meta.name)
    I = nm.index; T = lambda i: nm[i]
    mask = lambda age: allowed_mask(age, cls, labels)[0]
    rec = lambda hist, age, g=None, k=K: recommend_hybrid(model, hist, [], mask(age), age, g, k)
    names = lambda r, n=5: ", ".join(T(i) for i in r["picked"][:n])
    def rank(hist, age, title):
        s = recommend_hybrid(model, hist, [], mask(age), age, None, k=len(meta))
        return s["picked"].index(I(title)) + 1 if I(title) in s["picked"] else None
    tests = []
    def case(tid, name, inp, expected, fn):
        try: ok, actual = fn()
        except Exception as e: ok, actual = False, f"ERROR {e}"
        tests.append({"ID": tid, "Test case": name, "Input": inp, "Expected": expected, "Actual": actual,
                      "Result": "PASS" if ok else "FAIL"})

    TS, TS2, HA = I("Toy Story"), I("Toy Story 2"), I("Home Alone")
    def t1():
        g, b = rec([], 5, "F"), rec([], 5, "M")
        return g["picked"] != b["picked"], f"girl: {names(g, 3)} | boy: {names(b, 3)}"
    case("TC1", "Cold start: no history yet", "Age 5 girl vs age 5 boy, nothing rated",
         "Popular-among-children start lists, which differ by gender", t1)
    def t2():
        r = rec([(TS, "like")], 5); return r["picked"][0] == TS2, names(r)
    case("TC2", "Sequel: likes Toy Story", "Age 5, like: Toy Story", "Toy Story 2 is #1", t2)
    def t3():
        r = rec([(HA, "like")], 8); top = r["picked"][:3]
        return I("Home Alone 2: Lost in New York") in top and I("Home Alone 3") in top, names(r)
    case("TC3", "Sequels: likes Home Alone", "Age 8, like: Home Alone", "Home Alone 2 and Home Alone 3 both in the top 3", t3)
    def t4():
        r = rec([(I("Babe"), "like")], 5); return I("Babe: Pig in the City") in r["picked"][:3], names(r)
    case("TC4", "Sequel: likes Babe", "Age 5, like: Babe", "Babe: Pig in the City in the top 3", t4)
    def t5():
        a, b = rec([(TS, "like")], 5), rec([(TS, "dislike")], 5)
        ra, rb = rank([(TS, "like")], 5, "Toy Story 2"), rank([(TS, "dislike")], 5, "Toy Story 2")
        n = int(mask(5).sum()) - 1
        return ra == 1 and rb > 0.5 * n, f"liked → Toy Story 2 rank {ra}; disliked → rank {rb} of {n}"
    case("TC5", "LIKE vs DISLIKE the same film", "Age 5: like Toy Story vs dislike Toy Story",
         "Liked: Toy Story 2 is #1. Disliked: Toy Story 2 drops to the bottom half", t5)
    def t6():
        h = [(TS, "like"), (TS2, "like"), (I("Aladdin"), "dislike")]; r = rec(h, 5)
        bad = [i for i in r["picked"] if i in (TS, TS2, I("Aladdin"))]
        return not bad, names(r)
    case("TC6", "Rated films are never recommended again", "Age 5: like Toy Story, Toy Story 2; dislike Aladdin",
         "None of the three appear", t6)
    def t7():
        bp = I("Babe: Pig in the City")
        s1 = hybrid_scores(model, [(TS, "like")])["score"][bp]
        s2 = hybrid_scores(model, [(TS, "like"), (I("Babe"), "like")])["score"][bp]
        return s2 > s1, f"Babe: Pig in the City score {s1:.3f} → {s2:.3f}"
    case("TC7", "The profile learns with every new like", "Like Toy Story, then also like Babe",
         "Score of Babe: Pig in the City increases", t7)
    def t8():
        others = [(TS, "like"), (I("The Lion King"), "like"), (I("Aladdin"), "like")]
        A, B = others + [(HA, "like")], [(HA, "like")] + others          # Home Alone newest vs oldest
        ha2 = I("Home Alone 2: Lost in New York")
        sa, sb = hybrid_scores(model, A)["score"][ha2], hybrid_scores(model, B)["score"][ha2]
        ra, rb = rank(A, 8, T(ha2)), rank(B, 8, T(ha2))
        return sa > sb and ra <= rb, f"Home Alone 2: score {sa:.3f} / rank {ra} when Home Alone is newest; score {sb:.3f} / rank {rb} when oldest"
    case("TC8", "Recency: newer likes count more", "Age 8: same 4 likes; Home Alone as newest vs oldest",
         "Home Alone 2 ranks higher when Home Alone is the more recent like", t8)
    def t9():
        rng = np.random.default_rng(0); bad = 0; n = 0
        for age in (5, 8, 15):
            m_ = mask(age)
            for _ in range(30):
                h = [(int(i), "like") for i in rng.choice(len(meta), 3, replace=False)]
                bad += sum(not m_[i] for i in rec(h, age)["picked"]); n += 1
        return bad == 0, f"{n} random histories at ages 5/8/15: {bad} films above the age tier"
    case("TC9", "Age filter is never violated", "90 random histories (ages 5, 8, 15)", "0 recommended films outside the tier", t9)
    def t10():
        h = [(TS, "like")]; a, b = rec(h, 5), rec(h, 7)
        extra = [T(i) for i in b["picked"] if not mask(5)[i]]
        return a["picked"] != b["picked"] and extra, f"age 5: {names(a, 4)} | age 7 adds PG films: {', '.join(extra[:3])}"
    case("TC10", "Same likes, different age (5 vs 7)", "Like Toy Story at age 5 and at age 7",
         "Age 7 list differs and includes PG films that age 5 cannot get", t10)
    def t11():
        h = [(TS, "like")]; g, b = rec(h, 5, "F"), rec(h, 5, "M")
        return g["picked"] == b["picked"], "identical lists" if g["picked"] == b["picked"] else "lists differ"
    case("TC11", "Gender is not used once there is a history", "Age 5 girl vs boy, both like Toy Story",
         "Identical lists (gender only affects the cold start)", t11)
    def t12():
        a = rec([(TS, "like"), (TS, "dislike")], 5)["picked"]; b = rec([(TS, "dislike")], 5)["picked"]
        return a == b, "identical" if a == b else "different"
    case("TC12", "Changing your mind overrides the earlier rating", "Like Toy Story, later dislike it",
         "Same list as a user who only disliked it", t12)
    def t13():
        r = rec([(I("The Lion King"), "like")], 5)
        return all(i in r["why"] and r["shared"].get(i) for i in r["picked"]), \
            f"#1 {T(r['picked'][0])}: because you liked {r['why'].get(r['picked'][0])} ({', '.join(r['shared'].get(r['picked'][0], []))})"
    case("TC13", "Every recommendation is explained", "Age 5, like: The Lion King", "All 10 have a reason and shared features", t13)
    def t14():
        m_ = mask(5); pool = poster_pool_varied(model, m_, 5)[:60]
        from collections import Counter
        old, new = Counter(), Counter()
        for p in range(0, 60, 12):
            page = pool[p:p + 12]
            for i in page:
                old.update(recommend(model, [i], [], m_, 5)["picked"])
                new.update(recommend_hybrid(model, [(i, "like")], [], m_, 5, shown=page)["picked"])
        top_old, top_new = old.most_common(1)[0][1] / len(pool), new.most_common(1)[0][1] / len(pool)
        return len(new) > len(old) and top_new <= top_old - 0.15, (f"RP3β alone (baseline): {len(old)} distinct films, top film in {old.most_common(1)[0][1]/len(pool):.0%} of lists | "
                                           f"hybrid: {len(new)} distinct, top film in {new.most_common(1)[0][1]/len(pool):.0%}")
    case("TC14", "Lists are personal, not one fixed list", "60 children aged 5, each likes a different poster of the grid",
         "More different films than RP3β alone, and the most frequent film in at least 15 points fewer lists", t14)
    def t15():
        r = rec([(TS2, "like"), (I("Aladdin"), "dislike")], 5)
        kid = sum(bool(meta.genre_set[i] & KID_GENRES) for i in r["picked"][:5])
        return kid >= 4 and I("Aladdin") not in r["picked"], f"{names(r)} ({kid}/5 children's/animation)"
    case("TC15", "One dislike does not erase a whole taste", "Age 5: like Toy Story 2, then dislike Aladdin",
         "Top 5 stay children's/animation films; Aladdin is gone", t15)
    def t16():
        m5 = mask(5); page = poster_pool_varied(model, m5, 5)[:12]
        base, fixed = [], []
        for c in [page[0:3], page[3:6], page[6:9], page[9:12]]:
            h = [(i, "like") for i in c]; rest = set(page) - set(c)
            base.append(len(set(recommend_hybrid(model, h, [], m5, 5)["picked"]) & rest))
            fixed.append(len(set(recommend_hybrid(model, h, [], m5, 5, shown=page)["picked"]) & rest))
        return np.mean(fixed) <= 2 and np.mean(fixed) < np.mean(base), \
            f"skipped posters among the 10: {np.mean(fixed):.1f} with the penalty, {np.mean(base):.1f} without"
    case("TC16", "Skipped posters are not just repeated", "Age 5: sees grid page 1, likes 3 posters (4 different children)",
         "At most 2 of the 10 recommendations are posters the child saw and skipped", t16)
    def t17():
        m5 = mask(5); kid = meta.genre_set.map(lambda s: bool(s & KID_GENRES)).values
        page = poster_pool_varied(model, m5, 5)[:12]; n = 0
        for i in page:
            n += int((~kid[rec_shown := recommend_hybrid(model, [(i, "like")], [], m5, 5, shown=page)["picked"]]).sum())
        return n / len(page) <= 0.5, f"{n / len(page):.1f} non-children's films per list on average"
    case("TC17", "Young children get children's films", "Age 5: like one poster from grid page 1 (12 children)",
         "On average at most 0.5 of the 10 are not children's or animated films", t17)
    return pd.DataFrame(tests)


# =============================================================================
#  VARIED POSTER GRID AND "SEEN, NOT CHOSEN" PENALTY
#  The poster grid is how a young child tells the system what they like. If it shows only the most
#  popular films, those same films are also the best matches for almost anything, so the
#  recommendations repeat the grid. The grid therefore shows VARIED films (at most one film per
#  series, and films unlike the ones already on the page), and a poster that was shown but not
#  chosen loses a little score, so that unseen related films come first.
# =============================================================================



def poster_pool_varied(model, allowed, age, gender=None, n_other=60):
    """Grid order for children: allowed children's/animated films first, then other allowed films.
    Within each part, films are picked one by one: popular among children, but not from a series that
    is already on the grid and not too similar to the films already picked (maximal marginal relevance)."""
    add_hybrid(model)
    meta, S = model["meta"], model["S_content"]
    base, _, _ = start_popularity(model, age, gender)
    pop = base / max(base.max(), 1e-12)
    kid_mask = meta.genre_set.map(lambda s: bool(s & KID_GENRES)).values
    def order(cands):
        cands = list(cands); picked = []
        while cands:
            if picked:
                sim = S[np.ix_(cands, picked)].max(1)
                ok = sim < SERIES_SIM
                if not ok.any(): ok[:] = True          # only sequels left: allow them at the end
                val = np.where(ok, (1 - GRID_DIVERSITY) * pop[cands] - GRID_DIVERSITY * sim, -np.inf)
            else:
                val = pop[cands]
            j = cands.pop(int(np.argmax(val))); picked.append(j)
        return picked
    kid = order(np.where(allowed & kid_mask)[0])
    other_c = np.where(allowed & ~kid_mask)[0]
    other_c = other_c[np.argsort(-base[other_c], kind="stable")][:n_other * 2]
    return [int(i) for i in kid] + [int(i) for i in order(other_c)][:n_other]
