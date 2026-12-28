using System;
using System.Globalization;

namespace TestCricket.Core
{
    /// <summary>Outcome of a DRS review, before the original decision is applied.</summary>
    public enum DrsVerdict
    {
        /// <summary>Technology clearly shows the batter is out.</summary>
        Out,

        /// <summary>Technology clearly shows the batter is not out.</summary>
        NotOut,

        /// <summary>
        /// Marginal call: the on-field umpire's original decision stands
        /// and the reviewing team keeps its review.
        /// </summary>
        UmpiresCall,
    }

    /// <summary>Result of an LBW review (ball-tracking / Hawk-Eye style).</summary>
    public struct DrsLbwResult
    {
        /// <summary>Clear out / clear not out / umpire's call.</summary>
        public DrsVerdict Verdict;

        /// <summary>Decision that actually applies, after umpire's call is resolved.</summary>
        public bool FinalOut;

        /// <summary>
        /// True when the review is not consumed: either the decision was
        /// overturned, or it was umpire's call. False only when a clear
        /// review merely confirms the original decision.
        /// </summary>
        public bool ReviewRetained;

        /// <summary>Broadcast line, e.g. "PITCHING: IN LINE".</summary>
        public string PitchingText;

        /// <summary>Broadcast line, e.g. "IMPACT: IN LINE".</summary>
        public string ImpactText;

        /// <summary>Broadcast line, e.g. "WICKETS: HITTING".</summary>
        public string WicketsText;

        /// <summary>One-line human summary of the review outcome.</summary>
        public string Summary;
    }

    /// <summary>Result of a caught-behind / edge review (Snicko style).</summary>
    public struct DrsEdgeResult
    {
        /// <summary>Clear edge / clear no edge / umpire's call.</summary>
        public DrsVerdict Verdict;

        /// <summary>Decision that actually applies, after umpire's call is resolved.</summary>
        public bool FinalOut;

        /// <summary>True when the review is not consumed (overturn or umpire's call).</summary>
        public bool ReviewRetained;

        /// <summary>Snicko spike strength, clamped to 0..1.</summary>
        public float SnickoSpike;

        /// <summary>One-line human summary of the review outcome.</summary>
        public string Summary;
    }

    /// <summary>
    /// Pure DRS (Decision Review System) logic: LBW ball-tracking reviews,
    /// edge/Snicko reviews, per-innings review allowances and AI review
    /// judgement. No Unity dependency, so it is unit-testable headless.
    /// Coordinates match <see cref="DecisionEngine"/>: x = lateral metres
    /// from middle stump (+ = leg side for a right-hand batter),
    /// y = height above ground. <see cref="DecisionEngine.Lbw"/> is the
    /// underlying truth; this class layers the marginal "umpire's call"
    /// zones and review-retention rules on top of it.
    /// </summary>
    public static class DrsEngine
    {
        /// <summary>Reviews each team gets per innings.</summary>
        public const int ReviewsPerInnings = 2;

        // Marginal (umpire's call) zones. Each straddles a DecisionEngine
        // boundary: stump half-width 0.16, stump height 0.76, and the
        // outside-off impact line at -0.16.
        /// <summary>Inner edge of the marginal stump-line zone, |stumpX| in metres.</summary>
        public const float MarginalStumpXMin = 0.10f;

        /// <summary>Outer edge of the marginal stump-line zone, |stumpX| in metres.</summary>
        public const float MarginalStumpXMax = 0.22f;

        /// <summary>Lower edge of the marginal stump-height zone, stumpY in metres.</summary>
        public const float MarginalStumpYMin = 0.65f;

        /// <summary>Upper edge of the marginal stump-height zone, stumpY in metres.</summary>
        public const float MarginalStumpYMax = 0.87f;

        /// <summary>Outer (off-side) edge of the marginal impact zone, impactX in metres.</summary>
        public const float MarginalImpactXMin = -0.22f;

        /// <summary>Inner edge of the marginal impact zone, impactX in metres.</summary>
        public const float MarginalImpactXMax = -0.10f;

        /// <summary>Snicko spike at or above this is a clear edge.</summary>
        public const float ClearEdgeSpike = 0.55f;

        /// <summary>Snicko spike at or below this is clearly no edge.</summary>
        public const float ClearNoEdgeSpike = 0.25f;

        /// <summary>
        /// Review an LBW decision with ball tracking.
        /// Pitching outside leg, or impact clearly outside off when a shot
        /// was offered, is a clear not-out however close the projection is.
        /// Otherwise a projection in a marginal zone (line, height, or
        /// impact near the outside-off boundary with a shot offered) is
        /// umpire's call: the original decision stands and the review is
        /// retained. A clear verdict that disagrees with the original
        /// overturns it and the review is retained; a clear verdict that
        /// agrees upholds it and the review is lost.
        /// </summary>
        /// <param name="pitchingX">Where the ball bounced (NaN for a full toss).</param>
        /// <param name="impactX">Pad impact point, lateral metres from middle stump.</param>
        /// <param name="impactY">Pad impact height above ground, metres.</param>
        /// <param name="stumpX">Projected lateral position at the stumps, metres.</param>
        /// <param name="stumpY">Projected height at the stumps, metres.</param>
        /// <param name="shotOffered">True if the batter offered a genuine shot.</param>
        /// <param name="originalOut">The on-field umpire's original decision.</param>
        public static DrsLbwResult ReviewLbw(float pitchingX, float impactX, float impactY,
            float stumpX, float stumpY, bool shotOffered, bool originalOut)
        {
            // No reliable tracking: technology cannot overturn, so the
            // original decision stands and the review is retained.
            if (float.IsNaN(impactX) || float.IsNaN(impactY)
                || float.IsNaN(stumpX) || float.IsNaN(stumpY))
                return new DrsLbwResult { Verdict = DrsVerdict.UmpiresCall,
                    FinalOut = originalOut, ReviewRetained = true,
                    PitchingText = "PITCHING: NO TRACKING",
                    ImpactText = "IMPACT: NO TRACKING",
                    WicketsText = "WICKETS: NO TRACKING",
                    Summary = "UMPIRE'S CALL - no reliable ball tracking, original decision stands. Review retained." };
            DecisionEngine.LbwResult truth = DecisionEngine.Lbw(
                pitchingX, impactX, impactY, stumpX, stumpY, shotOffered);

            bool pitchingOutsideLeg =
                !float.IsNaN(pitchingX) && pitchingX > DecisionEngine.LegStumpLine;
            bool impactClearOutsideOff = shotOffered && impactX < MarginalImpactXMin;
            bool impactMarginal = shotOffered
                && impactX >= MarginalImpactXMin && impactX <= MarginalImpactXMax;

            // A clear miss in one dimension is clear overall, even if the
            // other dimension happens to sit in its marginal band (e.g. a
            // ball clipping leg stump line-wise but sailing well over).
            bool lineClearMiss = Math.Abs(stumpX) > MarginalStumpXMax;
            bool heightClearMiss = stumpY > MarginalStumpYMax || stumpY < 0f;
            bool wicketsClearMiss = lineClearMiss || heightClearMiss;
            bool wicketsMarginal = !wicketsClearMiss
                && (Math.Abs(stumpX) >= MarginalStumpXMin || stumpY >= MarginalStumpYMin);

            // Clear not-outs that no marginal projection can rescue. Each of
            // these also makes DecisionEngine.Lbw return not out.
            bool clearNotOut = pitchingOutsideLeg
                || impactClearOutsideOff
                || wicketsClearMiss
                || impactY > DecisionEngine.StumpHeight + 0.25f
                || Math.Abs(impactX) > 0.55f;

            DrsVerdict verdict;
            bool finalOut;
            bool retained;
            string marginalElement = null;

            if (!clearNotOut && (wicketsMarginal || impactMarginal))
            {
                verdict = DrsVerdict.UmpiresCall;
                finalOut = originalOut;
                retained = true;
                marginalElement = wicketsMarginal && impactMarginal
                    ? "impact and wickets"
                    : wicketsMarginal ? "wickets" : "impact";
            }
            else
            {
                // Clear verdict: trust DecisionEngine as the truth.
                verdict = truth.Out ? DrsVerdict.Out : DrsVerdict.NotOut;
                finalOut = truth.Out;
                retained = truth.Out != originalOut;
            }

            return new DrsLbwResult
            {
                Verdict = verdict,
                FinalOut = finalOut,
                ReviewRetained = retained,
                PitchingText = PitchingText(pitchingX, pitchingOutsideLeg),
                ImpactText = ImpactText(impactX, impactMarginal && verdict == DrsVerdict.UmpiresCall),
                WicketsText = WicketsText(stumpX, stumpY,
                    wicketsMarginal && verdict == DrsVerdict.UmpiresCall),
                Summary = LbwSummary(verdict, finalOut, retained, truth.Reason, marginalElement),
            };
        }

        /// <summary>
        /// Review a caught-behind decision with Snicko. A spike of
        /// <see cref="ClearEdgeSpike"/> or more is a clear edge (out), a
        /// spike of <see cref="ClearNoEdgeSpike"/> or less is clearly no
        /// edge (not out), and anything between is umpire's call: the
        /// original decision stands and the review is retained. As with
        /// LBW, an overturn retains the review and a clear confirmation
        /// loses it.
        /// </summary>
        /// <param name="spike">Snicko spike strength, 0..1 (clamped; NaN counts as 0).</param>
        /// <param name="originalOut">The on-field umpire's original decision.</param>
        public static DrsEdgeResult ReviewEdge(float spike, bool originalOut)
        {
            float clamped = float.IsNaN(spike) ? 0f : Clamp01(spike);

            DrsVerdict verdict;
            bool finalOut;
            bool retained;
            string finding;

            if (clamped >= ClearEdgeSpike)
            {
                verdict = DrsVerdict.Out;
                finalOut = true;
                retained = !originalOut;
                finding = "clear edge";
            }
            else if (clamped <= ClearNoEdgeSpike)
            {
                verdict = DrsVerdict.NotOut;
                finalOut = false;
                retained = originalOut;
                finding = "no edge";
            }
            else
            {
                verdict = DrsVerdict.UmpiresCall;
                finalOut = originalOut;
                retained = true;
                finding = "inconclusive spike";
            }

            string spikeText = clamped.ToString("0.00", CultureInfo.InvariantCulture);
            string summary;
            if (verdict == DrsVerdict.UmpiresCall)
            {
                summary = "UMPIRE'S CALL - Snicko " + spikeText + " (" + finding
                    + "), original decision stands (" + OutText(finalOut)
                    + "). Review retained.";
            }
            else if (retained)
            {
                summary = "OVERTURNED - Snicko " + spikeText + " (" + finding
                    + "), now " + OutText(finalOut) + ". Review retained.";
            }
            else
            {
                summary = "UPHELD - Snicko " + spikeText + " (" + finding
                    + "), " + OutText(finalOut) + " stands. Review lost.";
            }

            return new DrsEdgeResult
            {
                Verdict = verdict,
                FinalOut = finalOut,
                ReviewRetained = retained,
                SnickoSpike = clamped,
                Summary = summary,
            };
        }

        /// <summary>
        /// How close a projected LBW is to hitting the stumps, 0..1, for
        /// AI review judgement and UI meters. 1.0 is dead centre of the
        /// stumps, ~0.45 is right on the edge of the stump rectangle
        /// (line or top), the marginal umpire's-call band sits roughly in
        /// 0.25..0.65, and a clear miss approaches 0.
        /// </summary>
        /// <param name="stumpX">Projected lateral position at the stumps, metres.</param>
        /// <param name="stumpY">Projected height at the stumps, metres.</param>
        public static float LbwCloseness(float stumpX, float stumpY)
        {
            if (float.IsNaN(stumpX) || float.IsNaN(stumpY)) return 0f;

            // Elliptical distance from the centre of the stumps, normalised
            // so r = 1 is the edge of the stump rectangle on either axis.
            float halfHeight = DecisionEngine.StumpHeight * 0.5f;
            float nx = stumpX / DecisionEngine.StumpHalfWidth;
            float ny = (stumpY - halfHeight) / halfHeight;
            float r = (float)Math.Sqrt(nx * nx + ny * ny);
            return Clamp01(1f - 0.55f * r);
        }

        /// <summary>
        /// Should the AI spend a review on a decision this close? Never
        /// with no reviews left. The bar is high early with one review
        /// left (preserve it), and drops late in the innings or with many
        /// wickets down, when the match situation matters more than
        /// saving the review.
        /// </summary>
        /// <param name="closeness01">
        /// How likely the review is to succeed / how marginal the call was,
        /// 0..1 (e.g. from <see cref="LbwCloseness"/>).
        /// </param>
        /// <param name="reviewsLeft">Reviews the AI team still holds this innings.</param>
        /// <param name="wicketsDown">Wickets down in the innings, 0..10.</param>
        /// <param name="lateInnings">True late in the innings / match.</param>
        public static bool AiShouldReview(float closeness01, int reviewsLeft,
            int wicketsDown, bool lateInnings)
        {
            if (reviewsLeft <= 0 || float.IsNaN(closeness01)) return false;

            float threshold = 0.72f;
            if (lateInnings) threshold -= 0.12f;
            if (wicketsDown >= 7) threshold -= 0.08f;
            else if (wicketsDown <= 2) threshold += 0.05f;

            if (reviewsLeft >= 2) threshold -= 0.05f;      // can afford a punt
            else if (!lateInnings) threshold += 0.10f;     // preserve the last one

            if (threshold < 0.45f) threshold = 0.45f;
            if (threshold > 0.90f) threshold = 0.90f;

            return Clamp01(closeness01) >= threshold;
        }

        private static string PitchingText(float pitchingX, bool pitchingOutsideLeg)
        {
            if (float.IsNaN(pitchingX)) return "PITCHING: FULL TOSS";
            // Pitching outside off is legal for LBW, so it reads as in line.
            return pitchingOutsideLeg ? "PITCHING: OUTSIDE LEG" : "PITCHING: IN LINE";
        }

        private static string ImpactText(float impactX, bool showUmpiresCall)
        {
            if (showUmpiresCall) return "IMPACT: UMPIRE'S CALL";
            if (impactX < -DecisionEngine.StumpHalfWidth) return "IMPACT: OUTSIDE OFF";
            if (impactX > DecisionEngine.StumpHalfWidth) return "IMPACT: OUTSIDE LEG";
            return "IMPACT: IN LINE";
        }

        private static string WicketsText(float stumpX, float stumpY, bool showUmpiresCall)
        {
            if (showUmpiresCall) return "WICKETS: UMPIRE'S CALL";
            bool hitting = Math.Abs(stumpX) <= DecisionEngine.StumpHalfWidth
                && stumpY >= 0f && stumpY <= DecisionEngine.StumpHeight;
            return hitting ? "WICKETS: HITTING" : "WICKETS: MISSING";
        }

        private static string LbwSummary(DrsVerdict verdict, bool finalOut,
            bool retained, string truthReason, string marginalElement)
        {
            if (verdict == DrsVerdict.UmpiresCall)
            {
                return "UMPIRE'S CALL on " + marginalElement
                    + " - original decision stands (" + OutText(finalOut)
                    + "). Review retained.";
            }
            if (retained)
            {
                return "OVERTURNED - " + truthReason + ", now " + OutText(finalOut)
                    + ". Review retained.";
            }
            return "UPHELD - " + truthReason + ", " + OutText(finalOut)
                + " stands. Review lost.";
        }

        private static string OutText(bool isOut)
        {
            return isOut ? "OUT" : "NOT OUT";
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    /// <summary>
    /// Review allowances for a match: each team (0 and 1) starts every
    /// innings with <see cref="DrsEngine.ReviewsPerInnings"/> reviews.
    /// A review is only consumed when it is used and not retained
    /// (umpire's call and overturns keep the review). Invalid team
    /// indices are ignored rather than throwing, so UI/AI callers can
    /// never crash a match through this class.
    /// </summary>
    public class ReviewBank
    {
        private readonly int[] _remaining = new int[2];

        /// <summary>Create a bank with both teams on a full allowance.</summary>
        public ReviewBank()
        {
            ResetInnings();
        }

        /// <summary>Restore both teams to a full allowance for a new innings.</summary>
        public void ResetInnings()
        {
            _remaining[0] = DrsEngine.ReviewsPerInnings;
            _remaining[1] = DrsEngine.ReviewsPerInnings;
        }

        /// <summary>Reviews the team (0 or 1) still holds this innings; 0 if invalid.</summary>
        public int Remaining(int team)
        {
            return IsValidTeam(team) ? _remaining[team] : 0;
        }

        /// <summary>True if the team (0 or 1) has a review available to spend.</summary>
        public bool CanReview(int team)
        {
            return Remaining(team) > 0;
        }

        /// <summary>
        /// Record a review by the team (0 or 1). Decrements the allowance
        /// only when the review was not retained, never below zero.
        /// </summary>
        /// <param name="team">Team index, 0 or 1.</param>
        /// <param name="retained">True if umpire's call / overturn kept the review.</param>
        /// <returns>True if a review was actually consumed.</returns>
        public bool Use(int team, bool retained)
        {
            if (retained || !CanReview(team)) return false;
            _remaining[team]--;
            return true;
        }

        /// <summary>HUD line for the team (0 or 1), e.g. "REVIEWS LEFT: 1".</summary>
        public string Text(int team)
        {
            return "REVIEWS LEFT: " + Remaining(team).ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsValidTeam(int team)
        {
            return team == 0 || team == 1;
        }
    }
}
