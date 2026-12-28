# v3.1.0 Audit + Plan — realism/gameplay upgrade (from v3.0.0, 86aaa51)

Date: 2026-12-28. Branch `upgrade/6-systems`. Test Cricket only, $0,
cloud-only, no paid/copyrighted assets, preserve mechanics/balance.
Method: inspected all v300 screenshots at full size + code audit of
SkinnedPlayer/PlayerRig/BallPhysics/CameraDirector/Stadium*/GameplayDepth.

## Weakest components (ranked, evidence from v300 screenshots)

### P1 Players/equipment — weakest, fix first
- `v300-player-closeup.png`: helmet shell sits high/behind the head, peak
  and steel grille float detached in front of the face; cap on keeper
  similar. Root cause: equipment is oriented from the *procedural* rig's
  root/head rotation (`RootRot * HeadRot`) instead of the skinned head
  bone's actual world transform, so FBX rest-pose bone orientation is
  never accounted for.
- Gloves are small boxes on the forearms/wrists; the skinned hands stick
  out past/above them with straight open fingers (no finger-bone curl),
  so the bat looks unheld — bat blade floats beside open palms.
- Pads align to root facing, not shin direction, and sit off the leg in
  stance; pad rolls read as stacked boxes in close-up.
- Kit print/crest use root rotation (detached during torso twist).
- Only 4 mesh variants; skin tint range is narrow (1.07→0.88 multiplier)
  so squads look samey; hair is one mesh per variant with tint only.
- Fix: bone-relative equipment alignment (capture rest-pose offset in
  bone space, apply bone world transform each frame), enlarge/segment
  gloves to cover curled fingers, drive Mixamo finger bones (grip curl
  for batter/keeper, relaxed curl otherwise), lower/forward helmet,
  shin-aligned pads, wider skin-tone mapping, per-player height/build
  scale on the skinned root. Verify with close-up screenshots, iterate.

### P2 Animation
- Pose system is broad (stance, all shots, bowling, keeping, fielding,
  running) with easing + torso lag, but transitions use a single
  exponential rate per joint group: wrists/ankles lag (kSlow) causing
  floaty bat/feet, and there is no anticipation counter-movement,
  no secondary follow-through overshoot, head look is clamped Euler
  added to pose (can fight the pose), feet grounding only when
  near-stationary and only ±16cm.
- Shot key-blend timing is fixed fractions for every shot (defence and
  hook share contact timing); bowling gather→release same.
- Fix: per-joint-group critically-damped smoothing with velocity
  (no overshoot on hips, slight overshoot on wrists/bat), anticipation
  dip before swing/bowl/throw phases, head-tracking weight that yields
  during contact, foot grounding during walk/run stance phase,
  shot-specific contact timing. Pure easing/timing helpers unit-tested.

### P3 Stadium
- `v300-stadium-day/evening.png`: outfield is flat saturated green with
  hard mowing stripes; pitch is pale/washed with oversized white crease
  crosses; a white dashed 30-yard circle is drawn — that is a
  limited-overs marking and does not belong in Test cricket; crowd tiers
  are noisy texture; skyline buildings are flat boxes; evening is a
  uniform haze wash.
- Fix: remove/fade the 30-yard circle to a faint mowing ring, deepen
  grass colour variation + worn areas near pitch/crease, tone pitch
  colour + crease line width, crowd colour-variation patches, pavilion/
  roofline trim, boundary rope already sagging (keep), warmer low sun +
  longer shadows feel via light colour/intensity per session, dew sheen
  in evening. All procedural, combined meshes, no new draw-call blowup.

### P4 Gameplay/physics
- BallPhysics: Magnus + drag + bounce exist, but bounce uses one
  restitution/friction pair for pitch and outfield, seam deviation is a
  constant lateral kick, spin kick clamps are coarse, no ball-age
  (new-ball seam vs old-ball reverse) in physics, no pitch wear effect
  on bounce unevenness, bat-ball contact is outcome-table driven with
  no contact-point (middle/edge/toe) geometry.
- GameplayDepth helpers exist (timing window, footwork, edge chance,
  reaction, throw accuracy) — extend, don't replace: contact quality
  from timing+line+length geometry, seam movement scaled by ball age
  and pitch seam rating, uneven bounce from wear (bounded, seeded),
  outfield bounce/roll differing from pitch. Balance preserved: mean
  outcomes unchanged, variance only where cricket has variance.
  Every new pure function gets self-tests.

### P5 Broadcast
- CameraDirector framing is good; gaps: transitions between live poses
  are damped moves that can swing through the pitch, replay angle
  choice is fixed rotation not event-aware in all paths, close-up can
  clip the striker, HUD scorebug text small/overlapping context line
  (see v300-broadcast bottom-left), no wagon-wheel/ball-trail in replay.
- Fix: eased blend with arc lift on big transitions, event-aware replay
  angle (bowled→stump/wicket cam, catch→catch cam, boundary→follow),
  close-up min distance, scorebug layout spacing. Pure math tested.

### P6 Optimisation/measurement (headless only)
- No current census: extend ProfileV210 → ProfileV310 reporting per-tier
  renderer/draw-call estimate, triangles (mesh + skinned + instanced),
  texture memory estimate, material count, editor scene-build time,
  APK size; touch input path review (allocations in Update loops);
  long-match soak in self-test (simulate 5-day match ball-by-ball via
  MatchEngine/TestMatch, assert no state leak / bounded collections).
- Do NOT claim device FPS/memory — no phone test exists.

## Order + gates
P1→P6 in order; each: compile (Unity batchmode), self-tests all pass,
screenshots where visual, local commit. Final: v3.1.0/code31 APK
(aapt/apksigner verified), v310 screenshots inspected, README
changelog, GitHub snapshot push per snapshot-push.md (UTF-8 only,
exclude binaries, divergence check vs sync record).
