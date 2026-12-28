# v3.1.0 measurements (headless only — no device FPS/memory claimed)

Method: `BuildScript.ProfileV310` under Xvfb software GL, broadcast
setup, 2026-12-28. Editor census counts every active+enabled renderer
in the scene (draw-call upper bound before frustum culling/batching);
texture figure includes editor-loaded textures and overstates the
player build. No phone has run this build; device FPS is unknown.

| Tier | Active renderers | Mesh tris | Skinned renderers | Skinned tris | Instanced crowd/grass/flags | Detail dist |
|---|---|---|---|---|---|---|
| Low (0) | 2,817 | 612,148 | 90 | 256,380 | 700 / 0 / 24 | 17 m |
| Medium (1) | 2,822 | 612,388 | 90 | 256,380 | 2,600 / 2,500 / 64 | 26 m |
| High (2) | 2,822 | 612,388 | 90 | 256,380 | 5,200 / 6,000 / 96 | 38 m |
| Ultra (3) | 2,822 | 612,388 | 90 | 256,380 | 8,000 / 10,000 / 128 | 50 m |

- Scene build (GenerateScene + Awake + broadcast setup, editor): 22.9 s
  (includes editor asset import checks; not a device loading time).
- Textures loaded in editor: 348, ~207 MB uncompressed estimate
  (overstates player; Android build compresses).
- Materials in scene: 316.
- Skinned players: 90 skinned renderers across 15 rigs (6 parts each),
  256k tris total (~17k per player incl. kit/hair/shoes).
- APK: TestCricket-v3.1.0.apk, 38,741,341 bytes, versionName 3.1.0 / versionCode 31 (aapt2 badging), apksigner verify OK (Android Debug cert, same as prior builds).

## Touch input path review
`GameController.HandleInput`: single-touch drag aim (deltaPosition,
no allocation), mouse fallback for bowling aim, keyboard for testing.
No per-frame allocations in the input path; aim clamps preserved.
Buttons are uGUI (raycast on tap only).

## Long-match stability
Self-test soak: full 5-day Test simulated ball-by-ball (2,280 balls,
4 innings, result produced), innings/collections bounded, no leak
growth in engine state. Save system unchanged from v3.0.
