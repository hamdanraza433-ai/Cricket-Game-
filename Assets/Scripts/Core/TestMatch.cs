using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TestCricket.Core
{
    public enum MatchFormat { Quick, Full, Custom }
    public enum BreakKind { None, Lunch, Tea, Stumps }
    public enum NextAction { NextInnings, FollowOnChoice, MatchOver }

    /// One innings of a Test match (wraps the pure MatchEngine).
    public class InningsRecord
    {
        public int BattingTeam;
        public MatchEngine Engine;
        public bool Started;
        public bool Completed => Started && Engine != null && Engine.InningsOver;
    }

    /// Full Test match state machine (Phase 3): two innings per team,
    /// declaration, follow-on, sessions/days, new ball, pitch wear,
    /// result calculation (win by runs/wickets, innings win, tie, draw),
    /// Player of the Match, and corruption-safe save/resume.
    /// Pure logic apart from save-file IO (path injectable for tests).
    public class TestMatch
    {
        public MatchFormat Format = MatchFormat.Quick;
        public int OversPerInnings = 20;      // 0 = unlimited (Full Test)
        public int BattingFirst;
        public readonly List<InningsRecord> Innings = new List<InningsRecord>();
        public int CurrentIndex;              // 0..3
        public bool FollowOnEnforced;
        public bool MatchOver;
        public string ResultText = "";
        public int Winner = -1;               // team index, -1 = draw/tie
        public bool IsTie;
        // Time / conditions
        public int Day = 1;
        public int Session;                   // 0 morning, 1 afternoon, 2 evening
        public int BallsToday;
        public int TotalBalls;                // legal balls in match
        public int BallAgeBalls;              // legal balls since new ball
        public bool NewBallTakenThisInnings;

        public int OversPerDay => Format == MatchFormat.Full ? 90 : 30;
        public int OversPerSession => OversPerDay / 3;
        public int TotalOversCap => Format == MatchFormat.Full ? 450
            : OversPerInnings > 0 ? OversPerInnings * 4 : 80;
        public int FollowOnLead => Format == MatchFormat.Full ? 200
            : Mathf.Clamp(OversPerInnings * 4, 50, 150);   // Quick 20ov -> 80
        public int NewBallOvers => Format == MatchFormat.Full ? 80
            : Mathf.Max(8, OversPerInnings * 3 / 4);       // Quick 20ov -> 15
        public string FormatName => Format == MatchFormat.Full ? "Full Test (5 days)"
            : Format == MatchFormat.Custom ? "Custom Test (" + OversPerInnings + " ov/innings)"
            : "Quick Test (" + OversPerInnings + " ov/innings)";
        public string SessionName => Session == 0 ? "Morning" : Session == 1 ? "Afternoon" : "Evening";
        public string DaySessionText => "Day " + Day + " • " + SessionName;

        public InningsRecord Current => Innings.Count > CurrentIndex ? Innings[CurrentIndex] : null;
        public MatchEngine Engine => Current?.Engine;
        public int BattingTeam => Current != null ? Current.BattingTeam : BattingFirst;
        public int BowlingTeam => 1 - BattingTeam;
        public int InningsNumber => CurrentIndex + 1;

        public void Start(MatchFormat format, int oversPerInnings, int battingFirst)
        {
            Format = format;
            OversPerInnings = format == MatchFormat.Full ? 0 : Mathf.Max(5, oversPerInnings);
            BattingFirst = battingFirst;
            Innings.Clear();
            CurrentIndex = 0; FollowOnEnforced = false;
            MatchOver = false; ResultText = ""; Winner = -1; IsTie = false;
            Day = 1; Session = 0; BallsToday = 0; TotalBalls = 0;
            BallAgeBalls = 0; NewBallTakenThisInnings = false;
            OversLostToWeather = 0; // v3.2.0: was leaking across matches
            AddInnings(battingFirst);
        }
        InningsRecord AddInnings(int battingTeam)
        {
            var rec = new InningsRecord
            {
                BattingTeam = battingTeam,
                Engine = new MatchEngine(OversPerInnings > 0 ? OversPerInnings : 100000),
                Started = true
            };
            if (OversPerInnings == 0) rec.Engine.MaxOvers = 0; // unlimited
            int target = TargetForNextInnings(battingTeam); // before adding: count==3 in 4th innings
            Innings.Add(rec);
            BallAgeBalls = 0; NewBallTakenThisInnings = false;
            if (target > 0) rec.Engine.Target = target;
            return rec;
        }
        /// Runs needed to win when this innings is the last one (4th, or a
        /// chase after declaration sequence), else 0.
        public int TargetForNextInnings(int battingTeam)
        {
            // Target applies in the 4th innings: opponent total + 1 - own total.
            if (Innings.Count != 3) return 0;
            int own = TeamTotal(battingTeam), opp = TeamTotal(1 - battingTeam);
            return opp - own + 1;
        }
        public int TeamTotal(int team)
        {
            int t = 0;
            foreach (var r in Innings) if (r.BattingTeam == team) t += r.Engine.Score;
            return t;
        }
        public int TeamInningsCompleted(int team)
        {
            int n = 0;
            foreach (var r in Innings) if (r.BattingTeam == team && r.Completed) n++;
            return n;
        }
        /// Current lead of the batting team (negative = trailing).
        public int BattingLead => TeamTotal(BattingTeam) - TeamTotal(BowlingTeam);
        public string ContextText(string[] shortNames)
        {
            string bat = shortNames[BattingTeam], bowl = shortNames[BowlingTeam];
            if (MatchOver) return ResultText;
            if (CurrentIndex == 3 && Engine != null && Engine.Target > 0)
            {
                int need = Engine.Target - Engine.Score;
                return bat + " need " + need + " to win • " + (10 - Engine.Wickets) + " wkts in hand";
            }
            int lead = BattingLead;
            if (CurrentIndex == 0) return bat + " 1st innings • " + bowl + " bowling";
            if (lead > 0) return bat + " lead by " + lead;
            if (lead < 0) return bat + " trail by " + (-lead);
            return "Scores level";
        }
        public bool FollowOnAvailable
        {
            get
            {
                if (CurrentIndex != 1 || Current == null || !Current.Completed) return false;
                int lead = TeamTotal(BattingFirst) - TeamTotal(1 - BattingFirst);
                return lead >= FollowOnLead;
            }
        }
        /// Called after an innings completes. Decides result / follow-on
        /// choice / next innings. Call StartNextInnings to proceed.
        public NextAction AfterInnings()
        {
            if (MatchOver) return NextAction.MatchOver;
            // Innings victory: side batting twice still behind after its
            // 2nd innings completes (3rd innings of match under follow-on,
            // or 4th innings all out short — handled below as win by runs).
            if (CurrentIndex == 2 && FollowOnEnforced)
            {
                int twice = TeamTotal(1 - BattingFirst), once = TeamTotal(BattingFirst);
                if (twice < once) { FinishInningsWin(BattingFirst, once - twice); return NextAction.MatchOver; }
                if (twice == once && Current.Completed && Current.Engine.Wickets >= 10)
                {
                    // Scores level, batting side all out: other side needs 1.
                }
            }
            if (CurrentIndex == 3)
            {
                FinishFourthInnings();
                return NextAction.MatchOver;
            }
            if (TotalBalls >= TotalOversCap * 6)
            {
                FinishDraw();
                return NextAction.MatchOver;
            }
            if (FollowOnAvailable) return NextAction.FollowOnChoice;
            return NextAction.NextInnings;
        }
        public void StartNextInnings(bool enforceFollowOn)
        {
            int nextTeam;
            if (CurrentIndex == 1 && enforceFollowOn && FollowOnAvailable)
            {
                FollowOnEnforced = true;
                nextTeam = 1 - BattingFirst; // bat again immediately
            }
            else if (CurrentIndex == 0) nextTeam = 1 - BattingFirst;
            else if (CurrentIndex == 1) nextTeam = BattingFirst;
            else if (CurrentIndex == 2) nextTeam = FollowOnEnforced ? BattingFirst : 1 - BattingFirst;
            else return;
            CurrentIndex++;
            AddInnings(nextTeam);
        }
        void FinishInningsWin(int winner, int margin)
        {
            MatchOver = true; Winner = winner;
            ResultText = "WINNER_TEAM won by an innings and " + margin + " runs";
        }
        void FinishFourthInnings()
        {
            var e = Engine;
            int batTotal = TeamTotal(BattingTeam), bowlTotal = TeamTotal(BowlingTeam);
            MatchOver = true;
            if (batTotal > bowlTotal)
            {
                Winner = BattingTeam;
                ResultText = "WINNER_TEAM won by " + (10 - e.Wickets) + " wickets";
            }
            else if (batTotal == bowlTotal)
            {
                IsTie = true; Winner = -1;
                ResultText = "Match tied! Scores level at " + batTotal + ".";
            }
            else if (batTotal < bowlTotal)
            {
                // Innings closed (all out, declared, or overs complete in
                // Quick/Custom) short of the target: win by runs.
                Winner = BowlingTeam;
                ResultText = "WINNER_TEAM won by " + (bowlTotal - batTotal) + " runs";
            }
            else FinishDraw();
        }
        /// Match time/overs exhausted mid-innings: draw (target/all-out
        /// cases are resolved by AfterInnings before this is called).
        public void ForceTimeExpiry()
        {
            if (MatchOver) return;
            FinishDraw();
            ResultText = Format == MatchFormat.Full
                ? "Match drawn — time ran out on day 5"
                : "Match drawn — overs exhausted";
        }
        void FinishDraw()
        {
            MatchOver = true; Winner = -1; IsTie = false;
            ResultText = "Match drawn";
        }
        /// Human-readable result with team names substituted.
        public string ResultWithNames(string[] teamNames)
        {
            if (Winner >= 0) return ResultText.Replace("WINNER_TEAM", teamNames[Winner]);
            return ResultText;
        }
        /// Register a legal ball for time/conditions. Returns a break when
        /// a session/day ends (checked by caller at over completion).
        public BreakKind RegisterLegalBall()
        {
            TotalBalls++; BallsToday++; BallAgeBalls++;
            if (TotalBalls % 6 != 0) return BreakKind.None;
            int oversToday = BallsToday / 6;
            if (oversToday >= OversPerDay)
            {
                if (Day >= 5 && Format == MatchFormat.Full) return BreakKind.Stumps;
                Day++; Session = 0; BallsToday = 0;
                return BreakKind.Stumps;
            }
            int sessionOvers = OversPerSession;
            if (Session == 0 && oversToday >= sessionOvers) { Session = 1; return BreakKind.Lunch; }
            if (Session == 1 && oversToday >= sessionOvers * 2) { Session = 2; return BreakKind.Tea; }
            return BreakKind.None;
        }
        /// Rain/bad light: overs are lost from the match clock. Returns
        /// true when the lost time exhausts the match (draw territory).
        public int OversLostToWeather;
        public bool LoseOversToWeather(int overs)
        {
            if (overs <= 0 || MatchOver) return TimeExpired;
            OversLostToWeather += overs;
            TotalBalls += overs * 6;
            BallsToday += overs * 6;
            // Roll sessions/days forward over the lost time.
            while (BallsToday >= OversPerDay * 6)
            {
                BallsToday -= OversPerDay * 6;
                if (Format == MatchFormat.Full && Day >= 5) { Session = 2; BallsToday = OversPerDay * 6; break; }
                Day++; Session = 0;
            }
            if (Session == 0 && BallsToday >= OversPerSession * 6) Session = 1;
            if (Session == 1 && BallsToday >= OversPerSession * 12) Session = 2;
            return TimeExpired;
        }
        public bool TimeExpired => TotalBalls >= TotalOversCap * 6
            || (Format == MatchFormat.Full && Day > 5);
        /// Pitch wear 0..1: grows with days and total overs.
        public float PitchWear => Mathf.Clamp01((Day - 1) * 0.22f
            + TotalBalls / (float)(TotalOversCap * 6) * 0.55f);
        public bool NewBallAvailable => Engine != null && !NewBallTakenThisInnings
            && BallAgeBalls >= NewBallOvers * 6 && !Engine.InningsOver;
        public void TakeNewBall()
        {
            BallAgeBalls = 0; NewBallTakenThisInnings = true;
        }
        /// Swing multiplier from ball age: new ball swings most.
        public float BallSwingFactor
        {
            get
            {
                float ageOvers = BallAgeBalls / 6f;
                float scale = Format == MatchFormat.Full ? 1f : 0.25f;
                if (ageOvers < 10f * scale + 2f) return 1f;
                if (ageOvers < 40f * scale + 6f) return 0.72f;
                return 0.45f;
            }
        }
        /// AI declaration logic (also used as hint for user).
        public bool AiShouldDeclare() => AiShouldDeclare(PitchWear);
        public bool AiEnforceFollowOn()
        {
            return AiEnforceFollowOn(0f, 0f);
        }
        /// Phase 4: follow-on weighs bowler fatigue + pitch wear. Tired
        /// bowlers + flat pitch = bat again and rest them; worn pitch =
        /// enforce and bowl last on it.
        public bool AiEnforceFollowOn(float bowlerFatigue, float pitchWear)
        {
            int lead = TeamTotal(BattingFirst) - TeamTotal(1 - BattingFirst);
            int oversLeft = TotalOversCap - TotalBalls / 6;
            if (lead < FollowOnLead) return false;
            if (oversLeft <= (Format == MatchFormat.Full ? 60 : 10)) return false;
            if (bowlerFatigue > 0.72f && pitchWear < 0.45f && lead < FollowOnLead + 120) return false;
            return true;
        }
        /// Phase 4 declaration refinement: lead + time + pitch wear.
        /// Worn pitch lowers the target needed; lots of time left raises it.
        public bool AiShouldDeclare(float pitchWear)
        {
            var e = Engine;
            if (e == null || e.InningsOver) return false;
            int lead = BattingLead;
            int oversLeft = TotalOversCap - TotalBalls / 6;
            if (CurrentIndex == 0)
            {
                int want = Format == MatchFormat.Full ? 550 : OversPerInnings * 9;
                if (pitchWear > 0.4f) want -= 40;
                return e.Score >= want
                    && e.OversCompleted >= (Format == MatchFormat.Full ? 130 : OversPerInnings - 2);
            }
            if (CurrentIndex == 2)
            {
                int wantLead = Format == MatchFormat.Full ? 380 : FollowOnLead + 90;
                wantLead -= (int)(pitchWear * 70f);          // worn pitch: fewer needed
                if (oversLeft > (Format == MatchFormat.Full ? 140 : 30)) wantLead += 40; // time to bat on
                if (lead >= wantLead && oversLeft > (Format == MatchFormat.Full ? 50 : 10)) return true;
                if (lead > 200 && oversLeft <= (Format == MatchFormat.Full ? 80 : 14)
                    && oversLeft > 6) return true;
            }
            return false;
        }
        /// Player of the Match by simple impact points across all innings.
        public string PlayerOfTheMatch(string[][] teamPlayerNames, out int teamIdx, out int playerIdx)
        {
            float best = -1; teamIdx = 0; playerIdx = 0;
            var pts = new float[2, 11];
            foreach (var r in Innings)
            {
                var e = r.Engine;
                for (int i = 0; i < 11; i++)
                {
                    pts[r.BattingTeam, i] += e.Batters[i].Runs
                        + (e.Batters[i].Runs >= 100 ? 30 : e.Batters[i].Runs >= 50 ? 12 : 0);
                    pts[1 - r.BattingTeam, i] += e.Bowlers[i].Wickets * 26f
                        + (e.Bowlers[i].Wickets >= 5 ? 25 : 0);
                    pts[1 - r.BattingTeam, i] += e.Catches[i] * 12f;
                }
            }
            for (int t = 0; t < 2; t++) for (int i = 0; i < 11; i++)
                if (pts[t, i] > best) { best = pts[t, i]; teamIdx = t; playerIdx = i; }
            return teamPlayerNames[teamIdx][playerIdx] + " (" + Mathf.RoundToInt(best) + " impact pts)";
        }
        // ---- Save / resume ----
        public MatchSaveData ToSave(int stadiumIndex, int difficulty)
        {
            var d = new MatchSaveData
            {
                version = 1, format = (int)Format, oversPerInnings = OversPerInnings,
                battingFirst = BattingFirst, currentIndex = CurrentIndex,
                followOnEnforced = FollowOnEnforced, matchOver = MatchOver,
                resultText = ResultText, winner = Winner, isTie = IsTie,
                day = Day, session = Session, ballsToday = BallsToday,
                totalBalls = TotalBalls, ballAgeBalls = BallAgeBalls,
                newBallTaken = NewBallTakenThisInnings,
                stadiumIndex = stadiumIndex, difficulty = difficulty, oversLostToWeather = OversLostToWeather,
                innings = new InningsSaveData[Innings.Count]
            };
            for (int i = 0; i < Innings.Count; i++)
                d.innings[i] = InningsSaveData.From(Innings[i]);
            return d;
        }
        public static TestMatch FromSave(MatchSaveData d)
        {
            // v3.2.0 corrupt-save hardening: clamp every field to a sane
            // range so a hand-edited/partial save resumes (or degrades)
            // instead of crashing on the next ball.
            if (d == null) d = new MatchSaveData();
            var m = new TestMatch
            {
                Format = (MatchFormat)Mathf.Clamp(d.format, 0, 2),
                OversPerInnings = d.format == (int)MatchFormat.Full ? 0
                    : Mathf.Clamp(d.oversPerInnings, 5, 200),
                BattingFirst = Mathf.Clamp(d.battingFirst, 0, 1),
                FollowOnEnforced = d.followOnEnforced, MatchOver = d.matchOver,
                ResultText = d.resultText ?? "",
                Winner = Mathf.Clamp(d.winner, -1, 1), IsTie = d.isTie,
                Day = Mathf.Clamp(d.day, 1, 5), Session = Mathf.Clamp(d.session, 0, 2),
                BallsToday = Mathf.Clamp(d.ballsToday, 0, 600),
                TotalBalls = Mathf.Clamp(d.totalBalls, 0, 100000),
                BallAgeBalls = Mathf.Clamp(d.ballAgeBalls, 0, 100000),
                NewBallTakenThisInnings = d.newBallTaken,
                OversLostToWeather = Mathf.Max(0, d.oversLostToWeather)
            };
            if (d.innings != null)
                foreach (var s in d.innings)
                    if (s != null && m.Innings.Count < 4)
                        m.Innings.Add(s.ToRecord(m.OversPerInnings));
            if (m.Innings.Count == 0)
                m.Innings.Add(new InningsRecord { BattingTeam = m.BattingFirst,
                    Engine = new MatchEngine(m.OversPerInnings > 0 ? m.OversPerInnings : 0),
                    Started = true });
            m.CurrentIndex = Mathf.Clamp(d.currentIndex, 0, m.Innings.Count - 1);
            return m;
        }
    }

    [Serializable]
    public class BatterSave
    {
        public int runs, balls, fours, sixes, bowlerIndex, fielderIndex, howOut;
        public bool outFlag, batted;
        public string dismissalText;
    }
    [Serializable]
    public class BowlerSave
    {
        public int legalBalls, maidens, runsConceded, wickets, overRuns;
    }
    [Serializable]
    public class InningsSaveData
    {
        public int battingTeam, score, wickets, legalBalls, extras;
        public int extrasWide, extrasNoBall, extrasBye, extrasLegBye;
        public int striker, nonStriker, nextBatter, currentBowler, target;
        public bool inningsOver, declared;
        public string resultText;
        public BatterSave[] batters;
        public BowlerSave[] bowlers;
        public int[] catches;
        public string[] fallOfWickets;
        public string[] partnerships;
        public string[] thisOver;
        public int[] overRunsHistory;

        public static InningsSaveData From(InningsRecord r)
        {
            var e = r.Engine;
            var s = new InningsSaveData
            {
                battingTeam = r.BattingTeam, score = e.Score, wickets = e.Wickets,
                legalBalls = e.LegalBalls, extras = e.Extras,
                extrasWide = e.ExtrasWide, extrasNoBall = e.ExtrasNoBall,
                extrasBye = e.ExtrasBye, extrasLegBye = e.ExtrasLegBye,
                striker = e.Striker, nonStriker = e.NonStriker,
                nextBatter = e.NextBatter, currentBowler = e.CurrentBowler,
                target = e.Target, inningsOver = e.InningsOver,
                declared = e.Declared, resultText = e.ResultText,
                batters = new BatterSave[11], bowlers = new BowlerSave[11],
                catches = (int[])e.Catches.Clone(),
                fallOfWickets = e.FallOfWickets.ToArray(),
                partnerships = e.Partnerships.ToArray(),
                thisOver = e.ThisOver.ToArray(),
                overRunsHistory = e.OverRunsHistory.ToArray()
            };
            for (int i = 0; i < 11; i++)
            {
                var b = e.Batters[i];
                s.batters[i] = new BatterSave
                {
                    runs = b.Runs, balls = b.Balls, fours = b.Fours, sixes = b.Sixes,
                    outFlag = b.Out, batted = b.Batted, howOut = (int)b.HowOut,
                    bowlerIndex = b.BowlerIndex, fielderIndex = b.FielderIndex,
                    dismissalText = b.DismissalText
                };
                var w = e.Bowlers[i];
                s.bowlers[i] = new BowlerSave
                {
                    legalBalls = w.LegalBalls, maidens = w.Maidens,
                    runsConceded = w.RunsConceded, wickets = w.Wickets, overRuns = w.OverRuns
                };
            }
            return s;
        }
        public InningsRecord ToRecord(int oversPerInnings)
        {
            var e = new MatchEngine(oversPerInnings > 0 ? oversPerInnings : 100000);
            if (oversPerInnings == 0) e.MaxOvers = 0;
            e.Score = Math.Max(0, score); e.Wickets = Mathf.Clamp(wickets, 0, 10);
            e.LegalBalls = Math.Max(0, legalBalls); e.Extras = Math.Max(0, extras);
            // Repo-audit hardening: extras components were unclamped.
            e.ExtrasWide = Math.Max(0, extrasWide); e.ExtrasNoBall = Math.Max(0, extrasNoBall);
            e.ExtrasBye = Math.Max(0, extrasBye); e.ExtrasLegBye = Math.Max(0, extrasLegBye);
            e.Striker = Mathf.Clamp(striker, 0, 10);
            e.NonStriker = Mathf.Clamp(nonStriker, 0, 10);
            if (e.NonStriker == e.Striker) e.NonStriker = (e.Striker + 1) % 11;
            e.NextBatter = Mathf.Clamp(nextBatter, 2, 11);
            e.CurrentBowler = Mathf.Clamp(currentBowler, 0, 10);
            e.Target = Math.Max(0, target);
            e.InningsOver = inningsOver; e.Declared = declared; e.ResultText = resultText ?? "";
            for (int i = 0; i < 11; i++)
            {
                var b = batters != null && i < batters.Length && batters[i] != null
                    ? batters[i] : new BatterSave();
                var card = e.Batters[i];
                // Repo-audit hardening: per-player stats, dismissal enum and
                // bowler/fielder indices were unclamped (negative stats or
                // an out-of-range index could corrupt scorecards/awards).
                card.Runs = Math.Max(0, b.runs); card.Balls = Math.Max(0, b.balls);
                card.Fours = Math.Max(0, b.fours); card.Sixes = Math.Max(0, b.sixes);
                card.Out = b.outFlag; card.Batted = b.batted;
                card.HowOut = (Dismissal)Mathf.Clamp(b.howOut, 0, 6);
                card.BowlerIndex = Mathf.Clamp(b.bowlerIndex, -1, 10);
                card.FielderIndex = Mathf.Clamp(b.fielderIndex, -1, 10);
                card.DismissalText = b.dismissalText ?? "";
                var w = bowlers != null && i < bowlers.Length && bowlers[i] != null
                    ? bowlers[i] : new BowlerSave();
                var wc = e.Bowlers[i];
                wc.LegalBalls = Math.Max(0, w.legalBalls); wc.Maidens = Math.Max(0, w.maidens);
                wc.RunsConceded = Math.Max(0, w.runsConceded);
                wc.Wickets = Mathf.Clamp(w.wickets, 0, 10); wc.OverRuns = Math.Max(0, w.overRuns);
                if (catches != null && i < catches.Length) e.Catches[i] = Math.Max(0, catches[i]);
            }
            // Bound list sizes and drop null entries so a hand-edited save
            // cannot bloat memory or crash scorecard rendering.
            if (fallOfWickets != null)
                foreach (var s in fallOfWickets) if (s != null && e.FallOfWickets.Count < 10) e.FallOfWickets.Add(s);
            if (partnerships != null)
                foreach (var s in partnerships) if (s != null && e.Partnerships.Count < 10) e.Partnerships.Add(s);
            if (thisOver != null)
                foreach (var s in thisOver) if (s != null && e.ThisOver.Count < 32) e.ThisOver.Add(s);
            if (overRunsHistory != null)
                foreach (var n in overRunsHistory) if (e.OverRunsHistory.Count < 500) e.OverRunsHistory.Add(Math.Max(0, n));
            // battingTeam indexes pts[2,11] in PlayerOfTheMatch — clamp it.
            return new InningsRecord { BattingTeam = Mathf.Clamp(battingTeam, 0, 1), Engine = e, Started = true };
        }
    }

    [Serializable]
    public class MatchSaveData
    {
        public int version, format, oversPerInnings, battingFirst, currentIndex;
        public bool followOnEnforced, matchOver, isTie, newBallTaken;
        public string resultText;
        public int winner, day, session, ballsToday, totalBalls, ballAgeBalls;
        public int stadiumIndex, difficulty;
        // v0.9.0: teams/XI/weather/mode context so CONTINUE resumes the
        // exact fixture (defaults keep older saves readable).
        public int userTeam, oppTeam, weatherKind, activeMode, oversLostToWeather;
        public int[] xiUser, xiOpp;
        public InningsSaveData[] innings;
    }

    /// Corruption-safe save: write temp file, keep previous as .bak,
    /// then replace. Load falls back to .bak if main file is damaged.
    public static class SaveManager
    {
        public static string DefaultPath =>
            Path.Combine(Application.persistentDataPath, "testcricket_match.json");
        public static bool Exists(string path = null) =>
            File.Exists(path ?? DefaultPath) || File.Exists((path ?? DefaultPath) + ".bak");
        public static void Save(MatchSaveData data, string path = null)
        {
            path = path ?? DefaultPath;
            try
            {
                string json = JsonUtility.ToJson(data);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }
        public static MatchSaveData Load(string path = null)
        {
            path = path ?? DefaultPath;
            foreach (var p in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(p)) continue;
                    string raw = File.ReadAllText(p);
                    if (string.IsNullOrWhiteSpace(raw) || raw.Length < 20) continue;
                    var d = JsonUtility.FromJson<MatchSaveData>(raw);
                    if (d != null && d.innings != null && d.innings.Length > 0) return d;
                }
                catch (Exception e) { Debug.LogWarning("Save load failed (" + p + "): " + e.Message); }
            }
            return null;
        }
        public static void Delete(string path = null)
        {
            path = path ?? DefaultPath;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
            }
            catch { }
        }
    }
}
