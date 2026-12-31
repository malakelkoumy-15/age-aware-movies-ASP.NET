"""Rebuilds the three files that are not in this repository, because they are made from MovieLens data:

    recommender/model.pkl.gz        the trained model
    recommender/item_ratings.csv    the films with their age ratings
    import-data/movies.json         the film catalogue for the database

It downloads MovieLens-1M and two small files of MovieLens-20M (7 MB together) from GroupLens and looks up the age ratings
on Wikidata and TMDb, in the same way as notebooks/2_Age_Filter.ipynb.

First save your TMDb key:   node tools/save-tmdb-key.mjs
Then run in the main folder:  recommender\\.venv\\Scripts\\python.exe recommender\\build_data.py
If it stops halfway, run it again: finished downloads and lookups are kept in movielens-data.
"""
import gzip
import hashlib
import io
import json
import os
import pickle
import re
import subprocess
import sys
import time
import zipfile
from concurrent.futures import ThreadPoolExecutor

import numpy as np
import pandas as pd
import requests
import scipy.sparse as sp

import core
import export_movies
from model_loader import HERE, ITEM_RATINGS, MODEL_FILE

ROOT = os.path.dirname(HERE)
DATA = os.path.join(ROOT, "movielens-data")            # listed in .gitignore
ML20M_URL = "https://files.grouplens.org/datasets/movielens/ml-20m.zip"
ML20M_FILES = {                                        # SHA-256 of the two files that are used
    "ml-20m/links.csv": "5c8826f9523d6d004046ef579d42b655c58f7c5d55a868913180cf11e3e31c93",
    "ml-20m/movies.csv": "eed80dd12706c10362fea572a248f625cee3cfd3dba05086158314ac69d78fac",
}
HEADERS = {"User-Agent": "movie-age-ratings/1.0 (python-requests)", "Accept": "application/sparql-results+json"}
RATED = ("compliant", "noncompliant")


def tmdb_key():
    """The key saved by tools/save-tmdb-key.mjs. It is never printed."""
    key = os.environ.get("TMDB_KEY", "").strip()
    if not key:
        try:
            run = subprocess.run(["dotnet", "user-secrets", "list", "--project", os.path.join(ROOT, "src", "IBT.API")],
                                 capture_output=True, text=True)
            found = re.search(r"^Tmdb:ApiKey = (\S+)", run.stdout, re.M)
            key = found.group(1) if found else ""
        except OSError:
            pass
    if not key:
        sys.exit("No TMDb key found. Run this first: node tools/save-tmdb-key.mjs")
    return key


# ----------------------------------------------------------------------------- MovieLens
class RemoteFile(io.RawIOBase):
    """A file on a web server that is read in pieces, so that a large ZIP does not have to be downloaded."""

    def __init__(self, url):
        self.url, self.pos, self.session, self.verify = url, 0, requests.Session(), True
        try:
            r = self._get(0, 0)
        except requests.exceptions.SSLError:
            # GroupLens' certificate chain is incomplete (see core._download). The SHA-256 check below protects the files.
            import urllib3
            urllib3.disable_warnings(urllib3.exceptions.InsecureRequestWarning)
            self.verify = False
            r = self._get(0, 0)
        self.size = int(r.headers["Content-Range"].split("/")[1])

    def _get(self, first, last):
        for attempt in range(4):
            try:
                r = self.session.get(self.url, headers={"Range": f"bytes={first}-{last}"}, verify=self.verify, timeout=60)
                if r.status_code == 206:
                    return r
            except requests.exceptions.SSLError:
                raise
            except requests.RequestException:
                pass
            time.sleep(2 * (attempt + 1))
        sys.exit("GroupLens does not answer. Run the script again later.")

    def readable(self):
        return True

    def seekable(self):
        return True

    def tell(self):
        return self.pos

    def seek(self, offset, whence=0):
        self.pos = offset + (0, self.pos, self.size)[whence]
        return self.pos

    def readinto(self, buffer):
        if self.pos >= self.size or not len(buffer):
            return 0
        data = self._get(self.pos, min(self.pos + len(buffer), self.size) - 1).content
        buffer[:len(data)] = data
        self.pos += len(data)
        return len(data)


def fetch_ml20m():
    """Two small files of MovieLens-20M give the IMDb and TMDb number of each film."""
    if all(os.path.exists(os.path.join(DATA, n)) for n in ML20M_FILES):
        return
    os.makedirs(os.path.join(DATA, "ml-20m"), exist_ok=True)
    with zipfile.ZipFile(io.BufferedReader(RemoteFile(ML20M_URL), 1 << 18)) as z:
        for name, sha256 in ML20M_FILES.items():
            data = z.read(name)
            if hashlib.sha256(data).hexdigest() != sha256:
                sys.exit(f"{name} is not the expected file. Nothing was saved.")
            with open(os.path.join(DATA, name), "wb") as f:
                f.write(data)


def title_year(title):
    m = re.search(r"\((\d{4})\)\s*$", str(title).strip())
    return int(m.group(1)) if m else None


def film_numbers(meta):
    """The IMDb number of each film. It only counts if the year in both MovieLens titles is the same."""
    links = pd.read_csv(os.path.join(DATA, "ml-20m", "links.csv"), dtype={"imdbId": str})
    m20 = pd.read_csv(os.path.join(DATA, "ml-20m", "movies.csv"))
    items = meta[["iid", "title"]].copy()
    items = items.merge(links.rename(columns={"movieId": "iid"})[["iid", "imdbId", "tmdbId"]], on="iid", how="left")
    items = items.merge(m20.rename(columns={"movieId": "iid", "title": "title20"})[["iid", "title20"]],
                        on="iid", how="left")
    items["year"] = items.title.map(title_year)
    items["id_ok"] = items.imdbId.notna() & (items.year == items.title20.map(title_year))
    items["imdb"] = [f"tt{i.zfill(7)}" if ok else None for i, ok in zip(items.imdbId.fillna("0"), items.id_ok)]
    return items


# ----------------------------------------------------------------------------- age ratings
def cached(name):
    path = os.path.join(DATA, name)
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def save_cache(name, values):
    path = os.path.join(DATA, name)
    with open(path + ".part", "w", encoding="utf-8") as f:
        json.dump(values, f)
    os.replace(path + ".part", path)


def wikidata_labels(ids):
    """Age ratings per IMDb number. None: the film is not in Wikidata."""
    query = ("SELECT ?imdb ?ratingLabel WHERE { VALUES ?imdb { " + " ".join(f'"{i}"' for i in ids) + " } "
             "?film wdt:P345 ?imdb . OPTIONAL { ?film wdt:P1657 ?rating . } "
             'SERVICE wikibase:label { bd:serviceParam wikibase:language "en". } }')
    for attempt in range(5):
        try:
            r = requests.post("https://query.wikidata.org/sparql", data={"query": query}, headers=HEADERS, timeout=120)
            if r.status_code == 200:
                break
        except requests.RequestException:
            pass
        time.sleep(10 * (attempt + 1))
    else:
        sys.exit("Wikidata does not answer. Run the script again later.")
    found = {}
    for row in r.json()["results"]["bindings"]:
        labels = found.setdefault(row["imdb"]["value"], [])
        if "ratingLabel" in row:
            labels.append(row["ratingLabel"]["value"])
    return {i: found.get(i) for i in ids}


def tmdb_labels(tmdb_id, key):
    """The US age ratings of one film. None: no answer. Errors are not shown, because the address can hold the key."""
    long = len(key) > 40                               # the same rule as in PosterService.cs
    for attempt in range(5):
        try:
            r = requests.get(f"https://api.themoviedb.org/3/movie/{tmdb_id}/release_dates", timeout=20,
                             params={} if long else {"api_key": key},
                             headers={"Authorization": f"Bearer {key}"} if long else {})
        except requests.RequestException:
            r = None
        if r is not None and r.status_code == 404:
            return []
        if r is not None and r.status_code == 401:
            raise PermissionError
        if r is not None and r.ok:
            labels = [d.get("certification", "").strip() for c in r.json().get("results", [])
                      if c.get("iso_3166_1") == "US" for d in c.get("release_dates", [])]
            return [x for x in labels if x not in ("", "NR")]
        time.sleep(2 * (attempt + 1))
    return None


def classify(labels):
    names = {core.norm(x) for x in labels}
    if names & core.NONCOMPLIANT:                      # several ratings: the strictest one counts
        return "noncompliant"
    if names & core.COMPLIANT:
        return "compliant"
    return "unmapped" if names else "unrated"


def add_age_ratings(items, key):
    """Wikidata first. TMDb is asked for the films that Wikidata has no usable rating for."""
    wiki = cached("wikidata.json")
    todo = [i for i in items.imdb.dropna().unique() if i not in wiki]
    for start in range(0, len(todo), 200):
        wiki.update(wikidata_labels(todo[start:start + 200]))
        save_cache("wikidata.json", wiki)
        print(f"  Wikidata: {min(start + 200, len(todo))} of {len(todo)}")
        time.sleep(1)

    def from_wikidata(imdb):
        labels = wiki.get(imdb)
        return ("unmatched", None) if labels is None else (classify(labels), "; ".join(labels) or None)

    def tmdb_number(row):
        return str(int(row.tmdbId)) if row.id_ok and pd.notna(row.tmdbId) else None

    tmdb = cached("tmdb.json")
    need = dict.fromkeys(tmdb_number(r) for r in items.itertuples() if from_wikidata(r.imdb)[0] not in RATED)
    todo = [t for t in need if t and t not in tmdb]
    for start in range(0, len(todo), 200):
        part = todo[start:start + 200]
        try:
            with ThreadPoolExecutor(8) as pool:
                answers = list(pool.map(lambda t: tmdb_labels(t, key), part))
        except PermissionError:
            sys.exit("TMDb does not accept the key. Save it again: node tools/save-tmdb-key.mjs")
        tmdb.update({t: a for t, a in zip(part, answers) if a is not None})
        save_cache("tmdb.json", tmdb)
        if None in answers:                            # never treat a failed lookup as "no age rating"
            sys.exit("TMDb did not answer for some films. Run the script again.")
        print(f"  TMDb: {min(start + 200, len(todo))} of {len(todo)}")

    rows = []
    for r in items.itertuples():
        if not r.id_ok:
            rows.append(("unmatched", None, None))
            continue
        cls, raw = from_wikidata(r.imdb)
        labels = tmdb.get(tmdb_number(r)) or []
        if cls in RATED:
            rows.append((cls, raw, "Wikidata"))
        elif classify(labels) in RATED:
            rows.append((classify(labels), "; ".join(labels), "TMDb"))
        else:
            rows.append((cls, raw or "; ".join(labels) or None, None))
    items[["cls", "raw", "source"]] = pd.DataFrame(rows, index=items.index, dtype=object)
    return items


# ----------------------------------------------------------------------------- saving
def save_model(model):
    """The format that model_loader.py reads: sparse matrices, and the film table as plain lists."""
    meta = model["meta"]
    out = {
        "W": sp.csr_matrix(model["W"]),
        "meta": {"columns": list(meta.columns), "data": {c: meta[c].tolist() for c in meta.columns},
                 "dtypes": {c: str(t) for c, t in meta.dtypes.items()}},
        "child_pop": model["child_pop"], "n_children": model["n_children"],
        "Wn": sp.csr_matrix(model["Wn"]), "C": model["C"], "features": model["features"],
    }
    with gzip.open(MODEL_FILE + ".part", "wb") as f:
        pickle.dump(out, f)
    os.replace(MODEL_FILE + ".part", MODEL_FILE)


def main():
    key = tmdb_key()
    os.makedirs(DATA, exist_ok=True)
    print("1/4  Downloading MovieLens-1M and training the model")
    model = core.add_hybrid(core.build_model(DATA))
    print("2/4  Downloading the film numbers from MovieLens-20M")
    fetch_ml20m()
    print("3/4  Looking up the age ratings")
    items = add_age_ratings(film_numbers(model["meta"]), key)
    print("4/4  Saving")
    save_model(model)
    items.to_csv(ITEM_RATINGS, index=False, encoding="utf-8")
    export_movies.main()
    print("Done. movielens-data is no longer needed and can be deleted.")


if __name__ == "__main__":
    main()
