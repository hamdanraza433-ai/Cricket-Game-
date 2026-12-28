using System;
using UnityEngine;
using TestCricket.Gameplay;

namespace TestCricket.Core
{
    /// v2.2.0 gameplay-depth layer: pure, unit-testable logic for batting
    /// timing/footwork/edges, bowling variations/conditions, fielding/AI
    /// reactions and captaincy. GameController wires these into the existing
    /// outcome paths; controls, HUD and scoring rules are unchanged.
    public enum TimingGrade { Perfect, Good, Early, Late, Poor }

    public struct TimingResult
    {
        public TimingGrade Grade;
        public float Quality;      // 0..1 contact quality before shot suitability
        public float SignedError;  // seconds, + = late, - = early
        public string Label;
    }

    public struct Variation
    {
        public string Name;
        public float SpeedMul, SwingMul, SpinMul, Seam;
    }

    public static class GameplayDepth
    {
        static float Clamp01(float v) { return float.IsNaN(v) ? 0f : v < 0f ? 0f : v > 1f ? 1f : v; }

        // ---------- 1. Batting depth ----------

        /// Confidence (0..1, grows with runs/time at crease) and stamina
        /// (0..100) widen/narrow the effective timing window.
        public static float EffectiveWindow(float baseWindow, float confidence, int stamina, int ballsFaced)
        {
            float fatigue = ballsFaced > 90 ? Mathf.Min(0.22f, (ballsFaced - 90) / 600f) : 0f;
            float mul = 0.86f + Clamp01(confidence) * 0.30f + (Mathf.Clamp(stamina, 0, 100) - 75) / 500f - fatigue;
            return Mathf.Max(0.07f, baseWindow * Mathf.Clamp(mul, 0.68f, 1.28f));
        }

        public static TimingResult GradeTiming(float signedError, float window)
        {
            float a = Mathf.Abs(signedError);
            float q = Clamp01(1f - a / Mathf.Max(0.05f, window));
            TimingGrade g; string label;
            if (a <= window * 0.18f) { g = TimingGrade.Perfect; label = "PERFECT TIMING!"; }
            else if (a <= window * 0.45f) { g = TimingGrade.Good; label = "Good timing"; }
            else if (a > window) { g = TimingGrade.Poor; label = signedError < 0 ? "Way early" : "Way late"; }
            else if (signedError < 0) { g = TimingGrade.Early; label = "Early on it"; }
            else { g = TimingGrade.Late; label = "Late on it"; }
            // Perfect contact gets a small power bonus, poor timing bleeds pace.
            float quality = g == TimingGrade.Perfect ? Mathf.Min(1f, q * 1.06f)
                : g == TimingGrade.Poor ? q * 0.55f : q;
            return new TimingResult { Grade = g, Quality = quality, SignedError = signedError, Label = label };
        }

        /// Footwork: front-foot shots want full balls, back-foot shots want
        /// short balls; wrong footwork to spin invites the stumping/edge.
        public static float FootworkFactor(int shot, float lengthZ, bool isSpin)
        {
            // lengthZ: ~0 short, ~4.2 good, ~6.5 full, ~9 yorker (pitch coords)
            switch (shot)
            {
                case 0: return lengthZ > 3f ? 1f : 0.88f;                    // defend: get forward
                case 1: case 6: return lengthZ > 5.5f ? 1.05f : lengthZ > 3.5f ? 0.82f : 0.55f; // drives front foot
                case 2: case 5: return lengthZ < 3.2f ? 1.05f : 0.62f;       // cuts back foot
                case 3: return lengthZ < 2.6f ? 1.05f : 0.58f;               // pull/hook back foot
                case 4: return isSpin && lengthZ > 4f ? 1.05f : 0.7f;        // sweep: down to spin
                case 7: return lengthZ > 4.5f ? 1f : 0.66f;                  // loft: get under full ball
                default: return 0.85f;
            }
        }

        /// v3.1.0 contact geometry (pure, tested): where on the bat the
        /// ball meets it. Wide balls are harder to middle with vertical
        /// shots but suit cuts; high balls suit pull/hook, cramp drives.
        /// Bounded 0.82..1.05, mean ~1 so balance is preserved.
        public static float ContactGeometry(int shot, float lineX, float heightM)
        {
            float wide = Mathf.Clamp01(Mathf.Abs(lineX) / 0.85f);   // 0 stump line, 1 wide
            float high = Mathf.Clamp01((heightM - 0.55f) / 0.75f); // 0 knee, 1 chest+
            float f;
            switch (shot)
            {
                case 2: case 5: f = 0.94f + wide * 0.11f - high * 0.04f; break; // cuts want width
                case 3: case 9: f = 0.92f + high * 0.13f - wide * 0.05f; break; // pull/hook want height
                case 4: f = 1.02f - high * 0.16f; break;                        // sweep wants it low
                case 0: case 8: f = 1.03f - wide * 0.10f - high * 0.05f; break; // defence close to body
                default: f = 1.04f - wide * 0.14f - high * 0.09f; break;        // drives want it straight/full
            }
            return Mathf.Clamp(f, 0.82f, 1.05f);
        }

        /// Leave judgement: safe leave outside off / over the top; dangerous
        /// leave when it is hitting the stumps.
        public static float LeaveSafety(float xAtStumps, float yAtStumps)
        {
            if (Mathf.Abs(xAtStumps) < 0.22f && yAtStumps > 0f && yAtStumps < 0.74f) return 0f; // bowled
            if (Mathf.Abs(xAtStumps) > 0.55f || yAtStumps > 1.05f) return 1f;                  // safe
            return 0.45f;                                                                        // risky, close
        }

        /// Edge probability on a false shot; pace + bounce carry, spin drops.
        public static float EdgeChance(float quality, float speedKph, bool isSpin, int keeperRating)
        {
            float baseChance = 0.62f - Clamp01(quality) * 0.35f;
            float carry = isSpin ? 0.72f : Mathf.Clamp(speedKph / 150f, 0.75f, 1.05f);
            float keeper = 0.8f + Mathf.Clamp(keeperRating, 0, 100) / 250f;
            return Clamp01(baseChance * carry * keeper);
        }

        /// Lofted-shot risk: elevation + poor timing + deep fielders.
        public static float LoftCatchRisk(float quality, float elevationDeg, bool deepFieldSet)
        {
            float risk = (1f - Clamp01(quality)) * 0.55f + Mathf.Clamp01((elevationDeg - 24f) / 30f) * 0.30f;
            if (deepFieldSet) risk += 0.12f;
            return Clamp01(risk);
        }

        /// Confidence grows with runs and time, drops after a play-and-miss.
        public static float UpdateConfidence(float confidence, int runsThisBall, bool beaten, bool boundary)
        {
            float c = Clamp01(confidence) + runsThisBall * 0.012f + (boundary ? 0.05f : 0f) - (beaten ? 0.07f : 0f);
            return Mathf.Clamp(c, 0.05f, 1f);
        }

        // ---------- 2. Bowling depth ----------

        /// Named variations layered on the 8 stock deliveries: seam in/out,
        /// cutter, swing in/out, slower-ball grip, spin flight/dip/arm ball.
        /// roll 0..1 picks the variation; fatigue blunts pace and control.
        public static Variation VariationFor(DeliveryType type, double roll, float fatigue01,
            float pitchSeamMul, float pitchSpinMul, float swingConditionsMul)
        {
            float fat = Clamp01(fatigue01);
            var v = new Variation { Name = "", SpeedMul = 1f - fat * 0.07f, SwingMul = 1f, SpinMul = 1f, Seam = 0f };
            switch (type)
            {
                case DeliveryType.Fast:
                    if (roll < 0.30) { v.Name = "seam away"; v.Seam = -0.42f * pitchSeamMul; }
                    else if (roll < 0.55) { v.Name = "seam in"; v.Seam = 0.42f * pitchSeamMul; }
                    else if (roll < 0.75) { v.Name = "leg-cutter"; v.SpeedMul *= 0.93f; v.Seam = -0.55f * pitchSeamMul; }
                    else if (roll < 0.90) { v.Name = "off-cutter"; v.SpeedMul *= 0.93f; v.Seam = 0.55f * pitchSeamMul; }
                    break;
                case DeliveryType.Swing:
                    v.SwingMul = swingConditionsMul * (roll < 0.5 ? 1f : -1f);
                    v.Name = roll < 0.5 ? "outswinger" : "inswinger";
                    v.Seam = Mathf.Sign(v.SwingMul) * 0.30f * pitchSeamMul;
                    break;
                case DeliveryType.Slower:
                    v.Name = roll < 0.5 ? "back-of-the-hand slower ball" : "split-finger slower ball";
                    v.SpeedMul *= 0.96f; v.Seam = (roll < 0.5 ? -0.2f : 0.2f);
                    break;
                case DeliveryType.Bouncer:
                    v.Name = roll < 0.6 ? "effort bouncer" : "skiddy bouncer";
                    v.SpeedMul *= roll < 0.6 ? 1.02f : 0.97f;
                    break;
                case DeliveryType.Yorker:
                    v.Name = roll < 0.5 ? "inswinging yorker" : "wide yorker";
                    v.SwingMul = swingConditionsMul; v.Seam = 0.25f * pitchSeamMul;
                    break;
                case DeliveryType.OffSpin:
                    if (roll < 0.35) { v.Name = "flighted off-break"; v.SpeedMul *= 0.94f; v.SpinMul = 1.15f * pitchSpinMul; }
                    else if (roll < 0.65) { v.Name = "top-spinner, dipping late"; v.SpeedMul *= 1.05f; v.SpinMul = 0.8f * pitchSpinMul; }
                    else { v.Name = "off-break"; v.SpinMul = pitchSpinMul; }
                    break;
                case DeliveryType.LegSpin:
                    if (roll < 0.35) { v.Name = "big leg-break"; v.SpeedMul *= 0.95f; v.SpinMul = 1.18f * pitchSpinMul; }
                    else if (roll < 0.60) { v.Name = "top-spinner"; v.SpeedMul *= 1.06f; v.SpinMul = 0.75f * pitchSpinMul; }
                    else if (roll < 0.80) { v.Name = "slider"; v.SpeedMul *= 1.09f; v.SpinMul = 0.35f * pitchSpinMul; }
                    else { v.Name = "leg-break"; v.SpinMul = pitchSpinMul; }
                    break;
                case DeliveryType.ArmBall:
                    v.Name = "arm ball, skids on"; v.SpeedMul *= 1.04f; v.SpinMul = 0.4f;
                    break;
                case DeliveryType.Googly:
                    v.Name = "googly"; v.SpinMul = pitchSpinMul;
                    break;
            }
            return v;
        }

        /// Conditions: overcast boosts swing, dew kills it, worn pitch spins.
        public static float SwingConditions(float overcast01, float dew01, float ballAge01)
        {
            return Mathf.Clamp(0.75f + Clamp01(overcast01) * 0.55f - Clamp01(dew01) * 0.45f
                - Clamp01(ballAge01) * 0.30f, 0.35f, 1.45f);
        }
        public static float SpinConditions(float pitchWear01, float dew01)
        {
            return Mathf.Clamp(0.85f + Clamp01(pitchWear01) * 0.45f - Clamp01(dew01) * 0.25f, 0.6f, 1.4f);
        }

        // ---------- 3. Fielding / AI / captaincy ----------

        public static float ReactionSeconds(int fieldingRating, bool closeIn)
        {
            float r = 0.42f - Mathf.Clamp(fieldingRating, 0, 100) / 100f * 0.22f;
            return closeIn ? r * 0.8f : r;
        }
        public static float CatchChance(int fieldingRating, float difficulty01, bool diving)
        {
            float c = 0.55f + Mathf.Clamp(fieldingRating, 0, 100) / 100f * 0.42f
                - Clamp01(difficulty01) * 0.38f - (diving ? 0.10f : 0f);
            return Mathf.Clamp(c, 0.05f, 0.97f);
        }
        public static float ThrowAccuracy(int fieldingRating, float distanceM, float fatigue01)
        {
            float a = 0.45f + Mathf.Clamp(fieldingRating, 0, 100) / 100f * 0.45f
                - Mathf.Clamp01(distanceM / 70f) * 0.25f - Clamp01(fatigue01) * 0.12f;
            return Mathf.Clamp(a, 0.08f, 0.95f);
        }
        public static float DirectHitChance(int fieldingRating, float distanceM)
        {
            return Mathf.Clamp(ThrowAccuracy(fieldingRating, distanceM, 0f) * 0.55f, 0.04f, 0.55f);
        }
        public static float KeeperTakeChance(int keeperRating, float lateralM, bool legSide)
        {
            float c = 0.62f + Mathf.Clamp(keeperRating, 0, 100) / 100f * 0.34f
                - Mathf.Clamp01(Mathf.Abs(lateralM) / 1.6f) * 0.35f - (legSide ? 0.06f : 0f);
            return Mathf.Clamp(c, 0.08f, 0.98f);
        }

        /// AI batting intent 0 (block) .. 1 (slog) from match situation.
        public static float AiIntent(int wicketsDown, float requiredRate, int ballsLeftInDay,
            bool setBatter, bool tailEnder, float pitchWear01)
        {
            float intent = 0.32f;
            if (requiredRate > 0f) intent += Mathf.Clamp01((requiredRate - 2.5f) / 6f) * 0.45f;
            if (setBatter) intent += 0.14f;
            if (tailEnder) intent += 0.30f;
            if (wicketsDown >= 7) intent -= 0.10f;
            if (ballsLeftInDay > 0 && ballsLeftInDay <= 30 && requiredRate <= 0f) intent -= 0.18f; // bat for stumps
            intent -= Clamp01(pitchWear01) * 0.08f;
            return Clamp01(intent);
        }

        public static bool ShouldDeclare(int lead, int wicketsDown, int oversLeft, bool finalInningsChase)
        {
            if (finalInningsChase) return false;
            if (lead >= 420) return true;
            if (lead >= 320 && oversLeft <= 110) return true;
            if (lead >= 260 && wicketsDown >= 8 && oversLeft <= 80) return true;
            return false;
        }
        public static bool ShouldEnforceFollowOn(int lead, int oversLeft, float bowlerFatigue01, int followOnMargin)
        {
            if (lead < followOnMargin) return false;
            if (oversLeft < 60) return false;                 // not enough time, bat again
            if (bowlerFatigue01 > 0.72f && lead < followOnMargin + 120) return false; // rest the attack
            return true;
        }
        public static bool ShouldTakeNewBall(bool available, float oldBallSwing01, bool spinDominating)
        {
            if (!available) return false;
            if (spinDominating && oldBallSwing01 > 0.4f) return false; // keep the turning old ball a while
            return true;
        }

        // ---------- 4. Records / awards ----------

        /// Impact points for player-of-match/series: runs + wickets*22 +
        /// catches*8 + milestones, so all-round contributions rank fairly.
        public static float ImpactPoints(int runs, int wickets, int catches, int fifties, int hundreds)
        {
            return runs + wickets * 22f + catches * 8f + fifties * 10f + hundreds * 25f;
        }
        public static string CareerReward(int level, int xp)
        {
            if (level >= 10) return "Central contract + captaincy pool";
            if (level >= 7) return "Central contract";
            if (level >= 4) return "Domestic contract + new-ball/lead role";
            if (level >= 2) return "Domestic contract";
            return "Academy contract — keep scoring";
        }

        // ---------- 5/6. Commentary + tips (original lines) ----------

        static readonly string[] BoundaryLines = {
            "Crunched through the covers — nobody moved!",
            "Timed to perfection, racing away to the rope.",
            "Short, wide, and punished. Four more.",
            "That is a glorious shot, all timing and placement.",
            "Threaded through the gap — the outfield is lightning." };
        static readonly string[] WicketLines = {
            "Gone! The bowler strikes and the cordon erupts.",
            "That is the breakthrough they were hunting.",
            "Silence around the ground — a huge moment in this Test.",
            "The plan works to perfection. Wicket down." };
        static readonly string[] DotLines = {
            "Beaten! Past the outside edge, keeper takes it cleanly.",
            "Solid defence, bat close to pad. No run.",
            "Left alone outside off — good judgement.",
            "Pressure builds, another dot ball." };
        static readonly string[] AppealLines = {
            "Huge appeal... the umpire shakes his head.",
            "They all go up! Not out, says the umpire.",
            "Appeal for LBW — pitching outside the line, not out." };

        public static string CommentaryLine(string kind, int pick)
        {
            string[] arr = kind == "boundary" ? BoundaryLines
                : kind == "wicket" ? WicketLines
                : kind == "appeal" ? AppealLines : DotLines;
            return arr[((pick % arr.Length) + arr.Length) % arr.Length];
        }

        static readonly string[] Tips = {
            "Tip: watch the ball late — perfect timing beats power.",
            "Tip: front-foot shots need full balls; cuts and pulls need short ones.",
            "Tip: leave on length outside off to tire the new-ball bowlers.",
            "Tip: the googly turns the other way — read it off the hand.",
            "Tip: overcast skies swing it more; dew kills the swing.",
            "Tip: tired bowlers lose pace — survive the spell, cash in later.",
            "Tip: loft only when set; deep fielders wait for the mistake.",
            "Tip: confidence grows with runs — your timing window widens.",
            "Tip: on a worn pitch, spin grips — use your feet or sweep.",
            "Tip: direct hits win run-outs — throw flat and early." };
        public static string LoadingTip(int pick)
        {
            return Tips[((pick % Tips.Length) + Tips.Length) % Tips.Length];
        }
    }
}
