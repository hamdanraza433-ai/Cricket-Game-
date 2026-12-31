using System;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Batting
{
    /// <summary>
    /// Stage 1 batting model. Timing windows (error vs ideal contact time):
    /// Perfect ±40 ms, Good ±90 ms, Early/Late ±160 ms, beyond = miss.
    /// Wrong foot for the length halves every window.
    /// Power mapping (documented): Loft = 100%, Normal = 75%, Defend = 40%.
    /// </summary>
    public static class BattingModel
    {
        public const float PerfectWindowMs = 40f;
        public const float GoodWindowMs = 90f;
        public const float PlayableWindowMs = 160f;

        public static float PowerFor(ShotType shot)
        {
            switch (shot)
            {
                case ShotType.Loft: return 1.00f;
                case ShotType.Normal: return 0.75f;
                default: return 0.40f; // Defend
            }
        }

        /// <summary>Correct foot: front foot to yorker/full, back foot to good/short (nets rule).</summary>
        public static Footwork CorrectFootFor(LengthBand band)
        {
            return (band == LengthBand.Yorker || band == LengthBand.Full)
                ? Footwork.FrontFoot : Footwork.BackFoot;
        }

        public static TimingGrade Grade(float errorMs, bool correctFoot)
        {
            float scale = correctFoot ? 1f : 0.5f;
            float a = Mathf.Abs(errorMs);
            if (a <= PerfectWindowMs * scale) return TimingGrade.Perfect;
            if (a <= GoodWindowMs * scale) return TimingGrade.Good;
            if (a <= PlayableWindowMs * scale)
                return errorMs < 0f ? TimingGrade.Early : TimingGrade.Late;
            return TimingGrade.Miss;
        }

        /// <summary>Probability a played shot edges it. Poor timing edges; perfect timing never does.</summary>
        public static float EdgeProbability(TimingGrade grade, ShotType shot, bool correctFoot)
        {
            float p;
            switch (grade)
            {
                case TimingGrade.Perfect: p = 0f; break;
                case TimingGrade.Good: p = 0.03f; break;
                case TimingGrade.Early: p = 0.16f; break;
                case TimingGrade.Late: p = 0.20f; break;
                default: p = 0f; break; // a clean miss cannot edge
            }
            if (shot == ShotType.Loft) p *= 1.35f;
            if (shot == ShotType.Defend) p *= 0.55f;
            if (!correctFoot) p *= 1.5f;
            return Mathf.Clamp01(p);
        }

        /// <summary>World-space ground direction of each swipe sector (RH batter, +z towards bowler).</summary>
        public static Vector3 DirectionVector(ShotDirection dir)
        {
            float angleDeg;
            switch (dir)
            {
                case ShotDirection.Straight: angleDeg = 0f; break;
                case ShotDirection.Cover: angleDeg = 40f; break;
                case ShotDirection.Point: angleDeg = 85f; break;
                case ShotDirection.ThirdMan: angleDeg = 135f; break;
                case ShotDirection.FineLeg: angleDeg = -150f; break;
                case ShotDirection.SquareLeg: angleDeg = -95f; break;
                case ShotDirection.Midwicket: angleDeg = -50f; break;
                default: angleDeg = -18f; break; // LongOn
            }
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)).normalized;
        }

        /// <summary>Screen swipe (dx,dy; up = straight) to one of 8 sectors.</summary>
        public static ShotDirection DirectionFromSwipe(float dx, float dy)
        {
            // Angle measured clockwise from straight-up on screen.
            float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // -180..180
            if (angle >= -22.5f && angle < 22.5f) return ShotDirection.Straight;
            if (angle >= 22.5f && angle < 67.5f) return ShotDirection.Cover;
            if (angle >= 67.5f && angle < 112.5f) return ShotDirection.Point;
            if (angle >= 112.5f && angle < 157.5f) return ShotDirection.ThirdMan;
            if (angle >= 157.5f || angle < -157.5f) return ShotDirection.FineLeg;
            if (angle >= -157.5f && angle < -112.5f) return ShotDirection.SquareLeg;
            if (angle >= -112.5f && angle < -67.5f) return ShotDirection.Midwicket;
            return ShotDirection.LongOn;
        }

        public struct ShotResult
        {
            public TimingGrade Grade;
            public bool Edged;
            public Vector3 ExitVelocity; // m/s, world space
            public string Label;
        }

        /// <summary>
        /// Resolve one swing. Deterministic for a given rngSeed so tests can pin behaviour.
        /// Early timing drags the ball leg-side, late timing slices it off-side.
        /// </summary>
        public static ShotResult Resolve(ShotDirection dir, ShotType shot, Footwork foot,
                                         LengthBand band, float errorMs, int rngSeed)
        {
            bool correctFoot = foot == CorrectFootFor(band);
            TimingGrade grade = Grade(errorMs, correctFoot);
            var result = new ShotResult { Grade = grade, Edged = false, ExitVelocity = Vector3.zero };
            if (grade == TimingGrade.Miss)
            {
                result.Label = "Beaten";
                return result;
            }

            var rng = new System.Random(rngSeed);
            float edgeP = EdgeProbability(grade, shot, correctFoot);
            if (rng.NextDouble() < edgeP)
            {
                result.Edged = true;
                // Deflection behind, towards keeper/slips (+x off side, -z behind batter).
                float pace = 6f + (float)rng.NextDouble() * 5f;
                result.ExitVelocity = new Vector3(0.45f, 0.28f, -1f).normalized * pace;
                result.Label = "Edged";
                return result;
            }

            float quality = grade == TimingGrade.Perfect ? 1f
                          : grade == TimingGrade.Good ? 0.82f : 0.55f;
            float power = PowerFor(shot);
            float exitSpeed = (10f + 26f * power) * quality; // defend ~20, loft perfect ~36 m/s

            Vector3 ground = DirectionVector(dir);
            // Timing skew: early -> leg side (-x rotation), late -> off side.
            float skewDeg = Mathf.Clamp(errorMs, -160f, 160f) * 0.11f;
            ground = Quaternion.Euler(0f, skewDeg, 0f) * ground;

            float elevationDeg = shot == ShotType.Loft ? 34f
                               : shot == ShotType.Normal ? 10f : 2f;
            if (grade == TimingGrade.Early || grade == TimingGrade.Late)
                elevationDeg += shot == ShotType.Defend ? 4f : 10f; // mistimed = in the air more
            float elev = elevationDeg * Mathf.Deg2Rad;
            result.ExitVelocity = (ground * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev)) * exitSpeed;
            result.Label = grade.ToString();
            return result;
        }
    }
}
