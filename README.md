# Fresh Test Cricket

A brand-new, original Android Test cricket game in Unity 6 (C#), landscape,
stylised low-poly. Fictional teams, players and logos only — inspired by
WCC2 / Real Cricket 24 in feel only, with no copyrighted assets or content.

This is a fresh rebuild. The abandoned earlier project is not reused here.

## Stage status

- **Stage 1 — Batting nets: DONE (v0.1.0, debug-signed APK, awaiting phone test)**
  - Exact scale: pitch 20.12 m stump-to-stump, stumps 0.71 × 0.23 m, creases
    1.22 m, ball radius 0.036 m, boundary rope at 68 m (spec band 65–75 m).
  - Seeded net bowler: pace 120–145 km/h (outswing, inswing, bouncer, yorker,
    slower) and spin 75–95 km/h (off break, leg break, googly), scripted
    predictable trajectory with swing, seam/spin deviation and bounce.
    Lengths across yorker/full/good/short bands; speed, movement, length and
    timing readout after every ball.
  - Batting: swipe for 8 shot directions; Defend / Normal / Loft and
    Front foot / Back foot buttons. Timing Perfect ±40 ms, Good ±90 ms,
    Early/Late ±160 ms, else miss. Power Loft 100% / Normal 75% / Defend 40%.
    Wrong foot for the length halves the timing windows. Poor timing can edge
    to the keeper; beaten balls can bowl you (bails fly).
  - Session tally (balls, timing grades, edges, bowled, 4s, 6s, streak/best),
    reset, menu, controls help, Low/Medium quality toggle, FPS counter toggle.
  - Batting camera + ball-follow camera, synthesized bat/bounce/stumps/crowd
    sounds, procedural low-poly batter/bowler/keeper/slip with idle, run-up,
    delivery, stance and shot animations (not mocap, not photoreal).
  - Headless self-tests cover scale, trajectory determinism/bounce/length
    bands, speed ranges, timing windows incl. wrong-foot halving, edge
    probability bounds and the 8 swipe directions.

### Not yet built (honest list)

- Stage 2: fielding (11 automatic, presets, chase/catch/throw), running
  between wickets, Run / Cancel-run buttons, run-outs.
- Stage 3: player bowling (delivery pick, drag marker, release meter,
  no-ball/wide accuracy), match AI (Easy/Medium/Hard).
- Stage 4: full Laws engine (overs, extras, all dismissals incl. LBW),
  Test match (5 days, sessions, declaration, follow-on, new ball, results,
  pitch/ball wear), Quick 10/20-over modes, auto-simulate, save/resume.
- Stage 5: full menus, scoreboard/scorecard, bowling + replay cameras,
  crowd/celebration polish.
- Stage 6: signed release APK + AAB (Stage 1 APK is debug-signed).

Architecture and the full spec→stage map: `docs/ARCHITECTURE.md`.

## Controls (Stage 1)

- **Swipe** anywhere above the buttons: shot direction (up = straight,
  up-right = cover, right = point, down-right = third man, down = fine leg,
  down-left = square leg, left = midwicket, up-left = long on).
- **DEFEND / NORMAL / LOFT** buttons: shot type and power.
- **FRONT FOOT / BACK FOOT**: front foot to yorker/full balls, back foot to
  good/short balls. Wrong foot halves your timing window.
- Time the swipe as the ball reaches the bat. Desktop/editor fallback:
  arrow keys or WASD combinations.

## Build (cloud, $0)

Requires Unity 6000.3.31f1 LTS with Android Build Support (SDK/NDK/OpenJDK
bundled). Everything binary (scene, icon) is generated at build time, so a
clean text checkout builds:

```bash
# self-tests
Unity -batchmode -nographics -quit -projectPath . -buildTarget Android \
  -executeMethod FreshCricket.Editor.SelfTest.RunAll -logFile /tmp/selftest.log
# APK (scripts/build-apk.sh wraps Unity + Gradle for this VM)
bash scripts/build-apk.sh
```

APK: `Builds/FreshTestCricket-Stage1-v0.1.0.apk` (ARM64, IL2CPP, debug-signed,
landscape locked, min Android 7.1 / API 25).

Performance target: 30+ FPS on a generic mid-range Android (exact test phone
model/RAM to be confirmed). Default quality is Low (fast); Medium adds
dynamic shadows. Use the in-game FPS counter when phone-testing — no device
FPS has been measured yet.
