"""Paints the wallpapers of the themes that come with the app. Needs numpy and Pillow.   python walls.py"""
from pathlib import Path
import numpy as np
from PIL import Image
OUT = Path(__file__).resolve().parent.parent / "assets" / "walls"; OUT.mkdir(exist_ok=True); W, H = 2560, 1440
def rgb(s): return np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)]) / 255
def paint(name, sky, folds, seed, tilt):
    """Folds of cloth, one before the other: each is bright at its edge, gets darker further down, and throws a shadow on the one behind it."""
    r = np.random.default_rng(seed); y, x = np.mgrid[0:H, 0:W].astype(np.float32); u = x / H; v = y / H; t = np.clip(v * .8 + u * .12, 0, 1)[..., None]; a = rgb(sky[0]) * (1 - t) + rgb(sky[1]) * t; n = len(folds)
    for i, (lit, deep) in enumerate(folds):
        p = r.uniform(0, 6.3, 3); base = .22 + .74 * (i + .35) / n; edge = base + tilt * (u - .9) * (1 if i % 2 else -.7) + .105 * np.sin(u * 1.9 + p[0]) + .045 * np.sin(u * 3.7 + p[1]) + .012 * np.sin(u * 7.1 + p[2]); slope = np.gradient(edge, axis=1) * H; d = (v - edge) / np.sqrt(1 + slope ** 2)
        a = a * (1 - .42 * np.exp(-(np.clip(-d, 0, 1) / .085) ** 1.1) * (d < 0))[..., None]  # the shadow
        k = np.clip(d / (.42 - .02 * i), 0, 1) ** .72; c = rgb(lit) * (1 - k[..., None]) + rgb(deep) * k[..., None]; glow = np.exp(-(np.clip(d, 0, 1) / .018) ** 1.2) * (.5 + .5 * np.clip(-slope * 1.4 + .3, 0, 1)); c = c + (1 - c) * (.55 * glow + .10 * np.exp(-((d - .13) / .07) ** 2))[..., None]
        m = np.clip(d * H + .5, 0, 1)[..., None]; a = a * (1 - m) + c * m
    a = a + r.normal(0, .0035, a.shape)  # a trace of noise, or the soft colours would show steps
    f = OUT / f"{name}.jpg"; Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255 + .5)).save(f, quality=90, subsampling=0); print(name, f.stat().st_size // 1024, "KB")
paint("aurora", ("06222b", "1a6a72"), [("2f9d93", "0e4a55"), ("7fe0b8", "1d7f7c"), ("c9f4cf", "3aa48f"), ("4fc3b0", "0c4450"), ("9be8d0", "14606a")], 4, .22)
paint("dusk", ("2a1b4e", "7a4a9a"), [("8a5bb8", "3a2568"), ("f08fb0", "8a3f86"), ("ffc9b8", "d0587c"), ("b65a9c", "4a2266"), ("ffb39a", "a23a6e")], 11, .18)
paint("lagoon", ("0a2c66", "2f7fd0"), [("3b93e6", "0d3f8c"), ("8fd6ff", "2a7fd8"), ("dff4ff", "66b4ee"), ("4aa2ee", "0c3c86"), ("aee2ff", "1c62b8")], 23, .20)
paint("dune", ("7a4a34", "e2a876"), [("e9b488", "9a5a3c"), ("ffdcb0", "d08a58"), ("fff0d8", "e6b07c"), ("d98e5c", "7c4428"), ("ffd2a0", "b0683c")], 37, .16)
paint("graphite", ("15171c", "3a3f4a"), [("565d6c", "1e2129"), ("9aa3b4", "3c424f"), ("d5dbe6", "6e7686"), ("596071", "1a1d24"), ("aab3c4", "343a46")], 52, .20)
