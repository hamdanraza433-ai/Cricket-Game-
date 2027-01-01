using System;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Fielding
{
    /// <summary>Which set of stumps a throw/run refers to. BatterEnd z=0, BowlerEnd z=20.12.</summary>
    public enum PitchEnd { BatterEnd, BowlerEnd }

    public struct FieldPosition
    {
        public string Name;
        public Vector3 Pos;        // ground position, metres (batter stumps z=0, +x off side RH)
        public bool CloseCatcher;  // slip/gully-type catching position
        public FieldPosition(string name, float x, float z, bool close = false)
        {
            Name = name; Pos = new Vector3(x, 0f, z); CloseCatcher = close;
        }
    }

    /// <summary>
    /// Stage 2 fielding + running model. Pure/deterministic so every rule is unit-testable.
    ///
    /// Documented models:
    /// - Chase selection: fielder with the smallest time-to-intercept (reaction 0.25 s,
    ///   chase speed 7.2 m/s, ball moving at its current ground velocity), NOT just the
    ///   closest fielder.
    /// - Throw target: the end whose incoming batter is furthest from safety (largest
    ///   distance still to run to ground their bat beyond that end's popping crease).
    ///   If neither batter is running, the ball is returned to the keeper (BatterEnd).
    /// - Run-out: throw breaks the stumps strictly before the incoming batter grounds
    ///   beyond the crease; a dead tie is safe (benefit of the doubt).
    /// - Catch (outfield): ball still airborne (not bounced), within 1.35 m horizontally
    ///   of a fielder and between 0.25 m and 2.6 m high. Outside that = no catch, always.
    /// - Edge catch (keeper/slips): chance = clamp(1.05 - 0.45*distance
    ///   - 0.03*max(0, ballSpeed-9), 0.05, 0.97), rolled once with a seeded RNG.
    ///   A drop can only happen through this formula, never invisibly.
    /// - Boundary: crossing the 68 m rope after a bounce = 4, on the full = 6.
    ///   The boundary allowance replaces runs run (never double-counted).
    /// - Running: crease-to-crease distance = 20.12 - 2*1.22 = 17.68 m. A run completes
    ///   when both batters ground beyond the opposite creases; strike swaps on odd runs.
    ///   Cancel before completion sends both back to the creases they left; no run counts.
    /// </summary>
    public static class FieldingModel
    {
        public const float FielderSpeed = 7.2f;       // m/s chase speed
        public const float ReactionSeconds = 0.25f;
        public const float CatchRadius = 1.35f;       // horizontal metres
        public const float CatchMaxHeight = 2.6f;
        public const float CatchMinHeight = 0.25f;
        public const float BatterRunSpeed = 6.9f;     // m/s between wickets
        public static float RunDistance
        {
            get { return CricketScale.PitchLength - 2f * CricketScale.CreaseFromStumps; } // 17.68
        }
        public static float CreaseZ(PitchEnd end)
        {
            return end == PitchEnd.BatterEnd
                ? CricketScale.CreaseFromStumps
                : CricketScale.PitchLength - CricketScale.CreaseFromStumps;
        }
        public static float StumpsZ(PitchEnd end)
        {
            return end == PitchEnd.BatterEnd ? 0f : CricketScale.PitchLength;
        }

        /// <summary>11 fielders per preset: index 0 = Bowler, 1 = Keeper, 2..10 = others.</summary>
        public static FieldPosition[] Preset(FieldPreset preset)
        {
            switch (preset)
            {
                case FieldPreset.Attacking:
                    return new[]
                    {
                        new FieldPosition("Bowler", 0.8f, 17.6f),
                        new FieldPosition("Keeper", 0.15f, -3.4f),
                        new FieldPosition("First Slip", 1.4f, -4.2f, true),
                        new FieldPosition("Second Slip", 2.5f, -4.9f, true),
                        new FieldPosition("Gully", 6.0f, -1.0f, true),
                        new FieldPosition("Point", 14f, 4f),
                        new FieldPosition("Cover", 13f, 13f),
                        new FieldPosition("Mid Off", 7f, 24f),
                        new FieldPosition("Mid On", -7f, 24f),
                        new FieldPosition("Midwicket", -15f, 10f),
                        new FieldPosition("Square Leg", -13f, 2f),
                    };
                case FieldPreset.Defensive:
                    return new[]
                    {
                        new FieldPosition("Bowler", 0.8f, 17.6f),
                        new FieldPosition("Keeper", 0.15f, -3.4f),
                        new FieldPosition("Third Man", 28f, -18f),
                        new FieldPosition("Deep Point", 42f, 8f),
                        new FieldPosition("Deep Cover", 38f, 28f),
                        new FieldPosition("Long Off", 18f, 52f),
                        new FieldPosition("Long On", -18f, 52f),
                        new FieldPosition("Deep Midwicket", -42f, 24f),
                        new FieldPosition("Deep Square Leg", -44f, 2f),
                        new FieldPosition("Fine Leg", -24f, -24f),
                        new FieldPosition("Deep Extra Cover", 30f, 40f),
                    };
                default: // Balanced
                    return new[]
                    {
                        new FieldPosition("Bowler", 0.8f, 17.6f),
                        new FieldPosition("Keeper", 0.15f, -3.4f),
                        new FieldPosition("First Slip", 1.5f, -4.3f, true),
                        new FieldPosition("Gully", 7f, 0f, true),
                        new FieldPosition("Point", 18f, 5f),
                        new FieldPosition("Cover", 17f, 15f),
                        new FieldPosition("Mid Off", 8f, 27f),
                        new FieldPosition("Mid On", -8f, 27f),
                        new FieldPosition("Midwicket", -19f, 12f),
                        new FieldPosition("Square Leg", -16f, 3f),
                        new FieldPosition("Fine Leg", -14f, -12f),
                    };
            }
        }

        public static int CloseCatcherCount(FieldPreset preset)
        {
            int n = 0;
            foreach (var p in Preset(preset)) if (p.CloseCatcher) n++;
            return n;
        }

        /// <summary>
        /// Seconds until a fielder can reach the moving ball (ground plane).
        /// Solves |ball + vel*t - fielder| = speed * max(0, t - reaction).
        /// Returns +Infinity if the ball outruns the fielder.
        /// </summary>
        public static float TimeToIntercept(Vector3 fielderPos, Vector3 ballPos, Vector3 ballGroundVel,
                                            float speed = FielderSpeed, float reaction = ReactionSeconds)
        {
            Vector2 f = new Vector2(fielderPos.x, fielderPos.z);
            Vector2 b = new Vector2(ballPos.x, ballPos.z);
            Vector2 v = new Vector2(ballGroundVel.x, ballGroundVel.z);
            Vector2 d = b - f;
            if (v.sqrMagnitude < 0.01f)
                return reaction + d.magnitude / speed;
            // |d + v t|^2 = speed^2 (t - reaction)^2  ->  A t^2 + B t + C = 0
            float A = v.sqrMagnitude - speed * speed;
            float B = 2f * (Vector2.Dot(d, v) + speed * speed * reaction);
            float C = d.sqrMagnitude - speed * speed * reaction * reaction;
            if (Mathf.Abs(A) < 0.0001f)
            {
                if (Mathf.Abs(B) < 0.0001f) return float.PositiveInfinity;
                float tLin = -C / B;
                return tLin >= reaction ? tLin : float.PositiveInfinity;
            }
            float disc = B * B - 4f * A * C;
            if (disc < 0f) return float.PositiveInfinity;
            float sq = Mathf.Sqrt(disc);
            float t1 = (-B - sq) / (2f * A);
            float t2 = (-B + sq) / (2f * A);
            float best = float.PositiveInfinity;
            if (t1 >= reaction && t1 < best) best = t1;
            if (t2 >= reaction && t2 < best) best = t2;
            return best;
        }

        /// <summary>Index of the fielder who can reach the ball soonest (ties: lowest index).</summary>
        public static int ChooseChaser(Vector3[] fielderPositions, Vector3 ballPos, Vector3 ballGroundVel)
        {
            int best = -1;
            float bestTime = float.PositiveInfinity;
            for (int i = 0; i < fielderPositions.Length; i++)
            {
                float t = TimeToIntercept(fielderPositions[i], ballPos, ballGroundVel);
                if (t < bestTime) { bestTime = t; best = i; }
            }
            if (best < 0) // ball outruns everyone: closest fielder still chases (boundary save attempt)
            {
                float bestDist = float.MaxValue;
                for (int i = 0; i < fielderPositions.Length; i++)
                {
                    float dist = Vector3.Distance(fielderPositions[i], ballPos);
                    if (dist < bestDist) { bestDist = dist; best = i; }
                }
            }
            return best;
        }

        /// <summary>True once the batter has grounded beyond that end's popping crease.</summary>
        public static bool IsSafeAtEnd(float batterZ, PitchEnd end)
        {
            return end == PitchEnd.BatterEnd
                ? batterZ <= CreaseZ(end)
                : batterZ >= CreaseZ(end);
        }

        /// <summary>
        /// Throw-target rule (documented above): the end whose incoming batter has the
        /// most ground still to cover. batterADest/batterBDest = end each is running to.
        /// If nobody is running, return the ball to the keeper (BatterEnd).
        /// </summary>
        public static PitchEnd ChooseThrowEnd(bool running,
                                              float batterAZ, PitchEnd batterADest,
                                              float batterBZ, PitchEnd batterBDest)
        {
            if (!running) return PitchEnd.BatterEnd;
            float aRemaining = IsSafeAtEnd(batterAZ, batterADest)
                ? 0f : Mathf.Abs(CreaseZ(batterADest) - batterAZ);
            float bRemaining = IsSafeAtEnd(batterBZ, batterBDest)
                ? 0f : Mathf.Abs(CreaseZ(batterBDest) - batterBZ);
            return aRemaining >= bRemaining ? batterADest : batterBDest;
        }

        /// <summary>Run-out iff the throw breaks the stumps strictly before the batter is safe.</summary>
        public static bool IsRunOut(float throwArrivalTime, float batterSafeTime)
        {
            return throwArrivalTime < batterSafeTime;
        }

        /// <summary>Seconds for a batter at z to ground beyond the destination crease.</summary>
        public static float TimeToSafety(float batterZ, PitchEnd dest, float speed = BatterRunSpeed)
        {
            if (IsSafeAtEnd(batterZ, dest)) return 0f;
            return Mathf.Abs(CreaseZ(dest) - batterZ) / speed;
        }

        /// <summary>Boundary classification from trajectory facts. 0 = not a boundary.</summary>
        public static int BoundaryRuns(float distanceFromPitchCentre, bool bouncedBeforeCrossing)
        {
            if (distanceFromPitchCentre < CricketScale.BoundaryRadius) return 0;
            return bouncedBeforeCrossing ? 4 : 6;
        }

        public static bool StrikerIsAAfterRuns(bool strikerIsA, int completedRuns)
        {
            return completedRuns % 2 == 0 ? strikerIsA : !strikerIsA;
        }

        /// <summary>Outfield catch window (documented above). All three conditions required.</summary>
        public static bool CanCatch(float horizontalDistance, float ballHeight, bool bounced)
        {
            return !bounced
                   && horizontalDistance <= CatchRadius
                   && ballHeight >= CatchMinHeight
                   && ballHeight <= CatchMaxHeight;
        }

        /// <summary>Keeper/slip edge-catch chance (documented formula, clamped 0.05..0.97).</summary>
        public static float EdgeCatchChance(float distanceMetres, float ballSpeedMs)
        {
            float p = 1.05f - 0.45f * distanceMetres
                      - 0.03f * Mathf.Max(0f, ballSpeedMs - 9f);
            return Mathf.Clamp(p, 0.05f, 0.97f);
        }

        public static bool RollEdgeCatch(float distanceMetres, float ballSpeedMs, int rngSeed)
        {
            var rng = new System.Random(rngSeed);
            return rng.NextDouble() < EdgeCatchChance(distanceMetres, ballSpeedMs);
        }
    }

    /// <summary>
    /// Two batters running between creases (Stage 2 practice model, documented in
    /// FieldingModel). Pure logic: positions are z along the pitch; lanes (x) are
    /// presentation. Pressing RUN mid-leg queues another run; CANCEL reverses both
    /// batters to the creases they left and clears the queue.
    /// </summary>
    public class RunnerPair
    {
        public float PosA, PosB;                 // z positions
        public bool StrikerIsA = true;
        public bool Running { get; private set; }
        public bool Cancelling { get; private set; }
        public int QueuedRuns { get; private set; }
        public int CompletedThisBall { get; private set; }

        private float _destA, _destB, _legStartA, _legStartB;

        public PitchEnd DestEndA { get { return _destA > CricketScale.PitchLength / 2f ? PitchEnd.BowlerEnd : PitchEnd.BatterEnd; } }
        public PitchEnd DestEndB { get { return _destB > CricketScale.PitchLength / 2f ? PitchEnd.BowlerEnd : PitchEnd.BatterEnd; } }

        /// <summary>Place A on strike at the batter's crease, B at the bowler's crease.</summary>
        public void ResetForBall(bool strikerIsA)
        {
            StrikerIsA = strikerIsA;
            PosA = strikerIsA ? FieldingModel.CreaseZ(PitchEnd.BatterEnd)
                              : FieldingModel.CreaseZ(PitchEnd.BowlerEnd);
            PosB = strikerIsA ? FieldingModel.CreaseZ(PitchEnd.BowlerEnd)
                              : FieldingModel.CreaseZ(PitchEnd.BatterEnd);
            _destA = PosA; _destB = PosB;
            Running = false; Cancelling = false;
            QueuedRuns = 0; CompletedThisBall = 0;
        }

        public void PressRun()
        {
            if (!Running) BeginLeg();
            else if (!Cancelling) QueuedRuns++;
            else { Cancelling = false; BeginLegFromCurrent(); } // change of mind: go again
        }

        public void PressCancel()
        {
            if (!Running) return;
            QueuedRuns = 0;
            Cancelling = true;
            _destA = _legStartA;
            _destB = _legStartB;
        }

        private void BeginLeg()
        {
            _legStartA = PosA; _legStartB = PosB;
            BeginLegFromCurrent();
            Running = true;
            Cancelling = false;
        }

        private void BeginLegFromCurrent()
        {
            float near = FieldingModel.CreaseZ(PitchEnd.BatterEnd);
            float far = FieldingModel.CreaseZ(PitchEnd.BowlerEnd);
            _destA = PosA < CricketScale.PitchLength / 2f ? far : near;
            _destB = PosB < CricketScale.PitchLength / 2f ? far : near;
            Running = true;
        }

        /// <summary>Advance both batters. Returns true on the frame a run completes.</summary>
        public bool Update(float dt, float speed = FieldingModel.BatterRunSpeed)
        {
            if (!Running) return false;
            PosA = MoveTowards(PosA, _destA, speed * dt);
            PosB = MoveTowards(PosB, _destB, speed * dt);
            if (Mathf.Abs(PosA - _destA) > 0.001f || Mathf.Abs(PosB - _destB) > 0.001f)
                return false;
            // Both grounded beyond the creases they were heading for.
            if (Cancelling)
            {
                Running = false;
                Cancelling = false;
                return false;
            }
            CompletedThisBall++;
            StrikerIsA = !StrikerIsA;
            _legStartA = PosA; _legStartB = PosB;
            if (QueuedRuns > 0)
            {
                QueuedRuns--;
                BeginLegFromCurrent();
            }
            else Running = false;
            return true;
        }

        private static float MoveTowards(float from, float to, float maxDelta)
        {
            if (Mathf.Abs(to - from) <= maxDelta) return to;
            return from + Mathf.Sign(to - from) * maxDelta;
        }
    }
}
