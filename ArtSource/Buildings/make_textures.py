"""Paints the buildings' textures: simple, flat colours and crisp lines, with no noise, grime or bumps. Run by Blender,
in the background:

  blender -b --factory-startup --python ArtSource/Buildings/make_textures.py

Everything is drawn from scratch here, and every texture repeats without a seam. The textures are put together in two
sheets of 8 x 4 squares, which Unity reads as texture arrays, so every building can share one material:
  T_Building_Albedo.png   colour; alpha is how much a building's own colour tints it
  T_Building_Surface.png  red and green: bumps (a normal map's x and y); blue: smoothness
"""
import os
import struct
import zlib

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Assets", "_Project", "Level", "Kit", "Textures")
N = 1024
COLUMNS, ROWS = 8, 4

# In sheet order. Walls and floors repeat every so many metres; windows and facades (one bay of one floor) fit a square.
SIZES = {
    "brick": 2.0, "concrete": 3.0, "stone": 2.4, "plaster": 3.0, "metal": 2.4, "pavers": 2.0, "membrane": 4.0, "floor": 2.4,
    "rough": 1.5, "steel": 1.5, "wood": 1.2, "glass": 3.0,
    "w_sash": 0, "w_casement": 0, "w_industrial": 0, "w_large": 0, "w_broken": 0, "shopfront": 0,
    "f_brick": 0, "f_deco": 0, "f_brutal": 0, "f_loft": 0, "f_plaster": 0, "f_panel": 0, "f_grid": 0, "f_curtain": 0,
    "f_decrepit": 0, "bare": 2.0, "quoin": 0, "pane": 0, "f_curtain_dark": 0, "duct": 1.8,
}
NAMES = list(SIZES)
INDEX = {name: i for i, name in enumerate(NAMES)}

# Each style's bay width and floor height, where the window is in it (fractions: left, right, bottom, top), and its
# window, wall and extras. build_buildings.py models the same layout close up.
STYLES = {
    "brick":    dict(bay=2.6, floor=3.3, window=(0.28, 0.72, 0.25, 0.76), pane="w_sash", wall="brick", sill=1, lintel=1, quoin=1, course=4),
    "deco":     dict(bay=2.3, floor=3.5, window=(0.22, 0.78, 0.32, 0.94), pane="w_casement", wall="stone", spandrel=1),
    "brutal":   dict(bay=3.6, floor=3.5, window=(0.12, 0.88, 0.34, 0.82), pane="w_large", wall="concrete", band=1, sill=1),
    "loft":     dict(bay=3.9, floor=4.2, window=(0.14, 0.86, 0.18, 0.84), pane="w_industrial", wall="brick", sill=1, lintel=1, course=4),
    "plaster":  dict(bay=3.0, floor=3.3, window=(0.29, 0.71, 0.05, 0.77), pane="w_casement", wall="plaster", band=1, rail=1, lintel=1),
    "panel":    dict(bay=2.4, floor=3.4, window=(0.0, 1.0, 0.34, 0.80), pane="w_large", wall="metal"),
    "grid":     dict(bay=3.0, floor=3.4, window=(0.08, 0.92, 0.27, 0.95), pane="w_large", wall="concrete", spandrel=1, course=5),
    "decrepit": dict(bay=3.2, floor=3.5, window=(0.27, 0.73, 0.26, 0.78), pane="w_broken", wall="plaster", sill=1, lintel=1, quoin=1, course=5),
}

Y, X = np.mgrid[0:N, 0:N]
U, V = (X + 0.5) / N, (Y + 0.5) / N         # v goes up


class Tex:
    def __init__(self, colour=(0.85,) * 3, mask=1.0, smooth=0.12, size=2.0):
        self.c = np.ones((N, N, 3)) * np.array(colour)
        self.m, self.s = np.full((N, N), float(mask)), np.full((N, N), float(smooth))
        self.h = np.zeros((N, N))       # height, in metres
        self.size = size if isinstance(size, tuple) else (size, size)

    def box(self, x0, x1, y0, y1, colour=None, mask=None, smooth=None, height=None, shade=None):
        area = (U >= x0) & (U < x1) & (V >= y0) & (V < y1)
        return self.paint(area, colour, mask, smooth, height, shade)

    def paint(self, area, colour=None, mask=None, smooth=None, height=None, shade=None):
        if colour is not None: self.c[area] = np.array(colour)
        if mask is not None: self.m[area] = mask
        if smooth is not None: self.s[area] = smooth
        if height is not None: self.h[area] = height
        if shade is not None: self.c[area] *= shade
        return area

    def surface(self):
        flat = np.full((N, N), 128 / 255)
        return np.stack([flat, flat, self.s], -1)


def lines(t, across, up, width, shade, offset=0.0):
    """Thin, slightly darker lines round plain blocks."""
    row = np.floor(V * up)
    a = (U * across + offset * (row % 2)) % 1 * t.size[0] / across
    b = (V * up) % 1 * t.size[1] / up
    edge = np.minimum(np.minimum(a, t.size[0] / across - a), np.minimum(b, t.size[1] / up - b))
    t.paint(edge < width / 2, shade=shade)
    return t


def make_walls():
    r = {name: Tex((1.0,) * 3, smooth=0.08, size=SIZES[name]) for name in ("brick", "concrete", "stone", "plaster", "membrane", "steel")}
    r["metal"] = lines(Tex((1.0,) * 3, smooth=0.15, size=2.4), 2, 2, 0.03, 0.88)
    r["pavers"] = Tex((1.0,) * 3, smooth=0.06, size=2.0)
    r["floor"] = Tex((1.0,) * 3, smooth=0.1, size=2.4)
    r["floor"].c *= np.where(((U * 2).astype(int) + (V * 2).astype(int)) % 2, 1.0, 0.93)[..., None]

    # Broken concrete: big flat facets in three greys.
    t = Tex((1.0,) * 3, smooth=0.04, size=1.5)
    rng = np.random.default_rng(17)
    points, tones = rng.random((26, 2)), rng.choice((0.80, 0.90, 1.0), 26)
    best, which = np.full((N, N), 9.0), np.zeros((N, N), int)
    for i, (px, py) in enumerate(points):
        dx, dy = np.abs(U - px), np.abs(V - py)
        d = np.minimum(dx, 1 - dx) ** 2 + np.minimum(dy, 1 - dy) ** 2
        which[d < best] = i
        best = np.minimum(best, d)
    t.c *= tones[which][..., None]
    r["rough"] = t

    t = Tex((1.0,) * 3, smooth=0.06, size=1.2)
    t.c *= np.array((1.0, 0.93, 0.97))[(V * 3).astype(int)][..., None]
    t.paint(np.abs((V * 3 + 0.5) % 1 - 0.5) < 0.02, shade=0.72)
    r["wood"] = t
    r["glass"] = Tex((1.0,) * 3, smooth=0.55, size=3.0)
    # Sheet metal ducts: panels with a seam round them and a faint X pressed in.
    t = Tex((1.0,) * 3, smooth=0.3, size=1.8)
    t.paint((np.abs(U - V) < 0.006) | (np.abs(U + V - 1) < 0.006), shade=0.91)
    r["duct"] = lines(t, 1, 1, 0.06, 0.70)
    # The brick under fallen plaster: a few big bricks picked out on plain colour.
    t = Tex((1.0,) * 3, smooth=0.06, size=2.0)
    r["bare"] = lines(t, 4, 10, 0.03, 0.80, 0.5)
    return r


FRAME, PANE = (0.13, 0.14, 0.18), np.array((0.40, 0.62, 0.76))


def window(across, up, frame, bar, size):
    """Glass in a dark frame. The glass is grey, getting lighter lower down, and the building gives it its colour."""
    t = Tex((1.0,) * 3, 1, 0.6, size)
    t.c *= (1.0 - 0.34 * V)[..., None]
    t.paint((U * size[0] + V * size[1] > 0.95 * size[1]) & (U * size[0] + V * size[1] < 1.2 * size[1]), shade=1.07)
    fu, fv = frame / size[0], frame / size[1]
    bu, bv = bar / size[0] / 2, bar / size[1] / 2
    solid = (U < fu) | (U > 1 - fu) | (V < fv) | (V > 1 - fv)
    for i in range(1, across):
        solid |= np.abs(U - (fu + (1 - 2 * fu) * i / across)) < bu
    for j in range(1, up):
        solid |= np.abs(V - (fv + (1 - 2 * fv) * j / up)) < bv
    t.paint(solid, FRAME, 0, 0.1)
    return t


def make_windows():
    r = {
        "w_sash": window(2, 2, 0.10, 0.06, (1.3, 1.85)),
        "w_casement": window(2, 2, 0.10, 0.07, (1.28, 2.2)),
        "w_industrial": window(3, 3, 0.10, 0.07, (2.8, 2.8)),
        "w_large": window(2, 2, 0.09, 0.07, (2.5, 1.8)),
    }
    # An abandoned window: dark inside, with jagged glass left round each pane.
    t = window(2, 2, 0.10, 0.07, (1.5, 1.8))
    frame = t.s < 0.3
    t.c *= np.array((0.46, 0.58, 0.64))
    t.m[:] = 0
    rng = np.random.default_rng(47)
    dark = np.zeros((N, N), bool)
    for cx, cy in ((0.28, 0.27), (0.72, 0.27), (0.28, 0.73), (0.72, 0.73)):
        count = 11
        angles = (np.arange(count) + rng.uniform(-0.3, 0.3, count)) * 2 * np.pi / count
        reach = np.where(np.arange(count) % 2, rng.uniform(0.26, 0.36, count), rng.uniform(0.12, 0.20, count))
        points = [(cx + np.cos(g) * k, cy + np.sin(g) * k) for g, k in zip(angles, reach)]
        hole = np.zeros((N, N), bool)
        for (ax, ay), (bx, by) in zip(points, points[1:] + points[:1]):
            hole ^= ((ay > V) != (by > V)) & (U < (bx - ax) * (V - ay) / (by - ay + 1e-12) + ax)
        dark |= hole & (np.abs(U - cx) < 0.215) & (np.abs(V - cy) < 0.215)
    t.paint(frame, FRAME, 0, 0.1)
    t.paint(dark & ~frame, (0.07, 0.08, 0.10), 0, 0.05)
    r["w_broken"] = t

    # Street level, one shop wide (4 m) and 4.5 m tall.
    t = Tex((1.0,) * 3, size=(4.0, 4.5), smooth=0.08)
    t.box(0, 1, 0, 0.08, shade=0.75)
    t.box(0.05, 0.95, 0.75, 0.90, (0.23, 0.25, 0.29), 0)
    t.box(0.07, 0.62, 0.10, 0.70, FRAME, 0)
    t.box(0.66, 0.94, 0.0, 0.70, FRAME, 0)
    for x0, x1, y0, y1 in ((0.09, 0.335, 0.13, 0.68), (0.355, 0.60, 0.13, 0.68), (0.69, 0.91, 0.05, 0.67)):
        t.box(x0, x1, y0, y1, PANE, 0, 0.45)
    r["shopfront"] = t

    # Blocks up the corner of a building, long and short in turn (0.75 m wide and 0.9 m tall).
    t = Tex((1.0,) * 3, size=(0.75, 0.9), smooth=0.08)
    t.box(0, 0.73, 0.03, 0.46, (0.80, 0.77, 0.70), 0)
    t.box(0, 0.47, 0.53, 0.96, (0.80, 0.77, 0.70), 0)
    r["quoin"] = t
    return r


def sample(t, width, height, across, up):
    """A wall texture repeated a whole number of times over a bay, a window squeezed to fit, and so on."""
    out = Tex(size=(width, height))
    xs = ((U * across) % 1 * N).astype(int) % N
    ys = ((V * up) % 1 * N).astype(int) % N
    out.c, out.m, out.s, out.h = t.c[ys, xs].copy(), t.m[ys, xs].copy(), t.s[ys, xs].copy(), t.h[ys, xs].copy()
    return out


def inset(t, w, x0, x1, y0, y1, depth):
    a = (U >= x0) & (U < x1) & (V >= y0) & (V < y1)
    xs = np.clip((U - x0) / (x1 - x0) * N, 0, N - 1).astype(int)
    ys = np.clip((V - y0) / (y1 - y0) * N, 0, N - 1).astype(int)
    for name in ("c", "m", "s"):
        getattr(t, name)[a] = getattr(w, name)[ys, xs][a]
    glass = a & (w.m[ys, xs] > 0.5)
    t.c[glass] *= PANE
    t.m[glass] = 0
    # The shadow under the top of the hole: one flat, darker strip.
    t.c[a & (V > y1 - 0.16 / t.size[1])] *= 0.72

def make_facades(walls, windows):
    r = {}
    for name, s in STYLES.items():
        bay, floor, (x0, x1, y0, y1) = s["bay"], s["floor"], s["window"]
        wall = walls[s["wall"]]
        t = sample(wall, bay, floor, round(bay / 1.2), round(floor / 1.2)) if s["wall"] == "metal" else Tex(
            (1.0,) * 3, smooth=0.08, size=(bay, floor))
        if s.get("band"):
            t.box(0, 1, 0, 0.045, (0.80, 0.77, 0.70), 0)
        if s.get("spandrel"):
            t.box(x0, x1, 0, y0, (0.74,) * 3, 1, 0.1)
        inset(t, windows[s["pane"]], x0, x1, y0, y1, 0.18)
        if s.get("lintel"):
            t.box(x0 - 0.06, x1 + 0.06, y1, y1 + 0.078, (0.80, 0.77, 0.70), 0, 0.08)
        if s.get("sill"):
            t.box(x0 - 0.06, x1 + 0.06, y0 - 0.05, y0, (0.80, 0.77, 0.70), 0, 0.08)
            t.box(x0 - 0.04, x1 + 0.04, y0 - 0.085, y0 - 0.05, shade=0.7)
        if s.get("rail"):
            for c in np.linspace(x0 + 0.015, x1 - 0.015, 9):
                t.box(c - 0.004, c + 0.004, y0, y0 + 0.30, (0.20, 0.22, 0.26), 0, 0.4, 0.0)
            t.box(x0, x1, y0 + 0.29, y0 + 0.31, (0.20, 0.22, 0.26), 0, 0.4, 0.02)
        r["f_" + name] = t

    # Glass towers: one pane, lighter lower down, with a soft diagonal shine. Then the same pane in its frame.
    def shaded(u, v, t):
        t.c *= (1.04 - 0.30 * v)[..., None]
        t.paint((u * 2.3 + v * 2.8 > 2.5) & (u * 2.3 + v * 2.8 < 3.2), shade=1.07)
        return t
    r["pane"] = shaded(U, V, Tex((1.0,) * 3, 1, 0.6, (2.2, 2.8)))
    for name, frame in (("f_curtain", (0.76, 0.76, 0.74)), ("f_curtain_dark", (0.24, 0.27, 0.36))):
        t = shaded(np.clip((U - 0.04) / 0.92, 0, 1), np.clip((V - 0.03) / 0.94, 0, 1), Tex((1.0,) * 3, 1, 0.6, (2.4, 3.0)))
        t.paint(V > 0.91, shade=0.75)
        edge = np.minimum(np.minimum(U, 1 - U) * 2.4, np.minimum(V, 1 - V) * 3.0)
        t.paint(edge < 0.09, frame, 0.0, 0.1)
        r[name] = t
    return r


def write_png(path, array):
    """array: rows from the top, 0-1."""
    data = np.clip(array * 255 + 0.5, 0, 255).astype(np.uint8)
    height, width, channels = data.shape
    # Each row as the difference from the one above, which packs much smaller.
    up = data.copy()
    up[1:] -= data[:-1]
    raw = np.concatenate([np.full((height, 1), 2, np.uint8), up.reshape(height, -1)], 1).tobytes()

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, {3: 2, 4: 6}[channels], 0, 0, 0)) +
                chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(os.path.join(HERE, "textures"), exist_ok=True)
    walls = make_walls()
    windows = make_windows()
    made = {**walls, **windows, **make_facades(walls, windows)}
    albedo, surface = np.ones((ROWS * N, COLUMNS * N, 4)), np.full((ROWS * N, COLUMNS * N, 3), 0.5)
    for name, i in INDEX.items():
        y, x = i // COLUMNS * N, i % COLUMNS * N
        t = made[name]
        colour = np.concatenate([t.c, t.m[..., None]], -1)[::-1]
        bumps = t.surface()[::-1]
        albedo[y:y + N, x:x + N], surface[y:y + N, x:x + N] = colour, bumps
        write_png(os.path.join(HERE, "textures", name + ".png"), colour)        # for the .blend files
        write_png(os.path.join(HERE, "textures", name + "_surface.png"), bumps)
    write_png(os.path.join(OUT, "T_Building_Albedo.png"), albedo)
    # Bumps look the same at half the size.
    surface = (surface[::2, ::2] + surface[1::2, ::2] + surface[::2, 1::2] + surface[1::2, 1::2]) / 4
    write_png(os.path.join(OUT, "T_Building_Surface.png"), surface)
    print("TEXTURES done:", len(INDEX))


if __name__ == "__main__":
    main()
