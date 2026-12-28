# Phase A Audit — Realistic Test Cricket upgrade (v2.2.0 → v3.0.0)

Date: 2026-12-28. Branch `upgrade/6-systems`, Unity 6000.3.31f1, URP, $0 cloud-only.
Scope lock: **Test Cricket only.** Verified by grep: no ODI/T20 code or UI exists;
modes are Quick/Full/Custom Test, 3-Test Series, Tournament, WTC League, Career,
Practice Nets — all Test-based. Nothing to hide; focus stays Test.

## Current state (honest)

### Players — the main gap
- `PlayerRig.cs` (2,056 lines): fully procedural humanoid built from ellipsoids,
  boxes, cylinders, tori and segments (MatLib primitives). ~15 articulated joints
  (hips/torso/neck/head, shoulder/elbow/wrist, hip/knee/ankle), identity-driven:
  height, build class + per-player proportion variation, 10 skin tones with a
  procedural pore/mottle texture, geometry face detail (brow, nose, jaw, ears,
  iris, lips), 7 hair styles, beard styles, per-team kit designs, surname/number
  print, detailed equipment (helmet+grille, pads, gloves, bat with willow-grain
  texture, shoes with spikes, cap, towel, chest guard).
- It is *stylised-realistic at broadcast distance* and reads as assembled
  primitives in close-up. No skinned mesh, no bone weights, no real anatomy,
  no cloth deformation. This is the single biggest realism gap vs any
  Real-Cricket-class benchmark, and no amount of extra ellipsoid detail fixes it.
- Renderer cost: each rig is hundreds of MeshRenderers (v1.4.0 total ~5,939
  renderers / ~2.54M tris with detail on; distance detail-switching mitigates).
  A skinned mesh is *cheaper* per player than the procedural rig.

### Animation — surprisingly complete, keep it
- PoseDef keyframe system with smootherstep/anticipation/follow-through easing,
  torso-lag/head-stabilisation blending in `Update`, two-bone IK in `LateUpdate`
  (foot grounding, two-handed bat grip, keeper glove reach).
- Coverage already: batting stance/trigger, leave, duck/sway, 8 shots
  (front defence, drive, cut, pull/hook, sweep, late cut, on-drive, loft) with
  backlift→contact→follow-through key blends, bowling run-up/action
  (pace+spin), keeper crouch/take/dive, slip catch, field-ready, pickup, throw,
  dive catch, run/walk/run-between-wickets/dive-crease, appeal, celebrations,
  milestone, bowler celebrate, umpire out/not-out/no-ball/wide/four/six/bye/
  leg-bye. All gameplay-triggered from GameController.
- Gap: poses were tuned for primitive proportions; limb lengths differ slightly
  from a real skeleton, and there is no finger/spine-chain detail. The right
  move is to *retarget this pose system onto a real skeleton via IK targets*
  (hands/feet/hips/chest/head world targets), not rewrite animation.

### Stadium / environment — strong for procedural, keep + polish
- `StadiumBuilder.cs` (2,152 lines) + StadiumUpgrade3/4/5 combined-mesh layers:
  7 fictional stadiums, checker/diamond/circle mowing, worn square, detailed
  pitch (creases, footmarks, LED stumps with flying bails), boundary rope +
  cushions, tiered crowd-textured stands, roofs, pavilion, media centre, big
  screen, sightscreens, fictional ad boards, floodlight pylons, trees/cityscape,
  session light morning→evening, weather (overcast/dew/rain/bad light),
  GPU-instanced crowd/grass/flags, volumetric floodlight cones, DoF/bloom.
- Gaps vs realistic target: crowd is textured tiers + instanced low-poly figures
  (not individual animated people), grass is texture + instanced tufts (no
  per-blade near field), architecture is clean low-poly with procedural
  textures (no scanned PBR), sky is gradient + emissive clouds.

### Camera — broadcast-grade already, extend
- `CameraDirector.cs`: pure framing math, unit-tested. Broadcast telephoto
  behind bowler's arm, run-up push-in, delivery pan, outfield pull-back,
  boundary chase hard cut, behind-bowler gameplay, side-on, celebration orbit,
  replay angles (side/stump/overhead), cutaways between overs, DoF focus on ball.
- Gaps: no dedicated close-up batting camera in live play, no catch/wicket
  replay camera selection by event, no cinematic intro dolly in-match,
  transitions are damped moves + hard cuts (no eased blend helper).

### Performance
- Quality tiers Low/Medium/High/Ultra (`GraphicsConfig`), Medium default,
  instancing for crowd/grass/flags, detail-distance LOD for player parts.
- Headless only: no device FPS has ever been measured (no phone test yet).
  Any FPS claim would be invented; report draw calls/tris instead.

### Gameplay core — preserve untouched
`TestMatch.cs`, `MatchEngine.cs`, `BallPhysics.cs` (Magnus swing/drift),
`DecisionEngine.cs`, `DrsEngine.cs`, `Tactics.cs`, `GameController.cs`,
`UIManager.cs`, `Modes.cs`, `GameplayDepth.cs`. Self-test 250/250 at v2.2.0.
No rewrite is justified; presentation layers change around this core.

## Free rigged-human options (licence + practicality in this environment)

| Source | Licence | Account/payment | Realistic? | Verdict |
|---|---|---|---|---|
| **MakeHuman / MPFB2** | Exported meshes + system assets **CC0 1.0**; MPFB code GPL (build-time tool only, not shipped) | None. Blender 4.5.0 + MPFB + system_assets already installed in `~/workspace/tools` | Yes — parametric anatomy, skin/hair/eyes/clothes, Mixamo-compatible skeleton | **CHOSEN.** Already proven in this project: branch `rebuild/gate0-proof` generated CC0 batter+bowler FBX with IK cricket animation (proof APK). Tooling still present, so more variants can be generated headless at $0. |
| Quaternius | CC0 (per-pack; some newer packs QAL — check per kit) | None, direct download | No — stylised low-poly chunky characters; Universal Base Characters are cleaner but still stylised | Rejected for players: would trade primitive-stylised for low-poly-stylised, not realistic. Animation libraries are CC0 but generic (no cricket). |
| Mixamo (Adobe) | Royalty-free in finished products, but **raw files may not be redistributed** | **Adobe account required** — user account action, and raw FBX in a public GitHub repo would breach terms | Characters decent; mocap excellent but no cricket clips | Rejected: needs user account, redistribution ban conflicts with public repo snapshot. |
| Ready Player Me | Was CC BY-NC-SA (non-commercial) for website avatars; service shut down Jan 2026 after Netflix acquisition | Account/API, now discontinued | Stylised avatars | Rejected: non-commercial + discontinued. |
| Rocketbox (Microsoft) | MIT | None (GitHub) | Scanned-ish, dated | Possible fallback; large downloads, FBX/Max orientation, less parametric variety than MakeHuman. Not needed. |

Headless Unity import feasibility: proven by Gate 0 — FBX with
`mixamo_unity` rig imports in Unity 6000.3 batchmode, bones addressable by name
(Hips/Spine/Spine1/Spine2/Neck/Head, LeftArm/LeftForeArm/LeftHand,
LeftUpLeg/LeftLeg/LeftFoot, mirrored right), SkinnedMeshRenderer renders in
RenderTexture screenshots and in the proof APK.

## Honest conclusion + first concrete upgrade

Photoreal players are **not achievable** at $0 with free assets in this
environment — no scanned humans, no mocap, no paid assets. What *is*
achievable, and is a genuine step-change over primitives: **real skinned
anatomy** (MakeHuman CC0 mesh + skeleton + skin/hair textures) driven by the
existing cricket pose/IK system, with proper kit/equipment attached to bones.
That is the Phase B plan:

1. Generate 4 parametric variants headless in Blender (different ancestry mix,
   skin, hair, height, build), decimate for mobile, export FBX without embedded
   textures; downscale textures to 1024.
2. New `SkinnedPlayer` presentation layer: loads variant by identity hash,
   hides procedural body, drives skeleton from PlayerRig joint world targets
   via two-bone IK (all existing animations carry over), attaches
   helmet/pads/gloves/bat/cap, surname/number print, skin/hair tint variation,
   distance/quality LOD. Procedural rig remains the fallback (Low tier
   fielders, load failure).
3. Then Phase C animation polish on the real skeleton, D stadium polish,
   E camera additions, F regression, G APK v3.0.0 + screenshots + GitHub push.
