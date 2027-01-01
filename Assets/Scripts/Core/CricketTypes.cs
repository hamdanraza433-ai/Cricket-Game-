using System;

namespace FreshCricket.Core
{
    /// <summary>Exact real-world scale: 1 Unity unit = 1 metre. Stage 1 implemented.</summary>
    public static class CricketScale
    {
        public const float PitchLength = 20.12f;        // stump to stump
        public const float StumpHeight = 0.71f;
        public const float StumpWidth = 0.23f;          // overall width of the three stumps
        public const float CreaseFromStumps = 1.22f;    // popping crease in front of stumps
        public const float BallRadius = 0.036f;
        public const float BoundaryRadius = 68f;        // chosen inside the 65-75 m spec band
        public const float PitchWidth = 3.05f;          // Laws: 10 ft
        public const float Gravity = 9.81f;
        // Ideal bat-ball contact point, measured from the batter's stumps (z=0).
        public const float ContactZ = 1.05f;
        // Bowler release point z (just in front of the bowler's popping crease).
        public const float ReleaseZ = PitchLength - CreaseFromStumps - 0.35f;
    }

    public enum DeliveryType { Outswing, Inswing, Bouncer, Yorker, Slower, OffBreak, LegBreak, Googly }
    public enum LengthBand { Yorker, Full, Good, Short }
    public enum ShotType { Defend, Normal, Loft }
    public enum Footwork { FrontFoot, BackFoot }
    public enum TimingGrade { Perfect, Good, Early, Late, Mistimed, Miss }
    /// <summary>Eight swipe directions, clockwise from straight (towards the bowler) for a right-hander.</summary>
    public enum ShotDirection { Straight, Cover, Point, ThirdMan, FineLeg, SquareLeg, Midwicket, LongOn }
    public enum BallOutcome { None, Played, Edged, Bowled, Beaten, BoundaryFour, BoundarySix, Defensive }

    // ---- Later-stage data models / interfaces (designed now, implemented in their stage) ----

    public enum FieldPreset { Attacking, Balanced, Defensive }              // Stage 2
    public enum Difficulty { Easy, Medium, Hard }                            // Stage 3
    public enum Dismissal { None, Bowled, Caught, Lbw, RunOut, Stumped, HitWicket } // Stage 4
    public enum MatchMode { Nets, Quick10, Quick20, FullTest }               // Stage 4 (Nets = Stage 1)

    /// <summary>Stage 4 laws engine contract. NOT implemented in Stage 1.</summary>
    public interface ILawsEngine
    {
        bool IsLbw(bool noBall, bool pitchedOutsideLeg, bool batFirst, bool impactInLine,
                   bool shotOffered, bool wouldHitStumps);
        int BallsPerOver { get; } // 6
    }

    /// <summary>Stage 2 automatic fielding contract. NOT implemented in Stage 1.</summary>
    public interface IFieldingSystem
    {
        void SetPreset(FieldPreset preset);
        void OnBallHit(float ballX, float ballZ, bool airborne);
    }

    /// <summary>Stage 3 AI contract. NOT implemented in Stage 1 (net bowler is a seeded generator).</summary>
    public interface IAiController
    {
        void SetDifficulty(Difficulty difficulty);
    }

    /// <summary>Stage 4 save/resume contract. NOT implemented in Stage 1.</summary>
    public interface ISaveService
    {
        bool HasSave { get; }
        void Save(string json);
        string Load();
    }

    /// <summary>Fictional player identity. No real names anywhere in this project.</summary>
    [Serializable]
    public class PlayerProfile
    {
        public string Name;
        public string Role; // Batter / Bowler / Keeper / All-rounder
        public int Batting; // 0-100
        public int Bowling;
        public int Fielding;
    }

    [Serializable]
    public class TeamProfile
    {
        public string Name;
        public string ShortCode;
        public PlayerProfile[] Squad;
    }

    public static class FictionalTeams
    {
        public static TeamProfile[] All()
        {
            return new[]
            {
                MakeTeam("Emerald Vale", "EVL", 0),
                MakeTeam("Crimson Coast", "CRC", 1),
                MakeTeam("Northern Pines", "NPN", 2),
                MakeTeam("Golden Dunes", "GDN", 3),
            };
        }

        private static TeamProfile MakeTeam(string name, string code, int seed)
        {
            string[] first = { "Arman", "Bilal", "Cyrus", "Danish", "Emil", "Farhan", "Goran", "Hamid",
                               "Ilya", "Javed", "Kian", "Luka", "Mateo", "Nadir", "Oskar", "Ravi" };
            string[] last = { "Vale", "Ridge", "Stone", "Field", "Brook", "Marsh", "Cliff", "Shore",
                              "Peak", "Glen", "Ford", "Holt", "Reed", "Wynn", "Ash", "Birch" };
            var rng = new Random(1000 + seed * 77);
            var squad = new PlayerProfile[15];
            for (int i = 0; i < squad.Length; i++)
            {
                squad[i] = new PlayerProfile
                {
                    Name = first[(i * 3 + seed) % first.Length] + " " + last[(i * 5 + seed * 2) % last.Length],
                    Role = i < 6 ? "Batter" : (i == 6 ? "Keeper" : (i < 10 ? "All-rounder" : "Bowler")),
                    Batting = 45 + rng.Next(50),
                    Bowling = 35 + rng.Next(60),
                    Fielding = 50 + rng.Next(45),
                };
            }
            return new TeamProfile { Name = name, ShortCode = code, Squad = squad };
        }
    }
}
