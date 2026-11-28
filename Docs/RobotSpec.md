# Robot Spec Sheet

## Character

You play as a 1.8 m tall heavy bipedal parkour robot (eye height ~1.65 m, body width ~0.6 m). Movement should feel weighty, grounded, and responsive, with enough momentum to chain jumps, slides, and climbs without feeling floaty.

## Current Movement

| Mechanic | Value | Behavior |
|---|---|---|
| Walk (hold Ctrl) | 3.2 m/s | Steady pace for precise ledge positioning. Camera stays level. |
| Crouch (hold C) | 2.8 m/s, 1.0 m height | Collider snaps low instantly for reliable clearance; camera drops smoothly. Stays crouched until headroom is clear. |
| Slide (C while sprinting) | Up to +2.6 m/s burst (max 12.4 m/s), 3.5 m/s^2 friction | Triggers above 7.0 m/s; burst scales with sprint speed (0.20 s min duration, 0.5 s cooldown). Locks direction for free mouse look, preserves wall-chain overspeed, and chains slide-jumps cleanly. |
| Run (default) | 6.5 m/s | Standard pace. Reaches full speed in ~0.27 s. |
| Sprint (hold Shift) | 9.8 m/s forward/diagonal, 7.35 m/s sideways | Disabled backward. Builds at 5.0 m/s^2 (~0.66 s from run to full sprint). |
| Turning | 720 deg/s walking, 360 deg/s sprinting | Gentle curves up to 90 deg/s keep full sprint speed; sharper turns bleed a little momentum. Steering >120 deg backward brakes first. |
| Standing / run jump | 1.7 m height, 0.34 s apex time | Releasing Jump early cuts upward speed by 50%. Includes 0.1 s coyote time and 0.1 s jump buffer. |
| Sprint jump | 2.0 m height | Scales smoothly from run to sprint speed. |
| Jump forward boost | +15% speed on takeoff | Capped at tier speed + 15% while preserving overspeed. Disabled on same-frame landing jumps and slide-jumps. |
| Air control | 14 m/s^2 | Responsive mid-air steering for landing adjustments. |
| Normal landing | Free up to 0.5 m drop; -3% per meter up to 5.5 m | Flat landings and small step-downs keep full speed. Loss rate is derived so 5.5 m landings keep 85%, matching Landing Roll cleanly. |
| Hard landing | Drops >5.5 m below takeoff | Keeps 50% speed and triggers 0.25 s recovery (50% speed, no jumping). |
| Landing Roll (C on landing) | Drops 5.5-12.0 m, 0.45 s, 85% speed kept | Press C within 0.35 s before landing or 0.12 s after touchdown to cancel recovery into a tucked roll (min speed derived at ~5.5 m/s) with a 360 deg camera roll. |
| Two-Tier Mantle | Quick mantle: 1.6-2.5 m walls (0.22 s). Tall mantle: 2.5 m+ walls (0.30 s) | Thresholds derive from jump heights. Hold Space + W mid-air to climb over ledges up to ~4.1 m (1.0 m reach). Hold Space without W on tall walls (2.5 m+) to hang, then press W/Space to climb or C/S to drop. |
| Wall-Run | 4.0-13.8 m/s, 8.0 m/s^2 leg drive toward sprint, 0.8 m/s^2 excess drag | Mid-air with W held along a vertical wall (0.62 m reach, catches falls up to ~15.9 m/s). Lets rising jumps crest naturally, damps fall velocity, and uses speed-based traction (0.08x-0.45x gravity) with free-look up to ~80 deg. Resets fall drop on contact; detaches on A/D away, C, or wall end. |
| Wall-Jump | 1.7 m height, +2.2 m/s boost (max 13.8 m/s), 6.5 m/s away kick | Press Space during a wall-run (with 0.1 s coyote) to launch in your aim direction with at least ~27 deg wall clearance, or press Space near any tall/side wall for wall-to-wall ascents. Blocks same wall normal until landing or switching walls; yields to Mantle/Ledge-Hang when facing a climbable ledge. |

## Level Design Limits

Use these numbers when placing platforms and gaps in Unity:

| Metric | Value | Notes |
|---|---|---|
| Standing / run jump clearance | 1.7 m | Clean mid-air landing height without mantling |
| Sprint jump clearance | 2.0 m | Clean mid-air landing height without mantling |
| Max mantle height | ~4.1 m | 2.0 m sprint jump + 2.1 m climb reach |
| Run gap (edge to edge) | ~5.3 m | ~4.7 m jump distance + 0.6 m body width |
| Sprint gap (edge to edge) | ~8.3 m | ~7.7 m jump distance + 0.6 m body width |
| Runway to full sprint | ~6.3 m | ~0.9 m to run speed, ~5.4 m building sprint |
| Hard landing threshold | 5.5 m | Measured from takeoff height to landing height |
| Max rollable drop | 12.0 m | Drops beyond 12.0 m always trigger hard-landing recovery |

## How Derived Physics Works

Instead of tuning dependent physics thresholds by hand, `MovementConfig` derives them directly from the core movement stats:

- Gravity (-29.4 m/s^2 rising, -39.7 m/s^2 falling at 1.35x) and takeoff speeds derive from `standingJumpHeight` (1.7 m) and `jumpApexTime` (0.34 s).
- Landing speed loss per meter derives from `freeDropHeight` (0.5 m), `hardLandingDrop` (5.5 m), and `rollSpeedKept` (85%) so normal landings and landing rolls meet smoothly without gaps.
- Quick-mantle (1.6 m), ledge-hang (2.5 m), wall-run max catch fall speed (~15.9 m/s), roll minimum speed (~5.5 m/s), air wall-kick floor (6.5 m/s), and fall FOV speed bounds (~13.1-30.9 m/s) all scale automatically when core speeds, jump heights, or drop limits change.
