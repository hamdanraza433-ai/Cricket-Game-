using System;
using FreshCricket.Ball;
using FreshCricket.Batting;
using FreshCricket.Core;
using FreshCricket.Fielding;
using UnityEditor;
using UnityEngine;

namespace FreshCricket.Editor
{
    /// <summary>Headless logic tests. Run: -executeMethod FreshCricket.Editor.SelfTest.RunAll</summary>
    public static class SelfTest
    {
        private static int _pass, _fail;

        private static void Check(bool cond, string name)
        {
            if (cond) _pass++;
            else { _fail++; Debug.LogError("SELFTEST FAIL: " + name); }
        }

        private static void Near(float a, float b, float eps, string name)
        {
            Check(Mathf.Abs(a - b) <= eps, name + " (" + a + " vs " + b + ")");
        }

        public static void RunAll()
        {
            _pass = _fail = 0;

            // --- Scale constants (spec) ---
            Near(CricketScale.PitchLength, 20.12f, 0.001f, "pitch 20.12");
            Near(CricketScale.StumpHeight, 0.71f, 0.001f, "stumps 0.71 high");
            Near(CricketScale.StumpWidth, 0.23f, 0.001f, "stumps 0.23 wide");
            Near(CricketScale.CreaseFromStumps, 1.22f, 0.001f, "crease 1.22");
            Near(CricketScale.BallRadius, 0.036f, 0.0005f, "ball radius 0.036");
            Check(CricketScale.BoundaryRadius >= 65f && CricketScale.BoundaryRadius <= 75f,
                  "boundary inside 65-75");

            // --- Delivery generation: ranges, bands, determinism over 600 balls ---
            int yorker = 0, full = 0, good = 0, shortB = 0, pace = 0, spin = 0;
            bool speedsOk = true, lengthsOk = true, bounceOk = true, contactOk = true;
            for (int i = 0; i < 600; i++)
            {
                var spec = DeliveryGenerator.Generate(12345, i);
                if (spec.IsSpin)
                {
                    spin++;
                    if (spec.SpeedKmh < 75f || spec.SpeedKmh > 95f) speedsOk = false;
                }
                else
                {
                    pace++;
                    if (spec.SpeedKmh < 120f || spec.SpeedKmh > 145f) speedsOk = false;
                }
                if (spec.LengthFromStumps < 0f || spec.LengthFromStumps > 11f) lengthsOk = false;
                switch (spec.Band)
                {
                    case LengthBand.Yorker: yorker++; break;
                    case LengthBand.Full: full++; break;
                    case LengthBand.Good: good++; break;
                    default: shortB++; break;
                }
                var traj = new BallTrajectory(spec);
                var atBounce = traj.PositionAt(traj.TimeToBounce);
                if (Mathf.Abs(atBounce.z - spec.LengthFromStumps) > 0.05f ||
                    atBounce.y > CricketScale.BallRadius + 0.02f) bounceOk = false;
                if (traj.TimeToContact <= 0f || traj.TimeToContact >= traj.TimeToStumps ||
                    Mathf.Abs(traj.ContactPos.z - CricketScale.ContactZ) > 0.05f) contactOk = false;
                if (traj.ContactPos.y < CricketScale.BallRadius) contactOk = false;
            }
            Check(speedsOk, "speeds pace 120-145 / spin 75-95");
            Check(lengthsOk, "lengths within 0-11 m");
            Check(bounceOk, "bounce point matches length band position");
            Check(contactOk, "contact plane reached after bounce, above ground");
            Check(yorker > 20 && full > 60 && good > 60 && shortB > 30,
                  "all length bands sampled y=" + yorker + " f=" + full + " g=" + good + " s=" + shortB);
            Check(pace > 300 && spin > 100, "pace+spin mix pace=" + pace + " spin=" + spin);

            // Determinism: same seed+index -> identical spec and trajectory samples.
            var a = DeliveryGenerator.Generate(999, 42);
            var b = DeliveryGenerator.Generate(999, 42);
            Check(a.SpeedKmh == b.SpeedKmh && a.LengthFromStumps == b.LengthFromStumps &&
                  a.Type == b.Type && a.LineX == b.LineX, "generator deterministic");
            var ta = new BallTrajectory(a);
            var tb = new BallTrajectory(b);
            bool trajSame = true;
            for (int i = 0; i <= 20; i++)
            {
                float t = ta.TimeToStumps * i / 20f;
                if (Vector3.Distance(ta.PositionAt(t), tb.PositionAt(t)) > 0.0001f) trajSame = false;
            }
            Check(trajSame, "trajectory deterministic");

            // Swing/seam/spin actually move the ball sideways.
            var swingSpec = new DeliverySpec
            {
                Type = DeliveryType.Outswing, IsSpin = false, SpeedKmh = 140f,
                LengthFromStumps = 6.5f, LineX = 0.3f, SwingMetres = 0.35f, DeviationMetres = 0.05f,
            };
            var swingTraj = new BallTrajectory(swingSpec);
            Check(swingTraj.PositionAt(swingTraj.TimeToBounce * 0.5f).x <
                  swingTraj.BouncePos.x - 0.05f, "outswing curves late towards off side");
            var spinSpec = new DeliverySpec
            {
                Type = DeliveryType.LegBreak, IsSpin = true, SpeedKmh = 85f,
                LengthFromStumps = 5f, LineX = 0.1f, SwingMetres = 0f, DeviationMetres = 0.3f,
            };
            var spinTraj = new BallTrajectory(spinSpec);
            Check(spinTraj.StumpPos.x > spinSpec.LineX + 0.2f, "leg break deviates after bounce");

            // --- Timing windows ---
            Check(BattingModel.Grade(0f, true) == TimingGrade.Perfect, "0ms perfect");
            Check(BattingModel.Grade(40f, true) == TimingGrade.Perfect, "+40 perfect edge");
            Check(BattingModel.Grade(-40f, true) == TimingGrade.Perfect, "-40 perfect edge");
            Check(BattingModel.Grade(41f, true) == TimingGrade.Good, "+41 good");
            Check(BattingModel.Grade(90f, true) == TimingGrade.Good, "+90 good edge");
            Check(BattingModel.Grade(91f, true) == TimingGrade.Late, "+91 late");
            Check(BattingModel.Grade(-91f, true) == TimingGrade.Early, "-91 early");
            Check(BattingModel.Grade(160f, true) == TimingGrade.Late, "+160 late edge");
            Check(BattingModel.Grade(161f, true) == TimingGrade.Miss, "+161 miss");
            Check(BattingModel.Grade(-400f, true) == TimingGrade.Miss, "-400 miss");
            // Wrong foot halves windows.
            Check(BattingModel.Grade(20f, false) == TimingGrade.Perfect, "wrong foot +20 perfect");
            Check(BattingModel.Grade(21f, false) == TimingGrade.Good, "wrong foot +21 good");
            Check(BattingModel.Grade(45f, false) == TimingGrade.Good, "wrong foot +45 good edge");
            Check(BattingModel.Grade(46f, false) == TimingGrade.Late, "wrong foot +46 late");
            Check(BattingModel.Grade(80f, false) == TimingGrade.Late, "wrong foot +80 late edge");
            Check(BattingModel.Grade(81f, false) == TimingGrade.Miss, "wrong foot +81 miss");
            Check(BattingModel.CorrectFootFor(LengthBand.Yorker) == Footwork.FrontFoot, "yorker front foot");
            Check(BattingModel.CorrectFootFor(LengthBand.Full) == Footwork.FrontFoot, "full front foot");
            Check(BattingModel.CorrectFootFor(LengthBand.Good) == Footwork.BackFoot, "good back foot");
            Check(BattingModel.CorrectFootFor(LengthBand.Short) == Footwork.BackFoot, "short back foot");

            // Power mapping.
            Near(BattingModel.PowerFor(ShotType.Loft), 1f, 0.001f, "loft 100%");
            Near(BattingModel.PowerFor(ShotType.Normal), 0.75f, 0.001f, "normal 75%");
            Near(BattingModel.PowerFor(ShotType.Defend), 0.40f, 0.001f, "defend 40%");

            // Edge probability bounds + ordering.
            Check(BattingModel.EdgeProbability(TimingGrade.Perfect, ShotType.Loft, true) == 0f,
                  "perfect never edges");
            Check(BattingModel.EdgeProbability(TimingGrade.Miss, ShotType.Normal, true) == 0f,
                  "clean miss never edges");
            float eGood = BattingModel.EdgeProbability(TimingGrade.Good, ShotType.Normal, true);
            float eLate = BattingModel.EdgeProbability(TimingGrade.Late, ShotType.Normal, true);
            Check(eGood > 0f && eLate > eGood && eLate < 0.5f, "edge prob grows with poor timing");
            Check(BattingModel.EdgeProbability(TimingGrade.Late, ShotType.Loft, false) <= 1f,
                  "edge prob clamped");

            // --- 8 swipe directions ---
            Check(BattingModel.DirectionFromSwipe(0f, 1f) == ShotDirection.Straight, "swipe up straight");
            Check(BattingModel.DirectionFromSwipe(1f, 1f) == ShotDirection.Cover, "swipe up-right cover");
            Check(BattingModel.DirectionFromSwipe(1f, 0f) == ShotDirection.Point, "swipe right point");
            Check(BattingModel.DirectionFromSwipe(1f, -1f) == ShotDirection.ThirdMan, "swipe down-right third man");
            Check(BattingModel.DirectionFromSwipe(0f, -1f) == ShotDirection.FineLeg, "swipe down fine leg");
            Check(BattingModel.DirectionFromSwipe(-1f, -1f) == ShotDirection.SquareLeg, "swipe down-left square leg");
            Check(BattingModel.DirectionFromSwipe(-1f, 0f) == ShotDirection.Midwicket, "swipe left midwicket");
            Check(BattingModel.DirectionFromSwipe(-1f, 1f) == ShotDirection.LongOn, "swipe up-left long on");
            bool dirsOk = true;
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (ShotDirection d in Enum.GetValues(typeof(ShotDirection)))
            {
                var v = BattingModel.DirectionVector(d);
                if (Mathf.Abs(v.magnitude - 1f) > 0.01f || Mathf.Abs(v.y) > 0.001f) dirsOk = false;
                seen.Add(Mathf.RoundToInt(v.x * 100f) + "," + Mathf.RoundToInt(v.z * 100f));
            }
            Check(dirsOk && seen.Count == 8, "8 distinct unit ground directions");

            // Shot resolution: perfect loft carries far, defend drops short, miss = no contact.
            var loft = BattingModel.Resolve(ShotDirection.Straight, ShotType.Loft, Footwork.FrontFoot,
                                            LengthBand.Full, 0f, 5);
            Check(!loft.Edged && loft.ExitVelocity.magnitude > 30f, "perfect loft exit speed high");
            var defend = BattingModel.Resolve(ShotDirection.Straight, ShotType.Defend, Footwork.FrontFoot,
                                              LengthBand.Full, 0f, 5);
            Check(defend.ExitVelocity.magnitude < loft.ExitVelocity.magnitude * 0.65f,
                  "defend much softer than loft");
            var miss = BattingModel.Resolve(ShotDirection.Cover, ShotType.Normal, Footwork.FrontFoot,
                                            LengthBand.Full, 300f, 5);
            Check(miss.Grade == TimingGrade.Miss && miss.ExitVelocity == Vector3.zero, "miss = no contact");
            int edges = 0;
            for (int i = 0; i < 400; i++)
            {
                var r = BattingModel.Resolve(ShotDirection.Cover, ShotType.Normal, Footwork.BackFoot,
                                             LengthBand.Full, 70f, i * 13 + 1); // Late with halved window
                if (r.Edged) edges++;
            }
            Check(edges > 20 && edges < 220, "late+wrong-foot edges sometimes (" + edges + "/400)");


            // --- Stage 2: swipe input through the real processor (phone bug fix) ---
            // Simulated touch stream: down -> moves -> up, with timestamps.
            float H = 1080f; // landscape phone height px
            Check(SwipeInput.ThresholdPixels(H) < 50f, "swipe threshold phone-friendly");
            {
                var sw = new SwipeInput();
                SwipeInput.SwipeEvent ev;
                sw.PointerDown(1, new Vector2(960f, 300f), 10.00f);
                bool early = sw.PointerMove(1, new Vector2(965f, 320f), 10.03f, H, out ev);
                bool fired = sw.PointerMove(1, new Vector2(975f, 420f), 10.08f, H, out ev);
                float crossAt = ev.CrossTime;
                bool again = sw.PointerMove(1, new Vector2(980f, 520f), 10.12f, H, out ev);
                sw.PointerUp(1);
                Check(!early && fired && !again, "swipe fires once at threshold crossing");
                Check(ev.Direction == ShotDirection.Straight, "simulated swipe up = straight");
                Near(crossAt, 10.08f, 0.001f, "crossing time recorded");
            }
            {
                // All 8 directions via simulated streams.
                var dirs = new[]
                {
                    new Vector2(0f, 200f), new Vector2(150f, 150f), new Vector2(200f, 0f),
                    new Vector2(150f, -150f), new Vector2(0f, -200f), new Vector2(-150f, -150f),
                    new Vector2(-200f, 0f), new Vector2(-150f, 150f),
                };
                var expect = new[]
                {
                    ShotDirection.Straight, ShotDirection.Cover, ShotDirection.Point,
                    ShotDirection.ThirdMan, ShotDirection.FineLeg, ShotDirection.SquareLeg,
                    ShotDirection.Midwicket, ShotDirection.LongOn,
                };
                bool allOk = true;
                for (int i = 0; i < 8; i++)
                {
                    var sw = new SwipeInput();
                    SwipeInput.SwipeEvent ev;
                    sw.PointerDown(7, new Vector2(960f, 540f), 20f);
                    if (!sw.PointerMove(7, new Vector2(960f, 540f) + dirs[i], 20.07f, H, out ev)
                        || ev.Direction != expect[i]) allOk = false;
                    sw.PointerUp(7);
                }
                Check(allOk, "simulated swipes cover all 8 directions");
            }
            {
                // Timing through processor: contact at t=30.000. Crossing at +40ms
                // allowance point grades Perfect; early/late streams grade Early/Late.
                var sw = new SwipeInput();
                SwipeInput.SwipeEvent ev;
                sw.PointerDown(2, new Vector2(500f, 300f), 29.96f);
                sw.PointerMove(2, new Vector2(500f, 430f), 30.04f, H, out ev);
                float errPerfect = SwipeInput.TimingErrorMs(ev, 30.0f);
                Check(BattingModel.Grade(errPerfect, true) == TimingGrade.Perfect,
                      "swipe crossing at contact+allowance = Perfect (" + errPerfect + "ms)");
                Check(!SwipeInput.IsPracticeSwing(ev, 30.0f), "well-timed swipe is not practice");
                sw.PointerDown(3, new Vector2(500f, 300f), 29.80f);
                sw.PointerMove(3, new Vector2(500f, 430f), 29.90f, H, out ev);
                float errEarly = SwipeInput.TimingErrorMs(ev, 30.0f);
                Check(BattingModel.Grade(errEarly, true) == TimingGrade.Early,
                      "early swipe stream grades Early (" + errEarly + "ms)");
                sw.PointerDown(4, new Vector2(500f, 300f), 30.06f);
                sw.PointerMove(4, new Vector2(500f, 430f), 30.14f, H, out ev);
                float errLate = SwipeInput.TimingErrorMs(ev, 30.0f);
                Check(BattingModel.Grade(errLate, true) == TimingGrade.Late,
                      "late swipe stream grades Late (" + errLate + "ms)");
                // Run-up swipe (1 s before contact): fires (animation) but is practice.
                sw.PointerDown(5, new Vector2(500f, 300f), 28.95f);
                bool firedRunUp = sw.PointerMove(5, new Vector2(500f, 430f), 29.0f, H, out ev);
                Check(firedRunUp && SwipeInput.IsPracticeSwing(ev, 30.0f),
                      "run-up swipe fires as practice swing, not discarded");
                // Excluded start (on a button) never fires; tiny movement never fires.
                sw.PointerDown(6, new Vector2(500f, 60f), 31f, excluded: true);
                Check(!sw.PointerMove(6, new Vector2(500f, 300f), 31.1f, H, out ev),
                      "swipe starting on button excluded");
                sw.PointerDown(8, new Vector2(500f, 500f), 32f);
                Check(!sw.PointerMove(8, new Vector2(505f, 512f), 32.2f, H, out ev),
                      "tiny movement is not a swipe");
            }

            {
                // --- v0.2.1: phone swipe still dead — regression tests ---
                // Fast swipe: Began -> Ended, NO Moved in between.
                var sw = new SwipeInput();
                SwipeInput.SwipeEvent ev;
                sw.PointerDown(11, new Vector2(1500f, 200f), 40.00f);
                bool fastFired = sw.PointerMove(11, new Vector2(1500f, 420f), 40.05f, H, out ev);
                sw.PointerUp(11);
                Check(fastFired && ev.Direction == ShotDirection.Straight,
                      "fast Began->Ended swipe (no Moved) fires");
                // Same-frame swipe: down and final position in one frame.
                sw.PointerDown(12, new Vector2(960f, 300f), 41.00f);
                Check(sw.PointerMove(12, new Vector2(960f, 480f), 41.00f, H, out ev),
                      "same-frame swipe fires");
                sw.PointerUp(12);
                // Swipe starting in the OLD exclusion zones (bottom strip /
                // right-bottom thumb area) must fire now.
                sw.PointerDown(13, new Vector2(1700f, 60f), 42.00f); // bottom-right
                Check(sw.PointerMove(13, new Vector2(1700f, 320f), 42.08f, H, out ev),
                      "swipe from bottom-right thumb area fires");
                sw.PointerUp(13);
                sw.PointerDown(14, new Vector2(960f, 40f), 43.00f); // bottom strip
                Check(sw.PointerMove(14, new Vector2(960f, 300f), 43.08f, H, out ev),
                      "swipe from bottom strip fires");
                sw.PointerUp(14);
                // Only exact button rects exclude (GUI space, y down).
                var btnRects = new System.Collections.Generic.List<Rect>
                {
                    new Rect(1600f, 950f, 250f, 87f), // e.g. BACK FOOT button
                };
                Check(SwipeInput.IsInsideAny(new Vector2(1700f, 990f), btnRects),
                      "point on button rect excluded");
                Check(!SwipeInput.IsInsideAny(new Vector2(1700f, 900f), btnRects),
                      "point just above button NOT excluded");
                Check(!SwipeInput.IsInsideAny(new Vector2(960f, 540f), btnRects),
                      "screen centre NOT excluded");
                // Track recovery: Began never observed, first sighting is Moved
                // with delta — EnsureTrack reconstructs start, swipe fires.
                var sw2 = new SwipeInput();
                sw2.EnsureTrack(21, new Vector2(960f, 380f), new Vector2(0f, 80f), 44.00f);
                Check(sw2.HasTrack(21), "recovered track exists");
                Check(sw2.PointerMove(21, new Vector2(960f, 460f), 44.03f, H, out ev)
                      && ev.Direction == ShotDirection.Straight,
                      "recovered-track swipe fires");
                // Dedupe gate: parallel paths, one physical swipe = one fire.
                var gate = new SwipeGate();
                Check(gate.TryFire(50.00f), "gate: first path fires");
                Check(!gate.TryFire(50.05f), "gate: parallel path deduped");
                Check(!gate.TryFire(50.20f), "gate: still inside window deduped");
                Check(gate.TryFire(50.35f), "gate: next real swipe fires");
                Check(SwipeInput.ThresholdPixels(H) <= 30f,
                      "threshold short-flick friendly (" + SwipeInput.ThresholdPixels(H) + "px)");
            }

            // --- Stage 2: field presets ---
            foreach (FieldPreset preset in Enum.GetValues(typeof(FieldPreset)))
            {
                var pos = FieldingModel.Preset(preset);
                Check(pos.Length == 11, preset + " has 11 fielders");
                bool inside = true;
                var names = new System.Collections.Generic.HashSet<string>();
                foreach (var fp in pos)
                {
                    float d = Vector2.Distance(new Vector2(fp.Pos.x, fp.Pos.z),
                                               new Vector2(0f, CricketScale.PitchLength / 2f));
                    if (d >= CricketScale.BoundaryRadius) inside = false;
                    names.Add(fp.Name);
                }
                Check(inside, preset + " all fielders inside 68m boundary");
                Check(names.Count == 11 && pos[0].Name == "Bowler" && pos[1].Name == "Keeper",
                      preset + " named positions incl bowler+keeper");
            }
            Check(FieldingModel.CloseCatcherCount(FieldPreset.Attacking) >
                  FieldingModel.CloseCatcherCount(FieldPreset.Defensive),
                  "attacking has more close catchers than defensive");
            Check(FieldingModel.CloseCatcherCount(FieldPreset.Attacking) >= 3,
                  "attacking has slips+gully");

            // --- Stage 2: chaser selection by time-to-intercept ---
            {
                // Ball moving towards the farther fielder: he intercepts sooner
                // than the nearer fielder behind the ball.
                var fielders = new[]
                {
                    new Vector3(0f, 0f, 10f),   // near ball start, behind it
                    new Vector3(30f, 0f, 10f),  // far, ball heading to him
                };
                int chaser = FieldingModel.ChooseChaser(fielders, new Vector3(4f, 0f, 10f),
                                                        new Vector3(18f, 0f, 0f));
                Check(chaser == 1, "chaser chosen by intercept time, not raw distance");
                float tNear = FieldingModel.TimeToIntercept(fielders[0], new Vector3(4f, 0f, 10f),
                                                            new Vector3(18f, 0f, 0f));
                float tFar = FieldingModel.TimeToIntercept(fielders[1], new Vector3(4f, 0f, 10f),
                                                           new Vector3(18f, 0f, 0f));
                Check(tFar < tNear, "intercept times ordered correctly");
                // Stationary ball: closest wins.
                int chaser2 = FieldingModel.ChooseChaser(fielders, new Vector3(6f, 0f, 10f),
                                                         Vector3.zero);
                Check(chaser2 == 0, "stationary ball: nearest fielder chases");
            }

            // --- Stage 2: throw target end ---
            {
                float near = FieldingModel.CreaseZ(PitchEnd.BatterEnd);   // 1.22
                float far = FieldingModel.CreaseZ(PitchEnd.BowlerEnd);    // 18.90
                // A running to far end barely started, B nearly home: throw far.
                Check(FieldingModel.ChooseThrowEnd(true, 3f, PitchEnd.BowlerEnd,
                                                   2f, PitchEnd.BatterEnd) == PitchEnd.BowlerEnd,
                      "throw to end of batter furthest from safety");
                // Reverse: B far from home.
                Check(FieldingModel.ChooseThrowEnd(true, 17f, PitchEnd.BowlerEnd,
                                                   14f, PitchEnd.BatterEnd) == PitchEnd.BatterEnd,
                      "throw target flips with vulnerability");
                // Nobody running: return to keeper.
                Check(FieldingModel.ChooseThrowEnd(false, near, PitchEnd.BowlerEnd,
                                                   far, PitchEnd.BatterEnd) == PitchEnd.BatterEnd,
                      "no run: ball returned to keeper end");
                Check(FieldingModel.IsSafeAtEnd(near, PitchEnd.BatterEnd)
                      && !FieldingModel.IsSafeAtEnd(near + 0.5f, PitchEnd.BatterEnd)
                      && FieldingModel.IsSafeAtEnd(far, PitchEnd.BowlerEnd)
                      && !FieldingModel.IsSafeAtEnd(far - 0.5f, PitchEnd.BowlerEnd),
                      "crease safety boundaries exact");
            }

            // --- Stage 2: run-out timing margins ---
            Check(FieldingModel.IsRunOut(2.00f, 2.30f), "throw beats batter = run out");
            Check(!FieldingModel.IsRunOut(2.30f, 2.00f), "batter beats throw = safe");
            Check(!FieldingModel.IsRunOut(2.15f, 2.15f), "dead tie = safe");
            Near(FieldingModel.RunDistance, 17.68f, 0.01f, "run distance 17.68m from scale");
            Check(FieldingModel.TimeToSafety(10f, PitchEnd.BowlerEnd) > 1.2f
                  && FieldingModel.TimeToSafety(18.95f, PitchEnd.BowlerEnd) == 0f,
                  "time to safety from mid-pitch / already safe");

            // --- Stage 2: boundary 4 vs 6 ---
            Check(FieldingModel.BoundaryRuns(67.9f, true) == 0, "inside rope = no boundary");
            Check(FieldingModel.BoundaryRuns(68f, true) == 4, "crossing after bounce = four");
            Check(FieldingModel.BoundaryRuns(70f, false) == 6, "crossing on full = six");

            // --- Stage 2: strike swap + running pair ---
            Check(FieldingModel.StrikerIsAAfterRuns(true, 1) == false, "1 run swaps strike");
            Check(FieldingModel.StrikerIsAAfterRuns(true, 2) == true, "2 runs keeps strike");
            Check(FieldingModel.StrikerIsAAfterRuns(true, 3) == false, "3 runs swaps strike");
            {
                var pair = new RunnerPair();
                pair.ResetForBall(true);
                pair.PressRun();
                int completed = 0;
                for (int i = 0; i < 400 && pair.Running; i++)
                    if (pair.Update(0.05f)) completed++;
                Check(completed == 1 && pair.CompletedThisBall == 1 && !pair.StrikerIsA,
                      "one run completes, strike swaps");
                Near(pair.PosA, FieldingModel.CreaseZ(PitchEnd.BowlerEnd), 0.01f,
                     "runner grounds beyond far crease");
                // Queue a second run mid-leg: two complete, strike back.
                pair.ResetForBall(true);
                pair.PressRun();
                pair.Update(0.5f);
                pair.PressRun(); // queue
                completed = 0;
                for (int i = 0; i < 800 && pair.Running; i++)
                    if (pair.Update(0.05f)) completed++;
                Check(completed == 2 && pair.StrikerIsA, "queued second run completes");
                // Cancel mid-run: both return, no run, strike unchanged.
                pair.ResetForBall(true);
                pair.PressRun();
                for (int i = 0; i < 20; i++) pair.Update(0.05f);
                float midA = pair.PosA;
                pair.PressCancel();
                for (int i = 0; i < 400 && pair.Running; i++) pair.Update(0.05f);
                Check(midA > 4f && pair.CompletedThisBall == 0 && pair.StrikerIsA
                      && Mathf.Abs(pair.PosA - FieldingModel.CreaseZ(PitchEnd.BatterEnd)) < 0.01f,
                      "cancel reverses batters, no run counts");
            }

            // --- Stage 2: catch window + edge model ---
            Check(FieldingModel.CanCatch(1.35f, 2.6f, false), "catch at radius/height edge");
            Check(!FieldingModel.CanCatch(1.36f, 1.5f, false), "outside catch radius = no catch");
            Check(!FieldingModel.CanCatch(0.5f, 2.61f, false), "above catch height = no catch");
            Check(!FieldingModel.CanCatch(0.5f, 1.5f, true), "bounced ball cannot be caught");
            Check(!FieldingModel.CanCatch(0.5f, 0.1f, false), "below catch height = no catch");
            float edgeClose = FieldingModel.EdgeCatchChance(0.3f, 8f);
            float edgeFar = FieldingModel.EdgeCatchChance(1.5f, 12f);
            Check(edgeClose > 0.85f && edgeFar < edgeClose && edgeFar >= 0.05f,
                  "edge catch chance falls with distance/speed");
            int edgeCaught = 0;
            for (int i = 0; i < 400; i++)
                if (FieldingModel.RollEdgeCatch(0.8f, 9f, i * 17 + 3)) edgeCaught++;
            Check(edgeCaught > 150 && edgeCaught < 340,
                  "edge catches usually taken, sometimes dropped (" + edgeCaught + "/400)");

            // --- v0.3.0: 24-stroke batting system, every stroke individually ---
            {
                Check(StrokeSystem.All.Length == 24, "24 strokes defined");
                var names = new System.Collections.Generic.HashSet<string>();
                int[] perCat = new int[4];
                foreach (var d in StrokeSystem.All) { names.Add(d.Name); perCat[(int)d.Category]++; }
                Check(names.Count == 24, "24 unique stroke names");
                Check(perCat[0] == 6 && perCat[1] == 6 && perCat[2] == 6 && perCat[3] == 6,
                      "6 strokes per category");

                // Selection inputs that must select each stroke (docs/SHOT_SYSTEM.md).
                // id, shot, foot, direction, contactX, contactHeight, movement
                var sel = new object[][]
                {
                    new object[]{ StrokeId.ForwardDefensive, ShotType.Defend, Footwork.FrontFoot, ShotDirection.Straight, 0.1f, 0.3f, 0f },
                    new object[]{ StrokeId.BackwardDefensive, ShotType.Defend, Footwork.BackFoot, ShotDirection.Straight, 0.1f, 0.6f, 0f },
                    new object[]{ StrokeId.FrontFootSoftHands, ShotType.Defend, Footwork.FrontFoot, ShotDirection.SquareLeg, 0f, 0.3f, 0f },
                    new object[]{ StrokeId.BackFootSoftHands, ShotType.Defend, Footwork.BackFoot, ShotDirection.SquareLeg, 0f, 0.5f, 0f },
                    new object[]{ StrokeId.LateDefensive, ShotType.Defend, Footwork.BackFoot, ShotDirection.Straight, 0.2f, 0.5f, 0.3f },
                    new object[]{ StrokeId.OpenFacedBlock, ShotType.Defend, Footwork.BackFoot, ShotDirection.Point, 0.6f, 0.6f, 0f },
                    new object[]{ StrokeId.StraightDrive, ShotType.Normal, Footwork.FrontFoot, ShotDirection.Straight, 0f, 0.3f, 0f },
                    new object[]{ StrokeId.CoverDrive, ShotType.Normal, Footwork.FrontFoot, ShotDirection.Cover, 0.7f, 0.3f, 0f },
                    new object[]{ StrokeId.OffDrive, ShotType.Normal, Footwork.FrontFoot, ShotDirection.Cover, 0.2f, 0.3f, 0f },
                    new object[]{ StrokeId.OnDrive, ShotType.Normal, Footwork.FrontFoot, ShotDirection.LongOn, -0.2f, 0.3f, 0f },
                    new object[]{ StrokeId.SquareCut, ShotType.Normal, Footwork.BackFoot, ShotDirection.Point, 0.7f, 0.9f, 0f },
                    new object[]{ StrokeId.PullGrounded, ShotType.Normal, Footwork.BackFoot, ShotDirection.SquareLeg, 0f, 0.9f, 0f },
                    new object[]{ StrokeId.LoftedStraightDrive, ShotType.Loft, Footwork.FrontFoot, ShotDirection.Straight, 0f, 0.4f, 0f },
                    new object[]{ StrokeId.LoftedCoverDrive, ShotType.Loft, Footwork.FrontFoot, ShotDirection.Cover, 0.7f, 0.4f, 0f },
                    new object[]{ StrokeId.LoftedOffDrive, ShotType.Loft, Footwork.FrontFoot, ShotDirection.Cover, 0.2f, 0.4f, 0f },
                    new object[]{ StrokeId.LoftedOnDrive, ShotType.Loft, Footwork.FrontFoot, ShotDirection.LongOn, -0.2f, 0.4f, 0f },
                    new object[]{ StrokeId.LoftedFlick, ShotType.Loft, Footwork.FrontFoot, ShotDirection.Midwicket, -0.4f, 0.4f, 0f },
                    new object[]{ StrokeId.InsideOutLoftedDrive, ShotType.Loft, Footwork.FrontFoot, ShotDirection.Cover, -0.3f, 0.4f, 0f },
                    new object[]{ StrokeId.LoftedPull, ShotType.Loft, Footwork.BackFoot, ShotDirection.SquareLeg, 0f, 0.8f, 0f },
                    new object[]{ StrokeId.HookShot, ShotType.Loft, Footwork.BackFoot, ShotDirection.FineLeg, 0f, 1.4f, 0f },
                    new object[]{ StrokeId.LoftedBackFootSquareCut, ShotType.Loft, Footwork.BackFoot, ShotDirection.Point, 0.7f, 0.9f, 0f },
                    new object[]{ StrokeId.Uppercut, ShotType.Loft, Footwork.BackFoot, ShotDirection.ThirdMan, 0.7f, 1.3f, 0f },
                    new object[]{ StrokeId.LoftedBackFootPunch, ShotType.Loft, Footwork.BackFoot, ShotDirection.Straight, 0.2f, 0.8f, 0f },
                    new object[]{ StrokeId.LoftedBackFootLegSide, ShotType.Loft, Footwork.BackFoot, ShotDirection.Midwicket, -0.3f, 0.9f, 0f },
                };
                Check(sel.Length == 24, "selection table covers 24 strokes");

                foreach (var row in sel)
                {
                    var id = (StrokeId)row[0];
                    var def = StrokeSystem.Get(id);
                    var shot = (ShotType)row[1]; var foot = (Footwork)row[2];
                    var dir = (ShotDirection)row[3];
                    // Ideal ball for this stroke (midpoint of its ideal ranges).
                    var ideal = new BallContext
                    {
                        Band = def.IdealLengthMaxM < 6f ? LengthBand.Full
                             : def.IdealLengthMinM > 6f ? LengthBand.Short : LengthBand.Good,
                        LengthFromStumps = (def.IdealLengthMinM + def.IdealLengthMaxM) / 2f,
                        ContactX = (float)row[4],
                        ContactHeight = (float)row[5],
                        SpeedKmh = 140f, IsSpin = false, MovementMetres = (float)row[6]
                    };
                    // 1 selection mapping
                    Check(StrokeSystem.Select(shot, foot, dir, ideal).Id == id,
                          def.Name + ": selection mapping");
                    // 2 footwork direction matches preferred foot
                    Check(def.PreferredFoot == Footwork.FrontFoot
                              ? def.StrideForwardM > 0.25f && def.WeightShift > 0.4f
                              : def.StrideForwardM < -0.05f && def.WeightShift < -0.2f,
                          def.Name + ": footwork/weight shift");
                    // 3 pose distinctness vs every other stroke
                    float minDist = float.MaxValue;
                    foreach (var other in StrokeSystem.All)
                    {
                        if (other.Id == id) continue;
                        var sigA = def.PoseSignature(); var sigB = other.PoseSignature();
                        float sum = 0f;
                        for (int k = 0; k < sigA.Length; k++) sum += (sigA[k] - sigB[k]) * (sigA[k] - sigB[k]);
                        minDist = Mathf.Min(minDist, Mathf.Sqrt(sum));
                    }
                    Check(minDist > 12f, def.Name + ": pose distinct (min " + minDist.ToString("0") + ")");
                    // 4 timing: perfect at 0, window edge honoured
                    float suit = StrokeSystem.Suitability(def, ideal);
                    Check(StrokeSystem.GradeStroke(def, foot, ideal, 0f, suit) == TimingGrade.Perfect,
                          def.Name + ": 0ms perfect");
                    float scale = StrokeSystem.WindowScaleFor(def, foot, ideal, suit);
                    Check(StrokeSystem.GradeStroke(def, foot, ideal,
                              BattingModel.PerfectWindowMs * scale + 6f, suit) != TimingGrade.Perfect,
                          def.Name + ": perfect window edge");
                    Check(StrokeSystem.GradeStroke(def, foot, ideal, 400f, suit) == TimingGrade.Miss,
                          def.Name + ": 400ms miss");
                    // 5 suitability: right ball high, wrong ball much lower
                    var wrong = ideal;
                    if (def.IdealLengthMinM >= 5.5f)
                    { wrong.LengthFromStumps = 0.8f; wrong.ContactHeight = 0.15f; wrong.Band = LengthBand.Yorker; }
                    else
                    { wrong.LengthFromStumps = 10.5f; wrong.ContactHeight = 1.5f; wrong.Band = LengthBand.Short; }
                    wrong.ContactX = def.IdealLineMinM > 0.2f ? -0.7f : 0.9f;
                    float suitWrong = StrokeSystem.Suitability(def, wrong);
                    Check(suit > 0.80f, def.Name + ": suitable ball scores high (" + suit.ToString("0.00") + ")");
                    Check(suitWrong < suit - 0.25f,
                          def.Name + ": wrong ball penalised (" + suitWrong.ToString("0.00") + ")");
                    // 6 resolve well-timed: contact, launch, speed, direction
                    var res = StrokeSystem.Resolve(def, foot, ideal, 0f, 4242);
                    Check(!res.Edged && res.Grade == TimingGrade.Perfect,
                          def.Name + ": perfect contact, no edge");
                    Check(res.ContactPoint.y > 0.15f && res.ContactPoint.y < 1.5f &&
                          res.ContactPoint.z > 0.3f && res.ContactPoint.z < 1.75f,
                          def.Name + ": contact point plausible");
                    if (def.Category == StrokeCategory.Grounded)
                        Check(res.LaunchAngleDeg <= 4f, def.Name + ": grounded launch " + res.LaunchAngleDeg.ToString("0.0"));
                    else if (def.Category == StrokeCategory.Defensive)
                        Check(res.ExitSpeedMs < 7f && res.LaunchAngleDeg <= 1f,
                              def.Name + ": dead rebound " + res.ExitSpeedMs.ToString("0.0") + " m/s");
                    else
                        Check(res.LaunchAngleDeg >= 25f && res.ExitSpeedMs > 24f,
                              def.Name + ": lofted launch " + res.LaunchAngleDeg.ToString("0") +
                              "deg " + res.ExitSpeedMs.ToString("0") + " m/s");
                    float yaw = Mathf.Atan2(res.ExitVelocity.x, res.ExitVelocity.z) * Mathf.Rad2Deg;
                    float yawDiff = Mathf.Abs(Mathf.DeltaAngle(yaw, def.DirectionYawDeg));
                    Check(yawDiff < 25f, def.Name + ": exit direction " + yaw.ToString("0") + "deg");
                    // 7 mistimed/wrong-ball contact degrades outcome
                    var bad = StrokeSystem.Resolve(def, foot, wrong, 120f, 777);
                    Check(bad.Grade == TimingGrade.Mistimed || bad.Grade == TimingGrade.Miss ||
                          bad.ExitSpeedMs < res.ExitSpeedMs,
                          def.Name + ": wrong ball/timing degrades (" + bad.Grade + ")");
                }

                // Defensive rebound ordering: soft hands < normal < open-faced deflection.
                float soft = StrokeSystem.Get(StrokeId.FrontFootSoftHands).ExitSpeedMs;
                float normal = StrokeSystem.Get(StrokeId.ForwardDefensive).ExitSpeedMs;
                float open = StrokeSystem.Get(StrokeId.OpenFacedBlock).ExitSpeedMs;
                Check(soft < normal && normal < open, "defensive rebound soft<normal<open-faced");
                // Defensive windows wider than hook/uppercut.
                Check(StrokeSystem.Get(StrokeId.ForwardDefensive).WindowScale >
                      StrokeSystem.Get(StrokeId.HookShot).WindowScale &&
                      StrokeSystem.Get(StrokeId.BackwardDefensive).WindowScale >
                      StrokeSystem.Get(StrokeId.Uppercut).WindowScale,
                      "defensive timing windows wider than hook/uppercut");
                // Hook/uppercut need pace + height: slow full ball is unsuitable.
                var slowFull = new BallContext
                {
                    Band = LengthBand.Full, LengthFromStumps = 4f, ContactX = 0.2f,
                    ContactHeight = 0.3f, SpeedKmh = 85f, IsSpin = true, MovementMetres = 0.2f
                };
                Check(StrokeSystem.Suitability(StrokeSystem.Get(StrokeId.HookShot), slowFull) < 0.35f,
                      "hook vs slow full ball unsuitable");
                Check(StrokeSystem.Suitability(StrokeSystem.Get(StrokeId.Uppercut), slowFull) < 0.35f,
                      "uppercut vs slow full ball unsuitable");
            }

            // Fictional teams sanity.
            var teams = FictionalTeams.All();
            Check(teams.Length >= 4 && teams[0].Squad.Length == 15, "fictional squads present");

            Debug.Log("SELFTEST_RESULT pass=" + _pass + " fail=" + _fail);
            if (_fail > 0) EditorApplication.Exit(3);
        }
    }
}
