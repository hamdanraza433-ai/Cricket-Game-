using System;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Ball
{
    /// <summary>Everything needed to reproduce one delivery exactly (seeded, deterministic).</summary>
    [Serializable]
    public class DeliverySpec
    {
        public int Seed;
        public DeliveryType Type;
        public bool IsSpin;
        public float SpeedKmh;
        public float LengthFromStumps;   // bounce point distance from batter's stumps (m)
        public float LineX;               // lateral target at the bounce point (m, + = off side, RH batter)
        public float SwingMetres;         // total lateral drift before the bounce (+ = towards off side)
        public float DeviationMetres;     // seam/spin deviation after the bounce (+ = towards off side)

        public LengthBand Band
        {
            get
            {
                if (LengthFromStumps < 2f) return LengthBand.Yorker;
                if (LengthFromStumps < 6f) return LengthBand.Full;
                if (LengthFromStumps < 8f) return LengthBand.Good;
                return LengthBand.Short;
            }
        }

        public string MovementLabel
        {
            get
            {
                switch (Type)
                {
                    case DeliveryType.Outswing: return "Outswing";
                    case DeliveryType.Inswing: return "Inswing";
                    case DeliveryType.Bouncer: return "Bouncer";
                    case DeliveryType.Yorker: return "Yorker";
                    case DeliveryType.Slower: return "Slower ball";
                    case DeliveryType.OffBreak: return "Off break";
                    case DeliveryType.LegBreak: return "Leg break";
                    default: return "Googly";
                }
            }
        }
    }

    /// <summary>
    /// Scripted, predictable trajectory (Stage 1). Analytic piecewise projectile:
    /// release -> bounce (swing curve applied) -> contact plane (seam/spin deviation applied).
    /// Coordinate system: batter's stumps at z=0, bowler's stumps at z=20.12, +x = off side
    /// for a right-handed batter, y up. All units metres/seconds.
    /// </summary>
    public class BallTrajectory
    {
        public DeliverySpec Spec { get; private set; }
        public Vector3 ReleasePos { get; private set; }
        public Vector3 BouncePos { get; private set; }
        public float TimeToBounce { get; private set; }
        public float TimeToContact { get; private set; }   // z reaches CricketScale.ContactZ
        public float TimeToStumps { get; private set; }    // z reaches 0
        public Vector3 ContactPos { get; private set; }
        public Vector3 StumpPos { get; private set; }

        private float _vzPre, _vyPre, _vzPost, _vyPost, _xRelease;

        public BallTrajectory(DeliverySpec spec)
        {
            Spec = spec;
            float speedMs = spec.SpeedKmh / 3.6f;
            float releaseHeight = spec.IsSpin ? 1.95f : 2.15f;
            _xRelease = spec.IsSpin ? 0.25f : 0.35f; // over the wicket, right-arm
            ReleasePos = new Vector3(_xRelease, releaseHeight, CricketScale.ReleaseZ);
            BouncePos = new Vector3(spec.LineX, CricketScale.BallRadius, spec.LengthFromStumps);

            // Horizontal speed: small drag allowance so arrival pace feels right.
            float horizontal = speedMs * 0.985f;
            _vzPre = -horizontal;
            float dzPre = ReleasePos.z - BouncePos.z;
            TimeToBounce = dzPre / horizontal;
            // vy chosen so the ball is exactly at ball-radius height at the bounce point.
            _vyPre = (BouncePos.y - ReleasePos.y + 0.5f * CricketScale.Gravity * TimeToBounce * TimeToBounce)
                     / TimeToBounce;

            float vyAtBounce = _vyPre - CricketScale.Gravity * TimeToBounce;
            float restitution = spec.IsSpin ? 0.58f : 0.64f;
            _vyPost = -vyAtBounce * restitution;
            _vzPost = _vzPre * (spec.IsSpin ? 0.80f : 0.85f);

            // Yorker/full toss: contact plane is reached before the bounce point.
            if (BouncePos.z >= CricketScale.ContactZ)
                TimeToContact = TimeToBounce + (BouncePos.z - CricketScale.ContactZ) / -_vzPost;
            else
                TimeToContact = (ReleasePos.z - CricketScale.ContactZ) / horizontal;
            float tPostStumps = BouncePos.z / -_vzPost;
            TimeToStumps = TimeToBounce + tPostStumps;
            ContactPos = PositionAt(TimeToContact);
            StumpPos = PositionAt(TimeToStumps);
        }

        public Vector3 PositionAt(float t)
        {
            if (t <= TimeToBounce)
            {
                float f = TimeToBounce > 0f ? t / TimeToBounce : 0f;
                // Swing: smooth lateral curve from release x to bounce x, extra drift late.
                float baseX = Mathf.Lerp(_xRelease, Spec.LineX - Spec.SwingMetres, f);
                float swingX = Spec.SwingMetres * f * f;
                float y = ReleasePos.y + _vyPre * t - 0.5f * CricketScale.Gravity * t * t;
                return new Vector3(baseX + swingX, Mathf.Max(y, CricketScale.BallRadius),
                                   ReleasePos.z + _vzPre * t);
            }
            float tp = t - TimeToBounce;
            float totalPost = Mathf.Max(TimeToStumps - TimeToBounce, 0.0001f);
            float fp = Mathf.Clamp01(tp / totalPost);
            float x = Spec.LineX + Spec.DeviationMetres * fp;
            float yy = BouncePos.y + _vyPost * tp - 0.5f * CricketScale.Gravity * tp * tp;
            return new Vector3(x, Mathf.Max(yy, CricketScale.BallRadius), BouncePos.z + _vzPost * tp);
        }

        public Vector3 VelocityAt(float t)
        {
            float e = 0.004f;
            return (PositionAt(t + e) - PositionAt(Mathf.Max(0f, t - e))) / (t + e - Mathf.Max(0f, t - e));
        }
    }

    /// <summary>Seeded net-bowler delivery generator (Stage 1). Same seed+index = same ball, always.</summary>
    public static class DeliveryGenerator
    {
        public static DeliverySpec Generate(int sessionSeed, int ballIndex)
        {
            var rng = new System.Random(sessionSeed * 100003 + ballIndex * 9176 + 17);
            bool spin = rng.NextDouble() < 0.32;
            var spec = new DeliverySpec { Seed = sessionSeed * 1000 + ballIndex, IsSpin = spin };

            if (spin)
            {
                int pick = rng.Next(3);
                spec.Type = pick == 0 ? DeliveryType.OffBreak : (pick == 1 ? DeliveryType.LegBreak : DeliveryType.Googly);
                spec.SpeedKmh = 75f + (float)rng.NextDouble() * 20f; // 75-95
                // Off break turns into the RH batter (-x), leg break away (+x), googly the other way.
                float turn = 0.12f + (float)rng.NextDouble() * 0.22f;
                spec.DeviationMetres = spec.Type == DeliveryType.LegBreak ? turn : -turn;
                spec.SwingMetres = ((float)rng.NextDouble() - 0.5f) * 0.08f; // drift
            }
            else
            {
                int pick = rng.Next(100);
                spec.Type = pick < 26 ? DeliveryType.Outswing
                          : pick < 48 ? DeliveryType.Inswing
                          : pick < 62 ? DeliveryType.Bouncer
                          : pick < 76 ? DeliveryType.Yorker
                          : pick < 88 ? DeliveryType.Slower
                          : DeliveryType.Outswing;
                spec.SpeedKmh = spec.Type == DeliveryType.Slower
                    ? 120f + (float)rng.NextDouble() * 6f
                    : 126f + (float)rng.NextDouble() * 19f; // up to 145
                float swing = 0.10f + (float)rng.NextDouble() * 0.28f;
                spec.SwingMetres = spec.Type == DeliveryType.Outswing ? swing
                                 : spec.Type == DeliveryType.Inswing ? -swing
                                 : ((float)rng.NextDouble() - 0.5f) * 0.10f;
                spec.DeviationMetres = ((float)rng.NextDouble() - 0.5f) * 0.14f; // seam
            }

            // Length: type-driven bands, otherwise weighted across all four bands.
            float length;
            if (spec.Type == DeliveryType.Yorker) length = 0.4f + (float)rng.NextDouble() * 1.5f;
            else if (spec.Type == DeliveryType.Bouncer) length = 8.4f + (float)rng.NextDouble() * 2.4f;
            else
            {
                double r = rng.NextDouble();
                if (r < 0.14) length = 0.5f + (float)rng.NextDouble() * 1.4f;        // yorker 0-2
                else if (r < 0.44) length = 2.2f + (float)rng.NextDouble() * 3.6f;   // full 2-6
                else if (r < 0.78) length = 6.1f + (float)rng.NextDouble() * 1.8f;   // good 6-8
                else length = 8.2f + (float)rng.NextDouble() * 2.6f;                 // short 8-11
            }
            spec.LengthFromStumps = length;
            // Line: mostly around off stump / fourth stump, occasionally straight or wide-ish.
            spec.LineX = 0.05f + ((float)rng.NextDouble() - 0.35f) * 0.85f;
            return spec;
        }
    }
}
