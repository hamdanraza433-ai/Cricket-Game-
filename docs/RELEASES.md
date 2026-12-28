# TEST CRICKET — Releases Index

## Latest version (use this one)
- **v3.2.0** (versionCode 32) — Ownership cycle: bug hardening, soak depth, perf
- APK: `TestCricket-v3.2.0.apk` in project root
- GitHub: https://github.com/hamdanraza433-ai/Cricket-Game-
- Self-tests: 316/316 PASS (311 + 5 repo-audit checks)
- Repo repair 2026-12-28: player FBX/PNG assets restored to GitHub as hash-verified base64 (`Assets/EncodedPlayerAssets/`), auto-restore on Unity open; see `docs/REPO_ASSET_AUDIT.md`. Version unchanged.

## Version history (newest first)
| Version | What changed | APK |
|---|---|---|
| v3.2.0 | Bug hardening (save/NaN/state-leak), soak+edge tests 276→311, perf caches, 0 warnings | TestCricket-v3.2.0.apk |
| v3.1.0 | Equipment bone-alignment, animation timing, stadium fixes, gameplay bounce/seam, broadcast replays, measurements | removed (cleanup rule) |
| v3.0.0 | Real MakeHuman CC0 skinned players, animation/stadium/camera upgrade | removed (cleanup rule) |
| v2.2.0 | Gameplay depth: timing, bowling variations, AI/captaincy, 8 teams, audio | removed (cleanup rule) |
| v2.1.0 | Player anatomy/kits, animation quality, broadcast polish | removed (cleanup rule) |
| v2.0.0 | 6 upgrades: IK, GPU instancing, PBR, volumetric, Magnus, DoF post | removed (cleanup rule) |
| v1.4.0 | Player skins (last pre-upgrade build) | removed (cleanup rule) |
| v1.0.0–v1.3.0 | Phase 8 final, stadium updates, equipment | removed (cleanup rule) |
| v0.1.0–v0.11.0 | Early phases: stadium, Test engine, AI, DRS, modes | removed (cleanup rule) |

## Where things are
- Latest APK: project root (`TestCricket-v3.2.0.apk`)
- Old APKs: `removed (cleanup rule) (kept for reference, do not install old ones)
- Screenshots: `docs/screenshots/` named by version (v320-*, v310-*, v300-*, v220-*)
- Audit/plans: `docs/PHASE_A_AUDIT.md`, `docs/V31_AUDIT_PLAN.md`, `docs/V31_MEASUREMENTS.md`, `docs/V32_PLAN.md`, `docs/ASSET_LICENCES.md`
- Code: `Assets/Scripts/` (Core, Data, Gameplay, Presentation, UI)
- GitHub repo contains code + docs + base64-encoded player assets (auto-restored, hash-verified); APK/screenshot binaries are not in the repo
