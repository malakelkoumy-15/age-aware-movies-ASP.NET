"""Writes the film catalogue to import-data/movies.json, for the import into the new database.

Run in the AgeAwareMovies folder:  recommender\\.venv\\Scripts\\python recommender\\export_movies.py
"""
import json
import os

import core
from model_loader import HERE, load_labels, load_model

OUT = os.path.join(HERE, "..", "import-data", "movies.json")

# (lowest age of the tier, an age inside the tier), strictest tier first
TIERS = [(0, 5), (7, 8), (13, 15)]


def minimum_ages(cls, labels):
    """Lowest age that may see each film, asked from the unchanged age rule in core.py."""
    result = [18] * len(cls)
    masks = [(low, core.allowed_mask(age, cls, labels)[0]) for low, age in TIERS]
    for (_, younger), (_, older) in zip(masks, masks[1:]):
        # One number per film is only correct if every film allowed for a tier is allowed for older tiers too.
        assert not (younger & ~older).any(), "age tiers are not nested"
    for low, mask in reversed(masks):
        for i, allowed in enumerate(mask):
            if allowed:
                result[i] = low
    return result


def main():
    model = load_model()
    meta = model["meta"]
    cls, labels, tmdb, imdb = load_labels(model)
    ages = minimum_ages(cls, labels)
    rows = []
    for i in range(len(meta)):
        assert float(meta["pop"][i]).is_integer(), "popularity must be a whole number"
        rows.append({
            "id": str(int(meta.iid[i])),
            "title": meta.name[i],
            "originalTitle": meta.title[i],
            "searchText": f"{meta.name[i]} {meta.title[i]}".lower(),
            "year": meta.year[i],
            "genres": sorted(meta.genre_set[i]),
            "popularity": int(meta["pop"][i]),
            "ageLabel": core.display_label(cls[i], labels[i]),
            "minimumAge": ages[i],
            "tmdbId": int(tmdb[i]) if tmdb[i] == tmdb[i] and tmdb[i] else None,      # NaN is not equal to itself
            "imdbId": imdb[i] if isinstance(imdb[i], str) else None,
        })
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    print(f"{len(rows)} films written to {os.path.abspath(OUT)}")


if __name__ == "__main__":
    main()
