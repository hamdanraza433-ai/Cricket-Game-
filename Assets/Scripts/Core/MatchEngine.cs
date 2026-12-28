using System;
using System.Collections.Generic;

namespace TestCricket.Core
{
    public enum Dismissal { None, Bowled, Caught, LBW, RunOut, Stumped, HitWicket }
    public enum ExtraType { None, Wide, NoBall, Bye, LegBye }

    public class BatterCard { public int Index; public int Runs; public int Balls; public int Fours; public int Sixes; public bool Out; public Dismissal HowOut; public bool Batted;
        public string DismissalText = ""; public int BowlerIndex = -1; public int FielderIndex = -1; }
    public class BowlerCard { public int Index; public int LegalBalls; public int Maidens; public int RunsConceded; public int Wickets; public int OverRuns; }
    public class BallOutcome { public int Runs; public ExtraType Extra; public bool Wicket; public Dismissal HowOut; public bool BoundaryFour; public bool BoundarySix; public string Symbol = "0";
        /// Run-outs: Runs = runs completed before the wicket fell;
        /// OutIsNonStriker = the non-striker was the batter run out.
        public bool OutIsNonStriker;
        /// Fielder who took the catch / effected run-out or stumping (-1 unknown).
        public int FielderIndex = -1; }
    /// One scoring shot for the wagon wheel (angle deg from straight, + leg side).
    public struct ShotRecord { public float AngleDeg; public int Runs; public bool Boundary; }
    /// One delivery bounce point for the pitch map (x lateral, z from bowler's stumps).
    public struct PitchRecord { public float X; public float Z; public string Type; }

    /// Pure Test-cricket innings state engine (no Unity dependency, unit-testable).
    /// Phase 1: single innings, configurable overs. Designed to extend to two innings / declarations / follow-on.
    public class MatchEngine
    {
        public int MaxOvers = 20;
        public int Score, Wickets, LegalBalls, Extras;
        public int ExtrasWide, ExtrasNoBall, ExtrasBye, ExtrasLegBye;
        public bool Declared;
        /// Chase target for this innings (0 = none). Innings ends when reached.
        public int Target;
        public string[] BatterNames; public string[] BowlerNames;
        public readonly int[] Catches = new int[11];
        public readonly List<string> FallOfWickets = new List<string>();
        public readonly List<string> Partnerships = new List<string>();
        int pshipRuns, pshipBalls, pshipA, pshipB;
        public int PartnershipRuns => pshipRuns;
        public int PartnershipBalls => pshipBalls;
        public int Striker = 0, NonStriker = 1, NextBatter = 2;
        public int CurrentBowler = 10;
        public bool InningsOver;
        public string ResultText = "";
        public readonly BatterCard[] Batters = new BatterCard[11];
        public readonly BowlerCard[] Bowlers = new BowlerCard[11];
        public readonly List<string> ThisOver = new List<string>();
        public readonly List<ShotRecord> WagonWheel = new List<ShotRecord>();
        public readonly List<PitchRecord> PitchMap = new List<PitchRecord>();
        public readonly List<int> OverRunsHistory = new List<int>(); // Manhattan
        int currentOverRuns;
        int lastBowler = -1;
        static readonly int[] BowlerPool = { 10, 8, 9, 7, 6, 4 };

        public MatchEngine(int maxOvers = 20) { Reset(maxOvers); }
        public void Reset(int maxOvers)
        {
            MaxOvers = maxOvers; Score = Wickets = LegalBalls = Extras = 0;
            ExtrasWide = ExtrasNoBall = ExtrasBye = ExtrasLegBye = 0;
            Declared = false; Target = 0;
            FallOfWickets.Clear(); Partnerships.Clear();
            pshipRuns = pshipBalls = 0; pshipA = 0; pshipB = 1;
            for (int i = 0; i < 11; i++) Catches[i] = 0;
            Striker = 0; NonStriker = 1; NextBatter = 2; CurrentBowler = 10; lastBowler = -1;
            InningsOver = false; ResultText = ""; ThisOver.Clear();
            WagonWheel.Clear(); PitchMap.Clear(); OverRunsHistory.Clear(); currentOverRuns = 0;
            for (int i = 0; i < 11; i++) { Batters[i] = new BatterCard { Index = i }; Bowlers[i] = new BowlerCard { Index = i }; }
            Batters[0].Batted = Batters[1].Batted = true;
        }
        public int OversCompleted { get { return LegalBalls / 6; } }
        public int BallsThisOver { get { return LegalBalls % 6; } }
        public string OversText { get { return OversCompleted + "." + BallsThisOver; } }
        public float RunRate { get { return LegalBalls == 0 ? 0f : Score * 6f / LegalBalls; } }

        /// Apply one delivery outcome. Returns events for presentation layer.
        public void ApplyBall(BallOutcome o)
        {
            if (InningsOver || o == null) return;
            if (o.Runs < 0) o.Runs = 0; // corrupt outcome cannot subtract runs
            if (o.Wicket && o.HowOut == Dismissal.None) o.HowOut = Dismissal.Bowled;
            bool legal = o.Extra != ExtraType.Wide && o.Extra != ExtraType.NoBall;
            int batRuns = (o.Extra == ExtraType.Bye || o.Extra == ExtraType.LegBye || o.Extra == ExtraType.Wide) ? 0 : o.Runs;
            int extraRuns = o.Runs - batRuns + ((o.Extra == ExtraType.Wide || o.Extra == ExtraType.NoBall) ? 1 : 0);
            // For wide/no-ball, o.Runs counts additional runs beyond the penalty run.
            if (o.Extra == ExtraType.Wide || o.Extra == ExtraType.NoBall) { batRuns = o.Extra == ExtraType.NoBall ? o.Runs : 0; extraRuns = 1 + (o.Extra == ExtraType.Wide ? o.Runs : 0); }

            Score += batRuns + extraRuns; Extras += extraRuns; currentOverRuns += batRuns + extraRuns;
            if (o.Extra == ExtraType.Wide) ExtrasWide += extraRuns;
            else if (o.Extra == ExtraType.NoBall) ExtrasNoBall += 1;
            else if (o.Extra == ExtraType.Bye) ExtrasBye += extraRuns;
            else if (o.Extra == ExtraType.LegBye) ExtrasLegBye += extraRuns;
            pshipRuns += batRuns + extraRuns; if (legal) pshipBalls++;
            var bat = Batters[Striker]; var bowl = Bowlers[CurrentBowler];
            if (o.Extra != ExtraType.Wide) bat.Balls++;
            bat.Runs += batRuns;
            if (o.BoundaryFour) bat.Fours++;
            if (o.BoundarySix) bat.Sixes++;
            int bowlerRuns = batRuns + ((o.Extra == ExtraType.Wide || o.Extra == ExtraType.NoBall) ? extraRuns : 0);
            bowl.RunsConceded += bowlerRuns; bowl.OverRuns += bowlerRuns;
            if (legal) { LegalBalls++; bowl.LegalBalls++; }

            ThisOver.Add(o.Symbol ?? "0");
            // Display list only: cap so endless wides/no-balls cannot grow
            // it (and the HUD join) without bound. Scoring unaffected.
            if (ThisOver.Count > 32) ThisOver.RemoveRange(0, ThisOver.Count - 32);

            bool crossedRunsOdd = ((batRuns + ((o.Extra == ExtraType.Bye || o.Extra == ExtraType.LegBye || o.Extra == ExtraType.Wide) ? o.Runs : 0)) % 2) == 1;

            if (o.Wicket)
            {
                Wickets++;
                int outIdx = o.OutIsNonStriker ? NonStriker : Striker;
                Batters[outIdx].Out = true; Batters[outIdx].HowOut = o.HowOut;
                Batters[outIdx].BowlerIndex = CurrentBowler;
                Batters[outIdx].FielderIndex = o.FielderIndex;
                Batters[outIdx].DismissalText = BuildDismissalText(o);
                if (o.FielderIndex >= 0 && o.FielderIndex < 11
                    && (o.HowOut == Dismissal.Caught || o.HowOut == Dismissal.Stumped))
                    Catches[o.FielderIndex]++;
                if (o.HowOut != Dismissal.RunOut) bowl.Wickets++;
                FallOfWickets.Add(Wickets + "-" + Score + " (" + NameOf(BatterNames, outIdx) + ", " + OversText + " ov)");
                Partnerships.Add(Wickets + (Wickets == 1 ? "st" : Wickets == 2 ? "nd" : Wickets == 3 ? "rd" : "th")
                    + " wkt: " + pshipRuns + " (" + pshipBalls + "b) " + NameOf(BatterNames, pshipA) + " / " + NameOf(BatterNames, pshipB));
                pshipRuns = 0; pshipBalls = 0;
                if (Wickets >= 10) { EndInnings("All out"); return; }
                // Completed runs: batters crossed (odd) or not. The new batter
                // takes the end the dismissed batter occupied after crossing.
                if (crossedRunsOdd) SwapEnds();
                if (Striker == outIdx) Striker = NextBatter; else NonStriker = NextBatter;
                Batters[NextBatter].Batted = true; NextBatter++;
                pshipA = Striker; pshipB = NonStriker;
            }
            else if (crossedRunsOdd) SwapEnds();

            if (legal && LegalBalls % 6 == 0)
            {
                if (bowl.OverRuns == 0) bowl.Maidens++;
                bowl.OverRuns = 0;
                OverRunsHistory.Add(currentOverRuns); currentOverRuns = 0;
                ThisOver.Clear();
                SwapEnds();
                lastBowler = CurrentBowler;
                CurrentBowler = PickNextBowler();
                if (MaxOvers > 0 && OversCompleted >= MaxOvers) EndInnings("Overs complete");
            }
            if (!InningsOver && Target > 0 && Score >= Target) EndInnings("Target reached");
        }
        static string NameOf(string[] names, int idx)
        {
            return names != null && idx >= 0 && idx < names.Length && !string.IsNullOrEmpty(names[idx])
                ? names[idx] : "Player " + (idx + 1);
        }
        string BuildDismissalText(BallOutcome o)
        {
            string bowler = NameOf(BowlerNames, CurrentBowler);
            string fielder = o.FielderIndex >= 0 ? NameOf(BowlerNames, o.FielderIndex) : "";
            switch (o.HowOut)
            {
                case Dismissal.Bowled: return "b " + bowler;
                case Dismissal.LBW: return "lbw b " + bowler;
                case Dismissal.Caught: return (o.FielderIndex == CurrentBowler ? "c & b " + bowler
                    : "c " + (fielder.Length > 0 ? fielder : "fielder") + " b " + bowler);
                case Dismissal.Stumped: return "st " + (fielder.Length > 0 ? fielder : "keeper") + " b " + bowler;
                case Dismissal.RunOut: return "run out" + (fielder.Length > 0 ? " (" + fielder + ")" : "");
                case Dismissal.HitWicket: return "hit wicket b " + bowler;
                default: return "out";
            }
        }
        public void Declare()
        {
            if (InningsOver) return;
            Declared = true;
            EndInnings("Declared");
        }
        public string ExtrasText
        {
            get { return "Extras " + Extras + " (w " + ExtrasWide + ", nb " + ExtrasNoBall
                + ", b " + ExtrasBye + ", lb " + ExtrasLegBye + ")"; }
        }
        void SwapEnds() { int t = Striker; Striker = NonStriker; NonStriker = t; }
        int PickNextBowler()
        {
            // Rotate through main bowlers (indices 7,8,9,10,6,4), never same bowler consecutive overs.
            int[] pool = BowlerPool;
            foreach (int p in pool) if (p != lastBowler && Bowlers[p].LegalBalls <= Bowlers[lastBowler < 0 ? p : lastBowler].LegalBalls) return p;
            foreach (int p in pool) if (p != lastBowler) return p;
            return 10;
        }
        void EndInnings(string why) { InningsOver = true; ResultText = why + " — " + Score + "/" + Wickets + " in " + OversText + " overs"; }
        public string ScoreText { get { return Score + "/" + Wickets; } }
    }
}
