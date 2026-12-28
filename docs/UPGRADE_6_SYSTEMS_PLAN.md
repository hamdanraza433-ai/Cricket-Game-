# TEST CRICKET v2.0.0 — 6-System Graphics/Physics Upgrade Plan

Base: v1.4.0 (master), Unity 6000.3.31f1 LTS, URP, C#, procedural everything
(no external assets), custom BallPhysics, PoseDef-blended PlayerRig,
StadiumBuilder + StadiumUpgrade3/4/5, QualityManager tiers, ACES+bloom
PostVolume in GameController.SetupEnvironment, HUD = overlay canvas.

Rule: gameplay/controls/scoring/UI/HUD/game loop untouched. Each system is
additive/modular, verified (compile + SelfTest) and committed separately.

## Graphics config (foundation)
- NEW `Assets/Scripts/Presentation/GraphicsConfig.cs` — Low/Medium/High/Ultra
  values: instanced crowd/grass/flag counts, volumetric on/off+intensity,
  DoF on/off, motion blur, shadow distance. Default Medium.
- EDIT `Assets/Scripts/Core/QualityManager.cs` — Apply() pushes config into
  InstancedEnvironment / VolumetricLighting / Volume DoF+MotionBlur.

## 1. IK & articulated motion
- NEW `Assets/Scripts/Presentation/IkSolver.cs` — pure-math 2-bone IK +
  FABRIK chain solver + Transform application (aim root/mid joints).
- EDIT `PlayerRig.cs` — LateUpdate pass after pose blending: grounded foot
  placement (leg IK to ground when near-stationary), both-hands-on-bat arm
  IK during batting, public SetReachTarget() for keeper/fielder reaches.
  PoseDef animation/state machines unchanged.

## 2. GPU instancing
- NEW `Assets/Resources/Shaders/TcInstanced.shader` — instanced, per-instance
  colour, vertex idle wave/sway (cheer/wind), simple lambert+fog.
- NEW `Assets/Scripts/Presentation/InstancedEnvironment.cs` — crowd ring in
  the stands, grass tufts on outfield fringe, boundary flags; all via
  Graphics.RenderMeshInstanced (3 draw calls for thousands of instances),
  per-instance jitter/scale/colour, count from GraphicsConfig.
- EDIT `GameController.cs` — build/rebuild it after StadiumBuilder.Build
  (boot + PreviewStadium). Existing combined-mesh crowd stays.

## 3. PBR materials
- EDIT `MatLib.cs` — GetPbr() (albedo/metallic/smoothness), procedural
  normal maps (fabric weave, grass, concrete, pitch scuff, leather) generated
  in code, keyword-based normal assignment in GetTextured, env-reflection
  intensity on all Lit materials.
- EDIT `GameController.SetupEnvironment` — skybox default reflection (IBL)
  + reflection intensity so metallic/glossy surfaces pick up the sky.

## 4. Volumetric lighting & atmosphere
- NEW `Assets/Resources/Shaders/TcVolumetricCone.shader` — additive fresnel-
  faded light-shaft cone, depth-write off, no external textures.
- NEW `Assets/Scripts/Presentation/VolumetricLighting.cs` — floodlight
  shafts from 4 pylons + sun shaft, rim directional light (no shadows),
  intensity driven by session/evening + GraphicsConfig.
- Existing: soft PCF shadow sun, trilight hemisphere ambient, linear fog —
  kept and balanced, fog slightly tightened for depth.

## 5. Magnus-effect ball physics
- EDIT `Assets/Scripts/Gameplay/BallPhysics.cs` — angular velocity state,
  F = k*(omega x v) replacing the flat swing accel (omega solved at Launch
  so initial lateral accel matches the old SwingAccel => same balance),
  spin-axis drift/dip for spin deliveries, quadratic drag kept, bounce:
  tangential spin friction + spin restitution. Launch() signature unchanged.
- EDIT `Assets/Editor/BuildScript.cs` SelfTest — Magnus curve direction/
  magnitude, drag slowdown, bounce spin kick, IK/FABRIK, config tests.

## 6. DoF & cinematic post
- EDIT `GameController.cs` — add DepthOfField (bokeh) + MotionBlur to the
  existing PostVolume (ACES/bloom/vignette kept); per-frame focus tracking
  locks onto live ball, else striker/bowler; HUD canvas is overlay => never
  blurred. QualityManager toggles DoF/blur by tier (off on Low).

## Release
- Version 2.0.0 (ProjectSettings), full SelfTest, Android APK
  TestCricket-v2.0.0.apk, screenshots docs/screenshots/v200-*.png via new
  BuildScript.ScreenshotsV200, README changelog.
