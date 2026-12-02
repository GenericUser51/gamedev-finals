"""Builds the construction props used on building 24, at real size. Run by Blender, in the background:

  blender -b --factory-startup --python ArtSource/Buildings/build_construction.py

It writes Assets/Kit/Props/Meshes/SM_PROP_Constr_Extras.fbx. They use the buildings' material, so they match. Each prop
stands on y = 0, in the middle. A scaffold bay's outside faces +z, and it stacks every 2.2 m.
"""
import math
import os
import random
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_buildings as B     # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.dirname(B.HERE)), "Assets", "Kit", "Props", "Meshes")
TUBE, CLAMP, PLANK = (0.62, 0.65, 0.68), (0.30, 0.33, 0.38), (0.60, 0.47, 0.36)
CONCRETE, BLOCK, REBAR = (0.68, 0.68, 0.67), (0.57, 0.58, 0.60), (0.40, 0.27, 0.23)
CHUTE, TIMBER = (0.25, 0.36, 0.55), (0.66, 0.54, 0.40)


class Prop:
    def __init__(self, name):
        self.model = B.Model(False, name)
        self.name = name

    def bar(self, p, q, radius, tint, tex="steel"):
        self.model.bar(Vector(p), Vector(q), radius, tex, tint, "fixture")

    def box(self, x0, x1, y0, y1, z0, z1, tint, tex="concrete"):
        self.model.hexa([Vector((x, y0, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))] +
                        [Vector((x, y1, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))], tex, tint, "fixture")


def scaffold():
    p = Prop("FacadeScaffold_Bay")
    x, z, tall = 1.22, 0.46, 2.2
    for sx in (-x, x):
        for sz in (-z, z):
            p.bar((sx, 0, sz), (sx, tall, sz), 0.028, TUBE)
            p.box(sx - 0.045, sx + 0.045, 0.0, 0.10, sz - 0.045, sz + 0.045, CLAMP, "steel")
        p.bar((sx, 0.04, -z), (sx, 0.04, z), 0.024, TUBE)
        p.bar((sx, 1.10, -z), (sx, 1.10, z), 0.020, TUBE)
    for sz in (-z, z):
        p.bar((-x, 0.04, sz), (x, 0.04, sz), 0.024, TUBE)
    for y in (0.58, 1.10):
        p.bar((-x, y, z), (x, y, z), 0.022, TUBE)
    p.bar((-x, 0.10, z + 0.03), (x, tall - 0.06, z + 0.03), 0.020, TUBE)
    for k in range(4):
        low = -0.43 + 0.217 * k
        p.box(-1.24, 1.24, 0.065, 0.11, low, low + 0.205, B.scale(PLANK, (1.0, 0.9, 1.06, 0.95)[k]), "wood")
    p.box(-1.22, 1.22, 0.11, 0.27, z - 0.05, z - 0.02, B.scale(PLANK, 0.85), "wood")
    return p


def chute():
    """Four metres of rubbish chute: tapered sections, each hanging inside the one below's mouth, on two chains."""
    p = Prop("DebrisChute_4m")
    sides = 10

    def ring(y, r):
        return [Vector((math.cos(math.tau * i / sides) * r, y, math.sin(math.tau * i / sides) * r)) for i in range(sides)]
    for k in range(5):
        low, tint = 0.8 * k, B.scale(CHUTE, 1.0 if k % 2 else 0.88)
        bottom, top, lip = ring(low, 0.25), ring(low + 0.88, 0.34), ring(low + 0.88, 0.37)
        if k == 4:
            top, lip = ring(4.0, 0.33), ring(4.0, 0.36)
        for i in range(sides):
            j = (i + 1) % sides
            out = (bottom[i] + bottom[j]) / 2 - Vector((0, low, 0))
            p.model.face([bottom[i], bottom[j], top[j], top[i]], out, "plaster", tint, None, "fixture")
            p.model.face([bottom[i], bottom[j], top[j], top[i]], -out, "plaster", B.scale(tint, 0.45), None, "fixture")
            drop = Vector((0, 0.09, 0))
            p.model.face([lip[i] - drop, lip[j] - drop, lip[j], lip[i]], out, "plaster", B.scale(tint, 0.75), None, "fixture")
            p.model.face([top[i], top[j], lip[j], lip[i]], B.UP, "plaster", B.scale(tint, 0.75), None, "fixture")
    for s in (-0.40, 0.40):
        p.bar((s, 0.1, 0), (s, 4.0, 0), 0.012, CLAMP)
    return p


def hopper():
    """The funnel at the top of the chute."""
    p = Prop("DebrisChute_Hopper")
    low = [Vector((x, 0, z)) for x, z in ((-0.26, -0.26), (0.26, -0.26), (0.26, 0.26), (-0.26, 0.26))]
    high = [Vector((x, 0.85, z)) for x, z in ((-0.52, -0.42), (0.52, -0.42), (0.52, 0.42), (-0.52, 0.42))]
    for i in range(4):
        j = (i + 1) % 4
        out = (low[i] + low[j]) / 2
        p.model.face([low[i], low[j], high[j], high[i]], out, "plaster", CHUTE, None, "fixture")
        p.model.face([low[i], low[j], high[j], high[i]], -out, "plaster", B.scale(CHUTE, 0.5), None, "fixture")
        p.bar(high[i], high[j], 0.03, CLAMP)
    return p


def unfinished():
    """A floor that's still being built: pillars, part of the slab above, a half-built block wall and bare steel."""
    p = Prop("UnfinishedFloor_6m")
    rng = random.Random(24)
    w, d, tall, thick = 3.2, 2.2, 2.9, 0.24
    columns = [(sx, sz) for sx in (-w + 0.25, 0.0, w - 0.25) for sz in (-d + 0.25, d - 0.25)]
    for cx, cz in columns:
        p.box(cx - 0.2, cx + 0.2, 0, tall, cz - 0.2, cz + 0.2, CONCRETE)
    # The slab: full width at the back, and only half of it at the front so far.
    p.box(-w, w, tall, tall + thick, -0.2, d, B.scale(CONCRETE, 1.05))
    p.box(-w, 0.4, tall, tall + thick, -d, -0.2, B.scale(CONCRETE, 1.05))
    for x in [0.75 + 0.35 * k for k in range(7)]:
        p.bar((x, tall + 0.12, -0.2), (x, tall + 0.12, -0.2 - rng.uniform(0.55, 0.9)), 0.012, REBAR)
    for z in [-d + 0.25 + 0.35 * k for k in range(5)]:
        p.bar((0.4, tall + 0.12, z), (0.4 + rng.uniform(0.5, 0.85), tall + 0.12, z), 0.012, REBAR)
    # Timber round the edge of the slab.
    p.box(-w - 0.05, w + 0.05, tall - 0.06, tall + thick + 0.05, d, d + 0.05, TIMBER, "wood")
    p.box(-w - 0.05, -w, tall - 0.06, tall + thick + 0.05, -d, d, TIMBER, "wood")
    p.box(w, w + 0.05, tall - 0.06, tall + thick + 0.05, -0.2, d, TIMBER, "wood")
    # The next floor's pillars have just been started.
    for cx, cz in columns:
        if cz < 0 < cx:
            stub = tall            # this one hasn't got a slab round it yet
        else:
            stub = tall + thick + (0.7 if cx <= 0 else 0.25)
            p.box(cx - 0.2, cx + 0.2, tall + thick, stub, cz - 0.2, cz + 0.2, CONCRETE)
        for sx in (-0.13, 0.13):
            for sz in (-0.13, 0.13):
                lean = rng.uniform(-0.04, 0.04)
                p.bar((cx + sx, stub - 0.05, cz + sz), (cx + sx + lean, stub + rng.uniform(0.75, 1.05), cz + sz + lean), 0.014, REBAR)
        for k in (0.22, 0.48):
            r = 0.15
            for a, b in (((-r, -r), (r, -r)), ((r, -r), (r, r)), ((r, r), (-r, r)), ((-r, r), (-r, -r))):
                p.bar((cx + a[0], stub + k, cz + a[1]), (cx + b[0], stub + k, cz + b[1]), 0.008, REBAR)
    # A half-built block wall along the back, stepping down.
    for row in range(10):
        y, shift = 0.2 * row, 0.2 if row % 2 else 0.0
        x, end = -w + 0.47, w - 0.6 - 0.45 * row - (0.2 if row % 3 else 0)
        x += shift
        while x + 0.4 < end:
            if abs(x + 0.2) > 0.42:         # the middle pillar is in the way
                p.box(x + 0.006, x + 0.394, y + 0.005, y + 0.195, d - 0.36, d - 0.14, B.scale(BLOCK, rng.choice((0.93, 1.0, 1.06))))
            x += 0.4
    # Props holding up the new part of the slab.
    for x, z in ((-2.0, -1.3), (-0.8, -1.3), (-2.0, 0.6), (1.5, 0.6)):
        p.bar((x, 0, z), (x, tall * 0.55, z), 0.04, CLAMP)
        p.bar((x, tall * 0.5, z), (x, tall - 0.1, z), 0.028, TUBE)
        p.box(x - 0.12, x + 0.12, 0, 0.02, z - 0.12, z + 0.12, CLAMP, "steel")
        p.box(x - 0.45, x + 0.45, tall - 0.12, tall, z - 0.05, z + 0.05, TIMBER, "wood")
    return p


def net():
    """A sheet of netting that sags a little between its ties. It's see-through, so it has its own material."""
    p = Prop("DebrisNet_Panel")
    across, up, w, tall = 6, 5, 1.25, 2.2

    def point(i, j):
        u, v = i / across, j / up
        return Vector((-w + 2 * w * u, tall * v, 0.07 * math.sin(math.pi * u) * math.sin(math.pi * v) + 0.015 * math.sin(u * 14 + v * 5)))
    for i in range(across):
        for j in range(up):
            a, b, c, d = point(i, j), point(i + 1, j), point(i + 1, j + 1), point(i, j + 1)
            p.model.face([a, b, c, d], (b - a).cross(d - a) * -1, "plaster", (1, 1, 1),
                         [(i / across, j / up), ((i + 1) / across, j / up), ((i + 1) / across, (j + 1) / up), (i / across, (j + 1) / up)], "fixture")
    return p


def main():
    os.makedirs(OUT, exist_ok=True)
    materials, _ = B.fresh()
    for make in (scaffold, net, chute, hopper, unfinished):
        p = make()
        # A little darker facing down, so the shapes are clear without working out soft shadows.
        lights = [[0.62 if f[1].y < -0.5 else 1.0] * len(f[0]) for f in p.model.faces]
        obj = B.make_object(p.name, p.model.faces, lights, materials)
        print(f"PROP {p.name}: triangles {len(obj.data.polygons)}, size {[round(v, 2) for v in obj.dimensions]}", flush=True)
    B.save(os.path.join(OUT, "SM_PROP_Constr_Extras.fbx"), os.path.join(B.HERE, "Construction.blend"))


if __name__ == "__main__":
    main()
