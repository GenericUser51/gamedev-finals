# Turns the roof map (graph.json from graph.py) and the routes (routes.json from routes.py) into race tracks:
# start grids, a checkpoint every few buildings, and barriers down the alleys between the route and every roof you could reach off it.
# Usage: python tracks.py graph.json routes.json tracks.json, then Tools > Race > Import Tracks in Unity.
import json, sys, math, collections
G = json.load(open(sys.argv[1])); paths = json.load(open(sys.argv[2]))
N = {int(k): v for k, v in G["nodes"].items()}
x0, z0, step = G["grid"]
comp = {tuple(map(int, k.split(","))): v for k, v in G["comp"].items()}
cells = {tuple(map(int, k.split(","))): v for k, v in G["cells"].items()}
members = collections.defaultdict(list)
for c, n in comp.items(): members[n].append(c)
adj = collections.defaultdict(dict)
for e in G["edges"]: adj[e["a"]][e["b"]] = e
P = lambda c: (x0 + (c[0] + .5) * step, z0 + (c[1] + .5) * step)
Y = lambda c: cells[c][0]
bld = lambda n: N[n]["owner"]
isroof = lambda n: not bld(n).startswith(("Bridges", "Planks", "Structures"))
# Which of routes.py's routes become tracks (by their place in routes.json), and what they're called.
# Tracks laid out by hand: (name, description, buildings in order). The first building is the start; the rest are the
# checkpoints, and the last of those is the finish.
# Building numbers as on Design/Rooftops_TopDown_Numbers.png. These come first in the track list.
CUSTOM = [("Steel Frame Sprint", "Over the three-step block and the bridges, through the steel frame and north to the rooftop yard.", [14, 56, 81, 89, 127]),
          ("Ledge Line", "From the north-west scaffold site to the ledge tower, then east across the middle of the city.", [36, 119, 44, 60, 73]),
          ("Clock Tower Crossing", "From the clock tower, west across the centre of the city down to the terraces.", [130, 87, 44, 117]),
          ("Cross Town", "From the south-east corner, north-west across the whole city to the old route.", [69, 60, 47, 117, 115]),
          ("Final Track", "The whole city: from the old route's start, north to the ledge tower, east along the top and back down the south side.",
           [105, 11, 119, 59, 124, 130, 85, 60, 75, 63, 48])]
# Routes from routes.py that also become tracks: (place in routes.json, name, description). None at the moment.
TRACKS = []
CHECKPOINTS = 5             # per track, spread evenly over the buildings on the route; the last is the finish
BARRIERS = False            # barriers down the alleys off the route (turned off for now)
# Every building has one number: city buildings keep theirs (1-104); the original route buildings (BLD_01 to BLD_24)
# follow on from 105 in route order. Same numbers as Design/Rooftops_TopDown_Numbers.png.
ROUTE = ["01", "02", "03A", "03B", "03C", "04", "05", "06", "07", "08", "09A", "09B", "10",
         "12", "13", "14", "15", "16", "17", "18", "19", "20", "21", "22", "23", "24"]
def number(owner):
    name = owner.split("/")[-1]
    if name.startswith("BLD_"): return 105 + ROUTE.index(name.split("_")[1])
    if name.startswith("City_"): return int(name.split("_")[1])
    return None
def building_label(owner):
    n = number(owner)
    return f"Building {n}" if n is not None else owner.split("/")[-1].replace("_", " ")

def inner(n, near, back=2.5, toward=None):
    """A cell of part n near 'near' (moved 'back' metres towards 'toward' or the centre) with room round it."""
    cs = set(members[n])
    tx, tz = toward if toward else (N[n]["cx"], N[n]["cz"])
    nx, nz = P(near); d = math.hypot(tx - nx, tz - nz) or 1
    gx, gz = nx + (tx - nx) / d * min(back, d), nz + (tz - nz) / d * min(back, d)
    best = None
    for c in cs:
        room = all((c[0] + i, c[1] + k) in cs and abs(Y((c[0] + i, c[1] + k)) - Y(c)) < 0.3 for i in range(-2, 3) for k in range(-2, 3))
        if not room: continue
        px, pz = P(c); s = math.hypot(px - gx, pz - gz)
        if best is None or s < best[0]: best = (s, c)
    if best is None:
        best = (0, min(cs, key=lambda c: math.hypot(P(c)[0] - gx, P(c)[1] - gz)))
    return best[1]
def hop(a, b):
    """The shortest takeoff/landing cells of the link a -> b."""
    pr = min(adj[a][b]["pairs"], key=lambda p: math.hypot(p[0][0] - p[1][0], p[0][1] - p[1][1]))
    return tuple(pr[0]), tuple(pr[1])
tracks = []
for route, name, desc in TRACKS:
    path = paths[route]
    onpath = set(path); pathblds = {bld(n) for n in path}
    # Roofs right next to the route (2 m or less away) are part of its corridor: no barrier between them and the route
    # (it would have to stand on a roof), but their other sides are closed off like the route's own.
    for n in list(path):
        for m, e in adj[n].items():
            if (e["kind"] == "walk" or e["d"] <= 2.0) and isroof(m) and m not in onpath:
                onpath.add(m); pathblds.add(bld(m))
    # checkpoints: spread evenly over the new buildings the route reaches
    entries, prev_b = [], bld(path[0])
    for i in range(1, len(path)):
        if isroof(path[i]) and bld(path[i]) != prev_b:
            prev_b = bld(path[i]); entries.append(i)
    chosen = {entries[max(0, round(len(entries) * k / CHECKPOINTS) - 1)] for k in range(1, CHECKPOINTS + 1)}
    cps = []
    for i in range(1, len(path)):
        n = path[i]
        if i not in chosen: continue
        a = path[i - 1]; t, l = hop(a, n)
        nxt = next((path[j] for j in range(i + 1, len(path)) if bld(path[j]) != bld(n)), None)
        c = inner(n, l, 2.5)
        cps.append([n, c])
    # the finish is in the middle of the last roof
    last = path[-1]
    if cps and bld(cps[-1][0]) == bld(last):
        cps[-1][0] = last
        cps[-1][1] = inner(last, cps[-1][1], 999)
    else:
        cps.append([last, inner(last, members[last][0], 999)])
    out_cps = []
    for k, (n, c) in enumerate(cps):
        px, pz = P(c)
        nx_, nz_ = (P(cps[k + 1][1]) if k + 1 < len(cps) else (px + (px - P(cps[k - 1][1])[0]), pz + (pz - P(cps[k - 1][1])[1])))
        yaw = math.degrees(math.atan2(nx_ - px, nz_ - pz))
        out_cps.append([round(px, 2), round(Y(c), 2), round(pz, 2), round(yaw, 1), 3.0, building_label(bld(n))])
    # start grid: behind the first takeoff
    s = path[0]; t, l = hop(path[0], path[1])
    tx, tz = P(t); lx, lz = P(l); d = math.hypot(lx - tx, lz - tz) or 1; ux, uz = (lx - tx) / d, (lz - tz) / d
    px_, pz_ = -uz, ux
    S = set(members[s])
    def ok(x, z, y):
        c = (int(math.floor((x - x0) / step)), int(math.floor((z - z0) / step)))
        return all((c[0] + i, c[1] + k) in S and abs(Y((c[0] + i, c[1] + k)) - y) < 0.3 for i in range(-1, 2) for k in range(-1, 2))
    slots = []
    for back in [x * 0.5 for x in range(10, 60)]:
        bx, bz = tx - ux * back, tz - uz * back
        row = [(bx + px_ * o, bz + pz_ * o) for o in (-2.4, -0.8, 0.8, 2.4)]
        if all(ok(x, z, Y(t)) for x, z in row):
            row2 = [(x - ux * 1.8, z - uz * 1.8) for x, z in row]
            if all(ok(x, z, Y(t)) for x, z in row2):
                slots = row + row2; break
    if not slots:  # narrow roof: single file
        for back in [x * 0.5 for x in range(8, 80)]:
            col = [(tx - ux * (back + 1.6 * k), tz - uz * (back + 1.6 * k)) for k in range(8)]
            if all(ok(x, z, Y(t)) for x, z in col): slots = col; break
    if len(slots) < 8:  # odd shape: the 8 roomiest spots nearest a point behind the first jump
        gx, gz = tx - ux * 4, tz - uz * 4; slots = []
        for c in sorted(S, key=lambda c: math.hypot(P(c)[0] - gx, P(c)[1] - gz)):
            x, z = P(c)
            if ok(x, z, Y(t)) and all(math.hypot(x - a, z - b) >= 1.5 for a, b in slots): slots.append((x, z))
            if len(slots) == 8: break
        print("   fallback start grid for", name, len(slots))
    yaw0 = round(math.degrees(math.atan2(ux, uz)), 1)
    out_slots = [[round(x, 2), round(Y(t), 2), round(z, 2), yaw0] for x, z in slots]
    if not BARRIERS:
        tracks.append({"name": name, "description": desc, "slots": out_slots, "checkpoints": out_cps, "barriers": [],
                       "length": round(sum(math.hypot(N[a]["cx"] - N[b]["cx"], N[a]["cz"] - N[b]["cz"]) for a, b in zip(path, path[1:])), 1)})
        print(f"{name}: {len(out_slots)} start spots, {len(out_cps)} checkpoints, no barriers, ~{tracks[-1]['length']} m")
        print("    " + " > ".join(c[5] for c in out_cps))
        continue
    # barriers: thin sheets down the middle of the alley or street between the route and every roof off it that
    # you could reach (up to 10 m, with a double jump or a wall-run). The roofs themselves aren't touched.
    RR = int(10 / step)
    groups = collections.defaultdict(list)      # (route part, other part, axis) -> [(mid x, mid z, low y, high y)]
    blocked = []
    for c, n in comp.items():
        if n not in onpath: continue
        if all(comp.get((c[0] + dx, c[1] + dz)) == n for dx, dz in ((1,0),(-1,0),(0,1),(0,-1))): continue
        yc = Y(c)
        for dx in range(-RR, RR + 1):
            for dz in range(-RR, RR + 1):
                b = (c[0] + dx, c[1] + dz); m = comp.get(b)
                if m is None or m in onpath or bld(m) in pathblds: continue
                dist = math.hypot(dx, dz) * step
                if dist > 10: continue
                yb = Y(b)
                if yb - yc > 5.5: continue
                steps = max(2, int(dist / step * 2)); clear = True; lastA, firstB = 0, steps
                for q in range(1, steps + 1):
                    p = (round(c[0] + dx * q / steps), round(c[1] + dz * q / steps)); v = cells.get(p)
                    if comp.get(p) == n: lastA = q
                    if comp.get(p) == m and firstB == steps: firstB = q
                    if v is None or p in (b, c) or comp.get(p) in (n, m): continue
                    if v[0] > max(yb, yc) + 0.5: clear = False; break
                if not clear: continue
                frac = (lastA + firstB) / 2 / steps
                cx_, cz_ = P(c)
                mx, mz = cx_ + dx * step * frac, cz_ + dz * step * frac
                axis = "x" if abs(dx) >= abs(dz) else "z"       # "x": the sheet stands across x and runs along z
                blocked.append((c, b, n, m, axis, mx, mz, min(yc, yb), max(yc, yb), dx * step, dz * step, firstB / steps - frac))
    def hits(a3, b3, box):
        cx, cy, cz, sx, sy, sz = box; lo = [cx - sx/2, cy - sy/2, cz - sz/2]; hi = [cx + sx/2, cy + sy/2, cz + sz/2]
        t0, t1 = 0.0, 1.0
        for i in range(3):
            d = b3[i] - a3[i]
            if abs(d) < 1e-9:
                if not lo[i] <= a3[i] <= hi[i]: return False
                continue
            u0, u1 = (lo[i] - a3[i]) / d, (hi[i] - a3[i]) / d
            if u0 > u1: u0, u1 = u1, u0
            t0, t1 = max(t0, u0), min(t1, u1)
            if t0 > t1: return False
        return True
    def open_jumps(entries, boxes):
        return [e for e in entries if not any(hits((P(e[0])[0], Y(e[0]) + 1.0, P(e[0])[1]), (P(e[1])[0], Y(e[1]) + 1.0, P(e[1])[1]), bx) for bx in boxes)]
    routecells = [c for c, n in comp.items() if bld(n) in pathblds]
    # the route's own crossings: for each link, the shortest ways over (within a metre of the shortest)
    def crossings(a, b):
        prs = [(tuple(p[0]), tuple(p[1])) for p in adj[a][b]["pairs"]]
        dist = lambda pr: math.hypot(P(pr[0])[0] - P(pr[1])[0], P(pr[0])[1] - P(pr[1])[1])
        best = min(dist(pr) for pr in prs)
        return [pr for pr in prs if dist(pr) <= best + 1.0]
    hops = []
    for a, b in zip(path, path[1:]):
        for ta, lb in crossings(a, b): hops.append((P(ta), Y(ta), P(lb), Y(lb)))
    boxes, openings = [], 0
    todo = blocked
    for attempt in range(3):
      groups = collections.defaultdict(list)
      # first down the middle of the alley; later passes closer to the other roof, away from where the route jumps
      shift = (0.0, 0.7, 0.9)[attempt]
      extra = (0.0, 0.9, 1.4)[attempt]       # metres onto the other part, for bridges and roofs with no alley between
      for e in todo:
          L = math.hypot(e[9], e[10]) or 1.0
          off = e[11] * shift + extra / L
          groups[(e[2], e[3], e[4])].append((e[5] + e[9] * off, e[6] + e[10] * off, e[7], e[8]))
      walls = []
      for (n, m, axis), mids in groups.items():
          across = sorted(p[0] if axis == "x" else p[1] for p in mids)
          coord = across[len(across) // 2]
          along = [p[1] if axis == "x" else p[0] for p in mids]
          walls.append({"axis": axis, "coord": coord, "s0": min(along) - 1.0, "s1": max(along) + 1.0,
                        "y0": min(p[2] for p in mids) - 3.0, "y1": max(p[3] for p in mids) + 8.0})
      # sheets in the same alley become one
      walls.sort(key=lambda w: (w["axis"], w["coord"], w["s0"]))
      merged = []
      for w in walls:
          for v in merged:
              if v["axis"] == w["axis"] and abs(v["coord"] - w["coord"]) < 0.75 and w["s0"] <= v["s1"] + 0.5 and v["s0"] <= w["s1"] + 0.5:
                  span0, span1 = v["s1"] - v["s0"], w["s1"] - w["s0"]
                  v["coord"] = (v["coord"] * span0 + w["coord"] * span1) / (span0 + span1)
                  v["s0"], v["s1"] = min(v["s0"], w["s0"]), max(v["s1"], w["s1"])
                  v["y0"], v["y1"] = min(v["y0"], w["y0"]), max(v["y1"], w["y1"])
                  break
          else:
              merged.append(dict(w))
      # leave openings wherever the route itself runs or jumps through
      def cut(w, holes):
          pieces = [(w["s0"], w["s1"])]
          for a_, b_ in holes:
              nxt = []
              for p0, p1 in pieces:
                  if b_ <= p0 or a_ >= p1: nxt.append((p0, p1)); continue
                  if a_ > p0: nxt.append((p0, a_))
                  if b_ < p1: nxt.append((b_, p1))
              pieces = nxt
          return [p for p in pieces if p[1] - p[0] >= 0.6]
      for w in merged:
          k = 0 if w["axis"] == "x" else 1
          holes = []
          for c in routecells:
              pc = P(c)
              if abs(pc[k] - w["coord"]) < 0.2 and w["s0"] - 0.5 <= pc[1 - k] <= w["s1"] + 0.5 and w["y0"] - 0.5 <= Y(c) <= w["y1"]:
                  holes.append((pc[1 - k] - 0.6, pc[1 - k] + 0.6))
          for (pa, ya, pb, yb) in hops:
              d = pb[k] - pa[k]
              if abs(d) < 1e-6: continue
              t = (w["coord"] - pa[k]) / d
              if not 0 <= t <= 1: continue
              s = pa[1 - k] + (pb[1 - k] - pa[1 - k]) * t
              if w["s0"] - 1.5 <= s <= w["s1"] + 1.5:
                  holes.append((s - 1.4, s + 1.4))
          # don't stand on anyone's roof: trim the sheet wherever it's in the middle of one
          s = w["s0"]
          while s < w["s1"]:
              q = [0.0, 0.0]; q[k] = w["coord"]; q[1 - k] = s
              def part(dq):
                  r = list(q); r[k] += dq
                  return comp.get((int(math.floor((r[0] - x0) / step)), int(math.floor((r[1] - z0) / step))))
              here = part(0.0)
              narrow = here is not None and min(N[here]["max"][0] - N[here]["min"][0], N[here]["max"][1] - N[here]["min"][1]) < 3.0
              if here is not None and not narrow and not bld(here).startswith(("Bridges", "Planks")) and part(-0.75) == here and part(0.75) == here \
                      and w["y0"] <= Y((int(math.floor((q[0] - x0) / step)), int(math.floor((q[1] - z0) / step)))) <= w["y1"]:
                  holes.append((s - 0.3, s + 0.3))
              s += 0.25
          if holes: openings += 1
          for s0, s1 in cut(w, holes):
              cy, sy = (w["y0"] + w["y1"]) / 2, w["y1"] - w["y0"]
              if w["axis"] == "x":
                  boxes.append([round(w["coord"], 3), round(cy, 2), round((s0 + s1) / 2, 3), 0.15, round(sy, 2), round(s1 - s0, 3)])
              else:
                  boxes.append([round((s0 + s1) / 2, 3), round(cy, 2), round(w["coord"], 3), round(s1 - s0, 3), round(sy, 2), 0.15])
      todo = open_jumps(blocked, boxes)
      if not todo: break
    # Bridges and planks that join straight onto the route: a gate across the bridge a little way along it.
    for m in sorted({e[3] for e in open_jumps(blocked, boxes) if bld(e[3]).startswith(("Bridges", "Planks"))}):
        (bx0, bz0), (bx1, bz1) = N[m]["min"], N[m]["max"]
        k = 0 if bx1 - bx0 >= bz1 - bz0 else 1           # the bridge runs along x (0) or z (1)
        lo, hi = (bx0, bx1) if k == 0 else (bz0, bz1)
        w0, w1 = ((bz0, bz1) if k == 0 else (bx0, bx1))
        ends = [e for e in blocked if e[3] == m]
        near_lo = sum(1 for e in ends if abs(P(e[1])[k] - lo) < abs(P(e[1])[k] - hi))
        ys = [Y(c) for c in members[m]]
        y0, y1 = min(ys + [Y(e[0]) for e in ends]) - 3.0, max(ys + [Y(e[0]) for e in ends]) + 8.0
        for inward in (1.5, 3.0, 4.5, 6.0):
            coord = lo + inward if near_lo * 2 >= len(ends) else hi - inward
            if not lo < coord < hi: break
            gate = {"axis": "x" if k == 0 else "z", "coord": coord, "s0": w0 - 1.0, "s1": w1 + 1.0, "y0": y0, "y1": y1}
            holes = []
            for c in routecells:
                pc = P(c)
                if abs(pc[k] - coord) < 0.2 and gate["s0"] - 0.5 <= pc[1 - k] <= gate["s1"] + 0.5 and y0 - 0.5 <= Y(c) <= y1: holes.append(1)
            for (pa, ya, pb, yb) in hops:
                d = pb[k] - pa[k]
                if abs(d) < 1e-6: continue
                tt = (coord - pa[k]) / d
                if 0 <= tt <= 1 and gate["s0"] - 1.5 <= pa[1 - k] + (pb[1 - k] - pa[1 - k]) * tt <= gate["s1"] + 1.5: holes.append(1)
            if holes: continue
            cy, sy = (y0 + y1) / 2, y1 - y0
            if k == 0: boxes.append([round(coord, 3), round(cy, 2), round((w0 + w1) / 2, 3), 0.15, round(sy, 2), round(w1 - w0 + 2.0, 3)])
            else: boxes.append([round((w0 + w1) / 2, 3), round(cy, 2), round(coord, 3), round(w1 - w0 + 2.0, 3), round(sy, 2), 0.15])
            break
    # check: every link of the route still has a way over that no barrier blocks
    bad = 0
    for a, b in zip(path, path[1:]):
        free = 0
        for ta, lb in crossings(a, b):
            A, B = P(ta), P(lb)
            if not any(hits((A[0], Y(ta) + h, A[1]), (B[0], Y(lb) + h, B[1]), bx) for h in (0.3, 1.0, 1.7) for bx in boxes): free += 1
        if free == 0: bad += 1
    route_length = sum(math.hypot(N[a]["cx"] - N[b]["cx"], N[a]["cz"] - N[b]["cz"]) for a, b in zip(path, path[1:]))
    still = open_jumps(blocked, boxes); leaks = len(still)
    real = [e for e in still if math.hypot(e[9], e[10]) <= 6.0 + max(0.0, -(Y(e[1]) - Y(e[0]))) * 0.3 and Y(e[1]) - Y(e[0]) <= 1.0]
    where = collections.Counter(bld(e[3]) for e in real).most_common(3)
    print(f"   off-route jumps still open: {leaks} of {len(blocked)} ({len(real)} short enough for a plain running jump {where}), sheets with openings for the route: {openings}")
    tracks.append({"name": name, "description": desc, "slots": out_slots, "checkpoints": out_cps, "barriers": boxes,
                   "length": round(route_length, 1)})
    print(f"{name}: {len(out_slots)} start spots, {len(out_cps)} checkpoints, {len(boxes)} barriers, ~{tracks[-1]['length']} m, route links cut by barriers: {bad}")
    print("    " + " > ".join(c[5] for c in out_cps))
# the hand-made tracks
def main_part(k):
    found = [n for n in N if number(bld(n)) == k and isroof(n)]
    if not found: raise SystemExit(f"building {k} has no roof in the map scan")
    return max(found, key=lambda n: N[n]["cells"])
custom = []
for name, desc, listed in CUSTOM:
    start, numbers = listed[0], listed[1:]
    parts = [main_part(k) for k in numbers]
    spots = [inner(n, members[n][0], 999) for n in parts]          # middle of each roof, with room to stand
    out_cps = []
    for k, (n, c) in enumerate(zip(parts, spots)):
        px, pz = P(c)
        ref = P(spots[k + 1]) if k + 1 < len(spots) else (2 * px - P(spots[k - 1])[0], 2 * pz - P(spots[k - 1])[1])
        out_cps.append([round(px, 2), round(Y(c), 2), round(pz, 2), round(math.degrees(math.atan2(ref[0] - px, ref[1] - pz)), 1), 3.0, building_label(bld(n))])
    # start grid: on the start roof, at the end nearest the first checkpoint, facing it
    s = main_part(start); S = set(members[s]); fx, fz = P(spots[0])
    edge = min(S, key=lambda c: math.hypot(P(c)[0] - fx, P(c)[1] - fz))
    ex, ez = P(edge); cx, cz = N[s]["cx"], N[s]["cz"]; d = math.hypot(cx - ex, cz - ez) or 1
    gx, gz = ex + (cx - ex) / d * min(4.0, d), ez + (cz - ez) / d * min(4.0, d)
    def roomy(c): return all((c[0] + i, c[1] + k) in S and abs(Y((c[0] + i, c[1] + k)) - Y(c)) < 0.3 for i in range(-1, 2) for k in range(-1, 2))
    slots = []
    for c in sorted(S, key=lambda c: math.hypot(P(c)[0] - gx, P(c)[1] - gz)):
        x, z = P(c)
        if roomy(c) and all(math.hypot(x - a, z - b) >= 1.5 for a, b, _ in slots): slots.append((x, z, Y(c)))
        if len(slots) == 8: break
    yaw0 = round(math.degrees(math.atan2(fx - gx, fz - gz)), 1)
    pts = [(gx, gz)] + [(c[0], c[2]) for c in out_cps]
    custom.append({"name": name, "description": desc, "slots": [[round(x, 2), round(y, 2), round(z, 2), yaw0] for x, z, y in slots],
                   "checkpoints": out_cps, "barriers": [], "length": round(sum(math.hypot(a[0] - b[0], a[1] - b[1]) for a, b in zip(pts, pts[1:])), 1)})
    print(f"{name}: start on {building_label(bld(s))}, {len(slots)} start spots, ~{custom[-1]['length']} m in straight lines")
    print("    " + " > ".join(c[5] for c in out_cps))
tracks = custom + tracks
V = lambda x, y, z: {"x": x, "y": y, "z": z}
unity = {"tracks": [{"name": t["name"], "description": t["description"],
                     "length": t["length"],
                     "startSpots": [{"position": V(*s[:3]), "yaw": s[3]} for s in t["slots"]],
                     "checkpoints": [{"position": V(*c[:3]), "yaw": c[3], "radius": c[4], "building": c[5]} for c in t["checkpoints"]],
                     "barriers": [{"center": V(*b[:3]), "size": V(*b[3:])} for b in t["barriers"]]} for t in tracks]}
json.dump(unity, open(sys.argv[3], "w"), indent=1)