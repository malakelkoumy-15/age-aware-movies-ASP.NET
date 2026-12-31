"""Loads the trained model. Same steps as load_model_file() in the old backend/main.py."""
import gzip
import os
import pickle

import numpy as np
import pandas as pd

import core

HERE = os.path.dirname(os.path.abspath(__file__))
MODEL_FILE = os.path.join(HERE, "model.pkl.gz")
ITEM_RATINGS = os.path.join(HERE, "item_ratings.csv")


def load_model(path=MODEL_FILE):
    with gzip.open(path, "rb") as f:
        model = pickle.load(f)
    model["W"], model["Wn"] = model["W"].toarray(), model["Wn"].toarray()
    m = model["meta"]
    meta = pd.DataFrame({c: m["data"][c] for c in m["columns"]})
    for c, dt in m["dtypes"].items():                 # numbers keep their exact type
        if dt in ("int64", "int32", "float64", "float32"):
            meta[c] = np.asarray(m["data"][c], dtype=dt)
    model["meta"] = meta
    model["S_content"] = (model["C"] @ model["C"].T).toarray().astype(np.float32)
    return model


def load_labels(model):
    """cls, labels, tmdb, imdb: one value per film, in the order of the model."""
    return core.load_labels(model["meta"].iid, ITEM_RATINGS)
