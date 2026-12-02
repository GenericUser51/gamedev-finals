"""Builds the textured buildings from their exact collision shapes. Run by Blender, in the background:

  blender -b --factory-startup --python ArtSource/Buildings/build_buildings.py -- route          (the 27 route buildings)
  blender -b --factory-startup --python ArtSource/Buildings/build_buildings.py -- city           (the 104 city buildings)
  blender -b --factory-startup --python ArtSource/Buildings/build_buildings.py -- BLD_16_Skyscraper ...

Run make_textures.py first. It writes Assets/_Project/Level/Kit/Details/*.fbx (or Level/City/SM_City_Details.fbx), with
a full (_LOD0), far-away (_LOD1) and see-through glass (_GLASS) mesh for each building, and .blend files to look at.

The rules:
  - The collision decides everything. Walls, roofs, floors and openings stay exactly where they are. Sills and other
    trim stick out at most 6 cm. Around an opening, broken edges reach in a little, but leave the way through clear.
  - Every building carries on down to the street at STREET.
  - Windows line up with the floors. Between NEAR_LOW and NEAR_HIGH, where the player can be, they're modelled. Above
    and below that, they're painted on with the same layout, which costs next to nothing to draw.
  - Parts with a colour that shows how to use them (ledges, planks, scaffolding, wall-run signs...) aren't touched.

Coordinates are Unity's (metres, y up, x east, z north) until the mesh is made.
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from make_textures import INDEX, SIZES, STYLES     # noqa: E402

LEVEL = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Assets", "_Project", "Level")
UP, DOWN = Vector((0, 1, 0)), Vector((0, -1, 0))
EPS = 1e-4
STREET = -25.0
NEAR_LOW, NEAR_HIGH = 4.0, 36.0
SHOP, CROWN = 4.5, 1.1
EDGE = 0.04                 # rounded-off roof edge
OUT_MAX = 0.14              # how far trim may stick out
CORE = 0.5                  # a plain core behind the walls, so hairline gaps can't show the sky
THIN = 0.85
AO_RAYS, AO_DISTANCE = 28, 2.6
REACH_SIDE, REACH_TOP = 0.34, 1.05      # how far broken edges may reach into an opening
WHITE, DARK = (1, 1, 1), (0.10, 0.11, 0.13)
PANES, LIT = ((0.40, 0.62, 0.76), (0.40, 0.62, 0.76), (0.34, 0.55, 0.70)), (0.93, 0.74, 0.38)
BRICK_UNDER, RUST = (0.50, 0.25, 0.21), (0.34, 0.25, 0.27)

# ---------------------------------------------------------------------------- looks

# A building's colours: wall, trim, frame, roof. They're rich but not bright, and stay away from teal, orange and
# yellow: those show players what they can climb and run along. STONE is also the colour of the trim on the painted
# windows.
STONE, SNOW = (0.80, 0.77, 0.70), (0.96, 0.97, 0.98)
COLOURS = {
    "dusty": ((0.53, 0.21, 0.19), STONE, SNOW, (0.31, 0.31, 0.35)),
    "brown": ((0.41, 0.27, 0.22), STONE, SNOW, (0.30, 0.29, 0.31)),
    "cream": ((0.74, 0.67, 0.54), STONE, SNOW, (0.40, 0.39, 0.40)),
    "coal": ((0.24, 0.26, 0.32), STONE, SNOW, (0.24, 0.25, 0.30)),
    "sandstone": ((0.70, 0.62, 0.50), STONE, SNOW, (0.40, 0.38, 0.38)),
    "limestone": ((0.70, 0.69, 0.66), (0.84, 0.82, 0.76), SNOW, (0.40, 0.41, 0.45)),
    "slate": ((0.36, 0.45, 0.58), STONE, SNOW, (0.30, 0.33, 0.40)),
    "concrete": ((0.56, 0.58, 0.62), STONE, SNOW, (0.34, 0.35, 0.40)),
    "warm": ((0.60, 0.42, 0.38), STONE, SNOW, (0.36, 0.33, 0.35)),
    "white": ((0.87, 0.85, 0.80), (0.72, 0.69, 0.62), SNOW, (0.40, 0.40, 0.43)),
    "sage": ((0.43, 0.55, 0.43), STONE, SNOW, (0.33, 0.37, 0.36)),
    "powder": ((0.41, 0.55, 0.69), STONE, SNOW, (0.32, 0.36, 0.43)),
    "blush": ((0.68, 0.48, 0.46), STONE, SNOW, (0.37, 0.34, 0.37)),
    "silver": ((0.62, 0.67, 0.73), (0.78, 0.80, 0.82), SNOW, (0.36, 0.38, 0.43)),
    "ink": ((0.20, 0.23, 0.33), (0.36, 0.40, 0.50), SNOW, (0.30, 0.32, 0.38)),
    "bronze": ((0.42, 0.34, 0.30), (0.58, 0.51, 0.45), SNOW, (0.30, 0.28, 0.29)),
    "worn": ((0.56, 0.57, 0.58), (0.80, 0.77, 0.70), SNOW, (0.34, 0.35, 0.38)),
    "wornblue": ((0.45, 0.53, 0.61), (0.80, 0.77, 0.70), SNOW, (0.32, 0.35, 0.40)),
    "wornrose": ((0.58, 0.44, 0.42), (0.80, 0.77, 0.70), SNOW, (0.35, 0.33, 0.36)),
}
# Glass buildings: frame, three close shades of pane, roof.
GLASS = {
    "azure": ((0.72, 0.74, 0.77), (0.33, 0.52, 0.69), (0.36, 0.55, 0.72), (0.30, 0.49, 0.66), (0.40, 0.42, 0.47)),
    "teal": ((0.32, 0.35, 0.37), (0.46, 0.58, 0.52), (0.49, 0.61, 0.55), (0.43, 0.55, 0.49), (0.34, 0.36, 0.38)),
    "smoke": ((0.80, 0.77, 0.70), (0.28, 0.31, 0.38), (0.31, 0.34, 0.41), (0.25, 0.28, 0.35), (0.42, 0.42, 0.44)),
    "ink": ((0.20, 0.23, 0.33), (0.28, 0.38, 0.56), (0.31, 0.41, 0.59), (0.25, 0.35, 0.53), (0.30, 0.32, 0.38)),
}
# What sticks out of each one's frame: upright fins, a band at every floor, or a big grid.
GLASS_FRAMES = {"azure": "bands", "teal": "slim", "smoke": "grid", "ink": "fins"}
ROUTE = {
    "BLD_01": ("loft", "brown"), "BLD_02": ("deco", "sandstone"), "BLD_03A": ("brutal", "concrete"),
    "BLD_03B": ("brick", "dusty"), "BLD_03C": ("plaster", "sage"), "BLD_04": ("plaster", "white"),
    "BLD_05": ("panel", "ink"), "BLD_06": ("brick", "cream"), "BLD_07": ("loft", "coal"),
    "BLD_08": ("deco", "limestone"), "BLD_09A": ("plaster", "powder"), "BLD_09B": ("grid", "warm"),
    "BLD_10": ("brick", "brown"), "BLD_11": ("deco", "slate"), "BLD_12": ("grid", "ink"),
    "BLD_13": ("panel", "silver"), "BLD_14": ("loft", "dusty"), "BLD_15": ("plaster", "blush"),
    "BLD_21": ("brutal", "warm"), "BLD_23": ("deco", "sandstone"), "BLD_24": ("brutal", "slate"),
}
# Buildings you can go inside: decrepit, or glass with broken or dislodged panes (or both).
ENTER = {
    "BLD_16": ("decrepit", "worn"), "BLD_19": ("decrepit", "wornblue"), "BLD_22": ("decrepit", "wornrose"),
    "BLD_17": ("broken", "ink"), "BLD_18": ("dislodged", "smoke"), "BLD_20": ("both", "azure"),
}
CITY = [("brick", "dusty"), ("grid", "concrete"), ("deco", "limestone"), ("panel", "silver"), ("plaster", "white"),
        ("loft", "brown"), ("brutal", "concrete"), ("brick", "cream"), ("plaster", "powder"), ("deco", "slate"),
        ("panel", "ink"), ("grid", "warm"), ("loft", "coal"), ("plaster", "sage"), ("brick", "brown"),
        ("brutal", "warm"), ("deco", "sandstone"), ("panel", "bronze"), ("plaster", "blush"), ("loft", "dusty"),
        ("grid", "white"), ("brutal", "slate")]
CITY_ENTER = [("decrepit", "worn"), ("broken", "teal"), ("decrepit", "wornblue"), ("dislodged", "azure"),
              ("decrepit", "wornrose"), ("both", "smoke")]

# How some towers step in, high above anywhere you can get to: (how far up each step ends, how far west, east, south
# and north are set back by then, as a fraction of the narrower side).
TOWERS = {
    "BLD_16": [(0.45, (0, 0, 0, 0)), (0.77, (0.11, 0.11, 0.11, 0.11)), (1, (0.23, 0.23, 0.23, 0.23))],
    "BLD_17": [(0.50, (0, 0, 0, 0)), (1, (0, 0.30, 0, 0))],
    "BLD_18": [(0.50, (0, 0, 0, 0)), (1, (0.20, 0.20, 0.08, 0.08))],
    "BLD_19": [(0.55, (0, 0, 0, 0)), (1, (0.50, 0.50, 0.10, 0.10))],
    "BLD_20": [(0.40, (0, 0, 0, 0)), (0.70, (0, 0, 0.24, 0)), (1, (0.24, 0, 0.24, 0))],
}


def scale(c, k):
    return tuple(min(1.0, x * k) for x in c)


class Look:
    def __init__(self, style, colour, mode=None):
        self.style, self.mode, self.glass = style, mode, mode in ("broken", "dislodged", "both")
        if self.glass:
            self.frame, *self.panes, self.roof = GLASS[colour]
            self.pattern = GLASS_FRAMES[colour]
            self.wall, self.trim, self.wall_tex = self.frame, scale(self.frame, 1.05), "steel"
        else:
            self.wall, self.trim, self.frame, self.roof = COLOURS[colour]
            self.wall_tex = STYLES[style]["wall"]
        self.roof_tex = "membrane" if style in ("panel", "brutal", "loft", "decrepit") or self.glass else "pavers"


# ---------------------------------------------------------------------------- shapes

def anticlockwise(points):
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(points, points[1:] + points[:1]))
    return points if area > 0 else points[::-1]


def hull(points):
    points = sorted({(round(x, 4), round(z, 4)) for x, z in points})

    def half(pts):
        out = []
        for p in pts:
            while len(out) > 1 and ((out[-1][0] - out[-2][0]) * (p[1] - out[-2][1]) -
                                    (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0])) <= 1e-5:
                out.pop()
            out.append(p)
        return out[:-1]
    return half(points) + half(points[::-1])


class Solid:
    """A convex outline (x, z) between two heights."""

    def __init__(self, outline, bottom, top, kind, name):
        self.outline = anticlockwise([(float(x), float(z)) for x, z in outline])
        self.bottom, self.top, self.kind, self.name = bottom, top, kind, name
        xs, zs = [p[0] for p in self.outline], [p[1] for p in self.outline]
        self.x0, self.x1, self.z0, self.z1 = min(xs), max(xs), min(zs), max(zs)

    @staticmethod
    def box(x0, x1, z0, z1, bottom, top, kind, name):
        return Solid([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], bottom, top, kind, name)

    width = property(lambda self: self.x1 - self.x0)
    depth = property(lambda self: self.z1 - self.z0)
    height = property(lambda self: self.top - self.bottom)
    thickness = property(lambda self: min(self.width, self.depth))

    def edges(self):
        for a, b in zip(self.outline, self.outline[1:] + self.outline[:1]):
            along = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
            yield a, b, along, Vector((along.z, 0, -along.x))

    def contains(self, p, margin=0.0):
        if not self.bottom - margin <= p.y <= self.top + margin:
            return False
        return all((p.x - a[0]) * out.x + (p.z - a[1]) * out.z <= margin for a, _, _, out in self.edges())


def inset(outline, distance):
    lines = []
    for a, b in zip(outline, outline[1:] + outline[:1]):
        length = math.hypot(b[0] - a[0], b[1] - a[1])
        dx, dz = (b[0] - a[0]) / length, (b[1] - a[1]) / length
        lines.append((a[0] - dz * distance, a[1] + dx * distance, dx, dz))
    result = []
    for (px, pz, pdx, pdz), (qx, qz, qdx, qdz) in zip(lines[-1:] + lines[:-1], lines):
        t = ((qx - px) * qdz - (qz - pz) * qdx) / (pdx * qdz - pdz * qdx)
        result.append((px + pdx * t, pz + pdz * t))
    return result


def clip(shape, outline):
    """The part of a polygon inside a convex, anticlockwise one."""
    for a, b in zip(outline, outline[1:] + outline[:1]):
        def side(p):
            return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])
        result = []
        for p, q in zip(shape, shape[1:] + shape[:1]):
            sp, sq = side(p), side(q)
            if sp >= 0:
                result.append(p)
            if (sp > 0 > sq) or (sp < 0 < sq):
                t = sp / (sp - sq)
                result.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
        shape = result
        if len(shape) < 3:
            return []
    return shape


def overlaps(r, q, gap=EPS):
    return r[0] < q[1] - gap and r[1] > q[0] + gap and r[2] < q[3] - gap and r[3] > q[2] + gap


# Layers: "solid" and "trim" faces stay within the collision, give or take OUT_MAX (trim doesn't cast soft shadows,
# or it would darken the whole wall behind it). "broken" ones may reach into an opening, and
# "clear" ones are see-through glass.
class Model:
    def __init__(self, simple, seed):
        self.simple, self.random = simple, random.Random(seed)
        self.crash = None       # where the crane hit a glass building: (x, z, from height, to height, how far it reaches)
        self.faces = []         # (points, normal, texture, tint, uvs, layer, light or None to work it out)

    def face(self, points, normal, tex, tint=WHITE, uvs=None, layer="solid", light=None):
        points, normal = [Vector(p) for p in points], Vector(normal).normalized()
        area = sum(((points[i] - points[0]).cross(points[i + 1] - points[0]) for i in range(1, len(points) - 1)), Vector())
        if area.length < 1e-6:
            return
        if uvs is None:
            size = SIZES[tex] or 2.0
            if abs(normal.y) > 0.7:
                uvs = [(p.x / size, p.z / size) for p in points]
            else:
                flat = Vector((-normal.z, 0, normal.x)).normalized()
                uvs = [(p.dot(flat) / size, p.y / size) for p in points]
            du, dv = math.floor(min(u for u, _ in uvs)), math.floor(min(v for _, v in uvs))
            uvs = [(u - du, v - dv) for u, v in uvs]
        self.faces.append((points, normal, tex, tint, uvs, layer, light))

    def hexa(self, c, tex, tint, layer="solid"):
        """A box from its 8 corners: four round the bottom, then the four above them."""
        centre = sum(c, Vector()) / 8
        for ids in ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            pts = [c[i] for i in ids]
            n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
            if n.length < 1e-9:
                continue
            if n.dot(sum(pts, Vector()) / 4 - centre) < 0:
                n = -n
            n.normalize()
            # Along its longest side, so planks and scratches run the right way.
            a, b = pts[1] - pts[0], pts[3] - pts[0]
            if b.length > a.length:
                a, b = b, a
            size = SIZES[tex] or 2.0
            ua, ub = a.normalized(), b.normalized()
            self.face(pts, n, tex, tint, [((p - pts[0]).dot(ua) / size, (p - pts[0]).dot(ub) / size) for p in pts], layer)

    def bar(self, p, q, radius, tex, tint, layer="broken"):
        way = (q - p).normalized()
        a = way.orthogonal().normalized() * radius
        b = way.cross(a)
        self.hexa([p - a - b, p + a - b, p + a + b, p - a + b, q - a - b, q + a - b, q + a + b, q - a + b], tex, tint, layer)


class Wall:
    """An upright face, addressed by how far along it (s) and how high (y) you are."""

    def __init__(self, model, start, along, normal):
        self.model, self.along, self.normal = model, along, normal
        self.origin = Vector((start[0], 0, start[1]))
        self.mitre = (1.0, 1.0)     # how far trim carries on past each end to meet at the corner, for each metre it sticks out

    def point(self, s, y, depth=0.0):
        return self.origin + self.along * s + UP * y - self.normal * depth

    def shape(self, outline, tex, tint, depth=0.0, uvs=None, layer="solid", light=None):
        depths = depth if isinstance(depth, list) else [depth] * len(outline)
        self.model.face([self.point(s, y, d) for (s, y), d in zip(outline, depths)], self.normal, tex, tint, uvs, layer, light)

    def flat(self, s0, s1, y0, y1, tex, tint, depth=0.0, uv=None, layer="solid", light=None):
        if s1 - s0 > EPS and y1 - y0 > EPS:
            uvs = uv and [(uv[0], uv[2]), (uv[1], uv[2]), (uv[1], uv[3]), (uv[0], uv[3])]
            self.shape([(s0, y0), (s1, y0), (s1, y1), (s0, y1)], tex, tint, depth, uvs, layer, light)

    def sides(self, outline, near, far, tex, tint, layer="solid"):
        """The sides of a hole cut into the wall."""
        if self.model.simple:
            return
        area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(outline, outline[1:] + outline[:1]))
        for (s, y), (t, z) in zip(outline, outline[1:] + outline[:1]):
            inward = (self.along * (-(z - y)) + UP * (t - s)) * (1 if area > 0 else -1)
            if inward.length > 1e-6:
                self.model.face([self.point(s, y, near), self.point(t, z, near), self.point(t, z, far), self.point(s, y, far)],
                                inward, tex, tint, None, layer)

    def with_hole(self, outer, hole, tex, tint, depth=0.0, layer="solid", place=None):
        points = outer + hole
        for tri in tessellate_polygon([[Vector((s, y, 0)) for s, y in outer], [Vector((s, y, 0)) for s, y in hole]]):
            corners = [points[i] for i in tri]
            self.shape(corners, tex, tint, depth, place and [place(p) for p in corners], layer)

    def polygon(self, outline, tex, tint, depth=0.0, layer="solid"):
        for tri in tessellate_polygon([[Vector((s, y, 0)) for s, y in outline]]):
            self.shape([outline[i] for i in tri], tex, tint, depth, None, layer)

    def trim(self, s0, s1, y0, y1, out, tex, tint, length, over=0.0):
        """A strip that sticks out a little. over: how far it may go past the corners, so strips meet there."""
        s0, s1 = max(s0, -over * self.mitre[0]), min(s1, length + over * self.mitre[1])
        self.flat(s0, s1, y0, y1, tex, tint, -out, None, "trim")
        for y, n, light in ((y1, UP, None), (y0, DOWN, 0.45)):
            self.model.face([self.point(s0, y), self.point(s1, y), self.point(s1, y, -out), self.point(s0, y, -out)],
                            n, tex, tint, None, "trim", light)
        for s, n in ((s0, -self.along), (s1, self.along)):
            self.model.face([self.point(s, y0), self.point(s, y1), self.point(s, y1, -out), self.point(s, y0, -out)],
                            n, tex, tint, None, "trim")

    def fill(self, s0, s1, y0, y1, used, tex, tint):
        """Everything that isn't covered by the used rectangles."""
        used = [u for u in used if overlaps(u, (s0, s1, y0, y1))]
        ys = sorted({y0, y1} | {min(max(y, y0), y1) for u in used for y in u[2:4]})
        rows = []
        for a, b in zip(ys, ys[1:]):
            if b - a < EPS:
                continue
            gaps, s = [], s0
            for u in sorted(u for u in used if u[2] < b - EPS and u[3] > a + EPS):
                if u[0] > s + EPS:
                    gaps.append((s, min(u[0], s1)))
                s = max(s, u[1])
            if s < s1 - EPS:
                gaps.append((s, s1))
            if rows and rows[-1][2] == gaps:
                rows[-1] = (rows[-1][0], b, gaps)
            else:
                rows.append((a, b, gaps))
        for a, b, gaps in rows:
            # Split where it's close, so soft shadows look even.
            cuts = [a] + [y for y in (NEAR_LOW, NEAR_HIGH) if a < y < b] + [b]
            for c, d in zip(cuts, cuts[1:]):
                close = not self.model.simple and c >= NEAR_LOW - EPS and d <= NEAR_HIGH + EPS
                up = max(1, round((d - c) / 1.6)) if close else 1
                for left, right in gaps:
                    across = max(1, round((right - left) / 1.6)) if close else 1
                    for i in range(across):
                        for j in range(up):
                            self.flat(left + (right - left) * i / across, left + (right - left) * (i + 1) / across,
                                      c + (d - c) * j / up, c + (d - c) * (j + 1) / up, tex, tint)


# ---------------------------------------------------------------------------- walls with windows

def facade(wall, length, y0, y1, look, street=False, skip=(), avoid=(), edged=True):
    """A wall with rows of windows. skip: rectangles left empty. avoid: heights kept plain (ledges go round there)."""
    model, rng, st = wall.model, wall.model.random, STYLES[look.style]
    trim_tex = "steel" if look.style == "panel" else "concrete" if look.style in ("brutal", "grid") else "stone"
    used = list(skip)
    avoid = [(0.0, length, a, b) for a, b in avoid]

    def clear(r, gap=0.0):
        r = (r[0] - gap, r[1] + gap, r[2] - gap, r[3] + gap)
        return not any(overlaps(r, q) for q in used) and not any(overlaps(r, q) for q in avoid)

    top = y1 - (EDGE if edged else 0)
    close = not model.simple and y0 < NEAR_HIGH and top > NEAR_LOW
    worn = look.style == "decrepit"
    band = (0.0, length, top - 1.0, top)
    if edged and y1 - y0 > 2.6 and clear(band):
        # The top edge stays flush with the collision. The cornice starts 22 cm below it, so it never looks like part
        # of the roof you land on or grab.
        wall.flat(0.0, length, top - 0.22, top, trim_tex, look.trim)
        wall.flat(0.0, length, top - 1.0, top - 0.22, trim_tex, scale(look.trim, 0.9))
        used.append(band)
        if close:
            pieces = [(0.0, length)]
            if worn:        # some of the cornice has fallen off
                cuts = sorted(rng.uniform(0.15, 0.85) * length for _ in range(2))
                pieces = [(0.0, cuts[0] - 0.5), (cuts[0] + 0.5, cuts[1] - 0.3), (cuts[1] + 0.6, length)]
            for p, q in pieces:
                if q - p < 0.3:
                    continue
                for low_y, high_y, out in ((0.42, 0.22, 0.13), (0.58, 0.42, 0.08), (1.0, 0.88, 0.05)):
                    wall.trim(p - (out if p == 0 else 0), q + (out if q == length else 0), top - low_y, top - high_y, out,
                              trim_tex, look.trim, length, out)
                if look.style not in ("grid", "panel", "brutal"):
                    count = max(1, round((q - p) / 0.62))
                    for i in range(count):
                        s = p + (q - p) * (i + 0.5) / count
                        wall.trim(s - 0.12, s + 0.12, top - 0.80, top - 0.58, 0.07, trim_tex, look.trim, length)
    elif edged and y1 - y0 > 1.0 and clear((0.0, length, top - 0.4, top)):
        wall.flat(0.0, length, top - 0.4, top, trim_tex, look.trim)
        used.append((0.0, length, top - 0.4, top))
    margin = min(0.95 if st.get("quoin") else 0.55, length * 0.14)
    across = max(1, round((length - margin * 2) / st["bay"]))
    bay = (length - margin * 2) / across
    base = SHOP if street else 0.3
    room = y1 - CROWN - y0 - base
    if room < 2.3 or bay < 1.5:
        wall.fill(0, length, y0, top, used, look.wall_tex, look.wall)
        return
    if street and length > 3:
        shops = max(1, round((length - margin * 2) / 4.0))
        wall.flat(margin, length - margin, y0, y0 + SHOP, "shopfront", scale(look.wall, 1.1), 0, (0, shops, 0, 1))
        used.append((margin, length - margin, y0, y0 + SHOP))
    floors = max(1, round(room / st["floor"]))
    height = room / floors
    x0, x1, low, high = st["window"]

    if st.get("quoin") and margin > 0.85:
        # Blocks up both corners: modelled close up, painted elsewhere.
        low_y, high_y = y0 + base, top - 1.02
        steps = [low_y] + ([y for y in (NEAR_LOW, NEAR_HIGH) if low_y < y < high_y] if close else []) + [high_y]
        for c0, c1 in zip(steps, steps[1:]):
            if close and c0 >= NEAR_LOW - EPS and c1 <= NEAR_HIGH + EPS:
                for k in range(math.ceil(c0 / 0.45), int((c1 - 0.42) / 0.45) + 1):
                    for side in (0, 1):
                        wide = 0.55 if (k + side) % 2 else 0.35
                        r = (0.0, wide, 0.45 * k + 0.02, 0.45 * k + 0.43) if not side else (length - wide, length, 0.45 * k + 0.02, 0.45 * k + 0.43)
                        if clear(r) and not (worn and rng.random() < 0.22):
                            wall.trim(r[0] - (0.05 if not side else 0), r[1] + (0.05 if side else 0), r[2], r[3], 0.05,
                                      trim_tex, look.trim, length, 0.05)
            else:
                for s0, s1, u0, u1, shift in ((0.0, 0.75, 0, 1, 0.5), (length - 0.75, length, 1, 0, 0.0)):
                    if clear((s0, s1, c0, c1)):
                        wall.flat(s0, s1, c0, c1, "quoin", look.wall, 0, (u0, u1, c0 / 0.9 + shift, c1 / 0.9 + shift))
                        used.append((s0, s1, c0, c1))

    painted = []        # floors drawn as one flat picture each
    for f in range(floors):
        bottom = y0 + base + height * f
        row = (margin, length - margin, bottom, bottom + height)
        near = bottom + height > NEAR_LOW and bottom < NEAR_HIGH and not model.simple
        if st.get("course") and f and (floors - f) % st["course"] == 0 and clear((0, length, bottom - 0.12, bottom + 0.12)):
            out = 0.09 if near else 0.015
            wall.trim(-out, length + out, bottom - 0.12, bottom + 0.10, out, trim_tex, look.trim, length, out)
        if not near and clear(row):
            painted.append(f)
            used.append(row)
            continue
        if st.get("band") and near and f and clear((0, length, bottom - 0.02, bottom + 0.16)):
            wall.trim(0, length, bottom, bottom + height * 0.045, 0.05, trim_tex, look.trim, length)
        if look.style == "panel":
            spans = [(0, across)]
        else:
            spans = [(i, i + 1) for i in range(across)]
        for i, j in spans:
            a, b = margin + bay * i, margin + bay * j
            r = (a + (b - a) * x0, b - (b - a) * (1 - x1), bottom + height * low, bottom + height * high)
            if not clear(r, 0.12):
                if look.style == "panel":       # part of the strip is in the way, so try it bay by bay
                    for k in range(across):
                        q = (margin + bay * k + 0.1, margin + bay * (k + 1) - 0.1, r[2], r[3])
                        if clear(q, 0.12):
                            opening(wall, q, 1, look, st, bottom, height, length, near, rng, trim_tex)
                            used.append(q)
                continue
            if look.style == "decrepit" and near and rng.random() < 0.06:
                cell = (a + 0.1, b - 0.1, bottom + 0.3, bottom + height - 0.3)
                if clear(cell, 0.1):
                    patch(wall, cell, rng)
                    continue
            whole = opening(wall, r, j - i, look, st, bottom, height, length, near, rng, trim_tex)
            used.append(whole)

    start = None
    for f in range(floors + 1):
        on = f in painted
        if on and start is None:
            start = f
        elif not on and start is not None:
            wall.flat(margin, length - margin, y0 + base + height * start, y0 + base + height * f, "f_" + look.style,
                      look.wall, 0, (0, across, 0, f - start))
            start = None
    wall.fill(0, length, y0, top, used, look.wall_tex, look.wall)


def opening(wall, r, repeat, look, st, bottom, height, length, near, rng, trim_tex):
    """One window. Returns the part of the wall it takes up."""
    a, b, c, d = r
    pane, tint, uv = st["pane"], look.frame, (0, repeat, 0, 1)
    if not near:
        wall.flat(a, b, c, d, pane, tint, 0, uv)
        return r
    depth = {"brutal": 0.34, "grid": 0.42, "panel": 0.12}.get(look.style, 0.28)
    tint = LIT if look.style not in ("decrepit", "panel") and rng.random() < 0.13 else rng.choice(PANES)
    if look.style == "decrepit" and rng.random() < 0.35:
        # Boarded up, with one board slipping.
        count = 5
        wall.sides([(a, c), (b, c), (b, d), (a, d)], 0, depth, trim_tex, look.trim)
        wall.flat(a, b, c, d, "steel", DARK, depth)
        for k in range(count):
            h = (d - c) / count
            tilt = rng.uniform(-0.05, 0.05) + (rng.choice((-0.16, 0.16)) if k == 3 else 0)
            y = c + h * k + 0.02
            board = clip([(a, y - tilt), (b, y + tilt), (b, y + h - 0.04 + tilt), (a, y + h - 0.04 - tilt)], [(a, c), (b, c), (b, d), (a, d)])
            if board:
                wall.shape(board, "wood", scale((0.50, 0.39, 0.31), rng.choice((0.82, 1.0))), 0.05 + 0.004 * k)
    else:
        start = bottom + 0.02 if st.get("spandrel") else c
        wall.sides([(a, start), (b, start), (b, d), (a, d)], 0, depth, look.wall_tex, scale(look.wall, 0.9))
        if rng.random() < 0.5:
            uv = (repeat, 0, 0, 1)
        if look.style == "decrepit" and rng.random() < 0.5:
            uv = (uv[0], uv[1], 1, 0)
        wall.flat(a, b, c, d, pane, tint, depth, uv)
        if st.get("spandrel"):
            wall.flat(a, b, start, c, "steel", scale(look.wall, 0.74), 0.10)
            wall.model.face([wall.point(a, c, 0.10), wall.point(b, c, 0.10), wall.point(b, c, depth), wall.point(a, c, depth)], UP, trim_tex, look.trim)
            r = (a, b, start, d)
    edge = 0.05 * height
    if st.get("lintel") and d + 0.3 < bottom + height:
        broken = look.style == "decrepit" and rng.random() < 0.3
        wall.trim(a - 0.16, (a + b) / 2 if broken else b + 0.16, d, d + 0.26, 0.07, trim_tex, look.trim, length)
        if not broken and look.style == "brick":
            middle = (a + b) / 2
            wall.trim(middle - 0.13, middle + 0.13, d - 0.03, d + 0.33, 0.11, trim_tex, scale(look.trim, 1.05), length)
    if st.get("sill") and not (look.style == "decrepit" and rng.random() < 0.15):
        wall.trim(a - 0.16, b + 0.16, c - 0.17, c, 0.13, trim_tex, look.trim, length)
    if st.get("rail"):
        metal = (0.22, 0.24, 0.28)
        wall.flat(a, b, c + 0.94, c + 1.0, "steel", metal, 0.015)
        wall.flat(a, b, c + 0.08, c + 0.12, "steel", metal, 0.015)
        for k in range(9):
            s = a + (b - a) * (k + 0.5) / 9
            wall.flat(s - 0.012, s + 0.012, c + 0.12, c + 0.94, "steel", metal, 0.02)
    return r


def patch(wall, cell, rng):
    """Bare brick where the plaster has fallen off."""
    cs, cy = (cell[0] + cell[1]) / 2, (cell[2] + cell[3]) / 2
    rs, ry = (cell[1] - cell[0]) / 2, (cell[3] - cell[2]) / 2
    count, points = 18, []
    for i in range(count):
        angle = math.tau * i / count
        reach = rng.uniform(0.62, 1.0)
        points.append((cs + math.cos(angle) * rs * reach, cy + math.sin(angle) * ry * reach))
    wall.polygon(points, "bare", BRICK_UNDER, -0.006)


# ---------------------------------------------------------------------------- tops

def flat_face(model, inside, y, normal, tex, tint, cell):
    if not cell or model.simple:
        model.face([Vector((x, y, z)) for x, z in inside], normal, tex, tint)
        return
    xs, zs = [p[0] for p in inside], [p[1] for p in inside]
    x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
    nx, nz = max(1, round((x1 - x0) / cell)), max(1, round((z1 - z0) / cell))
    for i in range(nx):
        for k in range(nz):
            xa, xb = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
            za, zb = z0 + (z1 - z0) * k / nz, z0 + (z1 - z0) * (k + 1) / nz
            piece = clip([(xa, za), (xb, za), (xb, zb), (xa, zb)], inside)
            if piece:
                model.face([Vector((x, y, z)) for x, z in piece], normal, tex, tint)


def top_face(model, outline, y, look, tex, tint, edged, cell):
    """A flat top. With an edge, it has a stone coping round it."""
    def ring(outer, inner, y_out, y_in, ring_tint, direction):
        a, b = inset(outline, outer), inset(outline, inner)
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            along = Vector((outline[j][0] - outline[i][0], 0, outline[j][1] - outline[i][1])).normalized()
            model.face([Vector((a[i][0], y_out, a[i][1])), Vector((a[j][0], y_out, a[j][1])),
                        Vector((b[j][0], y_in, b[j][1])), Vector((b[i][0], y_in, b[i][1]))],
                       direction(Vector((along.z, 0, -along.x))), "concrete", ring_tint)
    inside = outline
    if edged:
        ring(0.0, EDGE, y - EDGE, y, look.trim, lambda out: out + UP)
        ring(EDGE, 0.42, y, y, look.trim, lambda out: UP)
        ring(0.42, 0.50, y, y, scale(look.roof, 0.55), lambda out: UP)
        inside = inset(outline, 0.5)
    flat_face(model, inside, y, UP, tex, tint, cell)


# ---------------------------------------------------------------------------- glass buildings

def jagged_hole(rng, s0, s1, y0, y1):
    r = min(s1 - s0, y1 - y0, 1.5) * 0.28
    cs = (s0 + s1) / 2 + rng.uniform(-0.12, 0.12) * (s1 - s0)
    cy = (y0 + y1) / 2 + rng.uniform(-0.12, 0.12) * (y1 - y0)
    count = rng.randint(8, 12)
    points = []
    for i in range(count):
        angle = math.tau * (i + rng.uniform(-0.3, 0.3)) / count
        reach = r * (rng.uniform(0.75, 1.0) if i % 2 else rng.uniform(0.4, 0.75))
        points.append((cs + math.cos(angle) * reach, cy + math.sin(angle) * reach))
    return points, (cs, cy)


def cracks(wall, rng, centre, s0, s1, y0, y1, depth, start):
    if wall.model.simple:
        return
    count, turn = rng.randint(5, 8), rng.uniform(0, math.tau)
    for i in range(count):
        angle = turn + math.tau * (i + rng.uniform(-0.3, 0.3)) / count
        ds, dy = math.cos(angle), math.sin(angle)
        room = min(((s1 if ds > 0 else s0) - centre[0]) / ds if abs(ds) > 0.01 else 9,
                   ((y1 if dy > 0 else y0) - centre[1]) / dy if abs(dy) > 0.01 else 9)
        end = min(room * 0.95, start + rng.uniform(0.35, 1.1))
        if end <= start + 0.1:
            continue
        bend, off, half = start + (end - start) * rng.uniform(0.4, 0.6), rng.uniform(-0.06, 0.06), 0.010
        a = (centre[0] + ds * start, centre[1] + dy * start)
        m = (min(max(centre[0] + ds * bend - dy * off, s0 + 0.02), s1 - 0.02),
             min(max(centre[1] + dy * bend + ds * off, y0 + 0.02), y1 - 0.02))
        e = (centre[0] + ds * end, centre[1] + dy * end)
        left, right = (m[0] - dy * half, m[1] + ds * half), (m[0] + dy * half, m[1] - ds * half)
        wall.shape([(a[0] + dy * half, a[1] - ds * half), right, left, (a[0] - dy * half, a[1] + ds * half)],
                   "steel", (0.88, 0.93, 0.97), depth - 0.004, light=1.0)
        wall.shape([right, e, left], "steel", (0.88, 0.93, 0.97), depth - 0.004, light=1.0)


def slipped(rng, a, b, c, d):
    """A pane hanging crooked in its frame from one top corner, cut off where the frame hides it."""
    left = rng.random() < 0.5
    hinge = (a + 0.04, d - 0.02) if left else (b - 0.04, d - 0.02)
    angle = rng.uniform(5, 11) * math.pi / 180 * (-1 if left else 1)
    co, si, drop = math.cos(angle), math.sin(angle), rng.uniform(0.02, 0.12)
    turned = [(hinge[0] + (s - hinge[0]) * co - (y - hinge[1]) * si, hinge[1] - drop + (s - hinge[0]) * si + (y - hinge[1]) * co)
              for s, y in ((a, c), (b, c), (b, d), (a, d))]
    return clip(turned, [(a - 0.03, c - 0.03), (b + 0.03, c - 0.03), (b + 0.03, d + 0.03), (a - 0.03, d + 0.03)])


def fault(rng, look, big):
    """What's wrong with a pane: nothing, "crack", "hole" or "slip"."""
    luck = rng.random()
    if not big:
        return "crack" if luck < 0.08 else None
    table = {"broken": (("hole", 0.13), ("crack", 0.14)), "dislodged": (("slip", 0.20), ("crack", 0.06)),
             "both": (("hole", 0.08), ("slip", 0.11), ("crack", 0.10))}[look.mode]
    for kind, chance in table:
        if luck < chance:
            return kind
        luck -= chance
    return None


def hit(wall, s, y, reach=1.0):
    """Whether a spot on a wall is where the crane hit it: worst level with the arm, and less above and below."""
    if not wall.model.crash:
        return False
    x, z, low, high, far = wall.model.crash
    if not low < y < high:
        return False
    p = wall.point(s, y)
    level = 1.0 - 0.45 * min(1.0, max(0.0, abs(y - 25.5) - 2.5) / 4.0)
    return math.hypot(p.x - x, p.z - z) < far * reach * level


def curtain_wall(wall, length, y0, y1, look, street, edged):
    """Solid parts of a glass building: shiny panes set deep in thick frames."""
    model, rng = wall.model, wall.model.random
    used, trim = [], scale(look.frame, 1.12)
    modelled = not model.simple and length > 2
    if edged and y1 - y0 > 4:
        # A plain, stepped top. Like the other cornices, it starts 22 cm below the roof edge.
        wall.flat(0, length, y1 - 0.22, y1, "steel", trim)
        wall.flat(0, length, y1 - 0.95, y1 - 0.22, "steel", look.frame)
        if modelled:
            for low, high, out in ((0.42, 0.22, 0.13), (0.95, 0.78, 0.11)):
                wall.trim(-out, length + out, y1 - low, y1 - high, out, "steel", trim, length, out)
        y1 -= 0.95
    if street and length > 3:
        shops = max(1, round(length / 4.0))
        wall.flat(0, length, y0, y0 + SHOP, "shopfront", look.frame, 0, (0, shops, 0, 1))
        y0 += SHOP
    if length < 0.6 or y1 - y0 < 0.6:
        wall.fill(0, length, y0, y1, used, "steel", look.frame)
        return
    across, up = max(1, round(length / 2.4)), max(1, round((y1 - y0) / 3.0))
    w, h = length / across, (y1 - y0) / up
    if modelled:
        # These stop short of the top, so they never look like part of a floor you jump onto.
        high = y1 - 0.25

        def bars(s0, s1, low, top, out):
            """A bar of the frame, in short pieces near the crash so the ones that were hit can be left out."""
            if not model.crash:
                wall.trim(s0, s1, low, top, out, "steel", trim, length)
                return
            upright = top - low > s1 - s0
            pieces = max(1, round((top - low if upright else s1 - s0) / 1.1))
            run = None
            for k in range(pieces + 1):
                t0, t1 = k / pieces, (k + 1) / pieces
                if k < pieces:
                    spot = ((s0 + s1) / 2, low + (top - low) * (t0 + t1) / 2) if upright else (s0 + (s1 - s0) * (t0 + t1) / 2, (low + top) / 2)
                    ok = not hit(wall, *spot)
                else:
                    ok = False
                if ok and run is None:
                    run = t0
                elif not ok and run is not None:
                    if upright:
                        wall.trim(s0, s1, low + (top - low) * run, low + (top - low) * t0, out, "steel", trim, length)
                    else:
                        wall.trim(s0 + (s1 - s0) * run, s0 + (s1 - s0) * t0, low, top, out, "steel", trim, length)
                    run = None
        if look.pattern in ("fins", "slim"):
            half, out = (0.07, 0.12) if look.pattern == "fins" else (0.04, 0.06)
            for i in range(1, across):
                wall.trim(w * i - half, w * i + half, y0, high, out, "steel", trim, length)
            for s in (half, length - half):
                wall.trim(s - half, s + half, y0, high, out, "steel", trim, length)
        if look.pattern == "bands":
            for j in range(1, up):
                wall.trim(-0.10, length + 0.10, y0 + h * j - 0.17, y0 + h * j + 0.17, 0.10, "steel", trim, length, 0.10)
        if look.pattern == "grid":
            for i in range(0, across + 1, 2):
                s = min(max(w * i, 0.13), length - 0.13)
                bars(s - 0.13, s + 0.13, y0, high, 0.12)
            for j in range(2, up, 2):
                bars(0, length, y0 + h * j - 0.13, y0 + h * j + 0.13, 0.08)
    start = None
    for j in range(up + 1):
        bottom = y0 + h * j
        near = j < up and not model.simple and bottom + h > NEAR_LOW and bottom < NEAR_HIGH
        if j < up and not near:
            start = j if start is None else start
            continue
        if start is not None:
            wall.flat(0, length, y0 + h * start, bottom, "f_curtain" if look.frame[0] > 0.5 else "f_curtain_dark", look.panes[0], 0, (0, across, 0, j - start))
            start = None
        if j == up:
            break
        for i in range(across):
            a, b, c, d = w * i + 0.09, w * (i + 1) - 0.09, bottom + 0.09, bottom + h - 0.09
            tint = look.panes[rng.choice((0, 0, 1, 1, 2))]
            kind = fault(rng, look, b - a > 0.8 and d - c > 0.8)
            if hit(wall, (a + b) / 2, (c + d) / 2):
                kind = "gone" if hit(wall, (a + b) / 2, (c + d) / 2, 0.72) or rng.random() < 0.5 else "hole"
            outline = [(a, c), (b, c), (b, d), (a, d)]

            def place(p, a=a, b=b, c=c, d=d):
                return (p[0] - a) / (b - a), (p[1] - c) / (d - c)
            wall.with_hole([(w * i, bottom), (w * (i + 1), bottom), (w * (i + 1), bottom + h), (w * i, bottom + h)], outline, "steel", look.frame)
            if kind == "gone":
                # The whole pane is out, with jagged bits of it left round the frame and bare concrete behind.
                wall.sides(outline, 0, 0.42, "steel", scale(look.frame, 0.85))
                wall.flat(a, b, c, d, "rough", (0.50, 0.50, 0.50), 0.42)
                for (s0, p0), (s1, p1) in zip(outline, outline[1:] + outline[:1]):
                    for k in range(4):
                        if rng.random() < 0.35:
                            continue
                        t0, t1, tip, deep = k / 4, (k + rng.uniform(0.6, 1.0)) / 4, rng.uniform(0.2, 0.8), rng.uniform(0.15, 0.6)
                        u0, v0 = s0 + (s1 - s0) * t0, p0 + (p1 - p0) * t0
                        u1, v1 = s0 + (s1 - s0) * t1, p0 + (p1 - p0) * t1
                        cs, cy = (a + b) / 2, (c + d) / 2
                        ms, my = u0 + (u1 - u0) * tip, v0 + (v1 - v0) * tip
                        away = max(math.hypot(cs - ms, cy - my), 0.01)
                        wall.shape([(u0, v0), (u1, v1), (ms + (cs - ms) / away * deep, my + (cy - my) / away * deep)], "glass",
                                   scale(tint, 1.5), 0.20)
            elif kind in ("hole", "slip"):
                wall.sides(outline, 0, 0.42, "steel", scale(look.frame, 0.85))
                wall.flat(a, b, c, d, "steel", DARK, 0.42)
                if kind == "hole":
                    hole, centre = jagged_hole(rng, a, b, c, d)
                    wall.with_hole(outline, hole, "pane", tint, 0.20, "solid", place)
                    cracks(wall, rng, centre, a, b, c, d, 0.20, min(b - a, d - c, 1.5) * 0.24)
                else:
                    shape = slipped(rng, a, b, c, d)
                    wall.shape(shape, "pane", scale(tint, 1.12), 0.26, [place(p) for p in shape])
            else:
                wall.sides(outline, 0, 0.20, "steel", scale(look.frame, 0.85))
                wall.flat(a, b, c, d, "pane", tint, 0.20, (0, 1, 0, 1))
                if kind == "crack":
                    cracks(wall, rng, (rng.uniform(a + 0.3, b - 0.3), rng.uniform(c + 0.3, d - 0.3)), a, b, c, d, 0.20, 0.0)
def clear_wall(model, part, look, openings):
    """A thin wall of see-through glass, in a frame as deep as the wall, so both sides are where the collision is."""
    rng, frame = model.random, look.frame
    sides = sorted(part.edges(), key=lambda e: -math.dist(e[0], e[1]))
    front, back = sides[0], sides[1]
    length, thick = math.dist(front[0], front[1]), part.thickness
    for a, b, along, normal in sides[2:]:
        Wall(model, a, along, normal).flat(0, math.dist(a, b), part.bottom, part.top, "steel", frame)
    for y, normal in ((part.top, UP), (part.bottom, DOWN)):
        model.face([Vector((x, y, z)) for x, z in part.outline], normal, "steel", frame)
    outer, inner = Wall(model, front[0], front[2], front[3]), Wall(model, back[0], back[2], back[3])
    if length < 0.7 or part.height < 0.7:
        outer.flat(0, length, part.bottom, part.top, "steel", frame)
        inner.flat(0, length, part.bottom, part.top, "steel", frame)
        return
    across, up = max(1, round(length / 2.1)), max(1, round(part.height / 2.6))
    w, h, bar = length / across, part.height / up, 0.09
    for i in range(across):
        for j in range(up):
            x, y = w * i, part.bottom + h * j
            a, b, c, d = x + bar, x + w - bar, y + bar, y + h - bar
            outline = [(a, c), (b, c), (b, d), (a, d)]
            outer.with_hole([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], outline, "steel", frame)
            back_outline = [(length - t, z) for t, z in outline[::-1]]
            inner.with_hole([(length - x - w, y), (length - x, y), (length - x, y + h), (length - x - w, y + h)], back_outline, "steel", frame)
            outer.sides(outline, 0, thick, "steel", scale(frame, 0.85))
            if model.simple:
                continue        # both versions share the same see-through glass
            kind = fault(rng, look, b - a > 0.9 and d - c > 0.9)
            if kind == "hole":
                hole, centre = jagged_hole(rng, a, b, c, d)
                outer.with_hole(outline, hole, "glass", WHITE, thick / 2, "clear")
                cracks(outer, rng, centre, a, b, c, d, thick / 2, min(b - a, d - c, 1.5) * 0.24)
            elif kind == "slip":
                shape = slipped(rng, a, b, c, d)
                lean = rng.choice((-1, 1)) * thick * 0.35
                outer.shape(shape, "glass", WHITE, [thick / 2 + lean * (d - min(y, d)) / (d - c) for _, y in shape], None, "clear")
            else:
                outer.flat(a, b, c, d, "glass", WHITE, thick / 2, None, "clear")
                if kind == "crack":
                    cracks(outer, rng, ((a + b) / 2, (c + d) / 2), a, b, c, d, thick / 2, 0.0)


# ---------------------------------------------------------------------------- ways in

class Way:
    """An opening you go through. `wall` is its outside face; depth there is how far in."""

    def __init__(self, model, axis, plane, half, s0, s1, y0, y1, outward):
        self.axis, self.plane, self.half, self.box = axis, plane, half, (s0, s1, y0, y1)
        self.outward, self.thick = outward, half * 2
        self.open_side = None       # "low" or "high" if it goes right to a torn-off corner, at the s0 or s1 end
        normal = Vector((outward, 0, 0)) if axis == "z" else Vector((0, 0, outward))
        along = Vector((-normal.z, 0, normal.x))
        start = (plane + outward * half, 0.0) if axis == "z" else (0.0, plane + outward * half)
        self.wall = Wall(model, start, along, normal)
        self.sign = along.z if axis == "z" else along.x
        a, b = s0 * self.sign, s1 * self.sign
        self.s0, self.s1, self.y0, self.y1 = min(a, b), max(a, b), y0, y1


def find_ways(model, walls, sources):
    """Gaps between two walls in the same line, with a floor below."""
    lines = {}
    for w in walls:
        square = abs(w.width - w.depth) < 0.02
        if w.width < w.depth or square:
            lines.setdefault(("z", round(w.x0, 3), round(w.x1, 3)), []).append((w.z0, w.z1, w.bottom, w.top))
        if w.width > w.depth or square:
            lines.setdefault(("x", round(w.z0, 3), round(w.z1, 3)), []).append((w.x0, w.x1, w.bottom, w.top))
    found = []
    for (axis, near, far), pieces in lines.items():
        along = sorted({v for p in pieces for v in p[:2]})
        up = sorted({v for p in pieces for v in p[2:]})

        def covered(i, j):
            s, y = (along[i] + along[i + 1]) / 2, (up[j] + up[j + 1]) / 2
            return any(p[0] < s < p[1] and p[2] < y < p[3] for p in pieces)
        columns = range(len(along) - 1)
        gaps = {(i, j) for i in columns for j in range(len(up) - 1)
                if along[i + 1] - along[i] > 0.01 and up[j + 1] - up[j] > 0.01 and not covered(i, j)
                and any(covered(k, j) for k in columns if k < i) and any(covered(k, j) for k in columns if k > i)}
        while gaps:
            group, todo = set(), [gaps.pop()]
            while todo:
                i, j = todo.pop()
                group.add((i, j))
                for n in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                    if n in gaps:
                        gaps.remove(n)
                        todo.append(n)
            found.append((axis, (near + far) / 2, (far - near) / 2, along[min(i for i, _ in group)],
                          along[max(i for i, _ in group) + 1], up[min(j for _, j in group)], up[max(j for _, j in group) + 1]))
    ways = []
    for axis, plane, half, s0, s1, y0, y1 in found:
        s = (s0 + s1) / 2
        below = Vector((plane, y0 - 0.05, s)) if axis == "z" else Vector((s, y0 - 0.05, plane))
        if not any(solid.contains(below) for solid in sources) or y1 - y0 < 2 or s1 - s0 < 2:
            continue
        # Outside is away from the middle of the walls that stand with this one.
        near = [w for w in walls if min(abs((w.z0 + w.z1) / 2 - s) if axis == "z" else abs((w.x0 + w.x1) / 2 - s), 99) < 99 and
                abs(((w.x0 + w.x1) / 2 if axis == "z" else (w.z0 + w.z1) / 2) - plane) < 24.5]
        base = next((q for q in sorted(sources, key=lambda q: q.width * q.depth)
                     if q.thickness > 5 and q.contains(below, 0.02)), None)
        if base:
            middle = (base.x0 + base.x1) / 2 if axis == "z" else (base.z0 + base.z1) / 2
        else:
            middle = sum(((w.x0 + w.x1) / 2 if axis == "z" else (w.z0 + w.z1) / 2) for w in near) / len(near)
        ways.append(Way(model, axis, plane, half, s0, s1, y0, y1, 1 if plane > middle else -1))
    return ways


def giant_hole(model, way, zone, wall_tex, wall_tint, solids):
    """Makes an opening look smashed through the wall: the plaster is torn away round it, then the brick, then the
    concrete, with bent steel bars sticking out. zone is the part of the outside face that was left empty for it."""
    rng, wall = model.random, way.wall
    s0, s1, y0, y1 = way.s0, way.s1, way.y0, way.y1
    open_top = zone is not None and zone[3] < y1 + 0.25
    deep1, deep2 = 0.09, 0.20

    def held(s, y):
        return any(q.contains(wall.point(s, y, way.thick / 2), 1e-3) for q in solids)

    # Points round the edge: where it is, where the broken edge reaches in to, and where the plaster is torn back to.
    chain = []

    waves = [(rng.uniform(0.6, 1.1), rng.uniform(0, math.tau)), (rng.uniform(1.7, 2.6), rng.uniform(0, math.tau)),
             (rng.uniform(4.0, 6.0), rng.uniform(0, math.tau))]

    def tear(distance, low, high):
        """How far back the plaster is torn: big bites with smaller chips in them."""
        big, middle, small = (math.sin(distance * f + p) for f, p in waves)
        return low + (high - low) * min(1.0, max(0.0, 0.5 + big * 0.30 + middle * 0.16 + small * 0.07 + rng.uniform(-0.06, 0.06)))

    def run(p, q, count, way_in, reach, torn):
        for k in range(count):
            t = (k + 0.5 + rng.uniform(-0.25, 0.25)) / count
            s, y = p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t
            solid = held(s - way_in[0] * 0.05, y - way_in[1] * 0.05)
            # More is left in the top corners, so the way in looks like a hole and not a doorway.
            arch = 0.22 + 0.78 * abs(t * 2 - 1) ** 1.6 if way_in[1] else 0.45 + 0.55 * max(0.0, (y - y0) / (y1 - y0))
            r = reach * arch * rng.uniform(0.6, 1.0) if solid else 0.0
            out = tear(s * 0.9 + y * 1.1, *torn)
            chain.append(((s, y), (s + way_in[0] * r, y + way_in[1] * r), (s - way_in[0] * out, y - way_in[1] * out), way_in, solid))

    up_count, across_count = max(5, round((y1 - y0) / 0.26)), max(6, round((s1 - s0) / 0.26))
    chain.append(((s0, y0), (s0, y0), (s0 - 0.9, y0 - 0.5), (1, 0), False))
    run((s0, y0 + 0.1), (s0, y1 - 0.45), up_count, (1, 0), 0.32, (0.35, 1.7))
    top_reach = min(1.0, (y1 - y0) * 0.22)
    corner = held(s0 + 0.1, y1 + 0.05)
    chain.append(((s0, y1), (s0 + 0.30, y1 - top_reach * 0.9) if corner else (s0, y1), (s0 - 0.9, y1 + 0.8), (1, -1), corner))
    run((s0 + 0.45, y1), (s1 - 0.45, y1), across_count, (0, -1), top_reach, (0.35, 1.55))
    corner = held(s1 - 0.1, y1 + 0.05)
    chain.append(((s1, y1), (s1 - 0.30, y1 - top_reach * 0.9) if corner else (s1, y1), (s1 + 0.9, y1 + 0.8), (-1, -1), corner))
    run((s1, y1 - 0.45), (s1, y0 + 0.1), up_count, (-1, 0), 0.32, (0.35, 1.7))
    chain.append(((s1, y0), (s1, y0), (s1 + 0.9, y0 - 0.5), (-1, 0), False))
    around = len(chain)
    for k in range(across_count):
        s = s1 + (s0 - s1) * (k + 0.5) / across_count
        chain.append(((s, y0), (s, y0), (s, y0 - tear(s * 1.3, 0.2, 1.3)), (0, 1), False))

    if zone:
        za, zb = zone[0] + (0.0 if way.open_side == "low" else 0.03), zone[1] - (0.0 if way.open_side == "high" else 0.03)
        zc, zd = zone[2] + 0.03, zone[3] - (0.0 if open_top else 0.03)
        chain = [(e, h, (min(max(b[0], za), zb), min(max(b[1], zc), zd)), n, f) for e, h, b, n, f in chain]
        mids = [(e[0] + (b[0] - e[0]) * 0.42, e[1] + (b[1] - e[1]) * 0.42) for e, _, b, _, _ in chain]
        torn = [b for _, _, b, _, _ in chain]
        ids = list(range(len(chain)))
        if way.open_side:
            # It goes right to a torn-off corner, so that side is left out, and the edge stops at the corner.
            left = next(i for i in ids if chain[i][0] == (s0, y1))
            right = next(i for i in ids if chain[i][0] == (s1, y1))
            if way.open_side == "low":
                ids = ids[left:]
                side = zone[0]
                corners = [(side, torn[ids[-1]][1]), (zone[0], zone[2]), (zone[1], zone[2]), (zone[1], zone[3]), (zone[0], zone[3])]
            else:
                ids = ids[around:] + ids[:right + 1]
                side = zone[1]
                corners = [(zone[1], zone[3]), (zone[0], zone[3]), (zone[0], zone[2]), (zone[1], zone[2]), (side, torn[ids[0]][1])]
            pairs = list(zip(ids, ids[1:]))
            wall.polygon([torn[i] for i in ids] + corners, wall_tex, wall_tint)
        elif open_top:
            # Nothing above to break: the top is left out, and both sides run up to it.
            first = next(i for i in ids if chain[i][0] == (s0, y1))
            last = next(i for i in ids if chain[i][0] == (s1, y1))
            ids = ids[last:] + ids[:first + 1]
            pairs = list(zip(ids, ids[1:]))
            path = [torn[i] for i in ids]
            outline = path + [(zone[0], zd), (zone[0], zone[2]), (zone[1], zone[2]), (zone[1], zd)]
            wall.polygon(outline, wall_tex, wall_tint)
        else:
            pairs = list(zip(ids, ids[1:] + ids[:1]))
            wall.with_hole([(zone[0], zone[2]), (zone[1], zone[2]), (zone[1], zone[3]), (zone[0], zone[3])], torn, wall_tex, wall_tint)

        def step(line, i, j, near, far, tex, tint):
            p, q, e = line[i], line[j], chain[i][0]
            inward = wall.along * (e[0] - p[0]) + UP * (e[1] - p[1])
            n = wall.along * (-(q[1] - p[1])) + UP * (q[0] - p[0])
            if n.length > 1e-5:
                n = n if n.dot(inward) > 0 else -n
                model.face([wall.point(*p, near), wall.point(*q, near), wall.point(*q, far), wall.point(*p, far)], n, tex, tint)
        for i, j in pairs:
            wall.shape([torn[i], torn[j], mids[j], mids[i]], "bare", BRICK_UNDER, deep1)
            step(torn, i, j, 0, deep1, "rough", (0.86, 0.84, 0.80))
            wall.shape([mids[i], mids[j], chain[j][1], chain[i][1]], "rough", (0.88, 0.87, 0.85), deep2, None, "broken")
            step(mids, i, j, deep1, deep2, "bare", scale(BRICK_UNDER, 0.8))
    front, back = (deep2 if zone else 0.08), way.thick
    for i in range(around - 1):
        (e, h, _, n, f), (e2, h2, _, n2, f2) = chain[i], chain[i + 1]
        if h == e and h2 == e2:
            continue
        inner = wall.along * (-(h2[1] - h[1])) + UP * (h2[0] - h[0])
        toward = wall.along * ((s0 + s1) / 2 - h[0]) + UP * ((y0 + y1) / 2 - h[1])
        inner = inner if inner.dot(toward) > 0 else -inner
        model.face([wall.point(*h, front), wall.point(*h2, front), wall.point(*h2, back), wall.point(*h, back)],
                   inner, "rough", (0.80, 0.79, 0.77), None, "broken")
        model.face([wall.point(*e, back), wall.point(*e2, back), wall.point(*h2, back), wall.point(*h, back)],
                   -wall.normal, "rough", (0.88, 0.87, 0.85), None, "broken")
        if not zone:
            model.face([wall.point(*e, front), wall.point(*e2, front), wall.point(*h2, front), wall.point(*h, front)],
                       wall.normal, "rough", (0.88, 0.87, 0.85), None, "broken")

    for e, h, b, n, solid in chain[1:around - 1]:
        if not solid or n[0] * n[1] or rng.random() < 0.62:
            continue
        depth = (front + back) / 2 + rng.uniform(-0.08, 0.08)
        limit = REACH_SIDE - 0.03 if n[0] else REACH_TOP - 0.05
        reach = min(limit, math.dist(e, h) + rng.uniform(0.12, 0.4))
        bend = rng.uniform(-0.12, 0.12)
        way_in = wall.along * n[0] + UP * n[1]
        cross = wall.along * n[1] + UP * n[0]
        p, middle = wall.point(*e, depth) - way_in * 0.05, wall.point(*e, depth) + way_in * reach * 0.6
        model.bar(p, middle, 0.014, "steel", RUST)
        model.bar(middle, wall.point(*e, depth) + way_in * reach + cross * bend, 0.014, "steel", RUST)

    # Rubble on the floor inside, kept by the sides.
    for k in range(26):
        size = rng.uniform(0.05, 0.16)
        from_side = rng.uniform(0.12, 0.75) ** 1.3
        s = s0 + from_side if k % 2 else s1 - from_side
        spot = wall.point(s, y0, way.thick * rng.uniform(0.3, 1.0) + rng.random() ** 2 * 1.6)
        if not any(q.contains(spot - UP * 0.03) for q in solids) or any(q.contains(spot + UP * 0.2) for q in solids):
            continue
        turn = rng.uniform(0, math.tau)
        base = [spot + Vector((math.cos(turn + t), 0, math.sin(turn + t))) * size * rng.uniform(0.7, 1.1) for t in (0, 1.6, 3.1, 4.7)]
        top = [spot + (p - spot) * rng.uniform(0.4, 0.8) + UP * size * rng.uniform(0.5, 0.9) for p in base]
        model.hexa(base + top, *(("brick", BRICK_UNDER) if rng.random() < 0.4 else ("concrete", (0.80, 0.81, 0.84))), "broken")


def shattered(model, way, solids):
    """Jagged glass left round the edges of an opening, and bits of it on the floor just inside."""
    rng, wall, mid = model.random, way.wall, way.thick / 2
    s0, s1, y0, y1 = way.s0, way.s1, way.y0, way.y1

    def shard(points):
        for n in (wall.normal, -wall.normal):
            model.face([wall.point(s, y, mid) for s, y in points], n, "glass", (0.68, 0.84, 0.93), None, "broken", 1.0)

    def held(s, y):
        return any(q.contains(wall.point(s, y, mid), 1e-3) for q in solids)

    def jagged(start, end, reach, small, large, place):
        t = start
        while t < end - 0.08:
            size = min(small + (large - small) * rng.random() ** 2, end - t)
            if rng.random() < 0.18:
                t += size * 0.6
                continue
            far, tip = reach * (0.25 + 0.75 * rng.random() ** 1.3), rng.uniform(0.05, 0.95)
            shard([place(t, 0), place(t + size * tip, far), place(t + size, 0)])
            t += size

    for edge, w in ((s0, 1), (s1, -1)):
        if (edge == s0 and way.open_side == "low") or (edge == s1 and way.open_side == "high"):
            continue        # the corner's gone, so there's no frame to hold any glass
        jagged(y0 + 0.02, y1 - 0.4, 0.31, 0.15, 1.3, lambda t, out: (edge + w * out, t))
    count = max(1, round((s1 - s0) / 0.5))
    for i in range(count):
        s, e = s0 + (s1 - s0) * i / count, s0 + (s1 - s0) * (i + 1) / count
        if held((s + e) / 2, y1 + 0.03):
            jagged(s, e, min(0.75, (y1 - y0) * 0.15), 0.15, 0.5, lambda t, out: (t, y1 - out))
        if held((s + e) / 2, y0 - 0.03):
            jagged(s, e, 0.05, 0.1, 0.5, lambda t, out: (t, y0 + out))
    for _ in range(18):
        spot = wall.point(rng.uniform(s0 + 0.2, s1 - 0.2), y0 + 0.012, way.thick + rng.uniform(0.1, 1.6))
        turn, size = rng.uniform(0, math.tau), rng.uniform(0.05, 0.14)
        pts = [spot + Vector((math.cos(turn + t), 0, math.sin(turn + t))) * size for t in (0, rng.uniform(1.7, 2.4), 4.2)]
        if all(any(q.contains(p - UP * 0.03) for q in solids) for p in pts):
            model.face(pts, UP, "glass", (0.68, 0.84, 0.93), None, "broken", 1.0)


def dislodged(model, way, look, solids):
    """Whole panes that came out of an opening: some still hang from the top, and some lie on the floor inside."""
    rng, wall, mid = model.random, way.wall, way.thick / 2
    s0, s1, y0, y1 = way.s0, way.s1, way.y0, way.y1
    count = max(2, round((s1 - s0) / 1.6))
    w = (s1 - s0) / count
    tall = min(REACH_TOP - 0.1, (y1 - y0) * 0.24)
    # Bent stubs of the missing frame.
    for i in range(1, count):
        s = s0 + w * i
        if any(q.contains(wall.point(s, y1 + 0.03, mid)) for q in solids):
            top = wall.point(s, y1, mid)
            model.bar(top, top - UP * tall * 0.75 + wall.along * rng.uniform(-0.18, 0.18), 0.03, "steel", look.frame)
    for i in range(count):
        a, b = s0 + w * i + 0.07, s0 + w * (i + 1) - 0.07
        if rng.random() < 0.25 or not any(q.contains(wall.point((a + b) / 2, y1 + 0.03, mid)) for q in solids):
            continue
        left, angle = rng.random() < 0.5, rng.uniform(9, 20) * math.pi / 180
        hinge = (a, y1 - 0.02) if left else (b, y1 - 0.02)
        ds, dy = (math.cos(angle), -math.sin(angle)) if left else (-math.cos(angle), -math.sin(angle))
        width = (b - a) * 0.92
        depth = tall - abs(dy) * width - 0.05
        if depth < 0.15:
            continue
        pts = [hinge, (hinge[0] + ds * width, hinge[1] + dy * width),
               (hinge[0] + ds * width, hinge[1] + dy * width - depth), (hinge[0] + ds * width * 0.1, hinge[1] - depth * 0.8)]
        pts = clip(pts if not left else pts[::-1], [(s0 + 0.01, y0), (s1 - 0.01, y0), (s1 - 0.01, y1), (s0 + 0.01, y1)])
        lean = rng.uniform(-0.1, 0.1)
        if pts:
            depths = [mid + lean * (y1 - y) for _, y in pts]
            corners = [wall.point(s, y, d) for (s, y), d in zip(pts, depths)]
            for n in (wall.normal, -wall.normal):
                model.face(corners, n, "glass", scale(look.panes[1], 1.25), None, "broken", 1.0)
            for p, q in zip(corners, corners[1:] + corners[:1]):
                if min((p - wall.point(s, y1, d)).length for (s, _), d in zip(pts, depths)) > 0.02:
                    model.bar(p, q, 0.012, "steel", look.frame)
    for k in range(4):
        spot = wall.point(s0 + (s1 - s0) * (k + 0.5) / 4 + rng.uniform(-0.3, 0.3), y0 + 0.015 + 0.004 * k, way.thick + rng.uniform(0.8, 1.8))
        turn = rng.uniform(0, math.tau)
        a, b = Vector((math.cos(turn), 0, math.sin(turn))), Vector((-math.sin(turn), 0, math.cos(turn)))
        pts = [spot + a * x + b * z for x, z in ((-0.7, -0.45), (0.7, -0.45), (0.7, 0.45), (-0.7, 0.45))]
        if all(any(q.contains(p - UP * 0.03) for q in solids) and not any(q.contains(p + UP * 0.1) for q in solids) for p in pts):
            model.face(pts, UP, "glass", scale(look.panes[1], 1.3), None, "broken", 1.0)
            for p, q in zip(pts, pts[1:] + pts[:1]):        # its frame
                model.bar(p + UP * 0.01, q + UP * 0.01, 0.018, "steel", look.frame)


# ---------------------------------------------------------------------------- putting a building together

def lookup(table, name):
    return table.get("_".join(name.split("_")[:2]))


def step_tower(part, steps):
    narrow, result, bottom = part.thickness, [], part.bottom
    for end, (west, east, south, north) in steps:
        top = part.bottom + part.height * end
        result.append(Solid.box(part.x0 + west * narrow, part.x1 - east * narrow, part.z0 + south * narrow,
                                part.z1 - north * narrow, bottom, top, "mass", part.name))
        bottom = top
    return result


def hidden(points, normal, solids, own):
    """True if a face is completely covered by the other parts."""
    if own.thickness < 1.0:
        return False
    centre = sum(points, Vector()) / len(points)
    samples = [centre] + [centre.lerp(p, 0.97) for p in points] + [centre.lerp(p, 0.5) for p in points]
    return all(any(b is not own and b.kind != "clear" and b.contains(s + normal * 0.01, -EPS) for b in solids) for s in samples)


def build_model(name, sources, kept, beams, look, towers, simple):
    """sources: the Solids to model. kept: ones that keep their own look. beams: tilted boxes, as 8 corners each."""
    model = Model(simple, name)
    parts = []
    for s in sources:
        if towers and s.kind == "mass" and s.name.endswith("Tower"):
            parts += step_tower(s, towers)
            continue
        if look.glass and s.kind == "wall":
            s.kind = "clear"
        parts.append(s)
    walls = [p for p in parts if p.kind in ("wall", "clear", "post")]
    solids = sources + kept
    ways = find_ways(model, walls, sources) if look.mode else []
    if name == "City_037_Tunnel":
        ways += torn_corner(model, sources)
    if name == "City_058_Hall":
        ways += glass_corner(model, sources)
        corner = next(w for w in ways if w.open_side == "low")
        model.crash = (corner.wall.origin.x, corner.s0, corner.y0 - 4.2, corner.y1 + 5.0, 5.0)
    # A wall that a ledge goes round stays plain there.
    ledges = [(k.bottom, k.top) for k in sources if k.kind == "vent" and k.name.startswith(("Ledge", "Balcony"))]
    building_top = max([p.top for p in parts if p.kind == "mass"] + [0])
    skip_faces, zones = set(), {}

    if look.mode == "decrepit":
        # Faces in line with each other are drawn as one wall, so windows line up from the street to the top.
        groups = {}
        for n, p in enumerate(parts):
            if p.kind in ("mass", "wall"):
                for e, (a, b, along, normal) in enumerate(p.edges()):
                    key = (round(normal.x, 3), round(normal.z, 3), round(normal.x * a[0] + normal.z * a[1], 3))
                    groups.setdefault(key, []).append((n, e, a, b, along, normal, p))
        for key, faces in groups.items():
            if not any(f[6].kind == "mass" and f[6].thickness > 3 for f in faces) or len(faces) < 2:
                continue
            along, normal = faces[0][4], faces[0][5]
            rects = []
            for n, e, a, b, _, _, p in faces:
                skip_faces.add((n, e))
                s = sorted((a[0] * along.x + a[1] * along.z, b[0] * along.x + b[1] * along.z))
                rects.append((s[0], s[1], p.bottom, p.top))
            left = min(r[0] for r in rects)
            length, low, high = max(r[1] for r in rects) - left, min(r[2] for r in rects), max(r[3] for r in rects)
            rects = [(r[0] - left, r[1] - left, r[2], r[3]) for r in rects]
            offset = normal * (normal.x * faces[0][2][0] + normal.z * faces[0][2][1])
            start = along * left + offset
            wall = Wall(model, (start.x, start.z), along, normal)
            xs, ys = sorted({v for r in rects for v in r[:2]}), sorted({v for r in rects for v in r[2:]})
            empty = [(a, b, c, d) for a, b in zip(xs, xs[1:]) for c, d in zip(ys, ys[1:])
                     if b - a > EPS and d - c > EPS and not any(overlaps((a, b, c, d), r) for r in rects)]
            skip = list(empty)
            for way in ways:
                # Open floors only have pillars, so there's no wall to tear away.
                if any(p.kind == "post" for p in parts):
                    continue
                if simple or way.wall.normal.dot(normal) < 0.99 or abs((way.wall.origin - offset).dot(normal)) > 0.01:
                    continue
                a, b = way.s0 - left, way.s1 - left
                zone = [max(0, a - 1.75), min(length, b + 1.75), max(low, way.y0 - 1.4), min(high, way.y1 + 1.6)]
                others = [q for q in empty if not overlaps(q, (a, b, way.y0, way.y1))]
                for q in others + [z for w, z in zones.items() if w.wall.normal.dot(normal) > 0.99 and z[4] == key]:
                    q = q[:4]
                    if overlaps(q, tuple(zone)):
                        if q[1] <= a + EPS: zone[0] = max(zone[0], q[1])
                        elif q[0] >= b - EPS: zone[1] = min(zone[1], q[0])
                        elif q[2] >= way.y1 - EPS: zone[3] = min(zone[3], q[2])
                        else: zone[2] = max(zone[2], q[3])
                zones[way] = (zone[0], zone[1], zone[2], zone[3], key)
                skip = [q for q in skip if not overlaps(q, tuple(zone))] + [tuple(zone)]
            facade(wall, length, low, high, look, low <= STREET + EPS, skip, [], True)
        zones = {w: (z[0] + dict_left, z[1] + dict_left, z[2], z[3]) for w, z in zones.items()
                 for dict_left in [min(min(f[2][0] * f[4].x + f[2][1] * f[4].z, f[3][0] * f[4].x + f[3][1] * f[4].z) for f in groups[z[4]])]}

    for n, part in enumerate(parts):
        if part.kind == "clear":
            clear_wall(model, part, look, ways)
            continue
        if part.kind == "vent":
            draw_vent(model, part, parts)
            continue
        if part.kind == "rubble":
            draw_rubble(model, part)
            continue
        if part.kind == "antenna":
            draw_antenna(model, part)
            continue
        if part.kind in ("stock", "rack", "shutter"):
            {"stock": draw_stock, "rack": draw_rack, "shutter": draw_shutter}[part.kind](model, part)
            continue
        mass = part.kind == "mass"
        street = part.bottom <= STREET + EPS
        on_top = any(q is not part and abs(q.bottom - part.top) < EPS and q.kind in ("mass", "wall", "clear", "post") and
                     q.x0 < part.x1 and q.x1 > part.x0 and q.z0 < part.z1 and q.z1 > part.z0 for q in parts)
        indoors = bool(look.mode) and on_top and mass and any(
            q.kind in ("wall", "clear", "post") and abs(q.bottom - part.top) < EPS for q in parts)
        covered = any(q.kind == "mass" and q is not part and abs(q.bottom - part.top) < EPS and
                      q.width >= part.width - EPS and q.depth >= part.depth - EPS for q in parts)
        edged = mass and part.thickness >= 2.5 and not indoors and not covered
        tex, tint = {
            "wall": ("plaster", scale(look.wall, 1.05)), "floor": ("floor", (0.80, 0.81, 0.84) if look.mode != "decrepit" else (0.66, 0.67, 0.71)),
            "slab": ("concrete", look.trim), "post": ("concrete", scale(look.trim, 0.9)), "prop": ("metal", (0.60, 0.63, 0.67)),
            "steel": ("steel", (0.26, 0.32, 0.45)), "wood": ("wood", (0.60, 0.47, 0.36)), "crane": ("steel", (0.60, 0.26, 0.23)),
            "crate": ("metal", (0.35, 0.44, 0.58)), "bare": ("concrete", (0.70, 0.71, 0.72)), "frame": ("steel", look.frame),
            "roofing": ("metal", (0.40, 0.46, 0.56)),
        }.get(part.kind, (look.wall_tex, look.wall))

        if part.kind in ("steel", "wood", "crane") and len(part.outline) == 4:
            # Thin bars and boards: plain boxes, with their texture along them.
            model.hexa([Vector((x, part.bottom, z)) for x, z in part.outline] + [Vector((x, part.top, z)) for x, z in part.outline], tex, tint)
            continue

        smallest = min(math.dist(a, b) for a, b, _, _ in part.edges())
        rounded = mass and len(part.outline) > 8 and smallest < 2.6
        if rounded:
            # Round towers: the floors are painted all the way round.
            st = STYLES[look.style]
            total = sum(math.dist(a, b) for a, b, _, _ in part.edges())
            count = max(3, round(total / st["bay"]))
            base = SHOP if street else 0.3
            room = part.top - CROWN - part.bottom - base
            floors = max(1, round(room / st["floor"]))
            gone = 0.0
            for a, b, along, normal in part.edges():
                length = math.dist(a, b)
                wall = Wall(model, a, along, normal)
                u0, u1 = gone / total * count, (gone + length) / total * count
                wall.flat(0, length, part.bottom + base, part.bottom + base + room, "f_" + look.style, look.wall, 0, (u0, u1, 0, floors))
                wall.flat(0, length, part.bottom, part.bottom + base, look.wall_tex, look.wall)
                wall.flat(0, length, part.top - CROWN, part.top - EDGE, "concrete", look.trim)
                gone += length
        else:
            for e, (a, b, along, normal) in enumerate(part.edges()):
                if (n, e) in skip_faces:
                    continue
                length, top = math.dist(a, b), part.top - (EDGE if edged else 0.0)
                wall = Wall(model, a, along, normal)
                others = [edge[3] for edge in part.edges()]
                wall.mitre = tuple(math.tan(normal.angle(others[(e + k) % len(others)]) / 2) for k in (-1, 1))
                if hidden([wall.point(0, part.bottom), wall.point(length, part.bottom), wall.point(length, top), wall.point(0, top)], normal, parts, part):
                    continue
                if mass and look.glass:
                    curtain_wall(wall, length, part.bottom, top, look, street, edged)
                elif mass:
                    facade(wall, length, part.bottom, part.top, look, street, (), ledges, edged)
                else:
                    wall.fill(0, length, part.bottom, top, (), tex, tint)
                    if part.kind == "wall" and look.mode == "decrepit" and not simple and length > 3.5 and part.height > 3:
                        for _ in range(int(length / 5) + 1):
                            s, y = random_spot(model.random, length, part)
                            patch(wall, (s - 0.75, s + 0.75, y - 0.6, y + 0.6), model.random)

        corners = [Vector((x, part.top, z)) for x, z in part.outline]
        if not hidden(corners, UP, parts, part):
            if mass:
                top_tex, top_tint = ("floor", (0.80, 0.81, 0.84) if look.glass else (0.66, 0.67, 0.71)) if indoors else (look.roof_tex, look.roof)
            elif part.kind in ("raised", "slab"):
                top_tex, top_tint = look.roof_tex, look.roof
            elif part.kind == "wall":
                top_tex, top_tint = "concrete", look.trim
            else:
                top_tex, top_tint = tex, tint
            top_face(model, part.outline, part.top, look, top_tex, top_tint, edged,
                     1.3 if part.thickness > 1.5 and part.top < NEAR_HIGH else 0)
        if part.bottom > STREET + EPS:
            ceiling = part.thickness > 1.5
            flat_face(model, part.outline, part.bottom, DOWN, "concrete" if ceiling and tex not in ("wood", "metal") else tex,
                      (0.90, 0.90, 0.88) if ceiling else tint, 1.6 if ceiling and part.bottom < NEAR_HIGH else 0)
        if mass and part.thickness > CORE * 3 and not simple:
            core = inset(part.outline, CORE)
            for a, b in zip(core, core[1:] + core[:1]):
                along = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
                Wall(model, a, along, Vector((along.z, 0, -along.x))).flat(
                    0, math.dist(a, b), part.bottom + EPS, part.top - CORE, "steel", scale(look.wall, 0.5), light=0.3)

    for corners in beams:
        tint, tex = ((0.60, 0.26, 0.23), "steel") if "Crane" in name else ((0.26, 0.32, 0.45), "steel")
        if name == "Bridges":
            tint, tex = beam_look(corners)
        model.hexa(corners, tex, tint)

    if not simple:
        for way, zone in zones.items():
            trim_behind(model, way, zone)
        for way in ways:
            if look.mode == "decrepit":
                giant_hole(model, way, zones.get(way), look.wall_tex, look.wall, solids)
                if name == "City_037_Tunnel" and way.open_side:
                    if way.wall.normal.z < -0.9:
                        crane_crash(model, way, look)
                    else:
                        side_crash(model, way, look)
            if look.mode in ("broken", "both"):
                shattered(model, way, solids)
            if look.mode in ("dislodged", "both"):
                dislodged(model, way, look, solids)
        if name == "City_058_Hall":
            glass_crash(model, [w for w in ways if w.open_side], look)
    check(name, model, sources, beams, ways)
    return model, kept, building_top, ways


def trim_behind(model, way, zone, deep=0.20):
    """Cuts back the edges of floors and walls that would stick out where the outside of the wall is torn away."""
    wall = way.wall

    def place(p):
        return (p - wall.origin).dot(wall.along), -(p - wall.origin).dot(wall.normal)
    for i, (points, normal, tex, tint, uvs, layer, light) in enumerate(model.faces):
        if layer != "solid" or abs(normal.dot(wall.normal)) > 0.1:
            continue
        spots = [place(p) for p in points]
        if min(d for _, d in spots) > deep - EPS or min(d for _, d in spots) < -0.01:
            continue
        s0, s1 = min(s for s, _ in spots), max(s for s, _ in spots)
        y0, y1 = min(p.y for p in points), max(p.y for p in points)
        if s1 < zone[0] + 0.01 or s0 > zone[1] - 0.01 or y1 < zone[2] + 0.01 or y0 > zone[3] - 0.01:
            continue
        new_points, new_uvs = [], []
        rows = list(zip(points, uvs, [d - deep for _, d in spots]))
        for (p, u, dp), (q, v, dq) in zip(rows, rows[1:] + rows[:1]):
            if dp >= 0:
                new_points.append(p)
                new_uvs.append(u)
            if (dp > 0 > dq) or (dp < 0 < dq):
                t = dp / (dp - dq)
                new_points.append(p.lerp(q, t))
                new_uvs.append((u[0] + (v[0] - u[0]) * t, u[1] + (v[1] - u[1]) * t))
        model.faces[i] = (new_points, normal, tex, tint, new_uvs, layer, light)
    model.faces = [f for f in model.faces if len(f[0]) > 2]


NEIGHBOURS = []        # the walls that the wall vents hang on
VENT, VENT_DARK = (0.70, 0.73, 0.76), (0.17, 0.19, 0.22)


def draw_vent(model, part, parts):
    """A square metal duct on the outside of a building, with slatted openings along its sides. Its top is the
    collision, so it's where you stand and grab."""
    low, high = part.bottom, part.top
    walls = [p for p in parts if p.kind not in ("vent", "clear")] + NEIGHBOURS
    for a, b, along, normal in part.edges():
        length = math.dist(a, b)
        wall = Wall(model, a, along, normal)
        if hidden([wall.point(0, low), wall.point(length, low), wall.point(length, high), wall.point(0, high)], normal, parts, part):
            continue
        # Nothing on a side that's up against a wall.
        if any(p.contains(wall.point(length / 2, (low + high) / 2, -0.05)) for p in walls):
            wall.flat(0, length, low, high, "duct", VENT)
            continue
        count = max(1, round(length / 1.8))
        bay = length / count
        for i in range(count):
            s0, s1 = bay * i, bay * (i + 1)
            if model.simple or high - low < 0.3 or bay < 0.9:
                wall.flat(s0, s1, low, high, "steel", VENT)
                continue
            edge = min(0.16, (high - low) * 0.2)
            r = (s0 + 0.2, s1 - 0.2, low + edge, high - edge)
            outline = [(r[0], r[2]), (r[1], r[2]), (r[1], r[3]), (r[0], r[3])]
            wall.with_hole([(s0, low), (s1, low), (s1, high), (s0, high)], outline, "steel", VENT)
            wall.sides(outline, 0, 0.12, "steel", scale(VENT, 0.7))
            wall.flat(*r, "steel", VENT_DARK, 0.12)
            slats = max(2, round((r[3] - r[2]) / 0.15))
            step = (r[3] - r[2]) / slats
            for k in range(slats):
                y = r[2] + step * k
                wall.shape([(r[0], y), (r[1], y), (r[1], y + step * 0.72), (r[0], y + step * 0.72)], "steel",
                           scale(VENT, 0.9), [0.015, 0.015, 0.10, 0.10])
        if not model.simple:
            for i in range(count + 1):
                s = min(max(bay * i, 0.04), length - 0.04)
                wall.trim(s - 0.04, s + 0.04, low, high, 0.03, "steel", scale(VENT, 0.85), length)
            # Brackets back to the wall it hangs on.
            for i in range(max(1, round(length / 3.0)) + 1):
                s = 0.25 + (length - 0.5) * i / max(1, round(length / 3.0))
                deep = next((k * 0.1 for k in range(3, 33) if any(
                    p.kind == "mass" and p.contains(wall.point(s, low - 0.35, k * 0.1)) for p in walls)), None)
                if deep:
                    size = min(0.7, deep * 0.7)
                    model.bar(wall.point(s, low - 0.04, deep - size), wall.point(s, low - size, deep), 0.035, "steel", VENT_DARK, "fixture")
                    model.bar(wall.point(s, low - 0.04, 0.12), wall.point(s, low - 0.04, deep), 0.035, "steel", VENT_DARK, "fixture")
    if not hidden([Vector((x, high, z)) for x, z in part.outline], UP, parts, part):
        flat_face(model, part.outline, high, UP, "duct", scale(VENT, 1.1), 1.3)
    flat_face(model, part.outline, low, DOWN, "duct", scale(VENT, 0.8), 1.6)


# What the Market Hall's own parts are drawn as, so it looks like a warehouse. Their collision doesn't change.
STORAGE = {"KIT_Storage": "stock", "KIT_Billboard": "shutter", "KIT_Rack": "rack"}
CARDBOARD, CRATE, WRAP = (0.58, 0.46, 0.34), (0.50, 0.40, 0.30), (0.60, 0.66, 0.70)


def block(model, x0, x1, y0, y1, z0, z1, tex, tint):
    model.hexa([Vector((x, y0, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))] +
               [Vector((x, y1, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))], tex, tint)


def carton(model, x0, x1, y0, y1, z0, z1, tint):
    """A cardboard box with a strip of tape over it."""
    block(model, x0, x1, y0, y1, z0, z1, "plaster", tint)
    if not model.simple:
        mid, half = (x0 + x1) / 2, 0.035
        block(model, mid - half, mid + half, y1 - 0.12, y1 + 0.002, z0 - 0.004, z1 + 0.004, "plaster", scale(tint, 1.3))


def wooden_crate(model, x0, x1, y0, y1, z0, z1):
    """Planks in a frame. The frame is the full size, and the planks are set back a little."""
    e, f = 0.03, 0.12
    first = len(model.faces)
    block(model, x0 + e, x1 - e, y0, y1 - 0.004, z0 + e, z1 - e, "wood", CRATE)
    # An even light: their corners are behind the frame, which would make the planks nearly black.
    model.faces[first:] = [f[:6] + (0.85,) for f in model.faces[first:]]
    dark = scale(CRATE, 0.78)
    for x in (x0, x1 - f):
        for z in (z0, z1 - f):
            block(model, x, x + f, y0, y1, z, z + f, "wood", dark)
    for y in (y0, y1 - f):
        for z in (z0, z1 - f):
            block(model, x0 + f, x1 - f, y, y + f, z, z + f, "wood", dark)
        for x in (x0, x1 - f):
            block(model, x, x + f, y, y + f, z0 + f, z1 - f, "wood", dark)


def pallet(model, x0, x1, y, z0, z1):
    for k in range(3):
        z = z0 + (z1 - z0 - 0.1) * k / 2
        block(model, x0, x1, y, y + 0.10, z, z + 0.10, "wood", scale(CRATE, 0.8))
    block(model, x0, x1, y + 0.10, y + 0.14, z0, z1, "wood", scale(CRATE, 1.1))


def draw_stock(model, part):
    """The things you climb: a wooden crate, or if it's tall, a pallet stacked with cardboard boxes."""
    x0, x1, z0, z1, y0, y1 = part.x0, part.x1, part.z0, part.z1, part.bottom, part.top
    if part.height < 1.5:
        wooden_crate(model, x0, x1, y0, y1, z0, z1)
        return
    rng = model.random
    pallet(model, x0, x1, y0, z0, z1)
    start, rows = y0 + 0.14, 3
    tall = (y1 - start) / rows
    for r in range(rows):
        for i in range(2):
            for k in range(2):
                gap = 0.012
                xa, xb = x0 + (x1 - x0) * i / 2, x0 + (x1 - x0) * (i + 1) / 2
                za, zb = z0 + (z1 - z0) * k / 2, z0 + (z1 - z0) * (k + 1) / 2
                carton(model, xa + gap, xb - gap, start + tall * r, start + tall * (r + 1) - (0.004 if r < rows - 1 else 0.002),
                       za + gap, zb - gap, scale(CARDBOARD, rng.choice((0.92, 1.0, 1.08))))


def draw_rack(model, part):
    """Tall pallet shelving full of boxes. It's as deep as its collision, and goes up nearly to the ceiling."""
    rng = model.random
    x0, x1, z0, z1, y0, y1 = part.x0, part.x1, part.z0, part.z1, part.bottom, part.top
    bays, levels = max(1, round((x1 - x0) / 2.9)), max(1, round((y1 - y0) / 1.7))
    bay, level = (x1 - x0 - 0.1) / bays, (y1 - y0) / levels
    post, beam = (0.24, 0.31, 0.45), (0.66, 0.68, 0.70)
    block(model, x0, x1, y0, y1, z0, z0 + 0.04, "steel", (0.30, 0.31, 0.34))
    for i in range(bays + 1):
        x = x0 + bay * i
        for z in (z0 + 0.04, z1 - 0.10):
            block(model, x, x + 0.1, y0, y1, z, z + 0.1 if z > z0 + 0.1 else z + 0.1, "steel", post)
        if not model.simple:
            for k in range(levels):
                a, c = y0 + level * k, y0 + level * (k + 1)
                model.bar(Vector((x + 0.05, a + 0.1, z0 + 0.16)), Vector((x + 0.05, c - 0.1, z1 - 0.12)), 0.018, "steel", post, "fixture")
    for k in range(levels + 1):
        y = min(y0 + level * k + (0.02 if k == 0 else 0), y1 - 0.12)
        for z in (z0 + 0.06, z1 - 0.07):
            block(model, x0 + 0.1, x1 - 0.1, y, y + 0.12, z, z + 0.05, "steel", beam)
        block(model, x0 + 0.1, x1 - 0.1, y + 0.08, y + 0.12, z0 + 0.11, z1 - 0.07, "wood", (0.55, 0.47, 0.38))
        if k == levels:
            break
        for i in range(bays):
            left, right, low = x0 + bay * i + 0.16, x0 + bay * (i + 1) - 0.06, y + 0.12
            room = level - 0.34
            kind, half = rng.random(), (left + right) / 2
            if kind < 0.10:
                continue        # an empty shelf
            for a, c in ((left, half - 0.05), (half + 0.05, right)):
                front, tall = z1 - rng.uniform(0.10, 0.22), room * rng.uniform(0.62, 1.0)
                what = rng.random()
                if what < 0.28:
                    wooden_crate(model, a, c, low, low + tall, z0 + 0.14, front)
                elif what < 0.45:
                    pallet(model, a, c, low, z0 + 0.14, front)
                    block(model, a + 0.04, c - 0.04, low + 0.14, low + tall, z0 + 0.18, front - 0.04, "plaster", WRAP)
                else:
                    count = rng.choice((2, 2, 3))
                    for m in range(count):
                        wide = (c - a) / count
                        carton(model, a + wide * m + 0.015, a + wide * (m + 1) - 0.015, low, low + tall * rng.uniform(0.7, 1.0),
                               z0 + 0.14, front - rng.uniform(0, 0.08), scale(CARDBOARD, rng.choice((0.85, 0.95, 1.05, 1.12))))


def draw_shutter(model, part):
    """The wall-run panel, as a row of roller shutters. It stays teal, because that's the colour you can run along."""
    teal, frame = (0.25, 0.70, 0.68), (0.27, 0.29, 0.33)
    for a, b, along, normal in part.edges():
        length = math.dist(a, b)
        wall = Wall(model, a, along, normal)
        low, high = part.bottom, part.top
        if length < 2 or normal.z > 0:      # its ends, and the side against the wall
            wall.flat(0, length, low, high, "steel", frame)
            continue
        doors = max(1, round(length / 4.6))
        wide = length / doors
        wall.flat(0, length, high - 0.28, high, "steel", frame)
        for i in range(doors):
            s0, s1 = wide * i + 0.12, wide * (i + 1) - 0.12
            for c, d in ((wide * i, s0), (s1, wide * (i + 1))):
                wall.flat(c, d, low, high - 0.28, "steel", frame)
            if model.simple:
                wall.flat(s0, s1, low, high - 0.28, "steel", teal)
                continue
            wall.sides([(s0, low), (s1, low), (s1, high - 0.28), (s0, high - 0.28)], 0, 0.06, "steel", scale(frame, 0.8))
            slats = max(4, round((high - 0.28 - low) / 0.22))
            step = (high - 0.28 - low) / slats
            for k in range(slats):
                y = low + step * k
                wall.shape([(s0, y), (s1, y), (s1, y + step * 0.8), (s0, y + step * 0.8)], "steel", teal, [0.012, 0.012, 0.03, 0.03])
                wall.shape([(s0, y + step * 0.8), (s1, y + step * 0.8), (s1, y + step), (s0, y + step)], "steel", scale(teal, 0.72), 0.05)
    for y, n in ((part.top, UP), (part.bottom, DOWN)):
        flat_face(model, part.outline, y, n, "steel", frame, 0)


def chunk(model, centre, size, tex, tint, flat=False, layer="fixture"):
    """An uneven lump of broken wall or concrete."""
    rng = model.random
    turn = rng.uniform(0, math.tau)
    tilt = 0.0 if flat else rng.uniform(-0.25, 0.25)
    corners = []
    for y in (0.0, size[1]):
        for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            k = rng.uniform(0.72, 1.0) * (0.8 if y else 1.0)
            px, pz = x * size[0] / 2 * k, z * size[2] / 2 * k
            corners.append(centre + Vector((px * math.cos(turn) - pz * math.sin(turn), y + tilt * px, px * math.sin(turn) + pz * math.cos(turn))))
    model.hexa(corners, tex, tint, layer)


def draw_rubble(model, part):
    """A heap of broken concrete and brick. It fills its collision, with a fairly flat top."""
    rng = model.random
    x0, x1, z0, z1, y0, y1 = part.x0, part.x1, part.z0, part.z1, part.bottom, part.top
    for low, high, e, tex, tint in ((y0, y0 + (y1 - y0) * 0.6, 0.0, "rough", (0.84, 0.83, 0.81)),
                                    (y0 + (y1 - y0) * 0.55, y1, 0.14, "bare", BRICK_UNDER)):
        corners = []
        for y in (low, high):
            for x, z in ((x0 + e, z0 + e), (x1 - e, z0 + e), (x1 - e, z1 - e), (x0 + e, z1 - e)):
                pull = rng.uniform(0.02, 0.18) if y == high else 0.0
                mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
                corners.append(Vector((x + (mx - x) * pull, y, z + (mz - z) * pull)))
        model.hexa(corners, tex, tint)
    for _ in range(9):
        size = rng.uniform(0.18, 0.42)
        spot = Vector((rng.uniform(x0 - 0.2, x1 + 0.2), y0, rng.uniform(z0 - 0.2, z1 + 0.2)))
        chunk(model, spot, (size, size * 0.6, size * 0.9), *rng.choice((("rough", (0.84, 0.83, 0.81)), ("bare", BRICK_UNDER))))


# Where the crane's arm goes through the wall of 37: its sides, its tip, and the heights of its rails.
ARM_X0, ARM_X1, ARM_TIP, ARM_LOW, ARM_HIGH = 160.82, 163.12, 85.2, 22.6, 24.1


def torn_corner(model, sources):
    """The corner of 37 that the crane's arm tore off: an opening on each side of it, meeting at the corner."""
    body = next(s for s in sources if s.bottom <= STREET + EPS)
    walls = [s for s in sources if s.kind in ("wall", "clear") and s.bottom < body.top + 0.1]
    lintel = min(s.bottom for s in sources if s.kind in ("wall", "clear") and s.bottom > body.top + 1)
    east = min(s.x0 for s in walls if s.z0 < body.z0 + 0.1 and s.x0 > body.x0 + 3)
    north = min(s.z0 for s in walls if s.x0 < body.x0 + 0.1 and s.z0 > body.z0 + 3)
    south_way = Way(model, "x", body.z0 + 0.25, 0.25, body.x0, east, body.top, lintel, -1)
    west_way = Way(model, "z", body.x0 + 0.25, 0.25, body.z0, north, body.top, lintel, -1)
    south_way.open_side, west_way.open_side = "low", "high"
    return [south_way, west_way]


# The middle of the crane's mast, and how far its arm reaches. It swung from west to north.
MAST_X, MAST_Z, ARM_REACH = 162.0, 65.5, 19.7


def glass_corner(model, sources):
    """The corner of 58 that the arm smashed through on its way to 37: its two nearest openings now meet there."""
    body = next(s for s in sources if s.bottom <= STREET + EPS)
    walls = [s for s in sources if s.kind in ("wall", "clear") and abs(s.bottom - body.top) < 0.1]
    lintel = min(s.bottom for s in sources if s.kind in ("wall", "clear") and s.bottom > body.top + 1)
    west = max(s.x1 for s in walls if s.z0 < body.z0 + 0.1 and s.x1 < body.x1 - 3)
    north = min(s.z0 for s in walls if s.x1 > body.x1 - 0.1 and s.z0 > body.z0 + 3)
    south_way = Way(model, "x", body.z0 + 0.25, 0.25, west, body.x1, body.top, lintel, -1)
    east_way = Way(model, "z", body.x1 - 0.25, 0.25, body.z0, north, body.top, lintel, 1)
    south_way.open_side, east_way.open_side = "high", "low"
    return [south_way, east_way]


def glass_crash(model, ways, look):
    """What the arm did to 58's corner on its way through. Only for looks, and nothing is left where you'd run into it."""
    rng = model.random
    south = next(w for w in ways if w.open_side == "high")
    east = next(w for w in ways if w.open_side == "low")
    x1, z0, floor, top = south.s1, east.s0, south.y0, south.y1
    frame, dark, grey = look.frame, (0.15, 0.15, 0.17), (0.84, 0.83, 0.81)

    def swept(p):
        """Which way the arm was moving when it went through here."""
        return Vector((p.z - MAST_Z, 0, MAST_X - p.x)).normalized()

    def twisted(p, drop, length, size):
        """A piece of the frame bent the way the arm went. drop: how far it hangs (or sticks up, if it's negative)."""
        way_in = swept(p)
        points = [p]
        for k in range(4):
            t = (k + 1) / 4
            points.append(p + way_in * length * t * t + UP * (-drop * t) + Vector((rng.uniform(-0.1, 0.1), rng.uniform(-0.05, 0.05), rng.uniform(-0.1, 0.1))))
        for a, c in zip(points, points[1:]):
            model.bar(a, c, size, "steel", frame, "fixture")

    # The frame's uprights, snapped off and bent: hanging from the top (above head height) and short ones at the floor.
    spots = [Vector((x1 - 0.25 - 1.15 * k, 0, z0 + 0.25)) for k in range(7)] + [Vector((x1 - 0.25, 0, z0 + 1.3 + 1.15 * k)) for k in range(5)]
    for p in spots:
        twisted(Vector((p.x, top, p.z)), rng.uniform(0.7, 1.5), rng.uniform(0.5, 1.2), 0.05)
        if rng.random() < 0.7:
            twisted(Vector((p.x, floor, p.z)), -rng.uniform(0.12, 0.32), rng.uniform(0.2, 0.45), 0.04)
        model.bar(Vector((p.x, top, p.z)), Vector((p.x, top - 0.3, p.z)) + swept(p) * rng.uniform(0.2, 0.6), 0.016, "steel", RUST, "fixture")
    # Bent pieces of the outside frame, above and below the hole.
    for way in ways:
        wall = way.wall
        for k in range(12):
            s = (way.s1 - 0.3 - rng.random() * 4.4) if way.open_side == "high" else (way.s0 + 0.3 + rng.random() * 4.4)
            y = rng.choice((rng.uniform(top + 1.8, top + 4.0), rng.uniform(floor - 3.2, floor - 0.4)))
            if not hit(wall, s, y):
                continue
            a = wall.point(s, y, 0.05)
            c = a + wall.normal * rng.uniform(0.25, 0.6) + UP * rng.uniform(-0.7, 0.3) + swept(a) * rng.uniform(0.1, 0.5)
            model.bar(a, c, 0.045, "steel", frame, "fixture")
            model.bar(c, c - UP * rng.uniform(0.3, 0.7) + swept(a) * 0.2, 0.045, "steel", frame, "fixture")
    # Two sections of window frame still hanging, with broken glass in them.
    for p, along in ((Vector((x1 - 3.4, top - 0.35, z0 + 0.35)), Vector((1, 0, 0))), (Vector((x1 - 0.35, top - 0.35, z0 + 2.7)), Vector((0, 0, 1)))):
        way_in = swept(p) * 0.45
        turn = along + UP * rng.uniform(-0.25, 0.25)
        corners = [p, p + turn * 1.5, p + turn * 1.5 - UP * 1.0 + way_in, p - UP * 1.1 + way_in]
        for a, c in zip(corners, corners[1:] + corners[:1]):
            model.bar(a, c, 0.045, "steel", frame, "fixture")
        for a in corners[:2]:
            model.bar(a, Vector((a.x, top, a.z)), 0.02, "steel", frame, "fixture")
        middle = sum(corners, Vector()) / 4
        for a, c in ((corners[0], corners[1]), (corners[1], corners[2]), (corners[3], corners[0])):
            tip = a.lerp(c, rng.uniform(0.3, 0.7)).lerp(middle, rng.uniform(0.5, 0.9))
            n = (c - a).cross(tip - a)
            for flip in (n, -n):
                model.face([a, c, tip], flip, "glass", scale(look.panes[1], 1.7), None, "fixture", 1.0)

    # Broken concrete along the edge of the floor and the underside of what's above.
    def edge_points(step):
        x = x1 - 5.6
        while x < x1:
            yield Vector((x, 0, z0 + 0.12))
            x += step
        z = z0
        while z < z0 + 4.8:
            yield Vector((x1 - 0.12, 0, z))
            z += step
    for p in edge_points(0.42):
        size = rng.uniform(0.28, 0.55)
        if rng.random() < 0.75:
            chunk(model, Vector((p.x, top - rng.uniform(0.12, 0.3), p.z)), (size, 0.36, size * 0.8), "rough", grey)
        if rng.random() < 0.7:
            chunk(model, Vector((p.x, floor - 0.22, p.z)), (size, 0.25, size * 0.8), "rough", grey, True)

    # Curved scrapes: each is part of a circle round the crane's mast.
    for k in range(9):
        radius = 14.2 + 0.62 * k
        previous = None
        for i in range(60):
            angle = math.pi / 2 + (math.pi / 2) * (1 - i / 59)
            p = Vector((MAST_X + math.cos(angle) * radius, floor + 0.013, MAST_Z + math.sin(angle) * radius))
            inside = p.x < x1 - 0.08 and p.z > z0 + 0.08 and radius < ARM_REACH
            if inside and previous is not None:
                out = Vector((p.x - MAST_X, 0, p.z - MAST_Z)).normalized() * (0.04 if k % 3 else 0.075)
                model.face([previous - out, previous + out, p + out, p - out], UP, "steel", dark, None, "fixture", 0.7)
            previous = p if inside else None

    # Glass, frame and concrete swept towards the side the arm left by. It's all too low to trip on.
    for k in range(95):
        angle, radius = math.pi / 2 + rng.uniform(0.28, 0.82), rng.uniform(13.6, ARM_REACH + 0.6)
        p = Vector((MAST_X + math.cos(angle) * radius, floor, MAST_Z + math.sin(angle) * radius))
        if not (p.x < x1 - 0.2 and p.z > z0 + 0.2):
            continue
        size = rng.uniform(0.08, 0.30)
        if rng.random() < 0.55:
            turn = rng.uniform(0, math.tau)
            pts = [p + UP * 0.016 + Vector((math.cos(turn + t), 0, math.sin(turn + t))) * size for t in (0, rng.uniform(1.7, 2.4), 4.2)]
            model.face(pts, UP, "glass", (0.68, 0.84, 0.93), None, "fixture", 1.0)
        else:
            chunk(model, p, (size, size * 0.6, size * 0.85), "rough", grey)
    for k in range(9):          # bits of frame
        angle, radius = math.pi / 2 + rng.uniform(0.3, 0.75), rng.uniform(14.5, 19.5)
        p = Vector((MAST_X + math.cos(angle) * radius, floor + 0.05, MAST_Z + math.sin(angle) * radius))
        turn = rng.uniform(0, math.tau)
        half = Vector((math.cos(turn), 0, math.sin(turn))) * rng.uniform(0.3, 0.7)
        if all(q.x < x1 - 0.2 and q.z > z0 + 0.2 for q in (p - half, p + half)):
            model.bar(p - half, p + half, 0.04, "steel", frame, "fixture")


def bent_steel(model, way, count):
    """Steel bars along the top of a hole, bent in by whatever came through it."""
    rng, wall = model.random, way.wall
    for k in range(count):
        s = way.s0 + (way.s1 - way.s0) * (k + 0.5) / count
        top = wall.point(s, way.y1 - 0.1, way.thick * 0.5)
        bend = top - wall.normal * rng.uniform(0.35, 0.7) - UP * rng.uniform(0.25, 0.5)
        model.bar(top, bend, 0.018, "steel", RUST, "fixture")
        model.bar(bend, bend - wall.normal * rng.uniform(0.3, 0.6) + wall.along * rng.uniform(-0.2, 0.2), 0.018, "steel", RUST, "fixture")


def side_crash(model, way, look):
    """The side wall the arm came through as it swung in: more bent steel and broken wall, and scrapes across the floor
    from the hole to where the arm stopped."""
    rng, wall, floor = model.random, way.wall, way.y0
    dark, grey = (0.15, 0.15, 0.17), (0.84, 0.83, 0.81)
    bent_steel(model, way, 12)
    # A long piece of wall still hanging by its steel, well above head height.
    middle = (way.s0 + way.s1) / 2 + 1.2
    hang = wall.point(middle, way.y1 - 1.45, 0.55)
    for x in (-0.5, 0.45):
        model.bar(hang + wall.along * x + UP * 0.7, wall.point(middle + x * 1.2, way.y1 + 0.05, 0.25), 0.016, "steel", RUST, "fixture")
    chunk(model, hang, (1.5, 0.8, 0.35), "bare", BRICK_UNDER)
    chunk(model, hang + wall.along * 0.2 + UP * 0.05, (0.9, 0.55, 0.45), "rough", grey)
    # Scrapes curving in from the side, all ending at the arm.
    for k in range(7):
        z0, z1 = 79.6 + 0.85 * k, 80.4 + 0.72 * k
        previous = None
        for i in range(7):
            t = i / 6
            p = Vector((158.45 + (ARM_X0 - 0.3 - 158.45) * t, floor + 0.013, z0 + (z1 - z0) * t * t + rng.uniform(-0.03, 0.03)))
            if previous is not None:
                wide = 0.045 * (1 - t * 0.4)
                across = Vector((0, 0, wide))
                model.face([previous - across, previous + across, p + across, p - across], UP, "steel", dark, None, "fixture", 0.7)
            previous = p
    # Wall swept up against the arm, kept off the walkway, and bits left along the bottom of the hole.
    for k in range(34):
        size = rng.uniform(0.12, 0.36)
        near = rng.random() < 0.6
        x = rng.uniform(ARM_X0 - 0.75, ARM_X0 - 0.3) if near else rng.uniform(158.4, 159.6)
        chunk(model, Vector((x, floor, rng.uniform(79.3, 85.6))), (size, size * rng.uniform(0.5, 0.95), size * 0.85),
              *rng.choice((("rough", grey), ("bare", BRICK_UNDER), ("plaster", look.wall))))
    # What's left of the corner: a low, jagged stump with its steel still standing.
    x, z = way.wall.origin.x, 78.72
    chunk(model, Vector((x + 0.27, floor, z + 0.27)), (0.5, 0.32, 0.5), "bare", BRICK_UNDER, True)
    for dx, dz in ((0.12, 0.12), (0.4, 0.14), (0.14, 0.4), (0.38, 0.38)):
        foot = Vector((x + dx, floor + 0.2, z + dz))
        bend = foot + UP * rng.uniform(0.3, 0.55) + Vector((rng.uniform(0.05, 0.15), 0, rng.uniform(-0.05, 0.05)))
        model.bar(foot, bend, 0.016, "steel", RUST, "fixture")
        model.bar(bend, bend + Vector((rng.uniform(0.3, 0.5), rng.uniform(0.0, 0.2), rng.uniform(-0.1, 0.1))), 0.016, "steel", RUST, "fixture")


def crane_crash(model, way, look):
    """Makes it look like the crane's arm smashed the hole in this wall. Only for looks: the walkway stays clear, and
    anything big enough to bump into is a Rubble part with its own collision."""
    rng, wall = model.random, way.wall
    floor, wall_z = way.y0, wall.origin.z
    red, dark = (0.60, 0.26, 0.23), (0.15, 0.15, 0.17)
    grey = (0.84, 0.83, 0.81)

    def crack(points, width, place, normal):
        """A dark, jagged line that gets thinner."""
        for i in range(len(points) - 1):
            (s, y), (t, z) = points[i], points[i + 1]
            length = math.hypot(t - s, z - y)
            if length < 1e-3:
                continue
            nx, ny = -(z - y) / length, (t - s) / length
            a, c = width * (1 - i / len(points)), width * (1 - (i + 1) / len(points))
            model.face([place(s + nx * a, y + ny * a), place(s - nx * a, y - ny * a), place(t - nx * c, z - ny * c), place(t + nx * c, z + ny * c)],
                       normal, "steel", dark, None, "fixture", 0.6)

    # Cracks running out from the hole, worst round the arm.
    cs, cy = (way.s0 + way.s1) / 2, (way.y0 + way.y1) / 2
    for k in range(16):
        angle = math.tau * (k + rng.uniform(-0.3, 0.3)) / 16
        dx, dy = math.cos(angle), math.sin(angle)
        edge = min(((way.s1 - way.s0) / 2 + 1.5) / max(abs(dx), 0.05), ((way.y1 - way.y0) / 2 + 1.4) / max(abs(dy), 0.05))
        s, y, points = cs + dx * edge, cy + dy * edge, []
        for _ in range(5):
            # The tower above only covers part of this side.
            if not (158.35 < s < 169.15 and 14 < y < 38) or (y > 28.9 and (s < 162.8 or y < 29.6)):
                break
            points.append((s, y))
            angle2 = angle + rng.uniform(-0.75, 0.75)
            step = rng.uniform(0.28, 0.55)
            s, y = s + math.cos(angle2) * step, y + math.sin(angle2) * step
        if len(points) > 1:
            crack(points, 0.055, lambda u, v: wall.point(u, v, -0.012), wall.normal)

    bent_steel(model, way, 14)
    # A slab of wall still hanging from its steel, beside the arm and well above head height.
    hang = wall.point(165.6, way.y1 - 1.55, 0.75)
    for x in (-0.3, 0.3):
        model.bar(hang + wall.along * x + UP * 0.75, wall.point(165.6 + x * 1.3, way.y1 + 0.05, 0.3), 0.016, "steel", RUST, "fixture")
    chunk(model, hang, (1.1, 0.85, 0.35), "bare", BRICK_UNDER)
    chunk(model, hang + UP * 0.1 - wall.normal * 0.2, (0.8, 0.6, 0.3), "rough", grey)

    # The end of the arm, crumpled: its rails curl out to each side and up, away from the walkway.
    for side, x in ((-1, ARM_X0), (1, ARM_X1)):
        paths = []
        for y, rise in ((ARM_HIGH, 1.0), (max(ARM_LOW, floor + 0.12), 0.25)):
            p, points = Vector((x, y, ARM_TIP - 0.1)), []
            for k in range(6):
                points.append(p)
                out = 0.10 + 0.17 * k
                p = p + Vector((side * out, rise * (0.12 + 0.10 * k) * rng.uniform(0.7, 1.3), max(0.06, 0.55 - 0.10 * k)))
            for a, c in zip(points, points[1:]):
                model.bar(a, c, 0.085, "steel", red, "fixture")
            paths.append(points)
        for k in range(1, 6):       # what's left of the bracing between them
            a, c = paths[0][k], paths[1][k if k % 2 else k - 1]
            if rng.random() < 0.8:
                model.bar(a, a + (c - a) * rng.uniform(0.55, 1.0), 0.045, "steel", red, "fixture")
    for k in range(5):              # snapped-off bars on the floor
        spot = Vector((rng.choice((rng.uniform(158.95, 160.2), rng.uniform(164.0, 167.5))), floor + 0.05, rng.uniform(84.0, 88.0)))
        turn = rng.uniform(0, math.tau)
        way2 = Vector((math.cos(turn), 0, math.sin(turn))) * rng.uniform(0.5, 1.0)
        model.bar(spot - way2 * 0.5, spot + way2 * 0.5 + UP * 0.08, 0.05, "steel", red, "fixture")

    # Scrapes either side of the arm, and cracks in the floor past its tip.
    for x in (ARM_X0 - 0.18, ARM_X1 + 0.18):
        points = [(x + rng.uniform(-0.05, 0.05), z) for z in (wall_z + 0.6, wall_z + 2.2, wall_z + 4.0, wall_z + 5.4, ARM_TIP)]
        crack(points[::-1], 0.10, lambda u, v: Vector((u, floor + 0.012, v)), UP)
    for k in range(9):
        angle = math.pi * (k + 0.5) / 9 + rng.uniform(-0.12, 0.12)
        x, z, points = (ARM_X0 + ARM_X1) / 2, 86.1, []
        for _ in range(5):
            if not (158.85 < x < 168.65 and z < 91.3):
                break
            points.append((x, z))
            step, a2 = rng.uniform(0.35, 0.75), angle + rng.uniform(-0.6, 0.6)
            x, z = x + math.cos(a2) * step, z + math.sin(a2) * step
        if len(points) > 1:
            crack(points, 0.05, lambda u, v: Vector((u, floor + 0.014, v)), UP)

    # Low rubble beside the arm (never on the walkway), thickest near the wall. It's too low to trip on.
    for k in range(70):
        far = rng.random() ** 1.7 * 8.0
        x = rng.uniform(158.95, ARM_X0 - 0.3) if rng.random() < 0.3 else rng.uniform(ARM_X1 + 0.3, 167.8)
        size = rng.uniform(0.10, 0.36) * (1.0 - far * 0.05)
        chunk(model, Vector((x, floor, wall_z + 0.65 + far)), (size, size * rng.uniform(0.4, 0.75), size * 0.85),
              *rng.choice((("rough", grey), ("rough", grey), ("bare", BRICK_UNDER), ("plaster", look.wall))))
    for x, z, size in ((164.6, 84.6, 1.1), (166.9, 80.6, 0.9), (166.2, 86.2, 0.8), (159.5, 83.2, 0.8)):     # flat slabs of wall
        chunk(model, Vector((x, floor, z)), (size, 0.2, size * 0.8), "plaster", look.wall, True)
        chunk(model, Vector((x + 0.12, floor + 0.14, z + 0.1)), (size * 0.6, 0.12, size * 0.5), "bare", BRICK_UNDER, True)


def draw_antenna(model, part):
    """A lattice radio mast in red and white bands. It narrows towards a pole, with dishes, panels and red lights. Its
    collision is one solid box as wide as its foot, so you can't get inside it."""
    cx, cz, y0 = (part.x0 + part.x1) / 2, (part.z0 + part.z1) / 2, part.bottom
    tall, half = part.height, part.width / 2 - 0.10
    size = part.width / 1.8
    mast = tall * 0.74
    red, white, lamp = (0.60, 0.24, 0.21), (0.86, 0.85, 0.81), (0.88, 0.20, 0.16)

    def band(y):
        return red if int((y - y0) / (tall / 7.0)) % 2 == 0 else white

    def corner(k, y):
        h = half * (1 - 0.68 * (y - y0) / mast)
        sx, sz = ((-1, -1), (1, -1), (1, 1), (-1, 1))[k % 4]
        return Vector((cx + sx * h, y, cz + sz * h))

    def bar(p, q, radius, tint):
        model.bar(p, q, radius * size, "steel", tint, "fixture")

    def slab(y, wide, thick, tint):
        low = [Vector((cx + x * wide, y, cz + z * wide)) for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        model.hexa(low + [p + UP * thick for p in low], "steel", tint, "fixture")

    def dish(y, way, radius):
        """A round microwave dish, facing way."""
        side = Vector((-way.z, 0, way.x))
        near = Vector((cx, y, cz)) + way * (half * (1 - 0.68 * (y - y0) / mast) + 0.12)
        far = near + way * radius * 0.7
        ring = [(math.cos(math.tau * i / 10) * radius, math.sin(math.tau * i / 10) * radius) for i in range(10)]
        back, front = ([c + side * u + UP * v for u, v in ring] for c in (near, far))
        model.face(front, way, "steel", white, None, "fixture")
        model.face(back, -way, "steel", scale(white, 0.7), None, "fixture")
        for i in range(10):
            j = (i + 1) % 10
            middle = (back[i] + back[j]) / 2 - near
            model.face([back[i], back[j], front[j], front[i]], middle, "steel", scale(white, 0.85), None, "fixture")

    steps = max(3, round(mast / (1.9 * size))) if not model.simple else 4
    for i in range(steps):
        low, high = y0 + mast * i / steps, y0 + mast * (i + 1) / steps
        tint = band((low + high) / 2)
        for k in range(4):
            bar(corner(k, low), corner(k, high), 0.075, tint)
            bar(corner(k, high), corner(k + 1, high), 0.045, tint)
            if not model.simple:
                a, b = (k, k + 1) if i % 2 else (k + 1, k)
                bar(corner(a, low), corner(b, high), 0.035, tint)
    joint, top = y0 + mast, part.top
    for i in range(3):
        low, high = joint + (top - joint) * i / 3, joint + (top - joint) * (i + 1) / 3
        bar(Vector((cx, low - (0.3 if i == 0 else 0), cz)), Vector((cx, high, cz)), 0.11 - 0.025 * i, red if i % 2 else white)
    slab(top - 0.02, 0.14 * size, 0.28 * size, lamp)
    if model.simple:
        return
    for share, wide in ((0.52, 0.72), (0.86, 0.50)):
        y = y0 + mast * share
        slab(y, wide * size, 0.09, scale(white, 0.6))
        for k in range(4):          # railings, with panel antennas above them
            way = Vector(((1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1))[k])
            side = Vector((-way.z, 0, way.x))
            edge = Vector((cx, y, cz)) + way * wide * size
            bar(edge - side * wide * size + UP * 0.6, edge + side * wide * size + UP * 0.6, 0.025, scale(white, 0.6))
            bar(edge - side * wide * size, edge - side * wide * size + UP * 0.6, 0.025, scale(white, 0.6))
            low = [edge + way * u + side * v + UP * 0.15 for u, v in ((0.05, -0.16), (0.20, -0.16), (0.20, 0.16), (0.05, 0.16))]
            model.hexa(low + [p + UP * 1.3 * size for p in low], "steel", white, "fixture")
        slab(y + 0.09, 0.12 * size, 0.2 * size, lamp)
    dish(y0 + mast * 0.36, Vector((1, 0, 0)), 0.62 * size)
    dish(y0 + mast * 0.44, Vector((0, 0, -1)), 0.50 * size)
    dish(y0 + mast * 0.70, Vector((-1, 0, 0)), 0.44 * size)
    for k in range(2):              # thin whip aerials either side of the pole
        way = Vector((1, 0, 0)) * (1 if k else -1)
        foot = Vector((cx, joint + 0.3, cz))
        bar(foot, foot + way * 0.55 * size, 0.03, white)
        bar(foot + way * 0.55 * size, foot + way * 0.55 * size + UP * (top - joint) * 0.55, 0.02, white)


def random_spot(rng, length, part):
    return rng.uniform(0.9, length - 0.9), rng.uniform(part.bottom + 0.8, part.top - 0.8)


def beam_look(c):
    """Bridges: wide flat pieces are boards, or a metal roof if they're thin; the rest is steel."""
    sizes = sorted(((c[1] - c[0]).length, (c[3] - c[0]).length, (c[4] - c[0]).length))
    return ((0.60, 0.47, 0.36), "wood") if sizes[1] > 1.3 else ((0.26, 0.32, 0.45), "steel")


def check(name, model, sources, beams, ways):
    """Nothing may stick out of the collision, apart from thin trim and the broken edges of an opening."""
    if beams:
        return      # tilted parts are drawn straight from their own corners
    for points, _, _, _, _, layer, _ in model.faces:
        if layer == "fixture":
            continue
        for p in points:
            if any(s.contains(p, OUT_MAX + 2e-3) for s in sources):
                continue
            ok = False
            for w in ways:
                s, depth = (p - w.wall.origin).dot(w.wall.along), -(p - w.wall.origin).dot(w.wall.normal)
                if layer in ("solid", "trim") or not (w.s0 - 0.01 < s < w.s1 + 0.01 and w.y0 - 0.01 < p.y < w.y1 + 0.01):
                    ok |= layer == "broken" and w.y0 - 0.01 < p.y < w.y0 + 0.2 and -0.2 < depth < w.thick + 3
                    continue
                ok |= -0.2 < depth < w.thick + 0.2 and (min(s - w.s0, w.s1 - s) < REACH_SIDE + 0.01 or w.y1 - p.y < REACH_TOP + 0.01)
                ok |= p.y < w.y0 + 0.2 and depth < w.thick + 3
            if not ok:
                raise SystemExit(f"{name}: a {layer} face sticks out at {tuple(round(v, 3) for v in p)}")


# ---------------------------------------------------------------------------- soft shadows

def height_light(y):
    t = min(1.0, max(0.0, (y - STREET) / (22.0 - STREET)))
    return 0.72 + 0.28 * t


def shade(model, kept):
    """How lit each corner of each face is (0-1): darker in corners and recesses, and towards the street."""
    verts, polys = [], []

    def add(points):
        polys.append(list(range(len(verts), len(verts) + len(points))))
        verts.extend(points)
    for points, _, _, _, _, layer, _ in model.faces:
        if layer not in ("clear", "trim"):
            add(points)
    for part in kept:
        add([Vector((x, part.top, z)) for x, z in part.outline])
        add([Vector((x, part.bottom, z)) for x, z in part.outline])
        for a, b, _, _ in part.edges():
            add([Vector((a[0], part.bottom, a[1])), Vector((b[0], part.bottom, b[1])),
                 Vector((b[0], part.top, b[1])), Vector((a[0], part.top, a[1]))])
    tree = BVHTree.FromPolygons(verts, polys)
    rng, rays = random.Random(7), []
    for i in range(AO_RAYS):
        u, v = (i + 0.5) / AO_RAYS, rng.random()
        r, a = math.sqrt(u), math.tau * v
        rays.append((r * math.cos(a), r * math.sin(a), math.sqrt(1 - u)))
    cache, result = {}, []
    for points, normal, tex, _, _, layer, light in model.faces:
        if layer == "clear" or light is not None:
            result.append([1.0 if light is None else light] * len(points))
            continue
        centre = sum(points, Vector()) / len(points)
        tangent = normal.orthogonal().normalized()
        bitangent = normal.cross(tangent)
        far = max(p.y for p in points) < NEAR_LOW or min(p.y for p in points) > NEAR_HIGH or tex.startswith("f_")
        corners = []
        for p in points:
            if far or tex in ("glass", "pane"):
                corners.append(height_light(p.y))
                continue
            if tex.startswith("w_"):
                corners.append(height_light(p.y))
                continue
            toward = centre - p
            start = p + toward * min(0.5, 0.04 / max(toward.length, EPS)) + normal * 0.012
            key = tuple(round(c, 2) for c in start) + tuple(round(c, 2) for c in normal)
            if key not in cache:
                blocked = 0.0
                for x, y, z in rays:
                    hit = tree.ray_cast(start, tangent * x + bitangent * y + normal * z, AO_DISTANCE)
                    if hit[0] is not None:
                        blocked += 1.0 - hit[3] / AO_DISTANCE * 0.6
                cache[key] = max(0.0, min(1.0, 1.06 - blocked / AO_RAYS)) * height_light(p.y)
            corners.append(cache[key])
        result.append(corners)
    return result


# ---------------------------------------------------------------------------- reading the shapes

def route_building(shape, detailed):
    name = shape["name"]
    enter, plain = lookup(ENTER, name), lookup(ROUTE, name)
    look = Look("decrepit", enter[1], enter[0]) if enter else Look(*plain)
    sources = [Solid([(p["x"], p["y"]) for p in shape["footprint"]], STREET, shape["height"], "mass", "Body")]
    kept = []
    for b in shape["blocks"]:
        lo, hi, material = b["min"], b["max"], b["material"]
        box = Solid.box(lo["x"], hi["x"], lo["z"], hi["z"], lo["y"], hi["y"], "kept", b["name"])
        if material == "KIT_Scaffold" and "Pole" not in b["name"]:
            box.kind = "vent"
            sources.append(box)
            continue
        if name.startswith("BLD_22") and material in STORAGE:
            box.kind = STORAGE[material]
            sources.append(box)
            continue
        if material not in detailed:
            kept.append(box)
            continue
        if box.bottom < EPS:
            box.bottom = STREET
        if material == "KIT_Prop":
            box.kind = "prop"
        elif material == "KIT_Roof":
            box.kind = "slab" if name.startswith("BLD_24") or b["name"].startswith(("Roof", "B_Roof")) else "floor"
        elif material == "KIT_Raised" and enter:
            box.kind = "floor"
        elif box.thickness >= 3 and box.height >= 2.2:
            box.kind = "mass"
        elif material == "KIT_Facade" and enter and box.thickness <= 0.6 and box.height >= 1 and "Rail" not in box.name:
            box.kind = "wall"
        elif material == "KIT_Facade":
            box.kind = "frame"
        else:
            box.kind = "raised"
        sources.append(box)
    for s in shape["slabs"]:
        sources.append(Solid([(p["x"], p["y"]) for p in s["outline"]], s["top"] - s["thickness"], s["top"], "vent", s["name"]))
    return name, sources, kept, [], look, lookup(TOWERS, name) if enter else None


def city_buildings(shapes):
    entered = plain = 0
    for b in shapes["buildings"]:
        name = b["name"]
        kind = name.split("_")[-1]
        if kind in ("Tunnel", "Hall", "OpenFloor"):
            mode, colour = CITY_ENTER[entered % len(CITY_ENTER)]
            look, entered = Look("decrepit", colour, mode), entered + 1
        else:
            # Neighbours along a row get different styles.
            look, plain = Look(*CITY[plain * 5 % len(CITY)]), plain + 1
        sources, beams = [], []
        for part in b["parts"]:
            pts = [Vector(p) for p in part["points"]]
            low, high = min(p.y for p in pts), max(p.y for p in pts)
            upright = all(min(abs(p.y - low), abs(p.y - high)) < 1e-3 for p in pts)
            if part["kind"] == "box" and (not upright or name == "Bridges"):
                beams.append([pts[i] for i in (0, 1, 5, 4, 2, 3, 7, 6)])
                continue
            solid = Solid(hull([(p.x, p.z) for p in pts]), low, high, "mass", part["name"])
            if name == "Vents":
                solid.kind = "vent"
                sources.append(solid)
                continue
            # Its narrowest width, even if it's turned.
            a = solid.thickness if len(solid.outline) != 4 else min(
                math.dist(p, q) for p, q in zip(solid.outline, solid.outline[1:] + solid.outline[:1]))
            b2 = solid.height
            if part["name"] == "Rubble":
                solid.kind = "rubble"
                sources.append(solid)
                continue
            if part["name"].startswith("Antenna"):
                solid.kind = "antenna" if part["name"] == "Antenna" else "bare"
                sources.append(solid)
                continue
            if low < 1e-3:
                solid.bottom = STREET
            elif kind in ("Tunnel", "Hall", "OpenFloor") and a <= THIN and b2 >= 0.9:
                solid.kind = "post" if kind == "OpenFloor" else "wall"
            elif kind.endswith("Site") or kind == "SteelFrame":
                if a < 0.45:
                    solid.kind = "crane" if kind == "CraneSite" else "steel"
                elif b2 < 0.45:
                    solid.kind = "wood" if kind != "SteelFrame" else "bare"
                elif b2 >= 2.2 and a >= 3:
                    solid.kind = "bare"
                else:
                    solid.kind = "crane" if kind == "CraneSite" and high > 20 else "crate" if a > 1.2 else "bare"
            elif b2 <= 0.75:
                solid.kind = "slab"
            elif a < 2.2 or b2 < 2.2:
                solid.kind = "raised"
            sources.append(solid)
        yield name, sources, [], beams, look, None


# ---------------------------------------------------------------------------- output

def to_blender(p):
    # Unity is left-handed with y up. Blender's FBX export and Unity's import together turn this back into Unity's.
    return Vector((-p.x, -p.z, p.y))


def make_materials():
    materials = []
    for name in INDEX:
        m = bpy.data.materials.new("Building_" + name)
        m.use_nodes = True
        nodes, link = m.node_tree.nodes, m.node_tree.links.new
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")

        def image(file, data):
            node = nodes.new("ShaderNodeTexImage")
            node.image = bpy.data.images.load(os.path.join(HERE, "textures", file), check_existing=True)
            node.image.alpha_mode = "CHANNEL_PACKED"
            if data:
                node.image.colorspace_settings.name = "Non-Color"
            return node

        def mixer(blend, a, b, factor=None):
            node = nodes.new("ShaderNodeMix")
            node.data_type, node.blend_type = "RGBA", blend
            node.inputs[0].default_value = 1.0
            if factor:
                link(factor, node.inputs[0])
            for socket, value in ((node.inputs[6], a), (node.inputs[7], b)):
                if isinstance(value, tuple):
                    socket.default_value = value
                else:
                    link(value, socket)
            return node.outputs[2]
        colour, bumps = image(name + ".png", False), image(name + "_surface.png", True)
        tint, gamma = nodes.new("ShaderNodeVertexColor"), nodes.new("ShaderNodeGamma")
        tint.layer_name = "Tint"
        gamma.inputs[1].default_value = 2.2
        link(tint.outputs[0], gamma.inputs[0])
        tinted = mixer("MULTIPLY", colour.outputs[0], gamma.outputs[0], colour.outputs[1])
        shadow = mixer("MIX", (0.20, 0.22, 0.38, 1), (1, 1, 1, 1), tint.outputs[1])
        link(mixer("MULTIPLY", tinted, shadow), bsdf.inputs["Base Color"])
        split, join, normal, flip = (nodes.new(t) for t in ("ShaderNodeSeparateColor", "ShaderNodeCombineColor", "ShaderNodeNormalMap", "ShaderNodeInvert"))
        link(bumps.outputs[0], split.inputs[0])
        link(split.outputs[0], join.inputs[0])
        link(split.outputs[1], join.inputs[1])
        join.inputs[2].default_value = 1.0
        link(join.outputs[0], normal.inputs["Color"])
        link(normal.outputs[0], bsdf.inputs["Normal"])
        link(split.outputs[2], flip.inputs["Color"])
        link(flip.outputs[0], bsdf.inputs["Roughness"])
        materials.append(m)
    clear = bpy.data.materials.new("Building_ClearGlass")
    clear.use_nodes = True
    bsdf = next(n for n in clear.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.35, 0.52, 0.64, 1)
    bsdf.inputs["Alpha"].default_value = 0.35
    bsdf.inputs["Roughness"].default_value = 0.05
    return materials, clear


def make_object(name, faces, lights, materials, clear=None):
    """Colours go in the vertex colours (alpha: how lit it is), and which texture goes in the second UV set."""
    bm = bmesh.new()
    uv, which = bm.loops.layers.uv.new("UVMap"), bm.loops.layers.uv.new("Texture")
    tints = bm.loops.layers.float_color.new("Tint")
    for (points, normal, tex, tint, uvs, _, _), lit in zip(faces, lights):
        converted = [to_blender(p) for p in points]
        area = sum(((converted[i] - converted[0]).cross(converted[i + 1] - converted[0]) for i in range(1, len(converted) - 1)), Vector())
        rows = list(zip(converted, uvs, lit))
        if area.dot(to_blender(normal)) < 0:
            rows.reverse()
        face = bm.faces.new([bm.verts.new(r[0]) for r in rows])
        face.smooth = False
        face.material_index = 0 if clear else INDEX[tex]
        for loop, (_, coords, value) in zip(face.loops, rows):
            loop[uv].uv = coords
            loop[which].uv = (INDEX[tex], 0)
            loop[tints] = (*tint, value)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY")
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for material in ([clear] if clear else materials):
        mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def save(fbx, blend):
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True, relative_remap=True)
    # Unity uses one material for everything, so the mesh mustn't be split up by texture.
    for obj in bpy.data.objects:
        obj.data.materials.clear()
        obj.data.polygons.foreach_set("material_index", [0] * len(obj.data.polygons))
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=False, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE", use_tspace=False,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP", colors_type="LINEAR", prioritize_active_color=True)


def add_building(entry, materials, clear):
    name, sources, kept, beams, look, towers = entry
    counts, ways = [], []
    for level, simple in enumerate((False, True)):
        copies = [Solid(s.outline, s.bottom, s.top, s.kind, s.name) for s in sources]
        model, _, _, found = build_model(name, copies, kept, beams, look, towers, simple)
        lights = shade(model, kept)
        pairs = list(zip(model.faces, lights))
        solid = [p for p in pairs if p[0][5] != "clear"]
        obj = make_object(f"{name}_LOD{level}", [p[0] for p in solid], [p[1] for p in solid], materials)
        counts.append(len(obj.data.polygons))
        if not simple:
            ways = found
            glass = [p for p in pairs if p[0][5] == "clear"]
            if glass:
                counts.append(len(make_object(f"{name}_GLASS", [p[0] for p in glass], [p[1] for p in glass], materials, clear).data.polygons))
    print(f"BUILT {name}: {look.mode or look.style}, triangles {counts}, openings {len(ways)}", flush=True)
    return counts


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    return make_materials()


def main():
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    with open(os.path.join(HERE, "route_shapes.json"), encoding="utf-8-sig") as f:
        route = json.load(f)
    by_name = {b["name"]: b for b in route["buildings"]}
    total = [0, 0]
    if "city" in names:
        names.remove("city")
        with open(os.path.join(HERE, "city_shapes.json")) as f:
            city = json.load(f)
        materials, clear = fresh()
        entries = list(city_buildings(city))
        behind = [s for e in entries for s in e[1] if s.kind == "mass"]
        for entry in entries:
            NEIGHBOURS[:] = behind if entry[0] == "Vents" else []
            counts = add_building(entry, materials, clear)
            total = [total[0] + counts[0], total[1] + counts[1]]
        save(os.path.join(LEVEL, "City", "SM_City_Details.fbx"), os.path.join(HERE, "City.blend"))
    if "street" in names:
        names.remove("street")
        import build_street
        materials, clear = fresh()
        build_street.build(materials)
        save(os.path.join(LEVEL, "City", "SM_City_Street.fbx"), os.path.join(HERE, "Street.blend"))
    for name in by_name if "route" in names else names:
        materials, clear = fresh()
        counts = add_building(route_building(by_name[name], set(route["detailedMaterials"])), materials, clear)
        total = [total[0] + counts[0], total[1] + counts[1]]
        save(os.path.join(LEVEL, "Kit", "Details", f"SM_{name}_Details.fbx"), os.path.join(HERE, name + ".blend"))
    print("BUILD done, triangles close up and far away:", total)


if __name__ == "__main__":
    main()
