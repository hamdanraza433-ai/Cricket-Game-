# v3.2.0 Plan — ownership cycle: validation, bug hunt, soak depth, perf

Date: 2026-12-28. Branch `upgrade/6-systems`, from v3.1.0/code31 (92537b9).
Test Cricket only, $0, free/licensed assets only, mechanics preserved,
no device/FPS claims. Quality over features; no architecture change —
the pure-engine + presentation split is sound and stays.

## Headless validation (baseline, before changes)

Entry points found: `Assets/Editor/BuildScript.cs` (`SelfTest`,
`BuildAndroid`, `ScreenshotsV310`, `ProfileV310`, `GenerateScene`),
`scripts/build-apk.sh` (Unity IL2CPP export + Gradle assembleRelease),
`Assets/Scripts/Core/AutoTest.cs` (in-player `-tc-autotest` harness),
`Assets/Tests/EditMode/MatchEngineTests.cs`.

Command (Unity 6000.3.31f1, matches ProjectVersion.txt):
`Unity -batchmode -nographics -quit -projectPath ~/workspace/test-cricket
-executeMethod TestCricket.Editor.BuildScript.SelfTest -logFile <log>`
(with `UNITY_NO_AUTH_BROKER=1 UNITY_INSECURE_STORAGE=1`, proxies unset —
see scripts/build-apk.sh).

Baseline result: **SELFTEST_RESULT pass=276 fail=0**, exit 0, zero
`error CS` (cached compile; a later fresh compile surfaced 110
CS0618 obsolete-API warnings — fixed in this cycle, see B5/commit
09b9964), no missing-script markers in Main.unity,
ProjectSettings bundleVersion 3.1.0 / AndroidBundleVersionCode 31
consistent with BuildScript.ConfigurePlayer. Only log noise: the
intentional corrupt-save probe (`Mode save load failed ... JSON parse
error`) inside an existing PASS test.

## Audit findings (weakest first, with evidence)

### B1 State leak: weather overs survive into the next match
`TestMatch.Start()` resets day/session/balls/follow-on but not
`OversLostToWeather` (declared mid-class, TestMatch.cs:255). A second
match in the same session inherits the previous match's rain total in
the result/weather text. Fix: reset in Start + regression test.

### B2 Corrupt-save crashes (save corruption)
`SaveManager.Load` only checks `innings != null && Length > 0`.
`TestMatch.FromSave` / `InningsSaveData.ToRecord` then dereference
`batters`/`bowlers` without null/length checks and trust
`striker/nonStriker/currentBowler/currentIndex/format/day/session`
verbatim — a hand-edited or partially-written save (striker=99,
batters=null, currentIndex=9) crashes on resume or on the next
`ApplyBall` (Batters[99]). Fix: sanitize/clamp every field in
FromSave/ToRecord; reject saves with no usable innings. Tests feed
deliberately corrupt saves.
Also `SaveManager.Delete` leaves the `.tmp` file behind
(ModeSaveManager.Delete already removes it — inconsistency).

### B3 NaN / invalid-input holes in pure decision + physics code
- `DecisionEngine.Lbw`: NaN impact/stump coordinates make every
  comparison false and fall through to **Out**. Only pitchingX may be
  NaN (full toss). Fix: NaN guard → not out.
- `DecisionEngine.DismissalPossible(None, None)` returns true.
- `BallPhysics.Step(dt<=0/NaN)` and `Launch` with NaN velocity:
  ball stays Active forever (never settles) — a stuck live ball.
  `SolveToBounce` with speed<=0 produces inf/NaN velocity.
- `GameplayDepth.Clamp01(NaN)` returns NaN, poisoning every
  probability that flows through it. Fix centrally.
- `MatchEngine.ApplyBall(null)` NRE; negative `Runs` corrupts score;
  `Wicket=true, HowOut=None` credits the bowler. Guard all three.

### B4 Unbounded display list
`MatchEngine.ThisOver` grows without bound under repeated wides/
no-balls (never cleared until a legal over completes) and is joined
into HUD text. Cap at the last 32 symbols (display only; scoring
unaffected). WagonWheel/PitchMap are bounded by the 450-over match
cap and stay as-is.

### B5 Per-frame hot-path waste
- `UIManager.Update` calls `GetComponent<RectTransform>()` every
  frame for player-card and wipe panels; `SetMeter` (called from
  GameController during live ball/meter) does the same. Cache
  RectTransforms at build time.
- `PlayerRig.Update` detail-LOD check calls `Camera.main`
  (tag search) every 0.35s **per rig** (~15 rigs). Cache one static
  camera reference, re-resolve only when null (Unity fake-null safe).
- `MatchEngine.PickNextBowler` allocates a new int[] every over.
  Static readonly pool.

### B6 Test depth gaps (the real weakest system)
276 tests exist but soak coverage is thin: one Quick soak (12 seeds,
always 4 innings, no follow-on/declaration/rain paths forced), one
Full soak (single seed, wickets on a fixed cadence, never declares,
never takes new ball, no save-resume equivalence). No tests for:
tie via 4th-innings all-out level, innings win margins, declaration
timing edges, rain exhausting a match to a draw, new-ball
availability window, tail batting (9/10/11 partnerships), session
break sequence across a full day, mid-over save→resume→continue
equivalence vs uninterrupted play, DRS review-retained matrix,
AI declare/follow-on boundary values, multi-seed Full Tests with
follow-on both enforced and declined. v3.2.0 adds these to the
existing self-test system (same Check() harness, deterministic LCG
seeds — no fake tests, every check asserts real state).

## Proposed fixes (commit per system)

1. `docs: V32 plan` (+ README/RELEASES index already in tree).
2. Engine/state hardening: B1+B2+B4 + tests.
3. Decision/physics/depth input guards: B3 + tests.
4. Perf hot paths: B5 (no behaviour change).
5. Soak/edge test expansion: B6 (multi-seed Full/Quick/Custom,
   follow-on both ways, declaration, tie, innings win, rain draw,
   new ball, tail, sessions, save-resume equivalence, DRS matrix,
   AI boundaries, bounded-state assertions).
6. Screenshots `docs/screenshots/v320-*.png` via new
   `ScreenshotsV320` harness (clone of V310 angles), inspected.
7. Release: version 3.2.0/code32 (ProjectSettings + BuildScript +
   build-apk.sh), APK headless, aapt2/apksigner verify, v3.1 APK →
   releases-archive/, README + RELEASES.md updated, GitHub push via
   snapshot-push flow.

## Architectural note
No major issue found. GameController (4170 lines) is large but the
pure cores (MatchEngine/TestMatch/Decision/DRS/GameplayDepth/
Tactics) are properly separated and testable; splitting
GameController now would be risk without user-visible gain — deferred,
documented here per instructions.

## Honest limits
Headless only: compile/self-test/screenshots/APK badging verified on
this VM. No physical-device run, no FPS/memory numbers claimed.
