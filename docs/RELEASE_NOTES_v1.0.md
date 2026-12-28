# TEST CRICKET v1.0.0 — Release Notes (2026-12-25)

Phase 8 final delivery. Professional 3D Test Cricket for Android (Unity 6 LTS, C#, URP), built entirely in Muse's cloud environment for $0. Original procedural assets, 6 fictional teams, 5 original stadiums. No Windows laptop involved.

## Install
- `TestCricket-v1.0.0.apk` (identical latest copy: `TestCricket-Phase1.apk`)
- Package `com.testcricket.game`, versionName 1.0.0, versionCode 14, ARM64 IL2CPP, minSdk 25, targetSdk 35, debug-signed. Landscape.
- Allow install from this source if Android prompts.

## What's in the game
- **Formats**: Quick Test (20 ov/innings), Full Test (5 days, 90 ov/day, sessions, follow-on 200, new ball), Custom Test (10/20/30/40 ov), Batting/Bowling Practice, Practice Nets drills.
- **Modes**: 3-Test Series, Tournament knockout, WTC-style League (15 fixtures + top-two final), Career (create player, XP/levels, contracts, seasons, selection pressure). 6 fictional teams × 15-player squads, team select + custom XI editor.
- **Authentic Test engine**: toss, Playing XI, 4 innings all played, declaration, follow-on, innings win, tie, draw, sessions/days, pitch deterioration, new ball, weather (overcast/dew/bad light/rain + covers + overs lost), full scorecard (dismissals, extras, FOW, partnerships, bowling figures), Player of the Match/Series, auto-save after every ball + resume.
- **Gameplay**: 8 shots with footwork + timing/aim, manual RUN/CANCEL with run-outs, 8 deliveries with accuracy meter + front-foot no-balls, LBW model, stumpings, custom ball physics (swing/seam/spin/bounce per-stadium pitch), AI bowling plans vs batter weaknesses, named fields + field editor, fatigue/captaincy, AI batting intent, text commentary feed, win predictor.
- **DRS**: 2 reviews/team/innings, ball-tracking (pitching/impact/wickets), ultra-edge snicko, umpire's call, AI reviews.
- **Presentation**: broadcast intro/pitch report, TV telephoto camera director (run-up push-in, boundary cut, replay angles) + Behind Bowler/Side On + height/zoom slider, 5 detailed stadiums with ~2,700 3D crowd figures each, stadium tour, between-overs cutaways, reactive crowd audio + menu music, wagon wheel/pitch map/Manhattan.
- **Identity (new in v1.0.0)**: original procedural TEST CRICKET logo mark (diamond shield, stumps, ball), splash screen, loading screen with rotating tips + progress, consistent broadcast UI theme.
- **Performance (v1.0.0)**: first-run default quality Medium (mid-phone sensible; saved settings untouched), quality Low/Medium/High/Ultra, FPS counter + 30/60 cap, auto-quality suggestion if sustained FPS < 24 (never auto-changes), boot/loading timing logged.

## v1.0.0 fixes
- Modal panel bleed fixed (menu text no longer shows through DRS/settings/nets/modes/scorecard): nested override-sorting canvases per modal + underlying screens hidden; modal panels fully opaque.
- Player/pitch-report card moved clear of HUD context lines; card widened so long titles fit.
- Modes status text resized so league/career lines no longer overlap.
- Screenshot harness root-canvas selection fixed for nested modal canvases.

## Verification
- Self-test **190/190 PASS** (166 previous + 24 Phase 8: 12 full Quick Test engine soaks to results with score/winner consistency, save round-trip, custom format caps, 6-team/5-stadium data validity, weather transitions, DRS bank, league drawn-final).
- Linux player auto-test, zero exceptions: splash → tour → settings quality/FPS → nets → modes/teams/custom XI/career → all 5 stadium previews → intro/toss/XI → deliveries both innings with live DRS → save/resume → scorecard/commentary/field editor → cameras → soak to match result → back to menu.
- Screenshots `docs/screenshots/v100-*.png` (menu/HUD/DRS/settings/scorecard/modes at 1920×1080, menu/HUD at 2400×1080 wide) inspected; DRS bleed confirmed gone.
- Boot timing (headless VM): total ~10.6s, stadium build ~10.2s of it; stadium preview rebuild 5–8s with loading panel. Phone timings will differ.

## Honest known limits
- Realistic-*style* procedural presentation — not photoreal, not motion capture. Players are detailed procedural rigs; crowd figures are low-poly combined meshes.
- Commentary is text only (no voice). DRS covers LBW + caught-behind only; ultra-edge spike is modelled.
- Career management is a light layer (contracts/selection/ageing), not a full life sim.
- On-device FPS/touch proof still needs the user's phone install; use Low + 30 FPS cap on weaker phones. Boot builds the stadium synchronously (~10s headless) before the splash plays.
- Debug-signed APK for direct install; Google Play publishing is out of scope under the $0 budget (developer fee).
- GitHub remote pending one-time private-repo creation + App access by the user; local git history maintained.

## Next roadmap (only if user wants to continue)
More stadiums/teams, deeper career, further player/animation and stadium depth, on-device performance pass from phone FPS feedback.
