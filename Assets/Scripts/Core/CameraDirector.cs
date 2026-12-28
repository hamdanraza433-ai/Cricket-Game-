using UnityEngine;

namespace TestCricket.Core
{
    /// v0.10.0 TV-broadcast camera director (pure framing math, unit-tested
    /// in BuildScript.SelfTest). Coordinates: pitch along Z, striker stumps
    /// z=+10.06, bowler stumps z=-10.06, bowler run-up starts z=-24.
    ///
    /// Design (judged against real TV + RC/WCC framing):
    ///  - Broadcast is a TELEPHOTO camera high behind the bowler's arm
    ///    (z=-31.5, y=12, vertical FOV ~25.5 idle tightening to ~23 on
    ///    delivery) so the pitch fills the frame vertically, batter +
    ///    keeper + slips sit in the top third, bowler enters bottom.
    ///  - Run-up: slow push-in (dolly + zoom) as the bowler approaches.
    ///  - Delivery: near-fixed camera, damped pan only — ball readable,
    ///    no jitter (critically-damped SmoothDamp in GameController).
    ///  - Shot to outfield: pull-back wide (rise + retreat + zoom out),
    ///    then ONE hard TV-style cut to a boundary camera when the ball
    ///    crosses ~40m, positioned inside the rope so it never clips
    ///    stands/ground.
    ///  - Behind Bowler (gameplay batting view): low over-the-shoulder,
    ///    ball visible from release, FOV 30 -> 27 on delivery.
    ///  - Side On: square-of-wicket tracking.
    ///  - zoom01 user slider scales FOV (0.82x..1.22x) and height.
    public struct CamPose
    {
        public Vector3 Pos; public Vector3 Look; public float Fov;
        public CamPose(Vector3 p, Vector3 l, float f) { Pos = p; Look = l; Fov = f; }
    }

    public static class CameraDirector
    {
        public const float BroadcastIdleFov = 25.5f;
        public const float BroadcastDeliveryFov = 23f;
        public const float BehindBowlerFov = 30f;
        public const float BoundaryCutDist = 40f;

        static float ZoomScale(float zoom01) => Mathf.Lerp(1.22f, 0.82f, Mathf.Clamp01(zoom01));
        static float HeightAdj(float zoom01) => Mathf.Lerp(-1.6f, 2.2f, Mathf.Clamp01(zoom01));

        /// Keep camera inside the rope ellipse (never inside stands) and
        /// above ground. Stands start beyond boundary+~10m.
        public static Vector3 ClampInsideGround(Vector3 p, float boundaryX, float boundaryZ)
        {
            float rx = boundaryX * 0.94f, rz = boundaryZ * 0.94f;
            float e = (p.x * p.x) / (rx * rx) + (p.z * p.z) / (rz * rz);
            if (e > 1f)
            {
                float s = 1f / Mathf.Sqrt(e);
                p.x *= s; p.z *= s;
            }
            p.y = Mathf.Clamp(p.y, 1.6f, 60f);
            return p;
        }

        /// Broadcast idle / between balls: pitch fills frame vertically.
        public static CamPose BroadcastIdle(float zoom01)
        {
            return new CamPose(
                new Vector3(1.3f, 12f + HeightAdj(zoom01), -31.5f),
                new Vector3(0f, 1.5f, 3.8f),
                BroadcastIdleFov * ZoomScale(zoom01));
        }

        /// Run-up push-in: bowlerZ from -24 (mark) to -10.9 (crease).
        public static CamPose BroadcastRunup(float bowlerZ, float zoom01)
        {
            float p = Mathf.Clamp01((bowlerZ + 24f) / 13.1f);
            float e = p * p * (3f - 2f * p);
            return new CamPose(
                new Vector3(1.3f - 0.4f * e, 12f + HeightAdj(zoom01) - 1.2f * e, -31.5f + 2.5f * e),
                new Vector3(0f, 1.5f, Mathf.Lerp(3.8f, 5.0f, e)),
                Mathf.Lerp(BroadcastIdleFov, BroadcastDeliveryFov, e) * ZoomScale(zoom01));
        }

        /// Delivery in flight (not yet struck / ball still in pitch zone):
        /// near-fixed telephoto, gentle pan following the ball.
        public static CamPose BroadcastDelivery(Vector3 ball, float zoom01)
        {
            float panX = Mathf.Clamp(ball.x * 0.35f, -2.2f, 2.2f);
            Vector3 look = Vector3.Lerp(new Vector3(0f, 1.4f, 5.0f),
                new Vector3(ball.x, Mathf.Max(0.5f, ball.y), ball.z), 0.45f);
            return new CamPose(
                new Vector3(0.9f + panX, 10.8f + HeightAdj(zoom01), -29f),
                look, BroadcastDeliveryFov * ZoomScale(zoom01));
        }

        /// Ball struck into the outfield: pull-back wide, whole ground
        /// readable, ball tracked. wide01 grows with ball distance.
        public static CamPose BroadcastWide(Vector3 ball, float boundaryX, float boundaryZ, float zoom01)
        {
            float dist = new Vector2(ball.x, ball.z).magnitude;
            float wide = Mathf.Clamp01((dist - 16f) / 34f);
            Vector3 pos = new Vector3(
                Mathf.Clamp(ball.x * 0.38f, -26f, 26f),
                11f + HeightAdj(zoom01) + wide * 13f,
                -32f - wide * 20f);
            pos = ClampInsideGround(pos, boundaryX, boundaryZ);
            Vector3 look = Vector3.Lerp(new Vector3(0f, 1f, 2f),
                new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 0.55f + wide * 0.35f);
            return new CamPose(pos, look,
                Mathf.Lerp(27f, 46f, wide) * Mathf.Lerp(1f, ZoomScale(zoom01), 0.5f));
        }

        /// Boundary chase camera (hard cut): inside the rope, offset
        /// ~38 degrees from the ball's line so ball + chaser + rope read.
        public static CamPose BoundaryChase(Vector3 ball, float boundaryX, float boundaryZ)
        {
            float ang = Mathf.Atan2(ball.x, ball.z) + 0.66f; // offset angle
            Vector3 pos = new Vector3(Mathf.Sin(ang) * boundaryX * 0.74f, 5.8f,
                                      Mathf.Cos(ang) * boundaryZ * 0.74f);
            pos = ClampInsideGround(pos, boundaryX, boundaryZ);
            return new CamPose(pos,
                new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 30f);
        }

        /// Behind Bowler gameplay batting view: low, over the shoulder,
        /// ball readable from release (release z=-10.9 is ~8.5m ahead).
        public static CamPose BehindBowler(bool ballLive, Vector3 ball, float zoom01)
        {
            Vector3 look = ballLive
                ? Vector3.Lerp(new Vector3(0f, 1.0f, 7.0f),
                    new Vector3(ball.x, Mathf.Max(0.5f, ball.y), ball.z), 0.42f)
                : new Vector3(0f, 1.0f, 7.0f);
            return new CamPose(
                new Vector3(1.15f, 3.15f + HeightAdj(zoom01) * 0.5f, -19.6f),
                look, (ballLive ? 27f : BehindBowlerFov) * ZoomScale(zoom01));
        }

        /// Behind-bowler pull-wide after the shot (keeps orientation).
        public static CamPose BehindBowlerWide(Vector3 ball, float boundaryX, float boundaryZ, float zoom01)
        {
            float dist = new Vector2(ball.x, ball.z).magnitude;
            float wide = Mathf.Clamp01((dist - 16f) / 34f);
            Vector3 pos = ClampInsideGround(new Vector3(
                Mathf.Clamp(ball.x * 0.30f, -20f, 20f),
                5.5f + HeightAdj(zoom01) * 0.5f + wide * 10f,
                -21f - wide * 16f), boundaryX, boundaryZ);
            Vector3 look = Vector3.Lerp(new Vector3(0f, 1f, 4f),
                new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 0.6f + wide * 0.3f);
            return new CamPose(pos, look, Mathf.Lerp(30f, 44f, wide));
        }

        /// Side On: square of the wicket, lateral tracking.
        public static CamPose SideOn(bool ballLive, Vector3 ball, float boundaryX, float zoom01)
        {
            float z = ballLive ? Mathf.Clamp(ball.z, -16f, 26f) : 0f;
            Vector3 look = ballLive
                ? Vector3.Lerp(new Vector3(0f, 1f, 0f),
                    new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 0.65f)
                : new Vector3(0f, 1f, 0f);
            return new CamPose(
                new Vector3(boundaryX * 0.58f, 7.5f + HeightAdj(zoom01), z),
                look, (ballLive ? 29f : 32f) * ZoomScale(zoom01));
        }

        /// Wicket/boundary celebration: closer slow orbit around pitch.
        public static CamPose Celebration(float time)
        {
            float a = time * 0.30f;
            return new CamPose(
                new Vector3(Mathf.Sin(a) * 15.5f, 4.6f, Mathf.Cos(a) * 15.5f + 2f),
                new Vector3(0f, 1.1f, 3.5f), 33f);
        }

        /// Replay angles: 0 side-on slow-mo, 1 stump cam, 2 overhead.
        public static CamPose Replay(int kind, Vector3 ball)
        {
            switch (kind)
            {
                case 1: // stump cam behind keeper, looking down the pitch
                    return new CamPose(new Vector3(0.4f, 1.35f, 14.6f),
                        new Vector3(ball.x * 0.5f, 0.8f, Mathf.Min(ball.z, 8f)), 38f);
                case 2: // overhead tactical
                    return new CamPose(new Vector3(0f, 46f, -6f),
                        new Vector3(ball.x * 0.4f, 0f, ball.z * 0.4f), 42f);
                case 3: // catch replay: low, square, fielder + ball large
                    return new CamPose(new Vector3(
                        Mathf.Clamp(ball.x * 0.55f, -30f, 30f), 2.2f,
                        Mathf.Clamp(ball.z + 13f, -30f, 34f)),
                        new Vector3(ball.x, Mathf.Max(0.5f, ball.y), ball.z), 30f);
                case 4: // wicket replay: low behind striker's stumps
                    return new CamPose(new Vector3(-1.6f, 1.5f, 15.2f),
                        new Vector3(0f, 0.75f, 9.6f), 34f);
                default: // side-on
                    return new CamPose(new Vector3(17f, 2.6f, Mathf.Clamp(ball.z, -10f, 14f)),
                        new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 30f);
            }
        }

        /// v3.0.0 batting close-up: low telephoto from the off side,
        /// striker fills frame (between balls / new batter / milestone).
        /// v3.1.0 minimum distance so the drift never clips the striker.
        public static CamPose BattingCloseUp(Vector3 strikerPos, float drift)
        {
            Vector3 off = new Vector3(4.9f + drift * 0.7f, 1.8f, -5.7f);
            if (off.magnitude < 6.8f) off = off.normalized * 6.8f;
            return new CamPose(strikerPos + off,
                strikerPos + new Vector3(0f, 1.15f, 0f), 30f);
        }
        /// v3.1.0 event-aware replay angle (pure, tested): dismissal kind
        /// (Dismissal enum order) -> Replay() kind. Bowled/LBW get the low
        /// wicket cam, catches the square catch cam, run-out/stumped the
        /// stump cam, everything else side-on.
        public static int ReplayKindForDismissal(int dismissal)
        {
            switch (dismissal)
            {
                case 1: case 3: case 6: return 4; // Bowled, LBW, HitWicket
                case 2: return 3;                 // Caught
                case 4: case 5: return 1;         // RunOut, Stumped
                default: return 0;
            }
        }
        /// Eased blend with an arc lift so big transitions rise over the
        /// pitch instead of swooping through it (pure, tested).
        public static CamPose BlendArc(CamPose a, CamPose b, float t, float lift)
        {
            var p = Blend(a, b, t);
            float e = Mathf.Clamp01(t);
            p.Pos.y += Mathf.Sin(e * Mathf.PI) * lift;
            return p;
        }

        /// v3.0.0 ball-follow chase: behind/above the ball's velocity,
        /// clamped inside the ground (lofted shots, boundary chases).
        public static CamPose BallFollow(Vector3 ball, Vector3 velocity,
            float boundaryX, float boundaryZ)
        {
            Vector3 dir = velocity; dir.y = 0f;
            if (dir.sqrMagnitude < 0.5f) dir = new Vector3(ball.x, 0f, ball.z);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            Vector3 pos = ball - dir * 17f + side * 5f + Vector3.up * 6.5f;
            pos = ClampInsideGround(pos, boundaryX, boundaryZ);
            return new CamPose(pos,
                new Vector3(ball.x, Mathf.Max(0.6f, ball.y), ball.z), 32f);
        }

        /// v3.0.0 cinematic intro: eased dolly from high aerial wide
        /// down into the broadcast idle framing. t01 0..1.
        public static CamPose CinematicIntro(float t01, float zoom01)
        {
            float t = Mathf.Clamp01(t01);
            float e = t * t * t * (t * (t * 6f - 15f) + 10f); // smootherstep
            var wide = new CamPose(new Vector3(38f, 30f, -58f),
                new Vector3(0f, 1f, 4f), 44f);
            return BlendArc(wide, BroadcastIdle(zoom01), e, 3.5f);
        }

        /// Eased blend between two camera poses (smooth transitions
        /// instead of hard cuts where a cut would jar).
        public static CamPose Blend(CamPose a, CamPose b, float t)
        {
            t = Mathf.Clamp01(t);
            float e = t * t * (3f - 2f * t);
            return new CamPose(Vector3.Lerp(a.Pos, b.Pos, e),
                Vector3.Lerp(a.Look, b.Look, e), Mathf.Lerp(a.Fov, b.Fov, e));
        }

        /// Angle (deg) subtended at camera between two world points —
        /// used by self-tests to prove pitch-fill framing.
        public static float SubtendedDeg(Vector3 cam, Vector3 a, Vector3 b)
        {
            return Vector3.Angle(a - cam, b - cam);
        }
    }
}
