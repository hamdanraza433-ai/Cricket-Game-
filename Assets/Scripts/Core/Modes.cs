using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Core
{
    /// Phase 6/7 modes module: weather, league (round-robin + top-two
    /// final) / series / tournament state, career profile (seasons,
    /// contracts, selection pressure), practice-nets drills, AI-vs-AI
    /// simulation, XI validation and mode saves.
    /// Pure logic apart from save-file IO (path injectable for tests, same
    /// corruption-safe temp + .bak pattern as SaveManager in TestMatch.cs).

    public enum WeatherKind { Sunny, Overcast, Showers, HeavyRain, BadLight, Dew }

    /// Weather for a match/session. Multipliers feed ball physics and
    /// outfield speed; RainChancePerOver is rolled once per over by the
    /// caller, which then asks OversLostToRain for the interruption length.
    [Serializable]
    public class WeatherState
    {
        public WeatherKind Kind;
        public float SwingMul = 1f;
        public float SpinMul = 1f;
        public float OutfieldMul = 1f;
        public float RainChancePerOver;
        public string ForecastText = "";
        public string Label = "";

        /// Build a fully-populated state for one kind (multipliers, label,
        /// forecast). Single source of truth for per-kind numbers.
        public static WeatherState Of(WeatherKind k)
        {
            var w = new WeatherState { Kind = k };
            switch (k)
            {
                case WeatherKind.Overcast:
                    w.SwingMul = 1.35f; w.SpinMul = 1f; w.OutfieldMul = 1f;
                    w.RainChancePerOver = 0.02f; w.Label = "Overcast";
                    w.ForecastText = "Grey skies overhead — the new ball will swing.";
                    break;
                case WeatherKind.Showers:
                    w.SwingMul = 1.15f; w.SpinMul = 0.95f; w.OutfieldMul = 0.9f;
                    w.RainChancePerOver = 0.06f; w.Label = "Showers";
                    w.ForecastText = "Passing showers around — expect interruptions and a slower outfield.";
                    break;
                case WeatherKind.HeavyRain:
                    w.SwingMul = 1.2f; w.SpinMul = 0.9f; w.OutfieldMul = 0.85f;
                    w.RainChancePerOver = 0.12f; w.Label = "Heavy rain";
                    w.ForecastText = "Heavy rain in the area — long delays likely, damp pitch when play resumes.";
                    break;
                case WeatherKind.BadLight:
                    w.SwingMul = 1.1f; w.SpinMul = 1f; w.OutfieldMul = 0.98f;
                    w.RainChancePerOver = 0.01f; w.Label = "Bad light";
                    w.ForecastText = "Gloomy light — batting will be tricky and play may be cut short.";
                    break;
                case WeatherKind.Dew:
                    w.SwingMul = 0.75f; w.SpinMul = 0.9f; w.OutfieldMul = 1.08f;
                    w.RainChancePerOver = 0.005f; w.Label = "Dew";
                    w.ForecastText = "Evening dew settling — swing dies, the outfield quickens.";
                    break;
                default: // Sunny
                    w.Kind = WeatherKind.Sunny;
                    w.SwingMul = 1f; w.SpinMul = 1f; w.OutfieldMul = 1f;
                    w.RainChancePerOver = 0.01f; w.Label = "Sunny";
                    w.ForecastText = "Clear skies and sunshine — a good day for batting.";
                    break;
            }
            return w;
        }

        /// Deterministic match weather from stadium character + seed:
        /// 0 Emerald balanced, 1 Harbour shower-prone, 2 Highland bad
        /// light, 3 Desert sun / evening dew, 4 Heritage overcast,
        /// 5 Monsoon Gardens tropical wet (showers/heavy rain/overcast
        /// dominate), 6 Northern Lights Arena arctic gloom (bad light,
        /// dew and overcast dominate). Same (stadium, seed) always
        /// gives the same weather.
        public static WeatherState ForMatch(int stadiumIndex, int seed)
        {
            // Weights in enum order: Sunny, Overcast, Showers, HeavyRain, BadLight, Dew.
            int[] weights;
            switch (stadiumIndex)
            {
                case 1: weights = new[] { 20, 25, 30, 10, 5, 10 }; break;   // Harbour
                case 2: weights = new[] { 20, 30, 10, 5, 30, 5 }; break;    // Highland
                case 3: weights = new[] { 55, 5, 2, 1, 7, 30 }; break;      // Desert Rose
                case 4: weights = new[] { 15, 45, 15, 8, 12, 5 }; break;    // Heritage
                case 5: weights = new[] { 5, 25, 35, 25, 5, 5 }; break;     // Monsoon Gardens
                case 6: weights = new[] { 5, 30, 5, 2, 33, 25 }; break;     // Northern Lights Arena
                default: weights = new[] { 35, 25, 15, 5, 10, 10 }; break;  // Emerald / unknown
            }
            var rng = new System.Random(seed * 397 ^ (stadiumIndex + 1) * 7919);
            int total = 0;
            foreach (int x in weights) total += x;
            int roll = rng.Next(total);
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0) return Of((WeatherKind)i);
            }
            return Of(WeatherKind.Sunny);
        }

        /// Evolve the weather into a new session (0 morning, 1 afternoon,
        /// 2 evening). Updates this state in place (kind, multipliers,
        /// label, forecast) and returns the new kind, so callers may use
        /// either the return value or the refreshed fields.
        public WeatherKind SessionKind(int session, System.Random rng)
        {
            rng = rng ?? new System.Random();
            double r = rng.NextDouble();
            WeatherKind next = Kind;
            switch (Kind)
            {
                case WeatherKind.HeavyRain:
                    if (r < 0.40) next = WeatherKind.Showers;
                    else if (r < 0.60) next = WeatherKind.Overcast;
                    break;
                case WeatherKind.Showers:
                    if (r < 0.35) next = WeatherKind.Overcast;
                    else if (r < 0.50) next = WeatherKind.Sunny;
                    else if (session >= 2 && r < 0.70) next = WeatherKind.BadLight;
                    break;
                case WeatherKind.Dew:
                    if (session < 2 && r < 0.70) next = WeatherKind.Sunny; // dew burns off
                    break;
                case WeatherKind.BadLight:
                    if (session < 2 && r < 0.60) next = WeatherKind.Overcast;
                    break;
                case WeatherKind.Overcast:
                    if (session >= 2 && r < 0.25) next = WeatherKind.BadLight;
                    else if (session >= 2 && r < 0.40) next = WeatherKind.Dew;
                    else if (r < 0.15) next = WeatherKind.Showers;
                    else if (r < 0.30) next = WeatherKind.Sunny;
                    break;
                default: // Sunny
                    if (session >= 2 && r < 0.30) next = WeatherKind.Dew;
                    else if (r < 0.10) next = WeatherKind.Overcast;
                    break;
            }
            var fresh = Of(next);
            Kind = fresh.Kind; SwingMul = fresh.SwingMul; SpinMul = fresh.SpinMul;
            OutfieldMul = fresh.OutfieldMul; RainChancePerOver = fresh.RainChancePerOver;
            ForecastText = fresh.ForecastText; Label = fresh.Label;
            return Kind;
        }

        /// Overs wiped out by one rain interruption: 2-8 normally,
        /// 5-14 when the state is HeavyRain.
        public int OversLostToRain(System.Random rng)
        {
            rng = rng ?? new System.Random();
            return Kind == WeatherKind.HeavyRain ? rng.Next(5, 15) : rng.Next(2, 9);
        }
    }

    [Serializable]
    public class Fixture
    {
        public int Home;
        public int Away;
        public int Stadium;
        public bool Played;
        public int Winner = -1; // team index, or -1 for a draw (see Played)
        public string Result = "";
    }

    /// Single round-robin league: every pair meets once (6 teams = 15
    /// fixtures), stadiums cycle 0-6 across all 7 grounds (v1.2.0).
    /// Win = 12 pts, draw = 4 pts each.
    /// Phase 7: when the round-robin finishes the top two contest a
    /// final; the champion is the final winner (a drawn final goes to
    /// the league-phase table topper). Complete still means only the
    /// round-robin is finished — use AllDone for "champion decided".
    [Serializable]
    public class LeagueState
    {
        public Fixture[] Fixtures;
        public int[] Points;
        public int[] Wins;
        public int[] Draws;
        public int[] Losses;
        // Top-two final (Phase 7). -1 / "" until SetupFinal/RecordFinal.
        // Old saves lack these fields and may load them as 0/0/0/null,
        // so final state is always validated (distinct finalists +
        // non-empty FinalResult) rather than trusting the -1 defaults.
        public int FinalHome = -1;
        public int FinalAway = -1;
        public int FinalWinner = -1; // team index, or -1 for a drawn final
        public string FinalResult = "";
        public int LeagueChampion = -1;

        public static LeagueState Create(int teamCount)
        {
            teamCount = Mathf.Max(2, teamCount);
            var league = new LeagueState
            {
                Points = new int[teamCount],
                Wins = new int[teamCount],
                Draws = new int[teamCount],
                Losses = new int[teamCount],
                FinalHome = -1, FinalAway = -1, FinalWinner = -1,
                FinalResult = "", LeagueChampion = -1,
            };
            var fixtures = new List<Fixture>();
            // Circle method: fixtures come out round by round, so the
            // schedule interleaves teams instead of grouping one team's
            // matches together. Odd counts get a bye slot (-1).
            int n = teamCount % 2 == 0 ? teamCount : teamCount + 1;
            var ring = new List<int>();
            for (int i = 0; i < n; i++) ring.Add(i < teamCount ? i : -1);
            for (int round = 0; round < n - 1; round++)
            {
                for (int i = 0; i < n / 2; i++)
                {
                    int home = ring[i], away = ring[n - 1 - i];
                    if (home < 0 || away < 0) continue;
                    if (round % 2 == 1) { int t = home; home = away; away = t; }
                    fixtures.Add(new Fixture
                    {
                        Home = home, Away = away,
                        Stadium = fixtures.Count % StadiumDatabase.All.Length,
                        Played = false, Winner = -1, Result = "",
                    });
                }
                int last = ring[n - 1];
                ring.RemoveAt(n - 1);
                ring.Insert(1, last);
            }
            league.Fixtures = fixtures.ToArray();
            return league;
        }

        /// Record a result. winner is a team index or -1 for a draw.
        /// No-op if the fixture was already played (idempotent) or the
        /// winner is not one of the two teams.
        public void RecordResult(int fixtureIdx, int winner, string result)
        {
            if (Fixtures == null || fixtureIdx < 0 || fixtureIdx >= Fixtures.Length) return;
            var f = Fixtures[fixtureIdx];
            if (f == null || f.Played) return;
            if (winner != -1 && winner != f.Home && winner != f.Away) return;
            EnsureArrays();
            f.Played = true;
            f.Winner = winner;
            f.Result = result ?? "";
            if (winner < 0)
            {
                Draws[f.Home]++; Draws[f.Away]++;
                Points[f.Home] += 4; Points[f.Away] += 4;
            }
            else
            {
                int loser = winner == f.Home ? f.Away : f.Home;
                Wins[winner]++; Losses[loser]++;
                Points[winner] += 12;
            }
        }

        /// Index of the team's next unplayed fixture, or -1 if none.
        public int NextFixtureFor(int team)
        {
            if (Fixtures == null) return -1;
            for (int i = 0; i < Fixtures.Length; i++)
            {
                var f = Fixtures[i];
                if (f != null && !f.Played && (f.Home == team || f.Away == team)) return i;
            }
            return -1;
        }

        /// Every round-robin fixture played. Does NOT imply a champion:
        /// the top-two final still has to be played (see FinalReady).
        public bool LeaguePhaseComplete
        {
            get
            {
                if (Fixtures == null || Fixtures.Length == 0) return false;
                foreach (var f in Fixtures) if (f != null && !f.Played) return false;
                return true;
            }
        }

        /// Kept for compatibility: same meaning as before Phase 7,
        /// i.e. the round-robin phase is complete. Callers that mean
        /// "league fully decided" must use AllDone / Champion() >= 0.
        public bool Complete { get { return LeaguePhaseComplete; } }

        bool FinalistsValid
        {
            get
            {
                EnsureArrays();
                return FinalHome >= 0 && FinalAway >= 0 && FinalHome != FinalAway
                    && FinalHome < Points.Length && FinalAway < Points.Length;
            }
        }

        /// Final played and champion decided.
        public bool AllDone
        {
            get
            {
                return LeaguePhaseComplete && FinalistsValid
                    && !string.IsNullOrEmpty(FinalResult)
                    && (LeagueChampion == FinalHome || LeagueChampion == FinalAway);
            }
        }

        /// Round-robin done, final not yet played (whether or not
        /// SetupFinal has been called). Also true for a pre-Phase-7
        /// save that finished the league with no final fields.
        public bool FinalReady { get { return LeaguePhaseComplete && !AllDone; } }

        /// Current top two in table order (the finalists once the
        /// league phase is complete; a projection before that).
        /// (-1, -1) if there are fewer than two teams.
        public (int, int) Finalists()
        {
            int[] order = TableOrder();
            if (order.Length < 2) return (-1, -1);
            return (order[0], order[1]);
        }

        /// Fix the finalists from the final table. No-op until the
        /// league phase is complete, once the final is played, or if
        /// valid finalists are already set (so repeat calls — and old
        /// saves whose missing fields loaded as 0/0 — are safe).
        public void SetupFinal()
        {
            if (!LeaguePhaseComplete || AllDone || FinalistsValid) return;
            var (home, away) = Finalists();
            if (home < 0 || away < 0) return;
            FinalHome = home;
            FinalAway = away;
            FinalWinner = -1;
            FinalResult = "";
            LeagueChampion = -1;
        }

        /// Record the final. winner is a finalist's team index or -1
        /// for a draw; a drawn final makes the league-phase table
        /// topper champion (noted in FinalResult). Sets the final up
        /// first if needed. No-op if the league phase is unfinished,
        /// the final is already recorded, or winner is not a finalist.
        public void RecordFinal(int winner, string result)
        {
            if (!LeaguePhaseComplete || AllDone) return;
            SetupFinal();
            if (!FinalistsValid) return;
            if (winner != -1 && winner != FinalHome && winner != FinalAway) return;
            FinalWinner = winner;
            LeagueChampion = winner >= 0 ? winner : TableOrder()[0];
            FinalResult = string.IsNullOrEmpty(result)
                ? (winner >= 0 ? "Final decided" : "Final drawn")
                : result;
            if (winner < 0)
                FinalResult += " (drawn final — league-phase table topper takes the title)";
        }

        /// Team indices sorted by points, then wins, then draws.
        public int[] TableOrder()
        {
            EnsureArrays();
            var order = new int[Points.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int c = Points[b].CompareTo(Points[a]);
                if (c != 0) return c;
                c = Wins[b].CompareTo(Wins[a]);
                if (c != 0) return c;
                c = Draws[b].CompareTo(Draws[a]);
                return c != 0 ? c : a.CompareTo(b);
            });
            return order;
        }

        public string TableText(string[] teamNames, string[] shortNames)
        {
            EnsureArrays();
            var sb = new StringBuilder();
            sb.AppendLine("   Team                  P   W   D   L   Pts");
            int[] order = TableOrder();
            for (int pos = 0; pos < order.Length; pos++)
            {
                int t = order[pos];
                string name = teamNames != null && t < teamNames.Length && !string.IsNullOrEmpty(teamNames[t])
                    ? teamNames[t] : "Team " + (t + 1);
                string sh = shortNames != null && t < shortNames.Length && !string.IsNullOrEmpty(shortNames[t])
                    ? " (" + shortNames[t] + ")" : "";
                int played = Wins[t] + Draws[t] + Losses[t];
                sb.AppendLine(string.Format("{0,2}. {1,-22} {2,2}  {3,2}  {4,2}  {5,2}   {6,3}",
                    pos + 1, name + sh, played, Wins[t], Draws[t], Losses[t], Points[t]));
            }
            string Label(int t) => teamNames != null && t < teamNames.Length
                && !string.IsNullOrEmpty(teamNames[t]) ? teamNames[t] : "Team " + (t + 1);
            if (FinalistsValid)
            {
                sb.Append("Final: " + Label(FinalHome) + " v " + Label(FinalAway));
                if (AllDone)
                    sb.Append(" — " + FinalResult + ". Champions: " + Label(LeagueChampion));
                else if (FinalReady)
                    sb.Append(" (to be played)");
            }
            else if (FinalReady)
            {
                var (home, away) = Finalists();
                if (home >= 0)
                    sb.Append("Final to come: " + Label(home) + " v " + Label(away)
                        + " (top two qualify)");
            }
            return sb.ToString().TrimEnd();
        }

        /// League champion, or -1 until the top-two final is played.
        /// NOTE (Phase 7 change): finishing top of the round-robin no
        /// longer makes a team champion — check Champion() >= 0 (or
        /// AllDone) before indexing a teams array with the result.
        public int Champion()
        {
            return AllDone ? LeagueChampion : -1;
        }

        void EnsureArrays()
        {
            int n = 0;
            if (Fixtures != null)
                foreach (var f in Fixtures)
                    if (f != null) n = Mathf.Max(n, Mathf.Max(f.Home, f.Away) + 1);
            if (Points != null) n = Mathf.Max(n, Points.Length);
            if (Points == null || Points.Length < n) Points = Grow(Points, n);
            if (Wins == null || Wins.Length < n) Wins = Grow(Wins, n);
            if (Draws == null || Draws.Length < n) Draws = Grow(Draws, n);
            if (Losses == null || Losses.Length < n) Losses = Grow(Losses, n);
        }

        static int[] Grow(int[] a, int n)
        {
            var b = new int[n];
            if (a != null) Array.Copy(a, b, Mathf.Min(a.Length, n));
            return b;
        }
    }

    /// A Test series (default 3 Tests) between the user and one opponent.
    [Serializable]
    public class SeriesState
    {
        public int Played;
        public int UserWins;
        public int OppWins;
        public int Draws;
        public int TargetTests = 3;

        int Target { get { return TargetTests > 0 ? TargetTests : 3; } }

        /// winnerSlot: 0 = user, 1 = opponent, -1 = draw.
        /// No-op once the series is complete.
        public void Record(int winnerSlot)
        {
            if (Complete) return;
            Played++;
            if (winnerSlot == 0) UserWins++;
            else if (winnerSlot == 1) OppWins++;
            else Draws++;
        }

        public bool Complete { get { return Played >= Target; } }

        public string Text(string userName, string oppName)
        {
            string u = string.IsNullOrEmpty(userName) ? "You" : userName;
            string o = string.IsNullOrEmpty(oppName) ? "Opponent" : oppName;
            string score = u + " " + UserWins + " - " + OppWins + " " + o
                + (Draws > 0 ? " (" + Draws + " drawn)" : "");
            if (!Complete)
                return "Series: " + score + "  •  Test " + (Played + 1) + " of " + Target;
            if (UserWins > OppWins) return u + " win the series " + UserWins + "-" + OppWins
                + (Draws > 0 ? " (" + Draws + " drawn)" : "");
            if (OppWins > UserWins) return o + " win the series " + OppWins + "-" + UserWins
                + (Draws > 0 ? " (" + Draws + " drawn)" : "");
            return "Series drawn " + UserWins + "-" + OppWins
                + (Draws > 0 ? " (" + Draws + " drawn)" : "");
        }
    }

    /// Knockout cup: semi-final, then final. The other semi-final is
    /// decided up front (OtherSemiWinner) so the final opponent is known
    /// as soon as the user wins their semi.
    [Serializable]
    public class TournamentState
    {
        public int Stage; // 0 semi, 1 final, 2 done
        public int SemiOpponent = -1;
        public int OtherSemiWinner = -1;
        public int FinalOpponent = -1;
        public int Champion = -1;
        public string LastResult = "";

        public static TournamentState Create(int userTeam, int teamCount, System.Random rng)
        {
            rng = rng ?? new System.Random();
            var others = new List<int>();
            for (int i = 0; i < teamCount; i++) if (i != userTeam) others.Add(i);
            // Shuffle so semi draw + other semi pairing are random.
            for (int i = others.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int t = others[i]; others[i] = others[j]; others[j] = t;
            }
            var state = new TournamentState { Stage = 0, FinalOpponent = -1, Champion = -1, LastResult = "" };
            state.SemiOpponent = others.Count > 0 ? others[0] : userTeam;
            if (others.Count >= 3)
                state.OtherSemiWinner = rng.Next(2) == 0 ? others[1] : others[2];
            else if (others.Count == 2)
                state.OtherSemiWinner = others[1];
            else
                state.OtherSemiWinner = state.SemiOpponent;
            return state;
        }
    }

    /// The user's own player in Career mode. Ratings grow with levels.
    /// Matches/Runs/Wickets/HighScore/Fifties/Hundreds are CAREER
    /// totals; Season* fields are the current season only and reset
    /// in EndSeason(). Phase 7 adds seasons, age, contracts and
    /// selection pressure. Old saves lack the new fields (they may
    /// load as 0), so every public method first runs Normalize(),
    /// which restores Season 1 / Age 21 / contract pay as needed.
    [Serializable]
    public class CareerProfile
    {
        public string Name = "";
        public string Role = "Batter";   // Opener / Batter / All-rounder / Wicketkeeper / Bowler
        public string Style = "";
        public int TeamIdx;
        public int Xp;
        public int Level = 1;
        public int Batting = 65;
        public int Bowling = 40;
        public int Matches;
        public int Runs;
        public int Wickets;
        public int HighScore;
        public int Fifties;
        public int Hundreds;
        // Phase 7: season / contract / selection.
        public int Season = 1;
        public int Age = 21;
        public int ContractTier;        // 0 Academy, 1 Domestic, 2 Central
        public int ContractPay = 5500;  // per season, set by EndSeason
        public int SelectionPressure = 50; // 0 secure .. 100 at risk
        public int SeasonMatches;
        public int SeasonRuns;
        public int SeasonWickets;

        static int PayFor(int tier, int level)
        {
            level = Mathf.Max(1, level);
            if (tier >= 2) return 75000 + 7500 * level;
            if (tier == 1) return 20000 + 2000 * level;
            return 5000 + 500 * level;
        }

        /// Repair defaults for profiles loaded from pre-Phase-7 saves
        /// (missing fields can deserialize as 0) and clamp ranges.
        /// Idempotent; safe on a brand-new profile.
        void Normalize()
        {
            if (Season < 1) Season = 1;
            if (Age <= 0) Age = 21;
            ContractTier = Mathf.Clamp(ContractTier, 0, 2);
            if (ContractPay <= 0) ContractPay = PayFor(ContractTier, Level);
            // A pre-Phase-7 profile (career matches played, no season
            // matches yet, pressure loaded as 0) starts mid-pressure.
            if (Matches > 0 && SeasonMatches == 0 && Season <= 1 && SelectionPressure == 0)
                SelectionPressure = 50;
            SelectionPressure = Mathf.Clamp(SelectionPressure, 0, 100);
            if (SeasonMatches < 0) SeasonMatches = 0;
            if (SeasonRuns < 0) SeasonRuns = 0;
            if (SeasonWickets < 0) SeasonWickets = 0;
        }

        public string ContractTierName()
        {
            Normalize();
            return ContractTier >= 2 ? "Central" : ContractTier == 1 ? "Domestic" : "Academy";
        }

        /// e.g. "Domestic contract • $24,000/season".
        public string ContractText()
        {
            Normalize();
            return ContractTierName() + " contract • $"
                + ContractPay.ToString("N0") + "/season";
        }

        public string SelectionPressureText()
        {
            Normalize();
            if (SelectionPressure < 30) return "Secure";
            if (SelectionPressure < 60) return "Moderate";
            if (SelectionPressure < 85) return "High";
            return "At risk";
        }

        /// Nudge selection pressure after a match on result alone:
        /// a win eases it (-6), a loss/draw raises it (+8).
        public void ApplySelectionPressure(bool teamWon)
        {
            Normalize();
            SelectionPressure = Mathf.Clamp(
                SelectionPressure + (teamWon ? -6 : 8), 0, 100);
        }

        /// Result + personal contribution (runs + 25/wicket):
        /// 100+ contribution -12, 60+ -8, 35+ -4, 15+ 0, under 15 +8,
        /// plus -5 for a team win / +5 otherwise. Called by GainXp.
        public void ApplySelectionPressure(bool teamWon, int runs, int wickets)
        {
            Normalize();
            int contribution = Mathf.Max(0, runs) + 25 * Mathf.Max(0, wickets);
            int delta = teamWon ? -5 : 5;
            if (contribution >= 100) delta -= 12;
            else if (contribution >= 60) delta -= 8;
            else if (contribution >= 35) delta -= 4;
            else if (contribution < 15) delta += 8;
            SelectionPressure = Mathf.Clamp(SelectionPressure + delta, 0, 100);
        }

        /// Close the season: Season++, Age++, contract re-graded from
        /// level + this season's contribution per match
        /// (SeasonRuns + 25*SeasonWickets) / SeasonMatches, pay set
        /// for the new tier, season stats reset, selection pressure
        /// re-based for the new season. Career totals/XP/ratings are
        /// untouched. Tier rules: Central at Level 7+, or Level 5+
        /// with 60+ contribution/match, or 110+ over 3+ matches;
        /// Domestic at Level 3+ or 40+ contribution/match; otherwise
        /// Academy. A season of 3+ matches under 20 contribution/match
        /// caps the tier at Domestic. No matches played keeps the tier.
        public void EndSeason()
        {
            Normalize();
            int matches = SeasonMatches;
            float contribution = matches > 0
                ? (SeasonRuns + 25f * SeasonWickets) / matches : 0f;
            int oldTier = ContractTier;
            int earned;
            if (matches == 0) earned = oldTier;
            else if (Level >= 7 || (Level >= 5 && contribution >= 60f)
                     || (matches >= 3 && contribution >= 110f)) earned = 2;
            else if (Level >= 3 || contribution >= 40f) earned = 1;
            else earned = 0;
            if (matches >= 3 && contribution < 20f) earned = Mathf.Min(earned, 1);
            ContractTier = earned;
            ContractPay = PayFor(ContractTier, Level);
            Season++;
            Age++;
            int pressure = ContractTier >= 2 ? 35 : ContractTier == 1 ? 45 : 55;
            if (ContractTier > oldTier) pressure -= 10;
            else if (ContractTier < oldTier) pressure += 15;
            if (matches == 0) pressure += 10;
            else if (contribution >= 70f) pressure -= 10;
            else if (contribution < 25f) pressure += 10;
            SelectionPressure = Mathf.Clamp(pressure, 5, 95);
            SeasonMatches = 0;
            SeasonRuns = 0;
            SeasonWickets = 0;
        }

        /// Batting-order slot for the career player.
        public int XiPosition()
        {
            string r = (Role ?? "").ToLowerInvariant();
            if (r.Contains("opener")) return 0;
            if (r.Contains("keeper")) return 5;
            if (r.Contains("all")) return 4;      // All-rounder
            if (r.Contains("bowler")) return 9;
            return 3;                              // Batter / default
        }

        /// Award XP for one match and update career + season stats
        /// and selection pressure.
        /// XP = 10 + runs + 25 per wicket + 30 for a team win
        /// (unchanged from Phase 6).
        /// Level = 1 + XP/300; each level gained adds +1 batting and
        /// +1 bowling (cap 95). Returns the XP gained.
        public int GainXp(int runs, int wickets, bool teamWon)
        {
            Normalize();
            runs = Mathf.Max(0, runs);
            wickets = Mathf.Max(0, wickets);
            int oldLevel = 1 + Mathf.Max(0, Xp) / 300;
            int gained = 10 + runs + wickets * 25 + (teamWon ? 30 : 0);
            Xp += gained;
            Level = 1 + Xp / 300;
            int levelsGained = Level - oldLevel;
            if (levelsGained > 0)
            {
                Batting = Mathf.Min(95, Batting + levelsGained);
                Bowling = Mathf.Min(95, Bowling + levelsGained);
            }
            Matches++;
            Runs += runs;
            Wickets += wickets;
            SeasonMatches++;
            SeasonRuns += runs;
            SeasonWickets += wickets;
            if (runs > HighScore) HighScore = runs;
            if (runs >= 100) Hundreds++;
            else if (runs >= 50) Fifties++;
            ApplySelectionPressure(teamWon, runs, wickets);
            return gained;
        }

        public string SummaryText()
        {
            Normalize();
            var sb = new StringBuilder();
            sb.AppendLine((string.IsNullOrEmpty(Name) ? "Career player" : Name)
                + " — " + Role + (string.IsNullOrEmpty(Style) ? "" : " (" + Style + ")"));
            sb.AppendLine("Level " + Level + "  •  " + Xp + " XP  •  Batting " + Batting
                + "  •  Bowling " + Bowling);
            float avg = Matches > 0 ? (float)Runs / Matches : 0f;
            sb.AppendLine("Matches " + Matches + "  •  Runs " + Runs + " (avg " + avg.ToString("0.0")
                + ", HS " + HighScore + ", 50s " + Fifties + ", 100s " + Hundreds + ")"
                + "  •  Wickets " + Wickets);
            sb.AppendLine("Season " + Season + "  •  Age " + Age + "  •  " + ContractText()
                + "  •  Selection pressure " + SelectionPressure + "/100 ("
                + SelectionPressureText() + ")");
            float seasonAvg = SeasonMatches > 0 ? (float)SeasonRuns / SeasonMatches : 0f;
            sb.Append("This season: " + SeasonMatches + " match"
                + (SeasonMatches == 1 ? "" : "es") + "  •  " + SeasonRuns + " runs (avg "
                + seasonAvg.ToString("0.0") + ")  •  " + SeasonWickets + " wickets");
            return sb.ToString();
        }
    }

    /// Practice-nets drills (Phase 7). Pure scoring logic: the caller
    /// reports each ball as hitTarget (ball put in the drill's target
    /// zone / correct response) and/or middled (clean contact).
    public enum NetDrill { TargetZones, BowlingMachine, YorkerChallenge, SpinTrap, TimingDrill }

    [Serializable]
    public class NetsSession
    {
        public NetDrill Drill;
        public int Balls;
        public int Score;
        public int Streak;
        public int BestStreak;
        public int MachineSpeedKph;
        public int TargetHits;
        public int MiddledBalls;

        /// Fresh session with the drill's default machine speed
        /// (TargetZones 115, BowlingMachine 135, YorkerChallenge 145,
        /// SpinTrap 82 kph). Caller may override MachineSpeedKph.
        public static NetsSession Create(NetDrill drill)
        {
            var s = new NetsSession { Drill = drill };
            switch (drill)
            {
                case NetDrill.BowlingMachine: s.MachineSpeedKph = 135; break;
                case NetDrill.YorkerChallenge: s.MachineSpeedKph = 145; break;
                case NetDrill.SpinTrap: s.MachineSpeedKph = 82; break;
                case NetDrill.TimingDrill: s.Drill = NetDrill.TimingDrill; s.MachineSpeedKph = 125; break;
                default: s.Drill = NetDrill.TargetZones; s.MachineSpeedKph = 115; break;
            }
            return s;
        }

        public void Reset()
        {
            Balls = 0; Score = 0; Streak = 0; BestStreak = 0;
            TargetHits = 0; MiddledBalls = 0;
        }

        public string DrillName()
        {
            switch (Drill)
            {
                case NetDrill.BowlingMachine: return "Bowling Machine";
                case NetDrill.YorkerChallenge: return "Yorker Challenge";
                case NetDrill.SpinTrap: return "Spin Trap";
                case NetDrill.TimingDrill: return "Timing Drill";
                default: return "Target Zones";
            }
        }

        public string InstructionText()
        {
            switch (Drill)
            {
                case NetDrill.BowlingMachine:
                    return "Machine at " + MachineSpeedKph + " kph — middle it and "
                        + "put it in the target zone. Pace on, watch the ball late.";
                case NetDrill.YorkerChallenge:
                    return "Yorkers at " + MachineSpeedKph + " kph — dig it out into "
                        + "the target zone. Jam the bat down, no backlift heroics.";
                case NetDrill.SpinTrap:
                    return "Spin at " + MachineSpeedKph + " kph — read it off the hand, "
                        + "use your feet and hit the target zone. Don't get trapped on the crease.";
                case NetDrill.TimingDrill:
                    return "Timing drill at " + MachineSpeedKph + " kph — tap HIT as the ball arrives. "
                        + "PERFECT/Good timing grades score bonus; early/late grades show what to fix.";
                default:
                    return "Hit the marked target zones. Middled into the zone scores "
                        + "most — build a streak for bonus points.";
            }
        }

        /// Score one ball and return the points it earned.
        /// Base: middled + target 10, target only 6, middled only 3,
        /// neither 0. Any scoring ball extends the streak (a blank
        /// resets it); from the 3rd consecutive scoring ball a streak
        /// bonus is added: +1, +2, +3, +4, then capped at +5.
        public int RecordBall(bool hitTarget, bool middled)
        {
            Balls++;
            if (hitTarget) TargetHits++;
            if (middled) MiddledBalls++;
            int points = hitTarget && middled ? 10
                : hitTarget ? 6
                : middled ? 3 : 0;
            if (points > 0)
            {
                Streak++;
                if (Streak > BestStreak) BestStreak = Streak;
                if (Streak >= 3) points += Mathf.Min(Streak - 2, 5);
            }
            else Streak = 0;
            Score += points;
            return points;
        }

        public string SummaryText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(DrillName() + " nets"
                + (MachineSpeedKph > 0 ? "  •  " + MachineSpeedKph + " kph" : ""));
            if (Balls == 0)
            {
                sb.Append("No balls faced yet. " + InstructionText());
                return sb.ToString();
            }
            float perBall = (float)Score / Balls;
            string grade = perBall >= 8f ? "Elite"
                : perBall >= 6f ? "Sharp"
                : perBall >= 4f ? "Solid"
                : perBall >= 2f ? "Rusty" : "Keep practising";
            sb.AppendLine("Score " + Score + " off " + Balls + " ball"
                + (Balls == 1 ? "" : "s") + " (" + perBall.ToString("0.0")
                + "/ball)  •  " + grade);
            sb.Append("Target hits " + TargetHits + "/" + Balls
                + "  •  Middled " + MiddledBalls + "/" + Balls
                + "  •  Best streak " + BestStreak
                + (Streak > 0 ? "  •  Current streak " + Streak : ""));
            return sb.ToString();
        }
    }

    public static class ModeSim
    {
        /// Simulate an AI-vs-AI Test. Returns 0 (A wins), 1 (B wins) or
        /// -1 (draw, ~28%). The stronger-rated team is favoured.
        /// margin reads like "won by 84 runs", "won by 5 wickets" or "drawn".
        public static int SimMatch(float ratingA, float ratingB, System.Random rng, out string margin)
        {
            rng = rng ?? new System.Random();
            if (rng.NextDouble() < 0.28)
            {
                margin = "drawn";
                return -1;
            }
            float pA = Mathf.Clamp(0.5f + (ratingA - ratingB) * 0.02f, 0.15f, 0.85f);
            int winner = rng.NextDouble() < pA ? 0 : 1;
            if (rng.NextDouble() < 0.55)
            {
                // Runs margin, skewed towards closer finishes.
                double u = rng.NextDouble();
                int runs = 12 + (int)(u * u * 228);
                margin = "won by " + runs + " runs";
            }
            else
            {
                int wickets = 1 + (int)(Mathf.Abs((float)(rng.NextDouble() + rng.NextDouble() - 1.0)) * 9.99f);
                wickets = Mathf.Clamp(wickets, 1, 10);
                margin = "won by " + wickets + (wickets == 1 ? " wicket" : " wickets");
            }
            return winner;
        }

        /// Overall XI strength: average of the top-7 batting ratings,
        /// top-5 bowling ratings and the whole XI's fielding.
        public static float TeamRating(TestCricket.Data.PlayerData[] xi)
        {
            if (xi == null || xi.Length == 0) return 50f;
            var bat = new List<int>();
            var bowl = new List<int>();
            float fieldSum = 0f;
            int count = 0;
            foreach (var p in xi)
            {
                if (p == null) continue;
                bat.Add(p.batting);
                bowl.Add(p.bowling);
                fieldSum += p.fielding;
                count++;
            }
            if (count == 0) return 50f;
            bat.Sort((a, b) => b.CompareTo(a));
            bowl.Sort((a, b) => b.CompareTo(a));
            float batTop = TopAverage(bat, 7);
            float bowlTop = TopAverage(bowl, 5);
            float field = fieldSum / count;
            return (batTop + bowlTop + field) / 3f;
        }

        static float TopAverage(List<int> sortedDesc, int take)
        {
            int n = Mathf.Min(take, sortedDesc.Count);
            if (n == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += sortedDesc[i];
            return sum / n;
        }
    }

    public static class XiValidator
    {
        /// "" if the XI is legal, otherwise a player-facing reason:
        /// exactly 11, a wicketkeeper, >=4 bowling options (bowling>=60)
        /// and >=5 batting options (batting>=65).
        public static string Validate(List<TestCricket.Data.PlayerData> xi)
        {
            int count = xi != null ? xi.Count : 0;
            if (count != 11)
                return "Select exactly 11 players (currently " + count + ").";
            bool hasKeeper = false;
            int bowlingOptions = 0, battingOptions = 0;
            foreach (var p in xi)
            {
                if (p == null) return "The XI has an empty slot — pick a player for every position.";
                if ((p.role ?? "").ToLowerInvariant().Contains("keeper")) hasKeeper = true;
                if (p.bowling >= 60) bowlingOptions++;
                if (p.batting >= 65) battingOptions++;
            }
            if (!hasKeeper)
                return "No wicketkeeper in the XI — pick a player whose role is Wicketkeeper.";
            if (bowlingOptions < 4)
                return "Only " + bowlingOptions + " bowling option" + (bowlingOptions == 1 ? "" : "s")
                    + " — an XI needs at least 4 players with bowling 60+.";
            if (battingOptions < 5)
                return "Only " + battingOptions + " batting option" + (battingOptions == 1 ? "" : "s")
                    + " — an XI needs at least 5 players with batting 65+.";
            return "";
        }
    }

    /// Everything the modes screens need to resume where the user left off.
    [Serializable]
    public class ModeSaveData
    {
        public int version = 1;
        public int userTeam;
        public int oppTeam;
        public int[] xiUser;
        public int activeMode; // 0 none, 1 series, 2 tournament, 3 league, 4 career, 5 nets
        public SeriesState series;
        public TournamentState tournament;
        public LeagueState league;
        public CareerProfile career;
        public NetsSession nets; // Phase 7; null in pre-Phase-7 saves
        public int modeStadium;
        public string lastResult = "";
    }

    /// Corruption-safe mode save: write temp, keep previous as .bak,
    /// then swap — same pattern as SaveManager (TestMatch.cs).
    public static class ModeSaveManager
    {
        public static string DefaultPath =>
            Path.Combine(Application.persistentDataPath, "testcricket_modes.json");
        public static bool Exists(string path = null) =>
            File.Exists(path ?? DefaultPath) || File.Exists((path ?? DefaultPath) + ".bak");
        public static void Save(ModeSaveData data, string path = null)
        {
            if (data == null) return;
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
            catch (Exception e) { Debug.LogWarning("Mode save failed: " + e.Message); }
        }
        public static ModeSaveData Load(string path = null)
        {
            path = path ?? DefaultPath;
            foreach (var p in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(p)) continue;
                    string text = File.ReadAllText(p);
                    var d = JsonUtility.FromJson<ModeSaveData>(text);
                    // JsonUtility returns a default object for garbage
                    // instead of throwing; require real fields present.
                    if (d != null && text.Contains("\"userTeam\"") && d.version >= 1) return d;
                }
                catch (Exception e) { Debug.LogWarning("Mode save load failed (" + p + "): " + e.Message); }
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
