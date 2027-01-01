using System;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Batting
{
    /// <summary>Four stroke categories (v0.3.0, user spec).</summary>
    public enum StrokeCategory { Defensive, Grounded, LoftedFrontFoot, LoftedBackFoot }

    /// <summary>The 24 strokes, six per category, in spec order.</summary>
    public enum StrokeId
    {
        // Defensive
        ForwardDefensive, BackwardDefensive, FrontFootSoftHands, BackFootSoftHands,
        LateDefensive, OpenFacedBlock,
        // Grounded / unlofted
        StraightDrive, CoverDrive, OffDrive, OnDrive, SquareCut, PullGrounded,
        // Lofted front-foot
        LoftedStraightDrive, LoftedCoverDrive, LoftedOffDrive, LoftedOnDrive,
        LoftedFlick, InsideOutLoftedDrive,
        // Lofted back-foot
        LoftedPull, HookShot, LoftedBackFootSquareCut, Uppercut,
        LoftedBackFootPunch, LoftedBackFootLegSide
    }

    /// <summary>
    /// One stroke's complete data: footwork, bat path, body/head position, contact
    /// point, timing window, power, launch, spin, rebound and the ball it suits.
    /// Every one of the 24 strokes has its own values — no renamed reuse.
    /// Angles in degrees, distances in metres, speeds in m/s unless named.
    /// Yaw convention matches BattingModel.DirectionVector (0 = straight to bowler,
    /// + = off side for a right-hander).
    /// </summary>
    public class StrokeDefinition
    {
        public StrokeId Id;
        public string Name;
        public StrokeCategory Category;
        public Footwork PreferredFoot;
        // Footwork / body
        public float StrideForwardM;     // + towards bowler, - back towards stumps
        public float StrideSideM;        // + towards off side
        public float WeightShift;        // -1 fully back foot .. +1 fully front foot
        public float HipHeightM;
        public float TorsoPitchDeg;      // forward lean at contact
        public float TorsoYawDeg;        // chest rotation at contact
        public float HeadPitchDeg;
        public float HeadYawDeg;
        // Bat path
        public float BackliftBatDeg;     // bat pivot pitch at top of backlift
        public float ContactBatDeg;      // bat pivot pitch at contact
        public float FollowThroughBatDeg;
        public float BatPlaneDeg;        // 0 = vertical bat, 90 = horizontal bat
        public float ShoulderLContactDeg, ShoulderRContactDeg;
        public float ElbowLContactDeg, ElbowRContactDeg;
        // Contact geometry (relative to batter's stumps / body)
        public float ContactHeightM;
        public float ContactForwardM;    // z of contact from stumps
        public float ContactSideM;       // x of contact (+ off side)
        // Timing / outcome
        public float WindowScale;        // multiplies 40/90/160 ms base windows
        public float Power;              // 0..1 of full power
        public float ExitSpeedMs;        // well-timed exit speed (defensive: rebound)
        public float LaunchAngleDeg;     // well-timed launch elevation
        public float LaunchRangeDeg;     // +/- variation across timing quality
        public float SpinRpm;            // spin imparted (+ topspin-ish, - slice)
        public float DirectionYawDeg;    // primary exit direction
        public float EdgeFactor;         // multiplies base edge probability
        // Ball this stroke suits
        public float IdealLengthMinM, IdealLengthMaxM;   // bounce distance from stumps
        public float IdealLineMinM, IdealLineMaxM;       // contact x (+ off side)
        public float IdealHeightMinM, IdealHeightMaxM;   // contact height
        public float MinPaceKmh;                          // 0 = any pace
        // Animation
        public float AnimDurationSec;
        public float RecoverySec;

        /// <summary>Numeric pose signature used by tests to prove strokes differ.</summary>
        public float[] PoseSignature()
        {
            return new[]
            {
                StrideForwardM * 100f, StrideSideM * 100f, WeightShift * 50f, HipHeightM * 100f,
                TorsoPitchDeg, TorsoYawDeg, HeadPitchDeg, HeadYawDeg,
                BackliftBatDeg, ContactBatDeg, FollowThroughBatDeg, BatPlaneDeg,
                ShoulderLContactDeg, ShoulderRContactDeg, ElbowLContactDeg, ElbowRContactDeg,
                ContactHeightM * 100f, ContactForwardM * 100f, ContactSideM * 100f
            };
        }
    }

    /// <summary>What the incoming ball looks like at the contact plane.</summary>
    public struct BallContext
    {
        public LengthBand Band;
        public float LengthFromStumps;  // bounce distance (m)
        public float ContactX;          // line at contact (+ off side)
        public float ContactHeight;     // height at contact plane (m)
        public float SpeedKmh;
        public bool IsSpin;
        public float MovementMetres;    // swing + deviation magnitude (late movement)
    }

    public struct StrokeResult
    {
        public StrokeDefinition Stroke;
        public TimingGrade Grade;       // Perfect/Good/Early/Late/Mistimed/Miss
        public bool Edged;
        public Vector3 ExitVelocity;
        public float LaunchAngleDeg;
        public float ExitSpeedMs;
        public float SpinRpm;
        public float Suitability;       // 0..1, documented model
        public Vector3 ContactPoint;    // stroke's intended contact (x, height, z from stumps)
        public string Label;            // "Cover Drive — Perfect"
    }

    /// <summary>
    /// 24-stroke batting system (v0.3.0). Controls: DEFEND = defensive,
    /// NORMAL = grounded, LOFT+FRONT FOOT = lofted front-foot,
    /// LOFT+BACK FOOT = lofted back-foot; swipe direction + ball line/length/
    /// height/movement pick the specific stroke (docs/SHOT_SYSTEM.md).
    /// Suitability model (documented, no invisible randomness): each stroke has
    /// ideal length/line/height ranges; suitability decays outside them and
    /// scales timing windows, exit speed and edge probability.
    /// </summary>
    public static class StrokeSystem
    {
        private static StrokeDefinition D(
            StrokeId id, string name, StrokeCategory cat, Footwork foot,
            float strideF, float strideS, float weight, float hipH,
            float torsoPitch, float torsoYaw, float headPitch, float headYaw,
            float backlift, float contactBat, float follow, float plane,
            float shL, float shR, float elL, float elR,
            float cH, float cF, float cS,
            float window, float power, float exit, float launch, float launchRange,
            float spin, float dirYaw, float edge,
            float lenMin, float lenMax, float lineMin, float lineMax,
            float hMin, float hMax, float minPace, float anim, float recovery)
        {
            return new StrokeDefinition
            {
                Id = id, Name = name, Category = cat, PreferredFoot = foot,
                StrideForwardM = strideF, StrideSideM = strideS, WeightShift = weight,
                HipHeightM = hipH, TorsoPitchDeg = torsoPitch, TorsoYawDeg = torsoYaw,
                HeadPitchDeg = headPitch, HeadYawDeg = headYaw,
                BackliftBatDeg = backlift, ContactBatDeg = contactBat,
                FollowThroughBatDeg = follow, BatPlaneDeg = plane,
                ShoulderLContactDeg = shL, ShoulderRContactDeg = shR,
                ElbowLContactDeg = elL, ElbowRContactDeg = elR,
                ContactHeightM = cH, ContactForwardM = cF, ContactSideM = cS,
                WindowScale = window, Power = power, ExitSpeedMs = exit,
                LaunchAngleDeg = launch, LaunchRangeDeg = launchRange,
                SpinRpm = spin, DirectionYawDeg = dirYaw, EdgeFactor = edge,
                IdealLengthMinM = lenMin, IdealLengthMaxM = lenMax,
                IdealLineMinM = lineMin, IdealLineMaxM = lineMax,
                IdealHeightMinM = hMin, IdealHeightMaxM = hMax,
                MinPaceKmh = minPace, AnimDurationSec = anim, RecoverySec = recovery
            };
        }

        public static readonly StrokeDefinition[] All =
        {
            // ---------- Defensive (bat close, wicket first, dead rebound) ----------
            D(StrokeId.ForwardDefensive, "Forward Defensive", StrokeCategory.Defensive, Footwork.FrontFoot,
              0.42f, 0.05f, 0.75f, 0.88f, 24f, -18f, -14f, 22f,
              38f, -14f, -20f, 6f, -52f, -38f, -18f, -24f,
              0.28f, 1.45f, 0.12f, 1.30f, 0.18f, 3.2f, -2f, 3f, -40f, 8f, 0.45f,
              1.5f, 7.5f, -0.25f, 0.45f, 0.05f, 0.55f, 0f, 0.70f, 0.35f),
            D(StrokeId.BackwardDefensive, "Backward Defensive", StrokeCategory.Defensive, Footwork.BackFoot,
              -0.30f, 0.02f, -0.70f, 0.90f, 16f, -24f, -10f, 26f,
              44f, -10f, -16f, 8f, -46f, -34f, -20f, -26f,
              0.55f, 0.55f, 0.10f, 1.25f, 0.16f, 3.6f, -1f, 3f, -30f, 4f, 0.50f,
              5.5f, 10.5f, -0.20f, 0.45f, 0.35f, 0.95f, 0f, 0.68f, 0.32f),
            D(StrokeId.FrontFootSoftHands, "Front-Foot Defensive (Soft Hands)", StrokeCategory.Defensive, Footwork.FrontFoot,
              0.36f, -0.04f, 0.55f, 0.89f, 22f, -14f, -16f, 20f,
              30f, -18f, -22f, 10f, -48f, -32f, -30f, -38f,
              0.24f, 1.30f, 0.02f, 1.35f, 0.10f, 1.6f, -3f, 2f, -60f, -38f, 0.35f,
              1.5f, 7.0f, -0.35f, 0.35f, 0.05f, 0.50f, 0f, 0.72f, 0.30f),
            D(StrokeId.BackFootSoftHands, "Back-Foot Defensive (Soft Hands)", StrokeCategory.Defensive, Footwork.BackFoot,
              -0.26f, -0.03f, -0.55f, 0.91f, 14f, -20f, -12f, 24f,
              36f, -14f, -18f, 12f, -42f, -28f, -34f, -42f,
              0.48f, 0.50f, -0.02f, 1.30f, 0.09f, 1.8f, -2f, 2f, -70f, -55f, 0.38f,
              5.0f, 10.0f, -0.30f, 0.40f, 0.30f, 0.90f, 0f, 0.70f, 0.30f),
            D(StrokeId.LateDefensive, "Late Defensive", StrokeCategory.Defensive, Footwork.BackFoot,
              -0.12f, 0.08f, -0.25f, 0.90f, 18f, -28f, -8f, 30f,
              26f, -6f, -12f, 14f, -40f, -30f, -26f, -34f,
              0.42f, 0.38f, 0.16f, 1.15f, 0.14f, 2.8f, -1f, 3f, -50f, 28f, 0.55f,
              4.0f, 9.0f, -0.15f, 0.55f, 0.20f, 0.85f, 0f, 0.62f, 0.28f),
            D(StrokeId.OpenFacedBlock, "Open-Faced Defensive Block", StrokeCategory.Defensive, Footwork.BackFoot,
              -0.18f, 0.16f, -0.40f, 0.90f, 15f, -32f, -9f, 34f,
              34f, -4f, -8f, 38f, -44f, -26f, -24f, -30f,
              0.50f, 0.48f, 0.30f, 1.20f, 0.22f, 5.2f, 0f, 3f, -120f, 118f, 0.70f,
              4.5f, 10.5f, 0.30f, 0.95f, 0.30f, 1.00f, 0f, 0.66f, 0.30f),

            // ---------- Grounded (ball stays down when timed) ----------
            D(StrokeId.StraightDrive, "Straight Drive", StrokeCategory.Grounded, Footwork.FrontFoot,
              0.48f, 0.02f, 0.85f, 0.87f, 20f, -6f, -16f, 14f,
              68f, -30f, -118f, 4f, -88f, -72f, -10f, -12f,
              0.30f, 1.55f, 0.08f, 1.00f, 0.78f, 27f, 2f, 3f, 500f, 0f, 0.90f,
              1.8f, 6.5f, -0.30f, 0.30f, 0.05f, 0.60f, 0f, 0.78f, 0.40f),
            D(StrokeId.CoverDrive, "Cover Drive", StrokeCategory.Grounded, Footwork.FrontFoot,
              0.46f, 0.22f, 0.82f, 0.87f, 21f, 16f, -15f, 8f,
              72f, -34f, -124f, 8f, -96f, -80f, -8f, -14f,
              0.32f, 1.50f, 0.38f, 0.95f, 0.80f, 28f, 2.5f, 3f, 550f, 42f, 1.05f,
              2.0f, 7.0f, 0.35f, 0.95f, 0.05f, 0.65f, 0f, 0.80f, 0.40f),
            D(StrokeId.OffDrive, "Off Drive", StrokeCategory.Grounded, Footwork.FrontFoot,
              0.47f, 0.10f, 0.84f, 0.87f, 20f, 4f, -16f, 12f,
              66f, -32f, -120f, 5f, -90f, -75f, -9f, -13f,
              0.30f, 1.52f, 0.22f, 1.00f, 0.77f, 26.5f, 2f, 3f, 520f, 20f, 0.95f,
              1.8f, 6.8f, 0.10f, 0.55f, 0.05f, 0.62f, 0f, 0.78f, 0.40f),
            D(StrokeId.OnDrive, "On Drive", StrokeCategory.Grounded, Footwork.FrontFoot,
              0.45f, -0.10f, 0.80f, 0.88f, 19f, -20f, -15f, 18f,
              64f, -28f, -112f, 6f, -82f, -66f, -12f, -16f,
              0.32f, 1.48f, -0.12f, 0.98f, 0.76f, 26f, 2.5f, 3f, 480f, -24f, 0.85f,
              1.8f, 6.5f, -0.55f, 0.05f, 0.05f, 0.60f, 0f, 0.78f, 0.40f),
            D(StrokeId.SquareCut, "Square Cut", StrokeCategory.Grounded, Footwork.BackFoot,
              -0.28f, 0.20f, -0.75f, 0.92f, 10f, 38f, -6f, -6f,
              58f, -52f, -96f, 78f, -104f, -88f, -16f, -20f,
              0.78f, 0.55f, 0.48f, 0.88f, 0.72f, 25f, 3f, 4f, -350f, 92f, 1.15f,
              6.0f, 11.0f, 0.40f, 1.05f, 0.55f, 1.25f, 0f, 0.70f, 0.34f),
            D(StrokeId.PullGrounded, "Pull Shot (Grounded)", StrokeCategory.Grounded, Footwork.BackFoot,
              -0.30f, -0.06f, -0.80f, 0.91f, 12f, -52f, -7f, 30f,
              62f, -58f, -104f, 72f, -98f, -84f, -18f, -22f,
              0.85f, 0.60f, -0.05f, 0.90f, 0.74f, 26f, 3.5f, 4f, -200f, -88f, 1.10f,
              6.5f, 11.0f, -0.45f, 0.35f, 0.60f, 1.30f, 0f, 0.72f, 0.34f),

            // ---------- Lofted front-foot ----------
            D(StrokeId.LoftedStraightDrive, "Lofted Straight Drive", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.50f, 0.02f, 0.90f, 0.86f, 16f, -4f, -12f, 12f,
              84f, -44f, -148f, 3f, -112f, -98f, -6f, -8f,
              0.38f, 1.60f, 0.08f, 0.85f, 1.00f, 34f, 32f, 8f, 700f, 0f, 1.25f,
              2.2f, 7.0f, -0.30f, 0.30f, 0.10f, 0.70f, 0f, 0.85f, 0.45f),
            D(StrokeId.LoftedCoverDrive, "Lofted Cover Drive", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.48f, 0.24f, 0.88f, 0.86f, 17f, 20f, -11f, 4f,
              88f, -48f, -152f, 7f, -118f, -104f, -5f, -10f,
              0.40f, 1.55f, 0.42f, 0.82f, 1.00f, 34.5f, 34f, 8f, 750f, 44f, 1.40f,
              2.2f, 7.2f, 0.35f, 0.95f, 0.10f, 0.72f, 0f, 0.86f, 0.45f),
            D(StrokeId.LoftedOffDrive, "Lofted Off Drive", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.49f, 0.12f, 0.89f, 0.86f, 16f, 8f, -12f, 10f,
              82f, -46f, -146f, 4f, -114f, -100f, -6f, -9f,
              0.38f, 1.58f, 0.24f, 0.85f, 0.98f, 33.5f, 30f, 8f, 720f, 22f, 1.30f,
              2.2f, 7.0f, 0.10f, 0.55f, 0.10f, 0.70f, 0f, 0.85f, 0.45f),
            D(StrokeId.LoftedOnDrive, "Lofted On Drive", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.47f, -0.12f, 0.86f, 0.87f, 15f, -24f, -11f, 16f,
              80f, -42f, -140f, 5f, -106f, -92f, -8f, -12f,
              0.40f, 1.54f, -0.14f, 0.84f, 0.97f, 33f, 31f, 8f, 680f, -26f, 1.20f,
              2.2f, 6.8f, -0.55f, 0.05f, 0.10f, 0.68f, 0f, 0.84f, 0.45f),
            D(StrokeId.LoftedFlick, "Lofted Flick", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.34f, -0.18f, 0.65f, 0.88f, 13f, -38f, -10f, 22f,
              52f, -36f, -126f, 18f, -92f, -84f, -14f, -10f,
              0.42f, 1.25f, -0.28f, 0.88f, 0.90f, 30f, 36f, 9f, 900f, -52f, 1.15f,
              1.2f, 5.5f, -0.70f, -0.10f, 0.08f, 0.62f, 0f, 0.78f, 0.40f),
            D(StrokeId.InsideOutLoftedDrive, "Inside-Out Lofted Drive", StrokeCategory.LoftedFrontFoot, Footwork.FrontFoot,
              0.44f, -0.20f, 0.78f, 0.87f, 15f, 26f, -11f, 2f,
              86f, -50f, -154f, 9f, -120f, -102f, -5f, -11f,
              0.40f, 1.50f, -0.10f, 0.78f, 0.99f, 34f, 38f, 8f, 800f, 48f, 1.50f,
              2.5f, 7.5f, -0.60f, 0.10f, 0.10f, 0.72f, 0f, 0.87f, 0.45f),

            // ---------- Lofted back-foot ----------
            D(StrokeId.LoftedPull, "Lofted Pull Shot", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.32f, -0.08f, -0.88f, 0.90f, 8f, -62f, -5f, 34f,
              78f, -72f, -132f, 68f, -122f, -110f, -12f, -16f,
              0.95f, 0.65f, -0.08f, 0.80f, 1.00f, 35f, 34f, 9f, -250f, -82f, 1.45f,
              7.0f, 11.0f, -0.45f, 0.35f, 0.70f, 1.45f, 0f, 0.80f, 0.42f),
            D(StrokeId.HookShot, "Hook Shot", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.36f, -0.10f, -0.92f, 0.89f, 6f, -72f, -3f, 38f,
              84f, -84f, -142f, 62f, -130f, -118f, -10f, -14f,
              1.35f, 0.45f, -0.12f, 0.70f, 1.00f, 34f, 40f, 10f, -300f, -118f, 1.65f,
              8.0f, 11.0f, -0.40f, 0.40f, 1.05f, 1.80f, 125f, 0.76f, 0.42f),
            D(StrokeId.LoftedBackFootSquareCut, "Lofted Back-Foot Square Cut", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.30f, 0.22f, -0.85f, 0.91f, 7f, 46f, -4f, -10f,
              72f, -66f, -124f, 74f, -124f, -108f, -12f, -16f,
              0.92f, 0.58f, 0.52f, 0.78f, 0.95f, 33f, 32f, 9f, -450f, 96f, 1.50f,
              6.5f, 11.0f, 0.40f, 1.05f, 0.65f, 1.40f, 0f, 0.78f, 0.40f),
            D(StrokeId.Uppercut, "Uppercut", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.24f, 0.18f, -0.80f, 0.93f, 4f, 34f, -2f, -14f,
              40f, -58f, -108f, 52f, -108f, -96f, -20f, -24f,
              1.25f, 0.40f, 0.42f, 0.68f, 0.88f, 29f, 46f, 10f, -600f, 132f, 1.70f,
              8.0f, 11.0f, 0.35f, 1.00f, 0.95f, 1.75f, 128f, 0.72f, 0.38f),
            D(StrokeId.LoftedBackFootPunch, "Lofted Back-Foot Punch", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.26f, 0.06f, -0.78f, 0.90f, 11f, 2f, -7f, 10f,
              70f, -54f, -128f, 10f, -116f, -100f, -9f, -12f,
              0.80f, 0.70f, 0.18f, 0.82f, 0.94f, 32.5f, 28f, 8f, 600f, 14f, 1.35f,
              5.5f, 9.5f, -0.10f, 0.60f, 0.55f, 1.15f, 0f, 0.79f, 0.40f),
            D(StrokeId.LoftedBackFootLegSide, "Lofted Back-Foot Leg-Side Shot", StrokeCategory.LoftedBackFoot, Footwork.BackFoot,
              -0.28f, -0.14f, -0.84f, 0.90f, 9f, -48f, -6f, 28f,
              74f, -64f, -130f, 46f, -118f, -106f, -11f, -15f,
              0.88f, 0.62f, -0.20f, 0.80f, 0.96f, 33.5f, 35f, 9f, 300f, -58f, 1.40f,
              6.0f, 10.5f, -0.65f, 0.10f, 0.60f, 1.35f, 0f, 0.80f, 0.42f),
        };

        public static StrokeDefinition Get(StrokeId id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return All[i];
            return All[0];
        }

        public static StrokeCategory CategoryFor(ShotType shot, Footwork foot)
        {
            if (shot == ShotType.Defend) return StrokeCategory.Defensive;
            if (shot == ShotType.Normal) return StrokeCategory.Grounded;
            return foot == Footwork.FrontFoot
                ? StrokeCategory.LoftedFrontFoot : StrokeCategory.LoftedBackFoot;
        }

        /// <summary>
        /// Specific stroke from category + swipe direction + ball line/length/
        /// height/movement. Full table in docs/SHOT_SYSTEM.md.
        /// </summary>
        public static StrokeDefinition Select(ShotType shot, Footwork foot,
                                              ShotDirection dir, BallContext ball)
        {
            switch (CategoryFor(shot, foot))
            {
                case StrokeCategory.Defensive:
                    if (dir == ShotDirection.Point || dir == ShotDirection.ThirdMan)
                        return Get(StrokeId.OpenFacedBlock);
                    if (dir == ShotDirection.FineLeg || dir == ShotDirection.SquareLeg ||
                        dir == ShotDirection.Midwicket)
                        return Get(foot == Footwork.FrontFoot
                            ? StrokeId.FrontFootSoftHands : StrokeId.BackFootSoftHands);
                    if (ball.MovementMetres >= 0.20f) return Get(StrokeId.LateDefensive);
                    return Get(foot == Footwork.FrontFoot
                        ? StrokeId.ForwardDefensive : StrokeId.BackwardDefensive);

                case StrokeCategory.Grounded:
                    switch (dir)
                    {
                        case ShotDirection.Straight: return Get(StrokeId.StraightDrive);
                        case ShotDirection.Cover:
                            return Get(ball.ContactX >= 0.38f
                                ? StrokeId.CoverDrive : StrokeId.OffDrive);
                        case ShotDirection.Point:
                        case ShotDirection.ThirdMan: return Get(StrokeId.SquareCut);
                        case ShotDirection.SquareLeg:
                        case ShotDirection.FineLeg: return Get(StrokeId.PullGrounded);
                        default: return Get(StrokeId.OnDrive); // LongOn / Midwicket
                    }

                case StrokeCategory.LoftedFrontFoot:
                    switch (dir)
                    {
                        case ShotDirection.Straight: return Get(StrokeId.LoftedStraightDrive);
                        case ShotDirection.Cover:
                            if (ball.ContactX < -0.05f) return Get(StrokeId.InsideOutLoftedDrive);
                            return Get(ball.ContactX >= 0.40f
                                ? StrokeId.LoftedCoverDrive : StrokeId.LoftedOffDrive);
                        case ShotDirection.Point:
                        case ShotDirection.ThirdMan: return Get(StrokeId.InsideOutLoftedDrive);
                        case ShotDirection.LongOn: return Get(StrokeId.LoftedOnDrive);
                        default: return Get(StrokeId.LoftedFlick); // Midwicket/SquareLeg/FineLeg
                    }

                default: // LoftedBackFoot
                    switch (dir)
                    {
                        case ShotDirection.ThirdMan: return Get(StrokeId.Uppercut);
                        case ShotDirection.Point: return Get(StrokeId.LoftedBackFootSquareCut);
                        case ShotDirection.FineLeg: return Get(StrokeId.HookShot);
                        case ShotDirection.SquareLeg:
                            return Get(ball.ContactHeight >= 1.05f
                                ? StrokeId.HookShot : StrokeId.LoftedPull);
                        case ShotDirection.Midwicket:
                        case ShotDirection.LongOn: return Get(StrokeId.LoftedBackFootLegSide);
                        default: return Get(StrokeId.LoftedBackFootPunch); // Straight/Cover
                    }
            }
        }

        private static float RangeScore(float v, float min, float max, float decayPerUnit)
        {
            if (v >= min && v <= max) return 1f;
            float outside = v < min ? min - v : v - max;
            return Mathf.Clamp01(1f - outside * decayPerUnit);
        }

        /// <summary>
        /// 0..1 suitability of this stroke for this ball. Length 45%, line 30%,
        /// height 25%; a stroke needing pace (hook/uppercut) is penalised
        /// against slow bowling. Documented in docs/SHOT_SYSTEM.md.
        /// </summary>
        public static float Suitability(StrokeDefinition def, BallContext ball)
        {
            float length = RangeScore(ball.LengthFromStumps, def.IdealLengthMinM,
                                      def.IdealLengthMaxM, 0.16f);
            float line = RangeScore(ball.ContactX, def.IdealLineMinM, def.IdealLineMaxM, 1.1f);
            float height = RangeScore(ball.ContactHeight, def.IdealHeightMinM,
                                      def.IdealHeightMaxM, 0.85f);
            float s = 0.45f * length + 0.30f * line + 0.25f * height;
            if (def.MinPaceKmh > 0f && ball.SpeedKmh < def.MinPaceKmh)
            {
                float paceRatio = Mathf.Clamp01(ball.SpeedKmh / def.MinPaceKmh);
                s *= paceRatio * paceRatio; // hook/uppercut need real pace to work with
            }
            return Mathf.Clamp(s, 0.05f, 1f);
        }

        /// <summary>Effective timing-window scale for stroke + ball + foot choice.</summary>
        public static float WindowScaleFor(StrokeDefinition def, Footwork foot,
                                           BallContext ball, float suitability)
        {
            float scale = def.WindowScale * (0.55f + 0.45f * suitability);
            if (foot != BattingModel.CorrectFootFor(ball.Band)) scale *= 0.5f; // wrong foot halves
            if (foot != def.PreferredFoot) scale *= 0.75f;
            return scale;
        }

        public static TimingGrade GradeStroke(StrokeDefinition def, Footwork foot,
                                              BallContext ball, float errorMs, float suitability)
        {
            float scale = WindowScaleFor(def, foot, ball, suitability);
            float a = Mathf.Abs(errorMs);
            TimingGrade grade;
            if (a <= BattingModel.PerfectWindowMs * scale) grade = TimingGrade.Perfect;
            else if (a <= BattingModel.GoodWindowMs * scale) grade = TimingGrade.Good;
            else if (a <= BattingModel.PlayableWindowMs * scale)
                grade = errorMs < 0f ? TimingGrade.Early : TimingGrade.Late;
            else return TimingGrade.Miss;
            // Contact made, but the stroke was wrong for the ball: mistimed.
            if (suitability < 0.40f && (grade == TimingGrade.Early || grade == TimingGrade.Late))
                return TimingGrade.Mistimed;
            if (suitability < 0.25f) return TimingGrade.Mistimed;
            return grade;
        }

        public static float EdgeProbability(StrokeDefinition def, TimingGrade grade, float suitability)
        {
            float p;
            switch (grade)
            {
                case TimingGrade.Perfect: p = 0f; break;
                case TimingGrade.Good: p = 0.03f; break;
                case TimingGrade.Early: p = 0.16f; break;
                case TimingGrade.Late: p = 0.20f; break;
                case TimingGrade.Mistimed: p = 0.28f; break;
                default: p = 0f; break;
            }
            return Mathf.Clamp01(p * def.EdgeFactor * (1.6f - suitability));
        }

        /// <summary>
        /// Resolve one stroke. Deterministic for a given seed. Early timing
        /// drags leg-side and lifts the ball; late timing slices off-side and
        /// keeps it down; mistimed contact balloons at reduced speed.
        /// </summary>
        public static StrokeResult Resolve(StrokeDefinition def, Footwork foot,
                                           BallContext ball, float errorMs, int rngSeed)
        {
            float suitability = Suitability(def, ball);
            TimingGrade grade = GradeStroke(def, foot, ball, errorMs, suitability);
            var result = new StrokeResult
            {
                Stroke = def, Grade = grade, Edged = false,
                ExitVelocity = Vector3.zero, Suitability = suitability,
                ContactPoint = new Vector3(def.ContactSideM, def.ContactHeightM,
                                           def.ContactForwardM),
                Label = def.Name + " — " + grade
            };
            if (grade == TimingGrade.Miss) return result;

            var rng = new System.Random(rngSeed);
            if (rng.NextDouble() < EdgeProbability(def, grade, suitability))
            {
                result.Edged = true;
                float pace = 6f + (float)rng.NextDouble() * 5f;
                result.ExitVelocity = new Vector3(0.45f, 0.28f, -1f).normalized * pace;
                result.ExitSpeedMs = pace;
                result.Label = def.Name + " — Edged";
                return result;
            }

            float quality = grade == TimingGrade.Perfect ? 1f
                          : grade == TimingGrade.Good ? 0.85f
                          : grade == TimingGrade.Mistimed ? 0.42f : 0.60f;
            float speed = def.ExitSpeedMs * quality * (0.70f + 0.30f * suitability);
            float launch = def.LaunchAngleDeg;
            if (grade == TimingGrade.Early) launch += def.LaunchRangeDeg * 0.7f;
            else if (grade == TimingGrade.Late) launch -= def.LaunchRangeDeg * 0.4f;
            else if (grade == TimingGrade.Mistimed) launch += def.LaunchRangeDeg + 6f;
            launch = Mathf.Clamp(launch, -4f, 62f);

            float skewDeg = Mathf.Clamp(errorMs, -160f, 160f) * 0.08f;
            float yawRad = (def.DirectionYawDeg + skewDeg) * Mathf.Deg2Rad;
            var ground = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            float elev = launch * Mathf.Deg2Rad;
            result.ExitVelocity = (ground * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev)) * speed;
            result.LaunchAngleDeg = launch;
            result.ExitSpeedMs = speed;
            result.SpinRpm = def.SpinRpm * quality;
            return result;
        }
    }
}
