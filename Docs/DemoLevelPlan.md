# Demo Level Plan

## Concept

Point-to-point (P2P) parkour escape set in an abandoned, unfinished skyscraper district.

| Role | Strengths | Role in Demo |
|---|---|---|
| Prey (Player) | High agility (slide, mantle, wall-run, roll) and High Alert (directional warning when aimed at off-screen). | Break line of sight, use verticality and shortcuts, and reach the extraction rooftop. |
| Hunter | Faster in a straight line and armed with a gun. | Pressures the Prey out of open straightaways and punishes exposed routes. |

## Setting and Visual Style

- **Environment:** Multiple abandoned concrete buildings and land-development structures (exposed floor slabs, square pillars, stairwells, scaffolding, steel I-beams, open elevator shafts).
- **Art direction:** Low-poly concrete geometry built from clean modular shapes.
- **Navigation cues:** One bright construction accent color (safety orange or yellow tarps, caution beams, painted ledges) to highlight climbable edges, slide gaps, and the main escape direction at full sprint speed.

## Level Design Rules

| Rule | Target | Why |
|---|---|---|
| Cover spacing | Every 10-15 m max | Gives the Prey a pillar, slide gap, ledge, or drop-down within 1-2 seconds when High Alert triggers. |
| Braided lanes | 2-3 reconnecting paths per section | Mixes fast/risky open floors, low slide shortcuts (1.3 m), and high vertical routes (2.0-3.0 m). |
| Tension rhythm | Tight interiors -> exposed crossings | Interiors let you shake the Hunter; rooftop/scaffolding gaps (5-6 m) create exposed High Alert moments. |
| Clear landmark | Extraction tower visible from start | Keeps P2P navigation readable without a minimap or floating arrows. |

## Demo Route Flow (P2P)

1. **Ground Entry (Building A):** Street-level concrete shell with pillars and low slide beams to introduce High Alert and breaking line of sight.
2. **Vertical Ascent (Building A):** Unfinished interior floors using quick mantles (1.8 m), tall ledges (2.6 m), and optional hang/peek spots.
3. **Exposed Crossing (Between Buildings):** Rooftop sprint gap (5.5 m), scaffolding catwalk, or wall-run bridge into the next unfinished tower.
4. **Final Chase and Extraction (Building B/C):** Multi-level concrete deck with a big drop-down shortcut (4.0 m+ for landing roll) leading to the extraction rooftop.

## Reusable Low-Poly Kit (Matched to RobotSpec)

- **Floor slabs and pillars:** 1 m grid ProBuilder blocks for quick concrete shells.
- **Slide gates:** 1.3 m clearance under beams/scaffolding (blocks 1.8 m standing, clears 1.0 m slide).
- **Quick mantle ledges:** 1.5-2.2 m height steps.
- **Tall mantle / hang ledges:** 2.3-3.0 m vertical climbs and floor edges.
- **Building gaps:** 4.5 m (slide/run jump) and 5.5-6.0 m (sprint jump or wall-run).
- **Drop shafts:** 4.0 m+ drops between floors (triggers hard landing / landing roll).
