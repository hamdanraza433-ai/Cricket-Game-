using System;

namespace TestCricket.Core
{
    /// Pure umpiring / running decision logic (no Unity dependency, unit-testable).
    /// Coordinates: x = lateral metres from middle stump (+ = leg side for a
    /// right-hand batter), y = height above ground at impact / stumps.
    /// Stumps are 0.2286 m wide (half-width 0.1143) and 0.711 m tall; we allow
    /// ball-radius margin in the projection checks.
    public static class DecisionEngine
    {
        public const float StumpHalfWidth = 0.16f;   // incl. ball radius margin
        public const float StumpHeight = 0.76f;      // incl. ball radius margin
        public const float LegStumpLine = 0.114f;    // pitching outside leg if x beyond this

        public struct LbwResult
        {
            public bool Out;
            public string Reason;
        }

        /// LBW under the Laws (simplified but faithful):
        /// - pitching outside leg stump: never out.
        /// - impact outside off stump when a genuine shot was offered: not out.
        /// - impact outside the line of the stumps (either side, no shot for
        ///   off side) still needs the ball to be hitting the stumps.
        /// - projected path must hit the stumps (line + height).
        /// pitchingX = where the ball bounced (NaN for a full toss).
        /// impactX/impactY = pad impact point. stumpX/stumpY = projected
        /// position when the ball would reach the stumps.
        public static LbwResult Lbw(float pitchingX, float impactX, float impactY,
            float stumpX, float stumpY, bool shotOffered)
        {
            // NaN anywhere except pitching (full toss) = no reliable
            // tracking: never give it out on garbage coordinates.
            if (float.IsNaN(impactX) || float.IsNaN(impactY)
                || float.IsNaN(stumpX) || float.IsNaN(stumpY))
                return new LbwResult { Out = false, Reason = "No reliable tracking" };
            if (!float.IsNaN(pitchingX) && pitchingX > LegStumpLine)
                return new LbwResult { Out = false, Reason = "Pitching outside leg stump" };
            if (impactY > StumpHeight + 0.25f)
                return new LbwResult { Out = false, Reason = "Impact too high" };
            if (shotOffered && impactX < -StumpHalfWidth)
                return new LbwResult { Out = false, Reason = "Impact outside off, shot offered" };
            if (Math.Abs(impactX) > 0.55f)
                return new LbwResult { Out = false, Reason = "Impact well outside the line" };
            if (Math.Abs(stumpX) > StumpHalfWidth)
                return new LbwResult { Out = false, Reason = stumpX > 0 ? "Missing leg stump" : "Missing off stump" };
            if (stumpY > StumpHeight)
                return new LbwResult { Out = false, Reason = "Going over the stumps" };
            if (stumpY < 0f)
                return new LbwResult { Out = false, Reason = "Bouncing before the stumps" };
            return new LbwResult { Out = true, Reason = "Hitting the stumps" };
        }

        /// Run-out: the throw breaks the wicket at time throwArrival (seconds
        /// from the throw). The batter needs batterTimeToCrease seconds to make
        /// the crease. directHit = throw hits the stumps without collection;
        /// otherwise the keeper/bowler needs collectTime extra to gather and
        /// break the wicket. Out only if the wicket is broken first.
        public static bool RunOut(float throwArrival, float batterTimeToCrease,
            bool directHit, float collectTime = 0.28f)
        {
            if (float.IsNaN(throwArrival) || float.IsNaN(batterTimeToCrease)) return false;
            float brokenAt = throwArrival + (directHit ? 0f : collectTime);
            return brokenAt < batterTimeToCrease;
        }

        /// Stumping: keeper breaks the wicket while the striker is out of the
        /// crease (no part of bat/body grounded behind the popping crease) and
        /// the ball is not a no-ball. Wide-ball stumpings are legal.
        public static bool Stumped(float strikerDistanceBeyondCrease, bool isNoBall)
        {
            if (isNoBall) return false;
            return strikerDistanceBeyondCrease > 0.05f;
        }

        /// Can a dismissal be given off this delivery? Bowled/caught/LBW/
        /// stumped are impossible off a no-ball; run-out is always possible;
        /// stumped is possible off a wide.
        public static bool DismissalPossible(Dismissal how, ExtraType extra)
        {
            if (how == Dismissal.None) return false;
            if (how == Dismissal.RunOut) return true;
            if (extra == ExtraType.NoBall) return false;
            if (extra == ExtraType.Wide) return how == Dismissal.Stumped;
            return true;
        }
    }
}
