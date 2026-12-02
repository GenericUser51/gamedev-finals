"""Builds the street under the city: roads, sidewalks, lane lines, crossings and streetlights. build_buildings.py runs
it ("-- street"). It's only for looks: players respawn before they get this far down."""
import json
import os

from mathutils import Vector

import build_buildings as B

ROAD, WALK, KERB, LINE = (0.25, 0.26, 0.29), (0.56, 0.56, 0.55), (0.68, 0.67, 0.64), (0.86, 0.86, 0.82)
POLE, LAMP = (0.20, 0.22, 0.26), (0.98, 0.92, 0.76)
Y = B.STREET
WALK_WIDTH, WALK_HEIGHT = 2.0, 0.16


def build(materials):
    with open(os.path.join(B.HERE, "street_shapes.json")) as f:
        feet = [B.anticlockwise([tuple(p) for p in h]) for h in json.load(f)["footprints"]]
    model = B.Model(False, "Street")
    boxes = [(min(p[0] for p in h), max(p[0] for p in h), min(p[1] for p in h), max(p[1] for p in h)) for h in feet]
    x0, x1 = min(b[0] for b in boxes) - 14, max(b[1] for b in boxes) + 14
    z0, z1 = min(b[2] for b in boxes) - 14, max(b[3] for b in boxes) + 14

    def flat(a, b, c, d, y, tint):
        model.face([Vector((a, y, c)), Vector((b, y, c)), Vector((b, y, d)), Vector((a, y, d))], B.UP, "plaster", tint,
                   None, "fixture", 0.95)

    def slab(outline, top):
        """A sidewalk: its top, a lighter kerb round it, and its sides."""
        # Where two sidewalks overlap, they're the same colour and height, so it doesn't show.
        model.face([Vector((x, top, z)) for x, z in outline], B.UP, "plaster", WALK, None, "fixture", 0.95)
        for a, b in zip(outline, outline[1:] + outline[:1]):
            along = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
            out = Vector((along.z, 0, -along.x))
            model.face([Vector((a[0], Y, a[1])), Vector((b[0], Y, b[1])), Vector((b[0], top, b[1])), Vector((a[0], top, a[1]))],
                       out, "plaster", KERB, None, "fixture", 0.95)

    flat(x0, x1, z0, z1, Y + 0.03, ROAD)
    for h in feet:
        slab(B.inset(h, -WALK_WIDTH), Y + WALK_HEIGHT)
    for a, b, c, d in ((x0 - 4, x0, z0 - 4, z1 + 4), (x1, x1 + 4, z0 - 4, z1 + 4), (x0, x1, z0 - 4, z0), (x0, x1, z1, z1 + 4)):
        slab([(a, c), (b, c), (b, d), (a, d)], Y + WALK_HEIGHT)

    # Roads: long, straight gaps between the buildings, wide enough for two lanes.
    def find(axis):
        """(from, to across the road, from, to along it)."""
        across, along = (2, 0) if axis == "x" else (0, 2)
        full = (z0, z1, x0, x1) if axis == "x" else (x0, x1, z0, z1)
        lows = sorted({round(b[across + 1], 2) for b in boxes} | {full[0]})
        highs = sorted({round(b[across], 2) for b in boxes} | {full[1]})
        found = []
        for lo in lows:
            for hi in highs:
                if not 8.4 <= hi - lo <= 15.5:
                    continue
                blocks = sorted((b[along], b[along + 1]) for b in boxes if b[across] < hi - 0.05 and b[across + 1] > lo + 0.05)
                at = full[2]
                for s, e in blocks + [(full[3], full[3])]:
                    if s - at >= 24:
                        found.append((lo, hi, at, s))
                    at = max(at, e)
        kept = []
        for r in sorted(found, key=lambda r: -(r[3] - r[2]) * min(r[1] - r[0], 11)):
            if not any(r[0] < k[1] - 0.5 and r[1] > k[0] + 0.5 and r[2] < k[3] - 1 and r[3] > k[2] + 1 for k in kept):
                kept.append(r)
        return kept

    east, north = find("x"), find("z")

    def mark(axis, a, b, c, d):
        """A painted rectangle: from a to b along the road, and from c to d across it."""
        flat(*((a, b, c, d) if axis == "x" else (c, d, a, b)), Y + 0.06, LINE)

    lights = []
    for axis, roads, others in (("x", east, north), ("z", north, east)):
        for lo, hi, start, end in roads:
            middle = (lo + hi) / 2
            crossings = sorted((o[0] + WALK_WIDTH, o[1] - WALK_WIDTH) for o in others
                               if o[2] < middle < o[3] and o[0] > start - 1 and o[1] < end + 1)
            at = start + 2.5
            while at < end - 4:
                if not any(c[0] - 4.5 < at + 2 and c[1] + 4.5 > at for c in crossings):
                    mark(axis, at, at + 2, middle - 0.08, middle + 0.08)
                at += 4.5
            for c0, c1 in crossings:
                for edge, away in ((c0, -1), (c1, 1)):
                    near, far = sorted((edge + away * 0.6, edge + away * 3.2))
                    if near < start or far > end:
                        continue
                    s = lo + WALK_WIDTH + 0.4
                    while s + 0.5 < hi - WALK_WIDTH - 0.2:
                        mark(axis, near, far, s, s + 0.5)
                        s += 1.05
            at, side = start + 6, 0
            while at < end - 4:
                if not any(c[0] - 4 < at < c[1] + 4 for c in crossings):
                    s, facing = (lo + WALK_WIDTH - 0.5, 1) if side else (hi - WALK_WIDTH + 0.5, -1)
                    p = (at, s) if axis == "x" else (s, at)
                    if not any(b[0] - 0.4 < p[0] < b[1] + 0.4 and b[2] - 0.4 < p[1] < b[3] + 0.4 for b in boxes):
                        lights.append((p, Vector((0, 0, facing)) if axis == "x" else Vector((facing, 0, 0))))
                    side = 1 - side
                at += 13

    for (x, z), way in lights:
        foot = Vector((x, Y + WALK_HEIGHT, z))
        top = foot + B.UP * 6.2
        model.bar(foot, foot + B.UP * 0.7, 0.16, "steel", POLE, "fixture")
        model.bar(foot, top, 0.08, "steel", POLE, "fixture")
        model.bar(top, top + way * 1.5 + B.UP * 0.25, 0.06, "steel", POLE, "fixture")
        end = top + way * 1.8 + B.UP * 0.2
        side = Vector((-way.z, 0, way.x)) * 0.2
        low = [end - way * 0.5 - side, end + way * 0.4 - side, end + way * 0.4 + side, end - way * 0.5 + side]
        model.hexa(low + [p + B.UP * 0.16 for p in low], "steel", POLE, "fixture")
        model.face([p - B.UP * 0.01 for p in low], B.DOWN, "plaster", LAMP, None, "fixture", 1.0)

    shades = [[f[6] if f[6] is not None else 0.9] * len(f[0]) for f in model.faces]
    obj = B.make_object("Street", model.faces, shades, materials)
    print(f"STREET roads {len(east)} + {len(north)}, lights {len(lights)}, triangles {len(obj.data.polygons)}")
