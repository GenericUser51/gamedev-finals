# Robot Spec Sheet

The player is a heavy bipedal robot. Its movement is beyond human, grounded in physics, and tuned for tight parkour spaces.

## Guiding rule

Start from **parkour level metrics** (jump height, time-to-apex, and platform spacing), then derive gravity and speeds so movement feels snappy, readable, and controllable:

$$g = -\frac{2h}{t_{\text{apex}}^2}, \qquad v_{\text{jump}} = \frac{2h}{t_{\text{apex}}}$$

## Current mechanics

| Ability | Value | Notes |
|---|---|---|
| Walk (hold Ctrl) | 3.0 m/s | Precise pace for ledges and tight positioning |
| Run (default) | 6.0 m/s | Normal pace: quick and controllable |
| Sprint | 9.0 m/s forward & diagonal; 75% (~6.75 m/s) straight sideways; none backward | Fast enough for big gaps without overshooting parkour platforms |
| Acceleration to run | 24 m/s² (~0.25 s to run speed) | Snappy starts and responsive direction changes |
| Sprint build-up | 3.5 m/s² above run speed (~0.86 s from run to full sprint) | Builds momentum over short ~6.4 m parkour runways |
| Ease-off | 10 m/s² when slowing to a lower speed while still moving | Smoothly winds down when releasing Sprint |
| Turn momentum loss | 0.35 (a 90° turn keeps ~70% of speed above run) | Rewards smooth lines without killing parkour flow |
| Standing / run jump | 1.4 m height, 0.30 s apex time | Derives gravity (-31.1 m/s²) and takeoff velocity (~9.33 m/s) |
| Sprint jump | 1.6 m height | Scales smoothly from run to sprint speed |
| Deceleration | 30 m/s² (sprint stop in ~0.30 s over ~1.35 m) | Crisp stopping on small platforms |
| Turning | 720°/s walking, 360°/s sprinting; steering >120° away brakes first | Tight arcs at speed with no sideways sliding |
| Jump forward boost | +15% on takeoff, capped at speed tier + 15% (disabled on same-frame landing jumps) | Gives running jumps extra carry without letting chained jumps bypass landing penalties |
| Landing speed loss | −5% on normal landings (>4.5 m/s fall speed), plus −5% per meter dropped | Small step-downs are free; big drops cost speed |
| Hard-landing drop | Landing more than 2.6 m below takeoff | Keeps 50% speed and triggers 0.25 s recovery (50% speed, no jump) |
| Gravity | Derived from jump height & apex time (-31.1 m/s² rising, -46.7 m/s² falling at 1.5×) | Quick rise, fast fall, no floating |
| Air steering | 10 m/s² | Enough mid-air adjustment to land cleanly |

## Derived limits (for level design)

| Limit | Value | How |
|---|---|---|
| Ledge reach, standing | ~1.7 m | 1.4 m jump + 0.3 m step offset |
| Ledge reach, sprinting | ~1.9 m | 1.6 m jump + 0.3 m step offset |
| Sprint jump distance | ~6.0 m (center to center) | 10.35 m/s (boosted) × 0.58 s airtime |
| Run jump distance | ~3.8 m (center to center) | 6.9 m/s (boosted) × 0.55 s airtime |
| Longest gap, edge to edge | ~6.6 m | Sprint jump distance + 0.6 m body width |
| Run-up to full sprint | ~7.2 m | ~0.75 m to run speed, then ~6.4 m building momentum |

These values depend on each other. Changing sprint speed, jump height, or `jumpApexTime` automatically updates gravity and distances.

## Future mechanics (targets)

| Ability | Human reference | Robot target | Justification |
|---|---|---|---|
| Mantle | ~2.4 m standing reach; ~3 m with a jump | Up to 3.0 m | Strong arms pull its full weight up quickly |
| Wall run-up (vertical) | ~3.5–4 m walls (top traceurs) | ~4.5 m | 1.2× the best humans |
| Wall-run (horizontal) | 2–4 steps | ~1 s, about 9–10 m at sprint | Grip and balance a human can't hold |
| Slide | ~1–2 m on a smooth floor | ~1 s, losing little speed | Low-friction plating |
| Roll | lets humans survive ~4–5 m drops | Cancels hard landings up to ~6 m | Reward for good timing |

## Open questions

- **Camera feel:** camera effects now run through an additive `ICameraEffect` stack (`SprintFovEffect`, `HeadBobEffect`, `LandingDipEffect`, `TurnLeanEffect`). Add `WallRunTiltEffect` and `SlideCameraEffect` as those states are built.
- **Camera FOV:** 75 vertical (~107° horizontal at 16:9). It affects how fast movement feels.
