# Robot Spec Sheet

## Character

You play as a 1.8 m tall heavy bipedal parkour robot (eye height ~1.65 m, body width ~0.6 m). Movement should feel weighty, grounded, and responsive, with enough momentum to chain jumps and turns without feeling floaty.

## Current Movement

| Mechanic | Value | Behavior |
|---|---|---|
| Walk (hold Ctrl) | 3 m/s | Steady pace for precise ledge positioning. Camera stays level. |
| Crouch (hold C) | 2.8 m/s, 1.0 m height | Lowers capsule and camera to pass under low obstacles. Stays crouched until headroom is clear. |
| Slide (hold C while sprinting) | +2 m/s burst (up to 11 m/s), 5.5 m/s^2 friction | Triggers above 6.5 m/s. Locks slide direction so you can look around freely; jumping mid-slide carries slide speed. |
| Run (default) | 6 m/s | Standard pace. Reaches full speed in ~0.25 s. |
| Sprint (hold Shift) | 9 m/s forward/diagonal, 6.75 m/s sideways | Disabled backward. Takes ~0.67 s to reach top speed. |
| Turning | 720 deg/s walking, 360 deg/s sprinting | Gentle curves up to 90 deg/s keep full sprint speed; sharper turns bleed a little momentum. Steering >120 deg backward brakes first. |
| Standing / run jump | 1.4 m height, 0.30 s apex time | Releasing Jump early cuts upward speed by 50%. Includes 0.1 s coyote time and 0.1 s jump buffer. |
| Sprint jump | 1.6 m height | Scales smoothly from run to sprint speed. |
| Jump forward boost | +15% speed on takeoff | Capped at tier speed + 15%. Disabled on same-frame landing jumps. |
| Air control | 10 m/s^2 | Light mid-air steering for landing adjustments. |
| Normal landing | -5% speed per meter dropped | Flat landings keep full speed. Only applies above 4.5 m/s fall speed; small step-downs are free. |
| Hard landing | Drops >4.0 m below takeoff | Keeps 50% speed and triggers 0.25 s recovery (50% speed, no jumping). |
| Two-Tier Mantle | Quick mantle: 1.5-2.2 m walls (0.22 s). Tall mantle: 2.3 m+ walls (0.30 s) | Hold Space + W mid-air to climb straight over any ledge (1.0 m reach). Hold Space without W on tall walls (2.3 m+) to hang below the lip, then press W/Space to climb or C/S to drop. |

## Level Design Limits

Use these numbers when placing platforms and gaps in Unity:

| Metric | Value | Notes |
|---|---|---|
| Standing / run ledge reach | ~1.7 m | 1.4 m jump + 0.3 m step offset |
| Sprint ledge reach | ~1.9 m | 1.6 m jump + 0.3 m step offset |
| Run gap (edge to edge) | ~4.4 m | ~3.8 m jump distance + 0.6 m body width |
| Sprint gap (edge to edge) | ~6.6 m | ~6.0 m jump distance + 0.6 m body width |
| Runway to full sprint | ~5.8 m | ~0.8 m to run speed, ~5.0 m building sprint |
| Hard landing threshold | 4.0 m | Measured from takeoff height to landing height |

## How Jump Gravity Works

Instead of guessing a gravity value, `PlayerMovement` derives gravity (-31.1 m/s^2) and takeoff speed directly from `standingJumpHeight` (1.4 m) and `jumpApexTime` (0.30 s). While falling, gravity is multiplied by 1.5 (-46.7 m/s^2) so drops feel crisp and heavy.

## Planned Mechanics

| Mechanic | Goal |
|---|---|
| Wall-Run | Run briefly along vertical walls (~1 s horizontal, up to ~4.5 m vertical climb). |
| Landing Roll | Timed input on landing to cancel hard-landing recovery on drops up to ~6 m. |
