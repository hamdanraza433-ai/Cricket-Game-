# Asset licences — TEST CRICKET v3.0.0

## MakeHuman / MPFB player models (Phase B)
- Four parametric characters (`Assets/Resources/Players/PlayerA–D.fbx`) generated
  headless with MPFB2 (MakeHuman Plugin For Blender) in Blender 4.5.0 via
  `tools/generate_players.py`, decimated for mobile, Mixamo-compatible skeleton.
- Exported character meshes and MakeHuman system assets used (body, skin
  textures `PlayerA–D_skin.png`, hair, eyebrows, eyes, `male_casualsuit01`
  clothing base, `shoes01`) are released by the MakeHuman project under
  **CC0 1.0 Universal (public domain dedication)**:
  https://creativecommons.org/publicdomain/zero/1.0/
  MakeHuman licence statement: exported models are CC0 and may be used in
  commercial games without attribution. Attribution kept here voluntarily.
  Project: https://makehumancommunity.org/
- MPFB code is GPL-3.0-or-later and Blender is GPL-3.0-or-later; both are
  build-time tools only and are not shipped in the game.
- `kit_diffuse.png` is a recolour to Test whites (shading lifted) of the CC0
  MakeHuman `male_casualsuit01` diffuse; `shoes_diffuse.png` likewise from
  CC0 `shoes01`.
- Characters are original parametric variations; not likenesses of any real
  person. All teams/players/branding in the game are fictional.

## Rejected sources (see docs/PHASE_A_AUDIT.md)
- Mixamo: Adobe account required; raw files may not be redistributed.
- Ready Player Me: non-commercial avatar terms; service discontinued Jan 2026.
- Quaternius: CC0 but stylised low-poly, not realistic.
- No Real Cricket or other copyrighted assets are used anywhere.

## Everything else
Stadium, pitch, equipment (bat/pads/gloves/helmet/cap/ball), animation
(hand-authored procedural pose/IK in Unity), code, UI and synthesized audio
are original to this project.
