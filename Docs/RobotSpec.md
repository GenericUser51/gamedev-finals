# Robot Spec Sheet

The player is a heavy bipedal robot. Its movement is beyond human, but grounded in physics.

## Guiding rule

Start from the human world record, then the robot either:

- **Matches it every time, without tiring**: motors don't get exhausted.
- **Beats it by 1.2×**: hydraulic legs, still heavy and bound by physics.

Nothing goes beyond about 1.5×. Anything with feet is limited by traction: it can only push as hard as its feet grip the ground (about 8–10 m/s² for humans, about 12 m/s² for the robot's grippier feet).

## Current mechanics

| Ability | Human reference | Factor | Robot value | Justification |
|---|---|---|---|---|
| Walk (hold Ctrl) | 4.35 m/s (20 km race walk record pace) | 1.0× | 4.35 m/s | Careful pace for precise moves. Still a record walking pace |
| Run (default) | ~5.9 m/s (marathon record pace) | 1.2× | 7 m/s | Normal pace: quick but controllable |
| Sprint | 12.4 m/s (Bolt's peak, held ~2 s) | 1.0×, sustained | 12.4 m/s forward and diagonal; 75% (~9.3 m/s) straight sideways; none backward | Motors don't tire. Legs drive hardest straight ahead |
| Acceleration to run | Sprinters gain most speed in the first strides | traction limit | 12.4 m/s² (~0.6 s to run speed) | Starting to move feels instant |
| Sprint build-up | Bolt claws out his last few m/s over several seconds | momentum | 1.8 m/s² above run speed (~3 s from run to full sprint) | Top speed is earned by holding a clean line |
| Ease-off | Runners coast down over a few strides | within traction | 9 m/s² when slowing to a lower speed while still moving | Releasing Sprint winds down instead of snapping |
| Turn momentum loss | Sharp turns at speed cost runners speed | momentum | 0.7: a 90° turn keeps about half the speed above run | Rewards smooth lines. Turning at run speed is free |
| Standing jump | 1.17 m (46 in, NFL Combine record, 2005) | 1.2× | 1.4 m | Hydraulic legs beat any athlete from rest |
| Sprint jump | ~1.3 m (standing record plus ~10–15% from a run-up) | 1.2× | 1.6 m | A run-up adds spring. Scales smoothly from walk to sprint speed |
| Deceleration | traction limit ~8–10 m/s² | game-feel exception | 30 m/s² (sprint stop in ~0.4 s over ~2.6 m) | Precise stopping matters more than strict realism. Still carries a sprint a few meters |
| Turning | grip allows only ~45°/s at full sprint | game-feel exception | 720°/s walking, 270°/s sprinting; steering more than 120° away brakes first | Direction and speed change together, so there's no sideways sliding. Wider arcs at speed |
| Jump forward boost | Long jumpers lose some forward speed at takeoff | beyond human | +20% on takeoff, capped at the speed tier + 20% | Legs drive forward: the robot flies faster than it runs. The cap stops chained jumps from building speed |
| Landing speed loss | Legs absorb landings, braking forward motion | realistic | −10% on every landing, plus −5% per meter dropped below takeoff | Landings cost a little speed. Tiny step-downs (falling under 4 m/s) are free |
| Hard-landing drop | ~2 m (comfortable without a roll) | 1.2× | Landing more than 2.4 m below where it left the ground | A heavy frame lands bigger drops, but feels it. A jump's own height doesn't count |
| Gravity | 9.81 m/s² | ~3× rising, ~4× falling | -28 rising, -42 falling (1.5× fall multiplier) | Heavy metal body: quick rise, fast fall, no floating. Jump heights are unaffected |
| Air steering | none | game-feel exception | 8 m/s² | No real-world basis. Zero air control feels bad |

## Derived limits (for level design)

| Limit | Value | How |
|---|---|---|
| Ledge reach, standing | ~1.7 m | 1.4 m jump + 0.3 m step offset |
| Ledge reach, sprinting | ~1.9 m | 1.6 m jump + 0.3 m step offset |
| Sprint jump distance | ~9.1 m (center to center) | 14.9 m/s (boosted) × 0.61 s airtime |
| Run jump distance | ~4.9 m (measured) | 8.4 m/s (boosted) × 0.58 s airtime |
| Longest gap, edge to edge | ~9.7 m | Jump distance + 0.6 m body width |
| Run-up to full sprint | ~31 m | ~2 m to run speed, then ~29 m building momentum |
| Longest gap from a 12 m takeoff (standing start) | ~7.2 m | Reaches ~9.2 m/s at the edge |

These values depend on each other. Changing sprint speed, jump height or gravity changes the distances.

## Future mechanics (targets)

| Ability | Human reference | Robot target | Justification |
|---|---|---|---|
| Mantle | ~2.4 m standing reach; ~3 m with a jump | Up to 3.0 m | Strong arms pull its full weight up quickly |
| Wall run-up (vertical) | ~3.5–4 m walls (top traceurs) | ~4.5 m | 1.2× the best humans |
| Wall-run (horizontal) | 2–4 steps | ~1 s, about 12 m at sprint | Grip and balance a human can't hold |
| Slide | ~1–2 m on a smooth floor | ~1 s, losing little speed | Low-friction plating |
| Roll | lets humans survive ~4–5 m drops | Cancels hard landings up to ~6 m | Reward for good timing |

## Open questions

- **Camera feel:** speed and weight need camera feedback (sprint FOV kick, head bob, landing dip, turn lean). Re-tune acceleration and turning after adding it.
- **Robot factor:** 1.2× for now. Revisit after play-testing.
- **Camera FOV:** 75 vertical (~107° horizontal at 16:9). It affects how fast movement feels.

## Sources

- Long jump 8.95 m: Mike Powell, 1991.
- High jump 2.45 m: Javier Sotomayor, 1993.
- Standing vertical 46 in (1.17 m): Gerald Sensabaugh, 2005 NFL Combine.
- Sprint 12.4 m/s: Usain Bolt's peak speed in his 9.58 s 100 m (2009).
