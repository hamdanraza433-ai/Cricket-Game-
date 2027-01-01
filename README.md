# Fresh Test Cricket

A brand-new, original Android Test cricket game in Unity 6 (C#), landscape,
stylised low-poly. Fictional teams, players and logos only — inspired by
WCC2 / Real Cricket 24 in feel only, with no copyrighted assets or content.

This is a fresh rebuild. The abandoned earlier project is not reused here.

## Stage status

- **24-stroke batting system: DONE (v0.3.0, debug-signed APK, awaiting phone test)**
  - 6 defensive, 6 grounded, 6 lofted front-foot, 6 lofted back-foot strokes,
    each with its own footwork, bat path, body/head position, contact point,
    timing window, power, launch angle, spin and rebound (docs/SHOT_SYSTEM.md).
  - DEFEND = defensive, NORMAL = grounded, LOFT+FRONT = lofted front-foot,
    LOFT+BACK = lofted back-foot; swipe direction + ball line/length/height
    select the stroke; readout shows stroke name + timing grade.
  - Suitability model: wrong stroke for the ball shrinks windows, cuts power
    and raises edge/mistime risk (documented, tested per stroke).
  - Procedural per-stroke animations (not mocap). v0.2.1 swipe fix and
    diagnostics preserved; version label now v0.3.0.
- **Stage 2 — Fielding & Running: DONE (v0.2.1)**
  - Open-field batting practice vs the seeded bowler (nets cage removed).
  - 11 automatic fielders with Attacking / Balanced / Defensive presets
    (selectable in menu, changeable between balls; fielders visibly move).
    Named Test positions: slips/gully in Attacking, boundary riders in Defensive.
  - Nearest fielder by time-to-intercept chases, picks up and throws to the
    correct end (the end whose incoming batter is furthest from safety;
    keeper/bowler back up). Throws can break the stumps for run-outs, judged
    on actual batter positions (dead tie = safe).
  - Catches: outfield catch window 1.35 m / 0.25-2.6 m airborne after 0.65 s
    reaction; keeper/slip edge catches by a documented distance/speed chance
    formula — drops only happen through that formula.
  - RUN / CANCEL RUN buttons: both batters run the 17.68 m crease-to-crease,
    queue extra runs, cancel sends them back, strike swaps on odd runs.
    Boundary 4 (after bounce) / 6 (on the full) from trajectory; boundary
    allowance replaces runs run, never double-counted. Practice score HUD
    (runs/wickets/balls/last ball) — this is NOT full Laws yet.
  - Swipe bug fix from Stage 1 phone test ("batsman hilta hi nahi"): swipes
    are now detected in any state and the shot animation plays immediately;
    timing is measured at threshold crossing minus 40 ms allowance, threshold
    lowered to 3.5% of screen height, on-screen SWIPE indicator shows input
    registering. Swings >350 ms before contact are practice swings.
  - Fielder animations: idle, chase, pick up, throw, catch, celebration.
    Synthesized throw/catch/celebration sounds added.
- **Stage 1 — Batting nets: DONE (v0.1.0)**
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

- Stage 3: player bowling (delivery pick, drag marker, release meter,
  no-ball/wide accuracy), match AI (Easy/Medium/Hard).
- Stage 4: full Laws engine (overs, extras, all dismissals incl. LBW),
  Test match (5 days, sessions, declaration, follow-on, new ball, results,
  pitch/ball wear), Quick 10/20-over modes, auto-simulate, save/resume.
- Stage 5: full menus, scoreboard/scorecard, bowling + replay cameras,
  crowd/celebration polish.
- Stage 6: signed release APK + AAB (Stage 1 APK is debug-signed).

Architecture and the full spec→stage map: `docs/ARCHITECTURE.md`.

## v0.2.1 swipe fix

User phone report on v0.2.0: batsman still did not move on swipe. Causes found:
huge swipe-exclusion zones covered the natural thumb area, fast swipes with a
coalesced Began phase had no track, and input was polled last in Update.
v0.2.1: swipes fire from anywhere except exact button rectangles, fast
Began->Ended swipes fire on final position, missing tracks recover from
deltaPosition, a second IMGUI event path feeds the same processor with
de-duplication, input is polled first, shot swing is bigger/longer (0.75 s),
and the HUD shows version + live touch/swipe diagnostics for screenshots.

## Controls (v0.3.0)

- **Swipe** anywhere above the buttons: shot direction (up = straight,
  up-right = cover, right = point, down-right = third man, down = fine leg,
  down-left = square leg, left = midwicket, up-left = long on).
- **DEFEND / NORMAL / LOFT** + **FRONT/BACK FOOT** select the stroke
  category (defensive / grounded / lofted front / lofted back); swipe
  direction picks the stroke — see docs/SHOT_SYSTEM.md. Readout names it.
- **FRONT FOOT / BACK FOOT**: front foot to yorker/full balls, back foot to
  good/short balls. Wrong foot halves your timing window.
- Time the swipe as the ball reaches the bat. The batsman swings as soon as
  you swipe; a SWIPE indicator confirms the direction registered.
- **RUN / CANCEL RUN** after contact: run between wickets / send batters back.
- **FIELD** button (top right) cycles Attacking/Balanced/Defensive between balls.
- Desktop/editor fallback: arrow keys/WASD = swipe, R = run, C = cancel.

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

APK: `Builds/FreshTestCricket-v0.3.0.apk` (ARM64, IL2CPP, debug-signed,
landscape locked, min Android 7.1 / API 25).

Performance target: 30+ FPS on a generic mid-range Android (exact test phone
model/RAM to be confirmed). Default quality is Low (fast); Medium adds
dynamic shadows. Use the in-game FPS counter when phone-testing — no device
FPS has been measured yet.
