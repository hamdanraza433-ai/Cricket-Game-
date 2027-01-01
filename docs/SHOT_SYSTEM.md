# 24-Stroke Batting Shot System (v0.3.0)

Original mechanics, fictional only. Animations are procedural keyframed poses
on the stylised low-poly figure (stance -> footwork -> backlift -> contact ->
follow-through -> recovery), each stroke driven by its own
`StrokeDefinition` in `Assets/Scripts/Batting/StrokeSystem.cs`. Not mocap.

## Controls

Existing buttons + 8-direction swipe:

| Buttons | Category |
|---|---|
| DEFEND | Defensive (6) |
| NORMAL | Grounded / unlofted (6) |
| LOFT + FRONT FOOT | Lofted front-foot (6) |
| LOFT + BACK FOOT | Lofted back-foot (6) |

Swipe direction + ball line/length/height/movement select the specific
stroke. The readout after each ball shows the stroke name + timing grade
(Perfect / Good / Early / Late / Mistimed / Miss).

## Selection table

### Defensive (DEFEND)
| Swipe / ball | Stroke |
|---|---|
| Point / Third Man swipe | Open-Faced Defensive Block (deflects to third-man region) |
| Fine Leg / Square Leg / Midwicket + FRONT | Front-Foot Defensive (Soft Hands) — drops dead, quick single |
| Fine Leg / Square Leg / Midwicket + BACK | Back-Foot Defensive (Soft Hands) |
| Straight/Cover/Long On, late movement >= 0.20 m (swing/seam/spin) | Late Defensive |
| Straight/Cover/Long On + FRONT | Forward Defensive |
| Straight/Cover/Long On + BACK | Backward Defensive |

### Grounded (NORMAL)
| Swipe / ball | Stroke |
|---|---|
| Straight | Straight Drive |
| Cover, wide line (contact x >= 0.38 m) | Cover Drive |
| Cover, straighter line | Off Drive |
| Long On / Midwicket | On Drive |
| Point / Third Man | Square Cut |
| Square Leg / Fine Leg | Pull Shot (Grounded) |

### Lofted front-foot (LOFT + FRONT FOOT)
| Swipe / ball | Stroke |
|---|---|
| Straight | Lofted Straight Drive |
| Cover, leg-side line (contact x < -0.05 m) | Inside-Out Lofted Drive |
| Cover, wide line (>= 0.40 m) | Lofted Cover Drive |
| Cover, straighter line | Lofted Off Drive |
| Point / Third Man | Inside-Out Lofted Drive |
| Long On | Lofted On Drive |
| Midwicket / Square Leg / Fine Leg | Lofted Flick |

### Lofted back-foot (LOFT + BACK FOOT)
| Swipe / ball | Stroke |
|---|---|
| Third Man | Uppercut (needs short/high, pace >= 128 km/h) |
| Point | Lofted Back-Foot Square Cut |
| Fine Leg | Hook Shot (needs short/high, pace >= 125 km/h) |
| Square Leg, contact height >= 1.05 m | Hook Shot |
| Square Leg, lower | Lofted Pull Shot |
| Midwicket / Long On | Lofted Back-Foot Leg-Side Shot |
| Straight / Cover | Lofted Back-Foot Punch |

## Per-stroke data

Each `StrokeDefinition` carries its own: stride direction/distance, weight
shift, hip height, torso/head pitch+yaw, backlift/contact/follow-through bat
angles, bat plane (vertical vs horizontal), shoulder/elbow contact angles,
contact point (height, forward, side), timing-window scale, power, exit
speed, launch angle + range, spin imparted, exit direction, edge factor,
ideal ball length/line/height ranges, minimum pace, animation + recovery
duration. Tests assert every stroke's pose signature differs measurably from
every other stroke's.

Highlights: defensive windows are widest (scale 1.15-1.35) with dead rebound
(soft hands 1.6-1.8 m/s < normal block 3.2-3.6 < open-faced deflection
5.2 m/s towards third man); grounded strokes launch at 2-3.5 degrees when
timed (ball stays down); lofted strokes launch 28-46 degrees with
stroke-specific exit speeds; hook/uppercut windows are narrowest
(0.68-0.70) and need short, high, fast balls.

## Suitability model (documented, no invisible randomness)

Suitability 0..1 = 45% length score + 30% line score + 25% height score,
each 1.0 inside the stroke's ideal range and decaying outside it
(length 0.16/m, line 1.1/m, height 0.85/m). Hook/uppercut are further
scaled down against bowling slower than their minimum pace.

Suitability scales: timing windows (x0.55-1.0), exit speed (x0.70-1.0) and
edge probability (x0.6-1.55). Wrong foot for the length halves windows
(original spec); foot differing from the stroke's preferred foot scales
windows x0.75. Base windows: Perfect +/-40 ms, Good +/-90, Early/Late
+/-160, beyond = Miss. Contact with suitability < 0.40 on an Early/Late
swing (or < 0.25 at any timing) grades **Mistimed**: ballooned launch,
42% power, higher edge chance. Examples: driving a yorker, front-foot
lofting a bouncer, hooking a slow full ball all become mistime/edge risks.

Timing also shapes the ball: early drags leg-side and lifts it, late slices
off-side and keeps it down. Spin imparted by the stroke curves the ball
sideways in flight (small Magnus-style term in the free-ball physics).

## Outcomes

Exit direction/velocity/elevation/spin feed the existing Stage 2
fielding/running/scoring: dot balls, 1/2/3 runs, boundaries 4/6, catches,
bowled, edges, run-outs all work as before.
