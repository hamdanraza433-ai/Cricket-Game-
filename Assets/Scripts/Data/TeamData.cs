using System;
using UnityEngine;

namespace TestCricket.Data
{
    [Serializable] public class PlayerData { public string name; public string role; public int batting; public int bowling; public int fielding; public string style;
        // Phase 4 attributes: weakness profile for AI plans, stamina for
        // fatigue, form (recent scores), batting hand for match-ups.
        public string weakness; public int stamina = 78; public int form = 70; public bool leftHand;
        // Phase 5 appearance identity (fictional players only). Defaults keep
        // older saves/data readable; teams.json supplies distinct values.
        public int heightCm = 180; public int build = 1; public int skin = 1;
        public int hairStyle = 0; public int hairColour = 0; public bool beard;
        public int shirtNumber = 1;
        // v2.2.0 derived attributes (no save-format change).
        public int Technique => Mathf.Clamp((batting * 2 + form) / 3, 20, 98);
        public int Power => Mathf.Clamp(batting / 2 + build * 14 + 18, 20, 98);
        public int Temperament => Mathf.Clamp((form + stamina) / 2, 20, 98);
        public int Accuracy => Mathf.Clamp((bowling * 2 + stamina) / 3, 20, 98);
        public int Variation => Mathf.Clamp(bowling / 2 + form / 2, 20, 98);
        public int Agility => Mathf.Clamp((fielding * 2 + stamina) / 3, 20, 98);
        public bool IsSpinStyle { get { string s = (style ?? "").ToLowerInvariant();
            return s.Contains("spin") || s.Contains("orthodox"); } }
        public bool IsPaceStyle { get { string s = (style ?? "").ToLowerInvariant();
            return s.Contains("fast") || s.Contains("swing") || s.Contains("medium"); } } }
    [Serializable] public class TeamData { public string name; public string shortName; public string accent; public PlayerData[] players;
        public Color AccentColor { get { Color c; return ColorUtility.TryParseHtmlString(accent, out c) ? c : Color.white; } } }
    [Serializable] public class TeamsFile { public TeamData[] teams; }

    public static class TeamDatabase
    {
        public static TeamData[] Load()
        {
            try
            {
                var ta = Resources.Load<TextAsset>("Data/teams");
                if (ta != null)
                {
                    var f = JsonUtility.FromJson<TeamsFile>(ta.text);
                    if (IsValid(f)) return f.teams;
                    Debug.LogWarning("teams.json incomplete, using built-in fallback teams.");
                }
                else Debug.LogWarning("teams.json not found in Resources, using built-in fallback teams.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Team data load failed (" + e.Message + "), using built-in fallback teams.");
            }
            return Fallback();
        }
        // Phase 6: team select + custom XI need at least 6 squads of 15
        // (pick 11 from 15); anything less falls back to built-in teams.
        static bool IsValid(TeamsFile f)
        {
            if (f == null || f.teams == null || f.teams.Length < 6) return false;
            for (int i = 0; i < f.teams.Length; i++)
                if (f.teams[i] == null || f.teams[i].players == null
                    || f.teams[i].players.Length < 15) return false;
            return true;
        }
        static TeamData[] Fallback()
        {
            // Programmatic 6 teams x 15 so team select / custom XI still work
            // if teams.json is missing or incomplete. XI order matches the
            // JSON: openers, batters, all-rounder, keeper (index 5),
            // all-rounder, 4 bowlers, then reserve opener/keeper/
            // all-rounder/bowler.
            string[] names = { "Emerald XI", "Crimson XI", "Azure XI", "Golden XI", "Violet XI", "Slate XI", "Coral XI", "Indigo XI" };
            string[] shorts = { "EMR", "CRM", "AZR", "GLD", "VIO", "SLA", "COR", "IND" };
            string[] accents = { "#0E9F6E", "#C0392B", "#1D6FDC", "#D4A017", "#7D3C98", "#546E7A", "#FF6B4A", "#3F51B5" };
            string[] roles = { "Opener", "Opener", "Batter", "Batter", "All-rounder", "Wicketkeeper",
                "All-rounder", "Bowler", "Bowler", "Bowler", "Bowler",
                "Opener", "Wicketkeeper", "All-rounder", "Bowler" };
            string[] styles = { "Right-hand bat", "Left-hand bat", "Right-hand bat", "Right-hand bat",
                "Right-arm medium", "Keeper-batter", "Off-spin", "Right-arm fast", "Left-arm swing",
                "Leg-spin", "Right-arm fast", "Left-hand bat", "Keeper-batter",
                "Left-arm orthodox", "Right-arm medium" };
            string[] weak = { "short ball", "spin", "swing outside off", "yorker", "leg-side trap" };
            string[] first = { "Arham", "Dorian", "Kian", "Sahil", "Tomas", "Rafi", "Jonas", "Mateo",
                "Ellis", "Nico", "Owen", "Finn", "Milo", "Cassian", "Ruben" };
            string[] last = { "Vale", "Beck", "Mercer", "Rook", "Ivers", "Anwar", "Feld", "Cruz",
                "Ward", "Brandt", "Hartley", "Aldous", "Serran", "Holt", "Voss" };
            int[] batBase = { 84, 82, 87, 85, 77, 79, 71, 42, 37, 34, 28, 80, 74, 70, 32 };
            int[] bowlBase = { 22, 20, 30, 34, 73, 20, 78, 86, 84, 83, 88, 24, 20, 76, 84 };
            int[] fieldBase = { 78, 75, 81, 75, 83, 90, 79, 69, 67, 70, 64, 76, 87, 79, 66 };
            var teams = new TeamData[8];
            for (int t = 0; t < 8; t++)
            {
                var team = new TeamData { name = names[t], shortName = shorts[t],
                    accent = accents[t], players = new PlayerData[15] };
                int offset = (t % 3) - 1; // slight strength variation per team
                for (int i = 0; i < 15; i++)
                {
                    int seed = t * 15 + i;
                    team.players[i] = new PlayerData {
                        name = first[(i + t * 4) % 15] + " " + last[(i + t * 7) % 15],
                        role = roles[i], style = styles[i],
                        batting = Mathf.Clamp(batBase[i] + offset, 20, 95),
                        bowling = Mathf.Clamp(bowlBase[i] - offset, 20, 95),
                        fielding = Mathf.Clamp(fieldBase[i] + offset, 20, 95),
                        weakness = weak[seed % weak.Length],
                        stamina = 76 + (seed * 7) % 15, form = 58 + (seed * 11) % 30,
                        leftHand = styles[i].StartsWith("Left-hand") || styles[i].StartsWith("Left-arm orthodox"),
                        heightCm = 170 + (seed * 5) % 26, build = seed % 3, skin = seed % 10,
                        hairStyle = seed % 7, hairColour = (seed * 3) % 8,
                        beard = seed % 3 == 0,
                        shirtNumber = ((i * 7 + t * 3) % 99) + 1 };
                }
                teams[t] = team;
            }
            return teams;
        }
    }
}
