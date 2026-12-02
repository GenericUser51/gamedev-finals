# Long one-way routes over at least 8 different buildings, overlapping each other as little as possible.
# Usage: python routes.py graph.json routes.json
import json, sys, math, collections, heapq
G = json.load(open(sys.argv[1])); N = {int(k): v for k, v in G["nodes"].items()}
adj = collections.defaultdict(dict)
for e in G["edges"]: adj[e["a"]][e["b"]] = e
bld = lambda n: N[n]["owner"]
isroof = lambda n: not bld(n).startswith(("Bridges", "Planks", "Structures"))
short = lambda o: o.replace("Buildings/City_", "C").replace("Bridges/", "Br:").replace("Planks/", "Pl:").replace("BLD_", "R")
def paths(s):
    # cheapest route by distance between part centres, with a cost per jump
    dist = {s: 0}; prev = {}; pq = [(0, s)]
    while pq:
        d, a = heapq.heappop(pq)
        if d > dist[a]: continue
        for b, e in adj[a].items():
            w = math.hypot(N[a]["cx"] - N[b]["cx"], N[a]["cz"] - N[b]["cz"]) + (4 if e["kind"] == "jump" else 2 if e["kind"] == "mantle" else 0)
            if d + w < dist.get(b, 1e9): dist[b] = d + w; prev[b] = a; heapq.heappush(pq, (d + w, b))
    return dist, prev
cands = []
for s in N:
    if not isroof(s) or N[s]["cells"] < 150: continue
    dist, prev = paths(s)
    for t, d in dist.items():
        if t == s or not isroof(t) or N[t]["cells"] < 100: continue
        p = [t]
        while p[-1] != s: p.append(prev[p[-1]])
        p.reverse()
        blds = []
        for n in p:
            if isroof(n) and (not blds or blds[-1] != bld(n)): blds.append(bld(n))
        if len(set(blds)) < 8: continue
        jumps = sum(adj[a][b]["kind"] == "jump" for a, b in zip(p, p[1:]))
        cands.append((len(set(blds)), d, jumps, p, blds))
print("candidates", len(cands))
cands.sort(key=lambda c: (-c[0], -c[1]))
picked = []
for c in cands:
    if any(len(set(c[4]) & set(q[4])) > 4 for q in picked): continue
    picked.append(c)
for c in picked[:14]:
    p = c[3]
    print(f"{c[0]} buildings, {c[1]:.0f} m, {c[2]} jumps, y {N[p[0]]['y']:.0f}->{N[p[-1]]['y']:.0f}, from ({N[p[0]]['cx']:.0f},{N[p[0]]['cz']:.0f}) to ({N[p[-1]]['cx']:.0f},{N[p[-1]]['cz']:.0f})")
    print("    " + " > ".join(f"{short(bld(n))}@{N[n]['y']:.0f}" + ("" if i == 0 else "[" + adj[p[i-1]][n]["kind"][0] + "]") for i, n in enumerate(p)))
json.dump([c[3] for c in picked[:14]], open(sys.argv[2], "w"))
