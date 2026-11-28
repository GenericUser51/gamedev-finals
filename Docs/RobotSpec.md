# Robot Spec Sheet

## Character

You play as a 1.8 m tall heavy bipedal parkour robot (eye height ~1.65 m, body width ~0.6 m). Movement should feel weighty, grounded, and responsive, with enough momentum to chain jumps, slides, and climbs without feeling floaty.

## Current Movement

| Mechanic | Value | Behavior |
|---|---|---|
| Walk (hold Ctrl) | 3.2 m/s | Steady pace for precise ledge positioning. Camera stays level. |
| Crouch (hold C) | 2.8 m/s, 1.0 m height | Collider snaps low instantly for reliable clearance; camera drops smoothly. Stays crouched until headroom is clear. |
| Slide (C while sprinting) | Up to +2 m/s burst (max 11.8 m/s), 3.0 m/s^2 friction | Triggers above 7.0 m/s; burst scales with sprint speed (0.20 s min duration, 0.5 s cooldown). Locks direction for free mouse look; slide-jumping preserves slide speed and chains into another slide on landing. |
| Run (default) | 6.5 m/s | Standard pace. Reaches full speed in ~0.27 s. |
| Sprint (hold Shift) | 9.8 m/s forward/diagonal, 7.35 m/s sideways | Disabled backward. Builds at 5.0 m/s^2 (~0.66 s from run to full sprint). |
| Turning | 720 deg/s walking, 360 deg/s sprinting | Gentle curves up to 90 deg/s keep full sprint speed; sharper turns bleed a little momentum. Steering >120 deg backward brakes first. |
| Standing / run jump | 1.6 m height, 0.34 s apex time | Releasing Jump early cuts upward speed by 50%. Includes 0.1 s coyote time and 0.1 s jump buffer. |
| Sprint jump | 1.9 m height | Scales smoothly from run to sprint speed. |
| Jump forward boost | +15% speed on takeoff | Capped at tier speed + 15% (or max slide speed when slide-jumping). Disabled on same-frame landing jumps. |
| Air control | 14 m/s^2 | Responsive mid-air steering for landing adjustments. |
| Normal landing | -5% speed per meter dropped | Flat landings keep full speed. Only applies above 4.5 m/s fall speed; small step-downs are free. |
| Hard landing | Drops >4.0 m below takeoff | Keeps 50% speed and triggers 0.25 s recovery (50% speed, no jumping). |
| Two-Tier Mantle | Quick mantle: 1.5-2.2 m walls (0.22 s). Tall mantle: 2.3 m+ walls (0.30 s) | Hold Space + W mid-air to climb straight over any ledge (1.0 m reach). Hold Space without W on tall walls (2.3 m+) to hang below the lip, then press W/Space to climb or C/S to drop. |
| Wall-Run | 4.0-11.8 m/s, 8.0 m/s^2 leg drive toward sprint, 0.8 m/s^2 excess drag | Mid-air with W held along a vertical wall (0.62 m reach). Lets rising jumps crest naturally, damps downward fall velocity, and uses speed-based traction (0.08x-0.45x gravity) with free-look up to ~80 deg. Resets fall drop on contact; detaches on A/D away, C, or wall end. |
| Wall-Jump | 1.6 m height, +1.0 m/s boost (max 11.8 m/s), 6.0 m/s away kick | Press Space during a wall-run (with 0.12 s coyote) to launch in your aim direction with at least ~27 deg wall clearance, or press Space near any tall/side wall for wall-to-wall ascents. Blocks same wall normal until landing or switching walls; yields to Mantle/Ledge-Hang when facing a climbable ledge. |

## Level Design Limits

Use these numbers when placing platforms and gaps in Unity:

| Metric | Value | Notes |
|---|---|---|
| Standing / run ledge reach | ~1.9 m | 1.6 m jump + 0.3 m step offset |
| Sprint ledge reach | ~2.2 m | 1.9 m jump + 0.3 m step offset |
| Run gap (edge to edge) | ~5.3 m | ~4.7 m jump distance + 0.6 m body width |
| Sprint gap (edge to edge) | ~8.4 m | ~7.8 m jump distance + 0.6 m body width |
| Runway to full sprint | ~6.3 m | ~0.9 m to run speed, ~5.4 m building sprint |
| Hard landing threshold | 4.0 m | Measured from takeoff height to landing height |

## How Jump Gravity Works

Instead of guessing a gravity value, `PlayerMovement` derives gravity (-27.7 m/s^2) and takeoff speed directly from `standingJumpHeight` (1.6 m) and `jumpApexTime` (0.34 s). While falling, gravity is multiplied by 1.35 (-37.4 m/s^2) so jumps have an athletic arc with a crisp landing.

## Planned Mechanics

| Mechanic | Goal |
|---|---|
| Landing Roll | Timed input on landing to cancel hard-landing recovery on drops up to ~6 m. |
