# Which roofs connect: walking, mantling or a safe running (double) jump (current movement: 10 m/s, 6.7 m jumps, one air jump).
# Usage: python graph.py grid.txt graph.json   (grid.txt comes from Tools > Race > Scan Roofs in Unity)
import sys, json, math, collections
src, out = sys.argv[1:3]
lines = open(src).read().split("\n")
x0, z0, step, nx, nz = lines[0].split(); x0, z0, step = float(x0), float(z0), float(step)
cells, owners, i = {}, [], 1
while lines[i] != "#OWNERS":
    a = lines[i].split(); cells[(int(a[0]), int(a[1]))] = (float(a[2]), int(a[3]), a[4] == "1"); i += 1
owners = [l for l in lines[i+1:] if l]
skip = {n for n, o in enumerate(owners) if o == "Player"}
pos = lambda c: (x0 + (c[0] + .5) * step, z0 + (c[1] + .5) * step)
# parts: walkable areas of one object at one level
comp, comps = {}, []
for c, (y, o, w) in cells.items():
    if not w or o in skip or c in comp: continue
    n = len(comps); comps.append([]); q = [c]; comp[c] = n
    while q:
        a = q.pop(); comps[n].append(a)
        for d in ((1,0),(-1,0),(0,1),(0,-1)):
            b = (a[0]+d[0], a[1]+d[1]); v = cells.get(b)
            if v and v[2] and v[1] == o and b not in comp and abs(v[0] - cells[a][0]) <= 0.6:
                comp[b] = n; q.append(b)
keep = [n for n, cs in enumerate(comps) if len(cs) >= (4 if owners[cells[cs[0]][1]].startswith(("Bridges", "Planks", "Structures")) else 12)]
keepset = set(keep)
edges = collections.defaultdict(lambda: {"kind": None, "d": 99, "pairs": []})
def add(a, b, kind, d, ca, cb):
    e = edges[(a, b)]
    rank = {"walk": 0, "mantle": 1, "jump": 2}
    if e["kind"] is None or rank[kind] < rank[e["kind"]] or (kind == e["kind"] and d < e["d"]):
        e["kind"], e["d"] = kind, d
    e["pairs"].append((ca, cb, kind))
R = int(8.8 / step) + 1
for c, n in comp.items():
    if n not in keepset: continue
    ya = cells[c][0]
    # is it an edge cell?
    edge = any(comp.get((c[0]+dx, c[1]+dz)) != n for dx, dz in ((1,0),(-1,0),(0,1),(0,-1)))
    if not edge: continue
    for dx in range(-R, R+1):
        for dz in range(-R, R+1):
            b = (c[0]+dx, c[1]+dz); m = comp.get(b)
            if m is None or m == n or m not in keepset: continue
            yb = cells[b][0]; dh = yb - ya; d = math.hypot(dx, dz) * step
            if d <= 1.0:
                if abs(dh) <= 0.6: add(n, m, "walk", d, c, b); continue
                if 0.6 < dh <= 3.6: add(n, m, "mantle", d, c, b); continue
                if dh < -0.6 and dh >= -9: add(n, m, "jump", d, c, b); continue
                continue
            if dh > 3.6 or dh < -9: continue
            # with the double jump: a running double jump covers about 10 m on the flat; these leave a margin
            limit = 3.5 if dh > 2.0 else 5.0 if dh > 1.0 else 6.5 if dh > 0.4 else 7.8 + (min(1.0, -dh * 0.25) if dh < 0 else 0)
            if d > limit: continue
            # nothing in the way, and a run-up of 3 m behind
            ok = True; steps = int(d / step * 2)
            for t in range(1, steps):
                p = (round(c[0] + dx * t / steps), round(c[1] + dz * t / steps)); v = cells.get(p)
                if p == c or p == b or v is None: continue
                if comp.get(p) in (n, m): continue
                if v[0] > min(ya, yb) - 0.4: ok = False; break
            if not ok: continue
            ux, uz = -dx / math.hypot(dx, dz), -dz / math.hypot(dx, dz); run = 0
            for t in range(1, 7):
                p = (round(c[0] + ux * t), round(c[1] + uz * t)); v = cells.get(p)
                if v and v[2] and abs(v[0] - ya) <= 0.6: run += 1
                else: break
            if run < 6: continue
            add(n, m, "jump", d, c, b)
nodes = {}
for n in keep:
    cs = comps[n]; ys = [cells[c][0] for c in cs]; ps = [pos(c) for c in cs]
    nodes[n] = {"owner": owners[cells[cs[0]][1]], "cells": len(cs), "y": round(sum(ys)/len(ys), 2),
                "cx": round(sum(p[0] for p in ps)/len(ps), 2), "cz": round(sum(p[1] for p in ps)/len(ps), 2),
                "min": [round(min(p[0] for p in ps), 2), round(min(p[1] for p in ps), 2)], "max": [round(max(p[0] for p in ps), 2), round(max(p[1] for p in ps), 2)]}
json.dump({"grid": [x0, z0, step], "nodes": nodes, "comp": {f"{c[0]},{c[1]}": n for c, n in comp.items() if n in keepset},
           "cells": {f"{c[0]},{c[1]}": [v[0], v[1]] for c, v in cells.items()},
           "edges": [{"a": a, "b": b, "kind": e["kind"], "d": round(e["d"], 2), "pairs": e["pairs"]} for (a, b), e in edges.items()]}, open(out, "w"))
deg = collections.Counter(a for a, b in edges)
print("parts", len(nodes), "links", len(edges), "kinds", collections.Counter(e["kind"] for e in edges.values()))
# reachable from the route start (BLD_01)
start = max((n for n in nodes if nodes[n]["owner"] == "BLD_01_StorageRoof"), key=lambda n: nodes[n]["cells"])
adj = collections.defaultdict(set)
for a, b in edges: adj[a].add(b)
seen = {start}; q = [start]
while q:
    a = q.pop()
    for b in adj[a]:
        if b not in seen: seen.add(b); q.append(b)
own = lambda s: {nodes[n]["owner"] for n in s}
print("reachable from BLD_01:", len(seen), "parts on", len(own(seen)), "objects")
print("route buildings reached:", sorted(o for o in own(seen) if o.startswith("BLD")))
print("not reached big roofs:", sorted({nodes[n]["owner"] for n in nodes if n not in seen and nodes[n]["cells"] > 300})[:60])
