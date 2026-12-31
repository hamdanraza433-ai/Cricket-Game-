using System;
using FreshCricket.Ball;
using FreshCricket.Batting;
using FreshCricket.Core;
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

            // Fictional teams sanity.
            var teams = FictionalTeams.All();
            Check(teams.Length >= 4 && teams[0].Squad.Length == 15, "fictional squads present");

            Debug.Log("SELFTEST_RESULT pass=" + _pass + " fail=" + _fail);
            if (_fail > 0) EditorApplication.Exit(3);
        }
    }
}
