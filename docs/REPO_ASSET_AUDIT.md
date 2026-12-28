# Repository Asset Audit — 2026-12-28

Independent review of the v3.2.0 GitHub source ZIP found a critical
delivery discrepancy. This document records the investigation and fix.
Version stays **v3.2.0 / versionCode 32** — this is a delivery repair,
not a new release.

## Finding

GitHub `main` (head `ee58a72`) contained, under
`Assets/Resources/Players/`, only the ten `.meta` files. The actual
binary assets were missing:

| File | Bytes | SHA-256 (first 16) |
|---|---:|---|
| PlayerA.fbx | 1,149,516 | 42da3866818258eb |
| PlayerB.fbx | 1,119,228 | 839423f8ed08d7d3 |
| PlayerC.fbx | 1,185,628 | a5aa77e70fec2698 |
| PlayerD.fbx | 1,237,132 | 8d1073d3f1c66652 |
| PlayerA_skin.png | 951,102 | e0ece45e3b1b7ac4 |
| PlayerB_skin.png | 827,808 | b93b9337de746a94 |
| PlayerC_skin.png | 979,795 | f4f8dfbf7821aa7f |
| PlayerD_skin.png | 993,570 | c5ddbb56b2cc1719 |
| kit_diffuse.png | 332,163 | ce0c5e64e01b1580 |
| shoes_diffuse.png | 570,374 | c26cf1f5a20eae6c |

`SkinnedPlayer.TryCreate()` loads `Resources.Load<GameObject>("Players/…")`
and falls back to the procedural `PlayerRig` when it returns null, so a
clean GitHub checkout silently ran with procedural players instead of
the MakeHuman skinned models. The local workspace and the shipped APK
always had the real assets; only the repository delivery was broken.

## Root cause

The project is published through the Muse GitHub connector's snapshot
push, which by design carries **UTF-8 text files only** (max 2,000
files / 16 MiB, non-UTF-8 content rejects the snapshot). Every publish
therefore selected the text files and excluded the FBX/PNG binaries —
including in the v3.0.0 commit that introduced the skinned players.
The `.meta` files are text, so they went up alone. No step in the
pipeline verified that a clean checkout reproduced the project.

## Fix

The connector still cannot carry binary contents, and no separate
credential flow (PAT/SSH/gh auth) is permitted, so the exact asset
bytes are stored in the repository as **base64 text** under
`Assets/EncodedPlayerAssets/` (outside `Resources`, so the encoded
copies are not shipped inside the APK), with
`Assets/EncodedPlayerAssets/manifest.json` recording each file's size
and SHA-256.

Restoration is automatic and hash-verified:

- **Unity**: `Assets/Editor/PlayerAssetRestore.cs` runs on editor load;
  any missing or hash-mismatched file in `Assets/Resources/Players/`
  is decoded from its `.b64` copy and the AssetDatabase refreshed.
  Existing correct files are untouched. Menu:
  *Test Cricket → Restore Player Assets*.
- **Without Unity**: `python3 tools/restore_player_assets.py`
  (`--check` verifies only).

This reproduces the byte-identical assets (SHA-256 verified) from a
clean checkout. It is a workaround for a connector limitation, and it
is documented as such rather than disguised.

## Other assets inspected

All other `Resources.Load` targets are text and were present remotely:
`Data/teams.json`, `Materials/UIDefaultBase.mat`,
`Materials/URPLitBase.mat`, `Shaders/TcInstanced.shader`,
`Shaders/TcVolumetricCone.shader`. Stadium, equipment and animation
are procedural code (`StadiumBuilder`, `StadiumUpgrade3/4/5`,
`PlayerRig`, `SkinnedPlayer`) with no external binary assets; the only
binary files under `Assets/` in the workspace are the ten player
assets above. Screenshots/APK binaries remain intentionally out of the
repo (cleanup rule: only the latest APK is kept locally).

## Save-data validation review

v3.2.0 already clamped most corrupt-save fields. Gaps found and fixed
in this repair (with regression tests in `BuildScript.SelfTest`):

- Extras components (`extrasWide` etc.) were unclamped.
- Per-batter/bowler stats could be negative; bowler wickets unbounded.
- `howOut` enum and bowler/fielder indices were unclamped.
- `battingTeam` was unclamped although it indexes `pts[2,11]` in
  `PlayerOfTheMatch` — a hand-edited save could crash awards.
- `fallOfWickets`/`partnerships`/`thisOver`/`overRunsHistory` were
  loaded unbounded and could contain null entries.
- Saved XI indices (`xiUser`/`xiOpp`, match + mode saves) were trusted
  raw although XI rendering indexes `players[i]` directly; now
  sanitized to in-range, de-duplicated indices (max 11), and
  `activeMode` is clamped.

## GameController review

`Assets/Scripts/Core/GameController.cs` is ~4,170 lines and owns match
flow, presentation wiring, camera direction calls, UI callbacks, mode
saves and screenshot debug hooks. The pure systems it orchestrates are
already separated (`TestMatch`, `MatchEngine`, `DecisionEngine`,
`DrsEngine`, `Tactics`, `Modes`, `PlayerRig`, `SkinnedPlayer`,
`StadiumBuilder`, `UIManager`). Extracting GameController subsystems
(e.g. save/resume, presentation setup) is worthwhile but is a
behaviour-risk refactor with no phone test available; per instructions
not to rewrite working gameplay, it is **deferred and documented**
rather than done blind. The only GameController change in this repair
is the low-risk XI sanitization above.

## Verification

See the repair report: clean-checkout download, hash verification,
Unity compile + self-tests (including new `Resources.Load` variant/
texture checks), and an APK built from the clean checkout.
