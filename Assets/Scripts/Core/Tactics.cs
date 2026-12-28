using System;
using System.Collections.Generic;
using UnityEngine;
using TestCricket.Gameplay;

namespace TestCricket.Core
{
    /// Phase 4 AI & tactics: bowling plans, named fields, fatigue/stamina,
    /// captaincy choices, AI batting intent, win predictor, commentary
    /// generation. Pure logic (UnityEngine math only), unit-testable.
    public enum BowlingPlan { None, ShortBarrage, SpinTrap, SwingProbe, YorkerAttack, LegSideTrap, DryUp }
    public enum FieldPreset { SlipCordon, Attack, Balanced, Ring, Boundary, SpinTrap, LegTrap }

    public static class Tactics
    {
        public static readonly string[] FieldNames = {
            "SLIP CORDON", "ATTACK", "BALANCED", "RING", "BOUNDARY", "SPIN TRAP", "LEG TRAP" };
        public static readonly string[] FieldDescriptions = {
            "3 slips + gully — hunt the edge with the new ball",
            "Catchers around the bat — new batter / tail",
            "Classic Test field — slips, ring, one deep",
            "Save the single — tight ring, pressure on",
            "Boundary riders — defend a total / set batter",
            "Short leg + silly point — spin trap close in",
            "Leg-side trap — short balls, men back square" };

        /// 9 fielder positions (keeper + bowler excluded). x<0 off side for RH bat.
        public static Vector3[] FieldPositions(FieldPreset p)
        {
            switch (p)
            {
                case FieldPreset.SlipCordon: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-3.4f,0,12.9f), new Vector3(-5.1f,0,12.6f),
                    new Vector3(-9.5f,0,10.5f), new Vector3(-19f,0,3f), new Vector3(-10f,0,-15f),
                    new Vector3(10f,0,-15f), new Vector3(16f,0,16f), new Vector3(-22f,0,22f) };
                case FieldPreset.Attack: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-3.4f,0,12.9f), new Vector3(-8.5f,0,11.0f),
                    new Vector3(-16f,0,2f), new Vector3(-9f,0,-13f), new Vector3(9f,0,-13f),
                    new Vector3(4.5f,0,6.5f), new Vector3(14f,0,18f), new Vector3(-20f,0,20f) };
                case FieldPreset.Ring: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-13f,0,9f), new Vector3(-17f,0,1f),
                    new Vector3(-15f,0,-9f), new Vector3(-7f,0,-15f), new Vector3(7f,0,-15f),
                    new Vector3(15f,0,-7f), new Vector3(16f,0,7f), new Vector3(-14f,0,17f) };
                case FieldPreset.Boundary: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-26f,0,14f), new Vector3(-38f,0,4f),
                    new Vector3(-36f,0,-14f), new Vector3(-24f,0,-34f), new Vector3(24f,0,-34f),
                    new Vector3(36f,0,-6f), new Vector3(30f,0,26f), new Vector3(-34f,0,30f) };
                case FieldPreset.SpinTrap: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-4.2f,0,11.8f), new Vector3(-3.2f,0,4.5f),
                    new Vector3(3.4f,0,5.2f), new Vector3(-11f,0,-13f), new Vector3(11f,0,-13f),
                    new Vector3(17f,0,2f), new Vector3(15f,0,20f), new Vector3(-21f,0,14f) };
                case FieldPreset.LegTrap: return new[] {
                    new Vector3(-1.7f,0,12.7f), new Vector3(-10f,0,8f), new Vector3(-20f,0,4f),
                    new Vector3(-11f,0,-14f), new Vector3(8f,0,-15f), new Vector3(21f,0,-4f),
                    new Vector3(24f,0,10f), new Vector3(19f,0,24f), new Vector3(8f,0,17f) };
                default: return new[] { // Balanced
                    new Vector3(-1.7f,0,12.7f), new Vector3(-8.5f,0,11.0f), new Vector3(-20f,0,6f),
                    new Vector3(-21f,0,-3f), new Vector3(-11f,0,-17f), new Vector3(11f,0,-17f),
                    new Vector3(19f,0,4f), new Vector3(17f,0,21f), new Vector3(-25f,0,25f) };
            }
        }

        /// Field reacts to where runs are scored: boundaries through a zone
        /// push that zone's fielder deep / plug the gap.
        public static Vector3[] ReactToWagon(FieldPreset p, List<ShotRecord> wagon)
        {
            var pos = FieldPositions(p);
            if (wagon == null || wagon.Count == 0) return pos;
            int offBound = 0, legBound = 0, straightBound = 0, behindBound = 0;
            foreach (var s in wagon)
            {
                if (!s.Boundary && s.Runs < 2) continue;
                float a = s.AngleDeg;
                if (a < -35f && a > -110f) offBound++;
                else if (a > 35f && a < 110f) legBound++;
                else if (Mathf.Abs(a) <= 35f) straightBound++;
                else behindBound++;
            }
            // Off-side leaking: point/cover go deep.
            if (offBound >= 3) { pos[2] = new Vector3(-34f, 0, 8f); pos[3] = new Vector3(-33f, 0, -10f); }
            else if (offBound >= 2) pos[2] = new Vector3(-28f, 0, 7f);
            // Leg-side leaking: square leg / midwicket deep.
            if (legBound >= 3) { pos[6] = new Vector3(33f, 0, 2f); pos[5] = new Vector3(22f, 0, -28f); }
            else if (legBound >= 2) pos[6] = new Vector3(27f, 0, 3f);
            // Straight boundaries: long-off/long-on back.
            if (straightBound >= 2) { pos[4] = new Vector3(-18f, 0, -36f); pos[5] = new Vector3(18f, 0, -36f); }
            // Edges flying behind: add slip / third man deeper.
            if (behindBound >= 2) { pos[1] = new Vector3(-3.4f, 0, 12.9f); pos[8] = new Vector3(-30f, 0, 27f); }
            return pos;
        }

        public static string PlanName(BowlingPlan p)
        {
            switch (p)
            {
                case BowlingPlan.ShortBarrage: return "short into the body";
                case BowlingPlan.SpinTrap: return "spin trap, men round the bat";
                case BowlingPlan.SwingProbe: return "swing probe outside off";
                case BowlingPlan.YorkerAttack: return "yorker attack at the toes";
                case BowlingPlan.LegSideTrap: return "leg-side trap";
                case BowlingPlan.DryUp: return "dry up the runs, ring field";
                default: return "stock lines";
            }
        }
        public static FieldPreset FieldForPlan(BowlingPlan p)
        {
            switch (p)
            {
                case BowlingPlan.ShortBarrage: return FieldPreset.LegTrap;
                case BowlingPlan.SpinTrap: return FieldPreset.SpinTrap;
                case BowlingPlan.SwingProbe: return FieldPreset.SlipCordon;
                case BowlingPlan.YorkerAttack: return FieldPreset.Attack;
                case BowlingPlan.LegSideTrap: return FieldPreset.LegTrap;
                case BowlingPlan.DryUp: return FieldPreset.Ring;
                default: return FieldPreset.Balanced;
            }
        }

        /// Choose a plan from the batter's weakness profile + bowler type +
        /// match situation. difficulty 0 Beginner (often no plan), 2 Hard.
        public static BowlingPlan ChoosePlan(string weakness, bool bowlerSpin, bool bowlerSwing,
            int batterBalls, int batterRuns, float pitchSpinMul, float pitchSwingMul,
            int difficulty, double roll)
        {
            string w = (weakness ?? "").ToLowerInvariant();
            if (difficulty == 0 && roll < 0.45) return BowlingPlan.None; // dumber AI
            bool set = batterBalls >= 30;
            bool scoringFreely = batterBalls >= 12 && batterRuns * 6f / Math.Max(1, batterBalls) > 5.2f;
            if (scoringFreely && difficulty >= 1) return BowlingPlan.DryUp;
            if (bowlerSpin)
            {
                if (w.Contains("spin") || pitchSpinMul > 1.25f) return BowlingPlan.SpinTrap;
                return set ? BowlingPlan.SpinTrap : BowlingPlan.DryUp;
            }
            if (w.Contains("short")) return BowlingPlan.ShortBarrage;
            if (w.Contains("yorker") || w.Contains("full")) return BowlingPlan.YorkerAttack;
            if (w.Contains("swing") || w.Contains("outside off") || bowlerSwing || pitchSwingMul > 1.25f)
                return BowlingPlan.SwingProbe;
            if (w.Contains("leg") || w.Contains("pull")) return BowlingPlan.LegSideTrap;
            if (batterBalls < 6) return bowlerSwing ? BowlingPlan.SwingProbe : BowlingPlan.YorkerAttack;
            return BowlingPlan.None;
        }

        /// Delivery for ball `ballInPlan` (0-based) of a plan sequence:
        /// set-up balls then the strike ball. Returns type + line/length zone.
        public static void PlanDelivery(BowlingPlan plan, int ballInPlan, bool legSpin,
            out DeliveryType type, out float line, out float lengthZ)
        {
            int b = ((ballInPlan % 6) + 6) % 6;
            type = DeliveryType.Fast; line = -0.25f; lengthZ = 4.2f;
            switch (plan)
            {
                case BowlingPlan.ShortBarrage: // bouncer, bouncer, full strike ball
                    if (b == 2 || b == 5) { type = DeliveryType.Yorker; line = 0.15f; lengthZ = 9.1f; }
                    else if (b == 3) { type = DeliveryType.Fast; line = 0.35f; lengthZ = 3.4f; }
                    else { type = DeliveryType.Bouncer; line = 0.30f; lengthZ = 0.3f; }
                    break;
                case BowlingPlan.SpinTrap: // loop, loop, quicker arm ball / googly
                    if (b == 3 || b == 5) { type = legSpin ? DeliveryType.Googly : DeliveryType.ArmBall; line = 0.05f; lengthZ = 6.4f; }
                    else { type = legSpin ? DeliveryType.LegSpin : DeliveryType.OffSpin; line = -0.10f; lengthZ = 5.2f; }
                    break;
                case BowlingPlan.SwingProbe: // leave-able outswingers, then inswinger at stumps
                    type = DeliveryType.Swing;
                    if (b == 4) { line = 0.10f; lengthZ = 6.2f; }
                    else { line = -0.55f; lengthZ = 4.6f; }
                    break;
                case BowlingPlan.YorkerAttack:
                    if (b == 1 || b == 4) { type = DeliveryType.Bouncer; line = 0.2f; lengthZ = 0.4f; }
                    else { type = DeliveryType.Yorker; line = 0.05f; lengthZ = 9.2f; }
                    break;
                case BowlingPlan.LegSideTrap: // into the ribs, men back square
                    if (b == 5) { type = DeliveryType.Slower; line = 0.45f; lengthZ = 5.0f; }
                    else { type = b % 2 == 0 ? DeliveryType.Bouncer : DeliveryType.Fast; line = 0.42f; lengthZ = b % 2 == 0 ? 0.5f : 2.2f; }
                    break;
                case BowlingPlan.DryUp: // tight off-stump channel, no width
                    type = DeliveryType.Fast; line = -0.30f; lengthZ = 4.4f;
                    if (b == 5) { type = DeliveryType.Slower; line = -0.35f; lengthZ = 5.4f; }
                    break;
            }
        }

        // ---- Fatigue / stamina ----
        /// Fatigue 0 fresh .. 1 spent, from spell + match workload vs stamina rating.
        public static float Fatigue(int spellBalls, int matchBalls, int staminaRating, bool isSpin)
        {
            float stam = Mathf.Clamp(staminaRating, 40, 99) / 100f;
            float spellLoad = spellBalls / (isSpin ? 90f : 54f);      // pace: ~9-over spell
            float matchLoad = matchBalls / (isSpin ? 240f : 150f);
            return Mathf.Clamp01((spellLoad * 0.75f + matchLoad * 0.45f) / (0.55f + stam * 0.7f));
        }
        public static float FatigueSpeedMul(float fatigue, bool isSpin)
            => 1f - fatigue * (isSpin ? 0.03f : 0.10f);
        public static float FatigueAccuracyMul(float fatigue) => 1f + fatigue * 0.9f; // error spread grows

        /// Captain's bowling change: score candidates by rating, freshness,
        /// new-ball suitability and weakness match-up. Returns player index.
        public static int PickBowler(int[] pool, int[] bowlingRating, float[] fatigue,
            bool[] isSpin, bool[] isPace, int lastBowler, bool newBall,
            string batterWeakness, int difficulty)
        {
            string w = (batterWeakness ?? "").ToLowerInvariant();
            int best = -1; float bestScore = -1e9f;
            foreach (int i in pool)
            {
                if (i == lastBowler) continue;
                float score = bowlingRating[i] * 1.0f - fatigue[i] * 55f;
                if (newBall && isPace[i]) score += 18f;
                if (newBall && isSpin[i]) score -= 22f;
                if (difficulty >= 1)
                {
                    if (w.Contains("spin") && isSpin[i]) score += 14f;
                    if ((w.Contains("short") || w.Contains("swing")) && isPace[i]) score += 12f;
                }
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best >= 0 ? best : pool[0];
        }

        /// Left/right match-up factor on batter error (1 = neutral).
        /// Left-arm angle across the right-hander (and vice versa) troubles.
        public static float MatchupErrorMul(string bowlerStyle, bool batterLeftHand)
        {
            string s = (bowlerStyle ?? "").ToLowerInvariant();
            bool leftArm = s.Contains("left-arm") || s.Contains("left arm");
            bool spin = s.Contains("spin") || s.Contains("orthodox");
            if (leftArm && !batterLeftHand) return spin ? 1.18f : 1.12f;
            if (!leftArm && batterLeftHand && spin) return 1.10f; // off-spin into the left-hander
            return 1f;
        }

        // ---- AI batting intent ----
        /// Aggression 0 (stonewall) .. 1 (slog) from match situation.
        public static float BattingAggression(int inningsIndex, int wickets, int batterIndex,
            int batterBalls, float requiredRate, int lead, int oversLeft,
            float pitchWear, bool lastSessionOfDay)
        {
            float a = 0.38f;
            if (batterIndex >= 8) a += 0.34f;                    // tail slogs
            else if (batterIndex <= 1 && batterBalls < 24) a -= 0.20f; // openers see off new ball
            if (batterBalls >= 40) a += 0.14f;                   // set batter counterattacks
            if (wickets >= 7 && batterIndex < 8) a -= 0.10f;     // shepherd the tail
            if (requiredRate > 0f)
            {
                if (requiredRate > 7f) a += 0.38f;
                else if (requiredRate > 5f) a += 0.22f;
                else if (requiredRate > 3.5f) a += 0.10f;
                else a -= 0.05f;
            }
            if (inningsIndex == 2 && lead > 250 && oversLeft < 40) a += 0.25f; // push for declaration
            if (lastSessionOfDay && inningsIndex < 3) a -= 0.12f; // survive to stumps
            if (pitchWear > 0.6f) a += 0.06f;                    // score before it crumbles
            return Mathf.Clamp01(a);
        }
        /// Should the AI batter leave this ball? Discipline outside off.
        public static bool ShouldLeave(float line, float lengthZ, float aggression,
            int batterIndex, double roll)
        {
            if (line > -0.55f) return false;                     // not wide enough to leave safely
            if (lengthZ > 7.6f) return false;                    // too full to leave
            float leaveProb = (1f - aggression) * (batterIndex <= 3 ? 0.85f : 0.55f);
            return roll < leaveProb;
        }

        // ---- Win predictor ----
        /// Simple model: returns (battingTeamWin%, bowlingTeamWin%, draw%).
        public static void WinPredictor(int inningsIndex, int lead, int wickets,
            int oversLeft, int target, int score, float pitchWear,
            out int batWin, out int bowlWin, out int draw)
        {
            float bat, bowl, dr;
            int wktsInHand = 10 - wickets;
            if (inningsIndex == 3 && target > 0)
            {
                int need = Math.Max(0, target - score);
                float ballsLeft = Math.Max(1, oversLeft * 6);
                float reqRate = need * 6f / ballsLeft;
                float chase = 50f + wktsInHand * 6.5f - reqRate * 11f - pitchWear * 12f;
                bat = Mathf.Clamp(chase, 2f, 96f);
                dr = Mathf.Clamp(oversLeft < 15 ? 34f - reqRate * 3f : 14f, 2f, 45f);
                if (bat + dr > 98f) dr = 98f - bat;
                bowl = 100f - bat - dr;
            }
            else
            {
                // Lead + wickets in hand vs time left.
                float strength = lead * 0.16f + wktsInHand * (inningsIndex == 0 ? 1.1f : 3.2f) + (inningsIndex == 2 ? 8f : 0f);
                float timeFactor = Mathf.Clamp01(oversLeft / 160f);
                bat = Mathf.Clamp(28f + strength * (0.35f + timeFactor * 0.65f), 3f, 92f);
                dr = Mathf.Clamp(70f - timeFactor * 36f - Mathf.Abs(lead) * 0.05f, 4f, 72f);
                if (bat + dr > 97f) dr = 97f - bat;
                bowl = 100f - bat - dr;
                if (bowl < 2f) { bowl = 2f; dr = 100f - bat - bowl; }
            }
            batWin = Mathf.RoundToInt(bat); bowlWin = Mathf.RoundToInt(bowl);
            draw = Math.Max(0, 100 - batWin - bowlWin);
        }

        // ---- Commentary (original text) ----
        static readonly string[] DotLines = {
            "Solid defence, right behind it.", "Beaten! Past the outside edge.",
            "Left alone outside off stump.", "Tight line, no run there.",
            "Pushed to cover, they think about it... no.", "Good leave, shouldered arms." };
        static readonly string[] SingleLines = {
            "Worked into the gap for one.", "Nudged off the pads, easy single.",
            "Dropped short, they scamper through.", "Turned round the corner for a single." };
        static readonly string[] TwoLines = {
            "Placed wide of the fielder, they come back for two.",
            "Driven into the deep, excellent running, two more." };
        static readonly string[] FourLines = {
            "FOUR! Cracked through the covers, no need to run for that.",
            "FOUR! Glorious timing, the outfield is lightning.",
            "FOUR! Short and punished, races to the rope." };
        static readonly string[] SixLines = {
            "SIX! Launched into the stands, huge hit!",
            "SIX! Picked the length early and deposited it over long-on." };
        static readonly string[] WicketLines = {
            "WICKET! The breakthrough they wanted.",
            "GONE! Big moment in this Test match." };
        public static string BallCommentary(string bowler, string batter, string deliveryName,
            int runs, bool boundaryFour, bool boundarySix, bool wicket, string symbol,
            int pick)
        {
            string head = bowler + " to " + batter + ", " + deliveryName.ToLowerInvariant() + ", ";
            if (wicket) return head + "OUT! " + WicketLines[Math.Abs(pick) % WicketLines.Length];
            if (boundarySix) return head + SixLines[Math.Abs(pick) % SixLines.Length];
            if (boundaryFour) return head + FourLines[Math.Abs(pick) % FourLines.Length];
            if (symbol != null && symbol.Contains("wd")) return head + "wide called, too far down the leg side.";
            if (symbol != null && symbol.Contains("nb")) return head + "no ball! Overstepped, penalty run.";
            if (runs >= 3) return head + "superb placement and running, " + runs + " runs!";
            if (runs == 2) return head + TwoLines[Math.Abs(pick) % TwoLines.Length];
            if (runs == 1) return head + SingleLines[Math.Abs(pick) % SingleLines.Length];
            return head + DotLines[Math.Abs(pick) % DotLines.Length];
        }
        public static string MilestoneLine(string batter, int runs)
        {
            if (runs >= 200) return "DOUBLE CENTURY for " + batter + "! A monumental Test innings.";
            if (runs >= 150) return "150 up for " + batter + ", batting on another level.";
            if (runs >= 100) return "CENTURY! " + batter + " raises the bat to all corners of the ground.";
            if (runs >= 50) return "Fifty for " + batter + ", a well-compiled half-century.";
            return "";
        }
        public static string PitchRemark(float wear, string stadiumName)
        {
            if (wear > 0.65f) return "The " + stadiumName + " pitch is crumbling now — turn and variable bounce.";
            if (wear > 0.35f) return "Footmarks are opening up at " + stadiumName + "; the spinners will fancy this.";
            if (wear > 0.12f) return "A few cracks appearing at " + stadiumName + ", but still good for batting.";
            return "The " + stadiumName + " surface looks true, good pace and carry.";
        }
    }
}
