using UnityEngine;

namespace TestCricket.Data
{
    public enum BackdropKind { City, Sea, Mountains, Desert, HeritageTown, Tropical, Aurora }

    /// One selectable stadium: identity, architecture palette, lighting and
    /// pitch behaviour. Data only — StadiumBuilder/GameController consume it.
    /// All seven grounds are original/fictional.
    public class StadiumDef
    {
        public string Id, Name, Descriptor, PitchTrait;
        public BackdropKind Backdrop;
        public float BoundaryX = 68f, BoundaryZ = 76f;
        public string Capacity = "38,000";
        public Color SkyHorizon = new Color(0.82f,0.88f,0.94f);
        public float StraightBoundary => BoundaryZ - 10.06f; // from striker's stumps
        public float SquareBoundary => BoundaryX;            // leg/off boundary
        // Pitch behaviour multipliers (1 = neutral)
        public float BounceMul = 1f, SpinMul = 1f, SeamMul = 1f, SwingMul = 1f, OutfieldMul = 1f;
        // Architecture
        public int Tiers = 3; public float StandScale = 1f; public int RoofStyle = 0; // 0 canopy,1 sail,2 partial,3 pergola,4 heritage,5 terraced canopy,6 enclosed ring
        public int MowPattern = 0; // 0 checker,1 stripes,2 diagonal,3 patchy,4 concentric circles,5 diamond checker
        public Color GrassLight, GrassDark, SquareCol, PitchCol, PitchEdge, ApronCol;
        public Color Seat0, Seat1, Seat2, Fascia, FasciaAccent, RoofCol, WallCol;
        public Color PavilionWall, PavilionRoof, RopeA, RopeB, SightCol, TreeCol, GroundCol;
        public string PavilionSign = "PAVILION";
        // Lighting / atmosphere
        public Color Sky, Fog, SunCol, AmbientSky, AmbientEq, AmbientGround;
        public float SunIntensity = 2.9f, SunPitch = 46f, SunYaw = -38f, FogStart = 120f, FogEnd = 340f;
        public int CloudCount = 14; public Color CloudCol = Color.white;
    }

    public static class StadiumDatabase
    {
        static Color C(float r, float g, float b) { return new Color(r, g, b); }

        public static readonly StadiumDef[] All =
        {
            new StadiumDef {
                Id = "emerald", Name = "Emerald Oval",
                Descriptor = "Classic lush Test ground in the city",
                PitchTrait = "Balanced pitch — true bounce, fair for bat and ball",
                Backdrop = BackdropKind.City, BoundaryX = 68f, BoundaryZ = 76f, Capacity = "42,000", SkyHorizon = C(0.78f,0.86f,0.94f),
                BounceMul = 1.00f, SpinMul = 1.00f, SeamMul = 1.00f, SwingMul = 1.00f, OutfieldMul = 1.00f,
                Tiers = 3, StandScale = 1.00f, RoofStyle = 0, MowPattern = 0,
                GrassLight = C(0.20f,0.40f,0.18f), GrassDark = C(0.15f,0.33f,0.14f),
                SquareCol = C(0.40f,0.52f,0.24f), PitchCol = C(0.76f,0.65f,0.44f), PitchEdge = C(0.54f,0.54f,0.32f),
                ApronCol = C(0.34f,0.48f,0.22f),
                Seat0 = C(0.16f,0.30f,0.52f), Seat1 = C(0.10f,0.42f,0.40f), Seat2 = C(0.42f,0.18f,0.30f),
                Fascia = C(0.07f,0.18f,0.32f), FasciaAccent = C(0.85f,0.65f,0.20f),
                RoofCol = C(0.38f,0.52f,0.58f), WallCol = C(0.62f,0.64f,0.66f),
                PavilionWall = C(0.90f,0.85f,0.74f), PavilionRoof = C(0.16f,0.32f,0.26f),
                RopeA = C(0.78f,0.14f,0.14f), RopeB = C(0.93f,0.93f,0.90f), SightCol = C(0.93f,0.94f,0.91f),
                TreeCol = C(0.14f,0.36f,0.14f), GroundCol = C(0.18f,0.38f,0.15f),
                Sky = C(0.30f,0.58f,0.90f), Fog = C(0.66f,0.78f,0.90f), SunCol = C(1f,0.92f,0.78f),
                AmbientSky = C(0.55f,0.68f,0.85f), AmbientEq = C(0.45f,0.52f,0.42f), AmbientGround = C(0.25f,0.32f,0.20f),
                SunIntensity = 2.9f, SunPitch = 46f, SunYaw = -38f, CloudCount = 12, FogStart = 150f, FogEnd = 430f,
            },
            new StadiumDef {
                Id = "harbour", Name = "Harbour Arena",
                Descriptor = "Coastal bowl — sea, ships and lighthouse beyond the sightscreen",
                PitchTrait = "Sea breeze — extra swing through the air",
                Backdrop = BackdropKind.Sea, BoundaryX = 66f, BoundaryZ = 78f, Capacity = "35,000", SkyHorizon = C(0.86f,0.92f,0.95f),
                BounceMul = 1.02f, SpinMul = 0.90f, SeamMul = 1.05f, SwingMul = 1.45f, OutfieldMul = 1.05f,
                Tiers = 3, StandScale = 0.96f, RoofStyle = 1, MowPattern = 1,
                GrassLight = C(0.21f,0.42f,0.21f), GrassDark = C(0.16f,0.35f,0.17f),
                SquareCol = C(0.42f,0.53f,0.28f), PitchCol = C(0.78f,0.68f,0.47f), PitchEdge = C(0.56f,0.56f,0.35f),
                ApronCol = C(0.38f,0.52f,0.26f),
                Seat0 = C(0.08f,0.55f,0.60f), Seat1 = C(0.90f,0.92f,0.90f), Seat2 = C(0.10f,0.35f,0.62f),
                Fascia = C(0.05f,0.42f,0.48f), FasciaAccent = C(0.95f,0.80f,0.30f),
                RoofCol = C(0.70f,0.79f,0.84f), WallCol = C(0.88f,0.90f,0.90f),
                PavilionWall = C(0.94f,0.96f,0.95f), PavilionRoof = C(0.06f,0.48f,0.52f),
                RopeA = C(0.05f,0.55f,0.60f), RopeB = C(0.95f,0.95f,0.93f), SightCol = C(0.94f,0.95f,0.93f),
                TreeCol = C(0.16f,0.46f,0.24f), GroundCol = C(0.76f,0.70f,0.52f),
                Sky = C(0.32f,0.66f,0.94f), Fog = C(0.70f,0.84f,0.93f), SunCol = C(1f,0.95f,0.84f),
                AmbientSky = C(0.60f,0.74f,0.88f), AmbientEq = C(0.50f,0.58f,0.50f), AmbientGround = C(0.32f,0.38f,0.28f),
                SunIntensity = 2.7f, SunPitch = 34f, SunYaw = 55f, CloudCount = 10, FogStart = 160f, FogEnd = 440f,
            },
            new StadiumDef {
                Id = "highland", Name = "Highland Bowl",
                Descriptor = "Intimate ground under pine slopes and snow peaks",
                PitchTrait = "Green seamer — extra seam movement and carry",
                Backdrop = BackdropKind.Mountains, BoundaryX = 64f, BoundaryZ = 70f, Capacity = "18,500", SkyHorizon = C(0.85f,0.90f,0.94f),
                BounceMul = 1.10f, SpinMul = 0.75f, SeamMul = 1.55f, SwingMul = 1.20f, OutfieldMul = 0.95f,
                Tiers = 2, StandScale = 0.82f, RoofStyle = 2, MowPattern = 2,
                GrassLight = C(0.17f,0.38f,0.19f), GrassDark = C(0.13f,0.31f,0.15f),
                SquareCol = C(0.34f,0.50f,0.24f), PitchCol = C(0.62f,0.60f,0.40f), PitchEdge = C(0.42f,0.52f,0.28f),
                ApronCol = C(0.28f,0.44f,0.22f),
                Seat0 = C(0.14f,0.34f,0.24f), Seat1 = C(0.55f,0.42f,0.26f), Seat2 = C(0.20f,0.28f,0.42f),
                Fascia = C(0.16f,0.26f,0.20f), FasciaAccent = C(0.80f,0.68f,0.40f),
                RoofCol = C(0.36f,0.30f,0.24f), WallCol = C(0.58f,0.56f,0.52f),
                PavilionWall = C(0.72f,0.62f,0.48f), PavilionRoof = C(0.30f,0.22f,0.16f),
                RopeA = C(0.16f,0.42f,0.26f), RopeB = C(0.92f,0.92f,0.88f), SightCol = C(0.92f,0.93f,0.90f),
                TreeCol = C(0.08f,0.30f,0.16f), GroundCol = C(0.16f,0.36f,0.17f),
                Sky = C(0.36f,0.62f,0.90f), Fog = C(0.68f,0.79f,0.89f), SunCol = C(0.96f,0.96f,0.92f),
                AmbientSky = C(0.58f,0.70f,0.86f), AmbientEq = C(0.42f,0.52f,0.44f), AmbientGround = C(0.22f,0.30f,0.20f),
                SunIntensity = 2.55f, SunPitch = 40f, SunYaw = -70f, CloudCount = 16, FogStart = 170f, FogEnd = 460f,
            },
            new StadiumDef {
                Id = "desert", Name = "Desert Rose Stadium",
                Descriptor = "Sandstone arena among dunes, golden-hour light",
                PitchTrait = "Dry turner — big spin, lower bounce",
                Backdrop = BackdropKind.Desert, BoundaryX = 72f, BoundaryZ = 74f, Capacity = "28,000", SkyHorizon = C(0.97f,0.82f,0.62f),
                BounceMul = 0.82f, SpinMul = 1.60f, SeamMul = 0.70f, SwingMul = 0.75f, OutfieldMul = 1.12f,
                Tiers = 2, StandScale = 0.94f, RoofStyle = 3, MowPattern = 3,
                GrassLight = C(0.32f,0.46f,0.22f), GrassDark = C(0.26f,0.40f,0.18f),
                SquareCol = C(0.52f,0.54f,0.30f), PitchCol = C(0.84f,0.70f,0.48f), PitchEdge = C(0.70f,0.58f,0.38f),
                ApronCol = C(0.72f,0.60f,0.38f),
                Seat0 = C(0.78f,0.42f,0.24f), Seat1 = C(0.88f,0.68f,0.38f), Seat2 = C(0.62f,0.30f,0.22f),
                Fascia = C(0.66f,0.40f,0.22f), FasciaAccent = C(0.96f,0.78f,0.36f),
                RoofCol = C(0.82f,0.64f,0.42f), WallCol = C(0.80f,0.66f,0.48f),
                PavilionWall = C(0.86f,0.72f,0.52f), PavilionRoof = C(0.58f,0.36f,0.20f),
                RopeA = C(0.80f,0.34f,0.16f), RopeB = C(0.95f,0.88f,0.72f), SightCol = C(0.94f,0.90f,0.80f),
                TreeCol = C(0.22f,0.46f,0.20f), GroundCol = C(0.84f,0.70f,0.46f),
                Sky = C(0.45f,0.62f,0.88f), Fog = C(0.90f,0.78f,0.60f), SunCol = C(1f,0.76f,0.50f),
                AmbientSky = C(0.70f,0.72f,0.82f), AmbientEq = C(0.66f,0.58f,0.44f), AmbientGround = C(0.50f,0.40f,0.26f),
                SunIntensity = 2.8f, SunPitch = 24f, SunYaw = -115f, CloudCount = 5,
                CloudCol = C(1f,0.92f,0.85f), FogStart = 160f, FogEnd = 440f,
            },
            new StadiumDef {
                Id = "heritage", Name = "Heritage Pavilion Ground",
                Descriptor = "Historic brick pavilion, clock tower and old trees",
                PitchTrait = "Overcast swing — ball hoops, gentle pace",
                Backdrop = BackdropKind.HeritageTown, BoundaryX = 65f, BoundaryZ = 75f, Capacity = "24,000", SkyHorizon = C(0.80f,0.84f,0.88f),
                BounceMul = 0.94f, SpinMul = 0.95f, SeamMul = 1.25f, SwingMul = 1.55f, OutfieldMul = 0.90f,
                Tiers = 2, StandScale = 0.88f, RoofStyle = 4, MowPattern = 1,
                GrassLight = C(0.19f,0.38f,0.18f), GrassDark = C(0.15f,0.32f,0.15f),
                SquareCol = C(0.38f,0.50f,0.24f), PitchCol = C(0.70f,0.62f,0.44f), PitchEdge = C(0.48f,0.52f,0.32f),
                ApronCol = C(0.32f,0.46f,0.22f),
                Seat0 = C(0.20f,0.38f,0.26f), Seat1 = C(0.48f,0.22f,0.20f), Seat2 = C(0.24f,0.30f,0.46f),
                Fascia = C(0.42f,0.20f,0.16f), FasciaAccent = C(0.92f,0.88f,0.78f),
                RoofCol = C(0.30f,0.38f,0.46f), WallCol = C(0.56f,0.34f,0.28f),
                PavilionWall = C(0.62f,0.36f,0.28f), PavilionRoof = C(0.24f,0.28f,0.32f),
                RopeA = C(0.20f,0.38f,0.26f), RopeB = C(0.93f,0.92f,0.88f), SightCol = C(0.92f,0.93f,0.90f),
                TreeCol = C(0.12f,0.34f,0.14f), GroundCol = C(0.18f,0.38f,0.16f),
                Sky = C(0.42f,0.58f,0.78f), Fog = C(0.72f,0.79f,0.86f), SunCol = C(0.94f,0.94f,0.90f),
                AmbientSky = C(0.62f,0.70f,0.80f), AmbientEq = C(0.50f,0.56f,0.48f), AmbientGround = C(0.28f,0.34f,0.24f),
                SunIntensity = 2.35f, SunPitch = 52f, SunYaw = -25f, CloudCount = 20,
                CloudCol = C(0.88f,0.90f,0.94f), FogStart = 145f, FogEnd = 400f,
            },
            new StadiumDef {
                Id = "monsoon", Name = "Monsoon Gardens",
                Descriptor = "Lush tropical gardens — palm avenues, terraced stands, misty hills",
                PitchTrait = "Humid turner — grip and swing, low bounce",
                Backdrop = BackdropKind.Tropical, BoundaryX = 67f, BoundaryZ = 74f, Capacity = "30,000", SkyHorizon = C(0.78f,0.88f,0.84f),
                BounceMul = 0.88f, SpinMul = 1.35f, SeamMul = 0.85f, SwingMul = 1.25f, OutfieldMul = 0.92f,
                Tiers = 3, StandScale = 0.94f, RoofStyle = 5, MowPattern = 4,
                GrassLight = C(0.16f,0.44f,0.20f), GrassDark = C(0.10f,0.34f,0.16f),
                SquareCol = C(0.30f,0.52f,0.24f), PitchCol = C(0.68f,0.58f,0.40f), PitchEdge = C(0.38f,0.52f,0.26f),
                ApronCol = C(0.24f,0.46f,0.22f),
                Seat0 = C(0.08f,0.42f,0.34f), Seat1 = C(0.92f,0.62f,0.16f), Seat2 = C(0.62f,0.18f,0.38f),
                Fascia = C(0.06f,0.30f,0.24f), FasciaAccent = C(0.98f,0.72f,0.22f),
                RoofCol = C(0.18f,0.46f,0.34f), WallCol = C(0.58f,0.62f,0.52f),
                PavilionWall = C(0.92f,0.86f,0.70f), PavilionRoof = C(0.10f,0.40f,0.30f),
                RopeA = C(0.90f,0.55f,0.10f), RopeB = C(0.95f,0.93f,0.86f), SightCol = C(0.92f,0.94f,0.88f),
                TreeCol = C(0.08f,0.42f,0.18f), GroundCol = C(0.14f,0.42f,0.18f),
                PavilionSign = "MONSOON GARDENS",
                Sky = C(0.38f,0.62f,0.72f), Fog = C(0.60f,0.80f,0.72f), SunCol = C(1f,0.94f,0.80f),
                AmbientSky = C(0.55f,0.72f,0.72f), AmbientEq = C(0.42f,0.58f,0.44f), AmbientGround = C(0.20f,0.36f,0.22f),
                SunIntensity = 2.35f, SunPitch = 58f, SunYaw = -55f, CloudCount = 22,
                CloudCol = C(0.90f,0.94f,0.94f), FogStart = 155f, FogEnd = 440f,
            },
            new StadiumDef {
                Id = "aurora", Name = "Northern Lights Arena",
                Descriptor = "Enclosed ring roof under teal aurora skies and snow pines",
                PitchTrait = "Cold seamer — sharp seam and carry under lights",
                Backdrop = BackdropKind.Aurora, BoundaryX = 65f, BoundaryZ = 72f, Capacity = "26,000", SkyHorizon = C(0.42f,0.72f,0.74f),
                BounceMul = 1.12f, SpinMul = 0.80f, SeamMul = 1.45f, SwingMul = 1.10f, OutfieldMul = 1.02f,
                Tiers = 3, StandScale = 0.90f, RoofStyle = 6, MowPattern = 5,
                GrassLight = C(0.18f,0.40f,0.24f), GrassDark = C(0.12f,0.32f,0.20f),
                SquareCol = C(0.34f,0.50f,0.28f), PitchCol = C(0.66f,0.62f,0.44f), PitchEdge = C(0.36f,0.50f,0.30f),
                ApronCol = C(0.28f,0.44f,0.28f),
                Seat0 = C(0.08f,0.28f,0.42f), Seat1 = C(0.72f,0.86f,0.90f), Seat2 = C(0.34f,0.26f,0.56f),
                Fascia = C(0.06f,0.20f,0.32f), FasciaAccent = C(0.20f,0.95f,0.78f),
                RoofCol = C(0.22f,0.34f,0.44f), WallCol = C(0.62f,0.70f,0.76f),
                PavilionWall = C(0.84f,0.88f,0.90f), PavilionRoof = C(0.12f,0.30f,0.42f),
                RopeA = C(0.10f,0.70f,0.66f), RopeB = C(0.94f,0.96f,0.95f), SightCol = C(0.94f,0.96f,0.96f),
                TreeCol = C(0.08f,0.32f,0.26f), GroundCol = C(0.72f,0.80f,0.80f),
                PavilionSign = "AURORA DOME",
                Sky = C(0.10f,0.30f,0.48f), Fog = C(0.46f,0.66f,0.72f), SunCol = C(0.92f,0.96f,1f),
                AmbientSky = C(0.38f,0.58f,0.72f), AmbientEq = C(0.36f,0.52f,0.52f), AmbientGround = C(0.30f,0.40f,0.38f),
                SunIntensity = 2.15f, SunPitch = 28f, SunYaw = 125f, CloudCount = 6,
                CloudCol = C(0.82f,0.90f,0.94f), FogStart = 150f, FogEnd = 430f,
            },
        };
    }
}
