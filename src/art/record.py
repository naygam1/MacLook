"""Paints the record player: the record, the arm, its foot and the button. Needs numpy and Pillow.   python record.py"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
OUT = Path(__file__).resolve().parent.parent / "assets" / "record"; OUT.mkdir(exist_ok=True); rng = np.random.default_rng(7)
def grid(w, h, k):  # the middle of every pixel, in units, k pixels for each
    y, x = np.mgrid[0:round(h * k), 0:round(w * k)].astype(float); return (x + .5) / k, (y + .5) / k
def cov(d, k): return np.clip(.5 - d * k, 0, 1)  # how much of a pixel lies inside, d = distance to the edge
def box(x, y, cx, cy, w, h, r): qx, qy = np.abs(x - cx) - w / 2 + r, np.abs(y - cy) - h / 2 + r; return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
def over(a, c, m): c = np.broadcast_to(np.asarray(c, float), a.shape[:2] + (3,)) if np.ndim(c) < 3 else c; m = m[..., None]; rgb = a[..., :3] * (1 - m) + c * m; al = a[..., 3:] * (1 - m) + m; return np.dstack([rgb, al])  # premultiplied
def save(a, name):
    al = a[..., 3:]; rgb = np.where(al > 1e-4, a[..., :3] / np.maximum(al, 1e-4), 0); Image.fromarray(np.uint8(np.clip(np.dstack([rgb, al]), 0, 1) * 255 + .5)).save(OUT / name, optimize=True); print(name, a.shape[:2], (OUT / name).stat().st_size // 1024, "KB")
def metal(t, lo=.36, hi=1.0):  # light on a round bar; t runs from -1 to 1 across it
    return lo + (hi - lo) * np.exp(-((t + .38) / .30) ** 2) + .24 * np.exp(-((t - .55) / .22) ** 2) - .20 * np.clip(np.abs(t) - .72, 0, 1) / .28

# ---- the record, 900 pixels, without its label: that turns, the light on the record does not
n = 900; y, x = np.mgrid[0:n, 0:n]; x = (x + .5) / n * 2 - 1; y = (y + .5) / n * 2 - 1; r = np.hypot(x, y); a = np.arctan2(y, x)
fine = np.interp(r, np.linspace(0, 1.42, 1500), np.convolve(rng.normal(0, 1, 1500), [.25, .5, .25], "same")); v = .050 + .010 * fine  # every ring a little different
def light(at, wide): d = np.angle(np.exp(1j * (a - at))); return np.exp(-(d / wide) ** 2)
sheen = light(-2.25, .26) + light(.89, .26) + .55 * (light(-2.62, .12) + light(.52, .12)) + .28 * (light(-1.2, .5) + light(1.94, .5)); v = v + sheen * (.17 + .050 * fine) * np.clip((r - .30) / .12, 0, 1) * (.72 + .28 * np.cos(r * 9))
for q, w in ((.945, .010), (.80, .005), (.665, .006), (.545, .005), (.43, .014)): v = np.where(np.abs(r - q) < w, v * .45 + .012, v)  # the quiet rings between two songs
v += .22 * np.exp(-((r - .985) / .006) ** 2) * (.35 + .65 * np.clip(-(x * .55 + y * .83), 0, 1)); v = np.where(r < .36, .07 + .03 * fine * .3, v)
img = np.dstack([v * .98, v * 1.0, v * 1.045]); Image.fromarray(np.uint8(np.clip(img, 0, 1) * 255 + .5)).save(OUT / "disc.jpg", quality=90); print("disc", (OUT / "disc.jpg").stat().st_size // 1024, "KB")

# ---- the arm: 64 x 252 units, turned around the point 32, 46; it hangs straight down, and the needle is 180 below that point
K = 4; W, H = 64, 252; X, Y = grid(W, H, K); A = np.zeros(X.shape + (4,)); cx, cy = 32, 46
def bar(a, x0, y0, x1, y1, w, lo=.36, hi=1.0, tint=(1, 1, 1.02)):  # a round metal bar between two points
    dx, dy = x1 - x0, y1 - y0; L = np.hypot(dx, dy); u = ((X - x0) * dx + (Y - y0) * dy) / L; s = (-(X - x0) * dy + (Y - y0) * dx) / L; d = np.maximum(np.abs(s) - w / 2, np.maximum(-u, u - L)); return over(a, metal(-s / (w / 2), lo, hi)[..., None] * np.array(tint), cov(d, K))
A = bar(A, cx, cy - 36, cx, cy - 12, 15, .30, .95); ring = np.abs(((Y - cy + 36) % 3) - 1.5) < .55; A[..., :3] *= np.where((ring & (Y < cy - 13) & (Y > cy - 35))[..., None], .72, 1)  # the weight at its back end, with grooves
A = bar(A, cx, cy - 40, cx, cy - 36, 11, .25, .85); A = bar(A, cx, cy - 12, cx, cy + 8, 7.5, .22, .80)
pts = [(cx, cy + 6), (cx, cy + 96)]; t = np.linspace(0, 1, 26); pts += [(cx + 7.5 * (np.sin(np.pi * (q - .5)) + 1) / 2 * 1.0, cy + 96 + 52 * q) for q in t[1:]]  # a straight tube that bends a little at the end
for p, q in zip(pts, pts[1:]): A = bar(A, *p, *q, 5.0)
hx, hy = pts[-1]; A = bar(A, hx - .3, hy - 3, hx - .9, hy + 5, 7.4, .30, .92)
c, s = np.cos(.20), np.sin(.20); u = (X - hx) * c + (Y - hy) * s; w = -(X - hx) * s + (Y - hy) * c; d = box(u, w, 0, 19, 13, 31, 3.2); shade = .115 + .10 * np.clip(-u / 6.5, 0, 1) ** 2 + .05 * (w < 7); A = over(A, np.dstack([shade] * 3), cov(d, K))  # the head, black
for k in (11, 17): A = over(A, (.62, .62, .64), cov(np.hypot(u - 0, w - k) - 1.35, K))
A = bar(A, hx + 1.5, hy + 21.3, hx + 13, hy + 18.6, 1.9, .40, 1.0); save(A, "arm.png")
sh = Image.fromarray(np.uint8(A[..., 3] * 255)).filter(ImageFilter.GaussianBlur(2.1 * K)); B = np.zeros_like(A); B[..., 3] = np.asarray(sh) / 255; save(B, "arm-shadow.png")

# ---- its foot, 64 x 64
X, Y = grid(64, 64, K); R = np.hypot(X - 32, Y - 32); T = np.arctan2(Y - 32, X - 32); F = np.zeros(X.shape + (4,)); turn = .5 + .5 * np.cos(2 * (T + .96)); F = over(F, (.46 + .44 * turn)[..., None] * np.array([1, 1, 1.02]), cov(R - 25, K)); F = over(F, (.10, .10, .11), cov(R - 21.5, K)); F = over(F, (.30 + .55 * (.5 + .5 * np.cos(2 * (T - .6))))[..., None] * np.array([1, 1, 1.02]), cov(R - 18.5, K)); F = over(F, (.13, .13, .14), cov(R - 11.5, K)); save(F, "foot.png")
# ---- the button, 44 x 44: brushed metal, turned on a lathe
X, Y = grid(44, 44, 6); R = np.hypot(X - 22, Y - 22); T = np.arctan2(Y - 22, X - 22); V = np.zeros(X.shape + (4,)); g = .5 + .5 * np.cos(2 * (T + .8)); g = .60 + .32 * g ** 1.6 + .025 * np.sin(R * 14) + .02 * rng.normal(0, 1, R.shape); V = over(V, (.34 + .40 * np.clip((Y - 4) / 36, 0, 1))[..., None] * np.array([1, 1, 1.01]), cov(R - 18.5, 6)); V = over(V, np.clip(g, 0, 1)[..., None] * np.array([1, 1, 1.01]), cov(R - 16.6, 6)); save(V, "button.png")
