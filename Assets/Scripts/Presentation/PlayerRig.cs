using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    public enum PlayerKitRole { Batter, Keeper, Fielder, Umpire }

    /// Phase 5 procedural player: articulated, identity-driven humanoid with
    /// detailed Test kit/equipment and blended full-body procedural animation.
    /// Honest scope: stylised-realistic proportions and motion, not mocap or
    /// photoreal character models. All players are fictional.
    public class PlayerRig : MonoBehaviour
    {
        struct PoseDef
        {
            public Vector3 BodyPos, BodyEuler, HipsPos;
            public float TorsoX, TorsoY, TorsoZ, HeadX, HeadY;
            public float ArmLX, ArmLZ, ArmRX, ArmRZ, ForeLX, ForeRX;
            public float WristLX, WristLZ, WristRX, WristRZ;
            public float LegLX, LegLZ, LegRX, LegRZ, KneeL, KneeR, AnkleL, AnkleR;
            public Vector3 BatEuler;
            public static PoseDef Base()
            {
                return new PoseDef
                {
                    BodyPos = Vector3.zero, BodyEuler = Vector3.zero,
                    HipsPos = new Vector3(0, 0.96f, 0),
                    TorsoX = 4, HeadX = -2,
                    ArmLX = -7, ArmLZ = 9, ArmRX = -7, ArmRZ = -9,
                    ForeLX = -16, ForeRX = -16,
                    LegLX = -3, LegLZ = 3, LegRX = 3, LegRZ = -3,
                    KneeL = 7, KneeR = 7, AnkleL = -4, AnkleR = -4,
                    BatEuler = new Vector3(-8, 0, 4)
                };
            }
            public static PoseDef Lerp(PoseDef a, PoseDef b, float t)
            {
                t = Mathf.Clamp01(t);
                PoseDef p;
                p.BodyPos = Vector3.Lerp(a.BodyPos, b.BodyPos, t);
                p.BodyEuler = Vector3.Lerp(a.BodyEuler, b.BodyEuler, t);
                p.HipsPos = Vector3.Lerp(a.HipsPos, b.HipsPos, t);
                p.TorsoX = Mathf.Lerp(a.TorsoX, b.TorsoX, t); p.TorsoY = Mathf.Lerp(a.TorsoY, b.TorsoY, t); p.TorsoZ = Mathf.Lerp(a.TorsoZ, b.TorsoZ, t);
                p.HeadX = Mathf.Lerp(a.HeadX, b.HeadX, t); p.HeadY = Mathf.Lerp(a.HeadY, b.HeadY, t);
                p.ArmLX = Mathf.Lerp(a.ArmLX, b.ArmLX, t); p.ArmLZ = Mathf.Lerp(a.ArmLZ, b.ArmLZ, t);
                p.ArmRX = Mathf.Lerp(a.ArmRX, b.ArmRX, t); p.ArmRZ = Mathf.Lerp(a.ArmRZ, b.ArmRZ, t);
                p.ForeLX = Mathf.Lerp(a.ForeLX, b.ForeLX, t); p.ForeRX = Mathf.Lerp(a.ForeRX, b.ForeRX, t);
                p.WristLX = Mathf.Lerp(a.WristLX, b.WristLX, t); p.WristLZ = Mathf.Lerp(a.WristLZ, b.WristLZ, t);
                p.WristRX = Mathf.Lerp(a.WristRX, b.WristRX, t); p.WristRZ = Mathf.Lerp(a.WristRZ, b.WristRZ, t);
                p.LegLX = Mathf.Lerp(a.LegLX, b.LegLX, t); p.LegLZ = Mathf.Lerp(a.LegLZ, b.LegLZ, t);
                p.LegRX = Mathf.Lerp(a.LegRX, b.LegRX, t); p.LegRZ = Mathf.Lerp(a.LegRZ, b.LegRZ, t);
                p.KneeL = Mathf.Lerp(a.KneeL, b.KneeL, t); p.KneeR = Mathf.Lerp(a.KneeR, b.KneeR, t);
                p.AnkleL = Mathf.Lerp(a.AnkleL, b.AnkleL, t); p.AnkleR = Mathf.Lerp(a.AnkleR, b.AnkleR, t);
                p.BatEuler = Vector3.Lerp(a.BatEuler, b.BatEuler, t);
                return p;
            }
            public PoseDef Mirrored()
            {
                var p = this;
                p.BodyEuler = new Vector3(BodyEuler.x, -BodyEuler.y, -BodyEuler.z);
                p.HipsPos = new Vector3(-HipsPos.x, HipsPos.y, HipsPos.z);
                p.TorsoY = -TorsoY; p.TorsoZ = -TorsoZ; p.HeadY = -HeadY;
                p.ArmLX = ArmRX; p.ArmLZ = -ArmRZ; p.ArmRX = ArmLX; p.ArmRZ = -ArmLZ;
                p.ForeLX = ForeRX; p.ForeRX = ForeLX;
                p.WristLX = WristRX; p.WristLZ = -WristRZ; p.WristRX = WristLX; p.WristRZ = -WristLZ;
                p.LegLX = LegRX; p.LegLZ = -LegRZ; p.LegRX = LegLX; p.LegRZ = -LegLZ;
                p.KneeL = KneeR; p.KneeR = KneeL; p.AnkleL = AnkleR; p.AnkleR = AnkleL;
                p.BatEuler = new Vector3(BatEuler.x, -BatEuler.y, -BatEuler.z);
                return p;
            }
        }

        /// v2.1.0 continuous athletic proportions: build class gives the
        /// base, identity hash adds small per-player variation so two
        /// "athletic" players are not clones. All factors stay near 1 so
        /// joint positions / IK / gameplay reach are unchanged.
        public struct Proportions
        {
            public float Shoulder, Chest, Hip, Limb, Neck;
        }
        public static Proportions ProportionsFor(int build, int hash)
        {
            float b = build <= 0 ? -1f : build >= 2 ? 1f : 0f;
            float v1 = ((hash % 7) - 3) / 3f;          // -1..1
            float v2 = (((hash / 7) % 7) - 3) / 3f;
            float v3 = (((hash / 49) % 7) - 3) / 3f;
            return new Proportions
            {
                Shoulder = 1f + b * 0.075f + v1 * 0.028f,
                Chest = 1f + b * 0.060f + v2 * 0.022f,
                Hip = 1f + b * 0.035f - v1 * 0.014f,
                Limb = 1f + b * 0.085f + v3 * 0.030f,
                Neck = 1f + b * 0.070f + v2 * 0.025f,
            };
        }
        Proportions prop = new Proportions { Shoulder = 1, Chest = 1, Hip = 1, Limb = 1, Neck = 1 };
        Vector3 chestBaseScale = new Vector3(0.345f, 0.34f, 0.23f);
        Transform body, hips, torso, neck, head, chest;
        Transform shoulderL, shoulderR, elbowL, elbowR, wristL, wristR;
        Transform hipL, hipR, kneeL, kneeR, ankleL, ankleR;
        public Transform Bat;
        readonly List<GameObject> detailParts = new List<GameObject>();

        /// v3.0.0: world-space joint snapshot retargeted onto the real
        /// skinned skeleton (SkinnedPlayer) every LateUpdate.
        public struct JointSnapshot
        {
            public Quaternion RootRot, BodyRot, HeadRot;
            public float TorsoYaw;
            public Quaternion AnkleRotL, AnkleRotR, WristRotL, WristRotR;
            public Vector3 Hips, Neck, ElbowL, ElbowR, WristL, WristR;
            public Vector3 KneeL, KneeR, AnkleL, AnkleR;
            public bool HasBat; public Vector3 BatGrip; public Quaternion BatRot;
        }
        SkinnedPlayer skinned;
        string skinnedKey = "";
        public bool SkinnedActive => skinned != null && skinned.Ready && skinned.IsVisible;
        public int SkinnedTris => skinned != null ? skinned.TriCount : 0;
        bool IsKeyRole => name == "Striker" || name == "NonStriker" ||
                          name == "Bowler" || name == "Keeper";
        /// Key roles always skinned; fielders/umpires skinned except on
        /// Low tier (perf), where the procedural rig shows instead.
        public bool WantSkinned => IsKeyRole || GraphicsConfig.Tier >= 1;
        PoseDef target = PoseDef.Base();
        float runPhase, walkPhase, detailTimer, lookYaw, lookPitch, lookYawTarget, lookPitchTarget;
        static Camera cachedMainCam; // v3.2.0: Camera.main is a tag search; resolve once
        bool detailVisible = true;
        static readonly System.Collections.Generic.Dictionary<Color, Material> kitTextMats =
            new System.Collections.Generic.Dictionary<Color, Material>();
        public Vector3 HomePos;
        // v2.0.0 IK: optional world-space reach target (keeper/fielder
        // gloves to ball), root-velocity tracking for foot grounding.
        Vector3 reachTarget; float reachWeight; bool reachLeft;
        Vector3 lastRootPos; float rootSpeed;
        public void SetReachTarget(Vector3 world, float weight, bool leftHand)
        { reachTarget = world; reachWeight = Mathf.Clamp01(weight); reachLeft = leftHand; }
        public void ClearReachTarget() { reachWeight = 0f; }
        public float Speed = 6.5f;
        public string IdentityName { get; private set; }
        public int RendererCount { get; private set; }

        PlayerData identity;
        Color accent = Color.green;
        PlayerKitRole kitRole = PlayerKitRole.Fielder;
        bool sweater;
        string teamMark = "TC";
        string identityKey = "";

        // v1.4.0 skins: 10-tone palette, warm undertones, none flat-plastic
        // (shared pore/mottle detail map multiplies over the tint).
        static readonly Color[] SkinTones =
        {
            new Color(0.99f, 0.83f, 0.69f), new Color(0.96f, 0.75f, 0.58f),
            new Color(0.92f, 0.68f, 0.50f), new Color(0.85f, 0.60f, 0.42f),
            new Color(0.76f, 0.51f, 0.35f), new Color(0.66f, 0.43f, 0.29f),
            new Color(0.55f, 0.35f, 0.23f), new Color(0.45f, 0.28f, 0.18f),
            new Color(0.35f, 0.21f, 0.14f), new Color(0.26f, 0.16f, 0.11f)
        };
        static readonly Color[] HairTones =
        {
            new Color(0.07f, 0.05f, 0.04f), new Color(0.16f, 0.09f, 0.05f),
            new Color(0.30f, 0.17f, 0.09f), new Color(0.50f, 0.32f, 0.16f),
            new Color(0.72f, 0.55f, 0.30f), new Color(0.82f, 0.68f, 0.42f),
            new Color(0.58f, 0.58f, 0.60f), new Color(0.42f, 0.16f, 0.08f)
        };
        static readonly Color[] IrisTones =
        {
            new Color(0.16f, 0.09f, 0.05f), new Color(0.28f, 0.16f, 0.08f),
            new Color(0.20f, 0.30f, 0.16f), new Color(0.16f, 0.28f, 0.42f),
            new Color(0.35f, 0.35f, 0.38f)
        };
        static Texture2D fabricTex, skinTex, hairTex, knitTex;
        // Deterministic per-player variation (face shape, beard style...).
        int IdHash
        {
            get
            {
                string n = identity != null ? identity.name ?? "player" : name;
                int h = 17;
                foreach (char c in n) h = h * 31 + c;
                return Mathf.Abs(h);
            }
        }
        static Texture2D SkinTexture()
        {
            if (skinTex != null) return skinTex;
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, true);
            var rng = new System.Random(140);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float mottle = Mathf.Sin(x * 0.055f + Mathf.Sin(y * 0.04f) * 2.2f) * 0.020f
                        + Mathf.Sin(y * 0.09f + x * 0.013f) * 0.014f;
                    float pore = (x % 5 == 0 && y % 5 == 0) ? -0.045f : 0f;
                    float v = 0.965f + mottle + pore + (float)rng.NextDouble() * 0.028f;
                    tex.SetPixel(x, y, new Color(v, v * 0.975f, v * 0.945f));
                }
            tex.Apply(true); tex.wrapMode = TextureWrapMode.Repeat;
            return skinTex = tex;
        }
        static Texture2D HairTexture()
        {
            if (hairTex != null) return hairTex;
            var tex = new Texture2D(128, 128, TextureFormat.RGB24, true);
            var rng = new System.Random(141);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float strand = Mathf.Sin((x + Mathf.Sin(y * 0.15f) * 3f) * 1.15f) * 0.11f;
                    float v = 0.88f + strand + (float)rng.NextDouble() * 0.07f;
                    tex.SetPixel(x, y, new Color(v, v * 0.97f, v * 0.94f));
                }
            tex.Apply(true); tex.wrapMode = TextureWrapMode.Repeat;
            return hairTex = tex;
        }
        static Texture2D KnitTexture()
        {
            if (knitTex != null) return knitTex;
            var tex = new Texture2D(128, 128, TextureFormat.RGB24, true);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float cable = Mathf.Sin(x * 0.55f + Mathf.Sin(y * 0.22f) * 1.6f) * 0.045f;
                    float rib = (x % 8 < 4 ? 0.025f : -0.025f);
                    float v = 0.93f + cable + rib;
                    tex.SetPixel(x, y, new Color(v, v * 0.98f, v * 0.93f));
                }
            tex.Apply(true); tex.wrapMode = TextureWrapMode.Repeat;
            return knitTex = tex;
        }
        static readonly Dictionary<string, Texture2D> batTextures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> ballTextures = new Dictionary<string, Texture2D>();

        public static PlayerRig Create(string name, Color accent, int variant, bool batterKit, bool keeperKit = false)
        {
            var data = new PlayerData
            {
                name = name, role = keeperKit ? "Wicketkeeper" : batterKit ? "Batter" : "Fielder",
                style = "Right-hand bat", heightCm = 170 + (Mathf.Abs(variant) * 5) % 26,
                build = Mathf.Abs(variant) % 3, skin = Mathf.Abs(variant) % 10,
                hairStyle = Mathf.Abs(variant) % 7, hairColour = Mathf.Abs(variant) % 8,
                beard = variant % 3 == 0, shirtNumber = Mathf.Abs(variant) + 1
            };
            return Create(name, data, accent,
                keeperKit ? PlayerKitRole.Keeper : batterKit ? PlayerKitRole.Batter : PlayerKitRole.Fielder,
                false, "TC");
        }

        public static PlayerRig Create(string name, PlayerData data, Color accent,
            PlayerKitRole role, bool sweater, string teamMark)
        {
            var root = new GameObject(name);
            var rig = root.AddComponent<PlayerRig>();
            rig.ConfigureIdentity(data, accent, role, sweater, teamMark, force: true);
            return rig;
        }

        public void ConfigureIdentity(PlayerData data, Color accentColor, PlayerKitRole role,
            bool useSweater, string mark, bool force = false)
        {
            string key = (data != null ? data.name : "player") + "|" + role + "|" + useSweater
                + "|" + accentColor + "|" + mark;
            if (!force && key == identityKey && body != null) return;
            identity = data;
            accent = accentColor;
            kitRole = role;
            sweater = useSweater && role != PlayerKitRole.Umpire;
            teamMark = string.IsNullOrEmpty(mark) ? "TC" : mark;
            identityKey = key;
            IdentityName = data != null ? data.name : name;
            BuildBody();
        }

        float HeightScale => identity != null && identity.heightCm > 120
            ? Mathf.Clamp(identity.heightCm, 168, 195) / 182f : 0.99f;
        float Width => identity == null ? 1f : identity.build <= 0 ? 0.88f : identity.build >= 2 ? 1.14f : 1f;
        bool LeftHandBat => identity != null && identity.leftHand;
        bool LeftArmBowl => identity != null && (identity.style ?? "").ToLowerInvariant().Contains("left-arm");

        Material ShirtMat()
        {
            if (fabricTex == null) fabricTex = FabricTexture();
            return sweater ? MatLib.GetTextured("SweaterKnitFabric", KnitTexture(), new Vector2(3, 3), 0.12f)
                : MatLib.GetTextured("KitFabricWhites", fabricTex, new Vector2(2, 2), 0.18f);
        }
        static Texture2D FabricTexture()
        {
            // Fine woven whites: cross-weave, faint pinstripe, soft shading noise.
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, true);
            var rng = new System.Random(71);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float weave = ((x + y) % 2 == 0 ? 0.016f : -0.011f)
                        + (x % 4 == 0 ? -0.014f : 0f) + (y % 4 == 0 ? -0.010f : 0f)
                        + (x % 64 < 3 ? -0.035f : 0f) // pinstripe
                        + (y % 85 < 2 ? -0.028f : 0f) // panel seam row
                        + (x % 6 == 0 && y % 6 == 0 ? -0.018f : 0f) // mesh dots
                        + Mathf.Sin(y * 0.11f) * 0.008f
                        + (float)rng.NextDouble() * 0.016f;
                    float v = 0.945f + weave;
                    tex.SetPixel(x, y, new Color(v, v * 0.985f, v * 0.94f));
                }
            tex.Apply(true); tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }
        Material BatMat()
        {
            string key = accent.ToString();
            Texture2D tex;
            if (!batTextures.TryGetValue(key, out tex))
            {
                // Willow face: vertical grain lines, heartwood edges, knots,
                // edge tape, toe scuffs and an original "TC" maker sticker in
                // the team accent (fictional branding only).
                const int W = 256, H = 512;
                tex = new Texture2D(W, H, TextureFormat.RGB24, true);
                var rng = new System.Random(97);
                var colTone = new float[W];
                for (int x = 0; x < W; x++) colTone[x] = (float)rng.NextDouble() * 0.05f - 0.025f;
                var dark = accent * 0.55f;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, v = y / (float)H;
                        float wobble = Mathf.Sin(y * 0.018f + x * 0.02f) * 3f;
                        float grainLine = Mathf.Abs(((x + wobble) % 17f) - 8.5f) < 1.1f ? -0.10f : 0f;
                        float edgeWear = (x < 20 || x > W - 21) && y < 300 ? -0.045f : 0f;
                        float grain = Mathf.Sin((x + Mathf.Sin(y * 0.03f) * 5f) * 0.32f) * 0.035f
                            + colTone[x] + grainLine + (float)rng.NextDouble() * 0.018f;
                        float heart = Mathf.SmoothStep(0.30f, 0.02f, Mathf.Min(u, 1f - u)) * 0.10f;
                        var c = new Color(0.88f + grain - heart + edgeWear, 0.735f + grain - heart * 0.8f + edgeWear,
                            0.52f + grain * 0.7f - heart * 0.5f + edgeWear * 0.7f);
                        // A couple of subtle knots low on the blade.
                        float knot = Mathf.Pow((x - 70) / 13f, 2f) + Mathf.Pow((y - 120) / 26f, 2f);
                        if (knot < 1f) c *= 0.88f + knot * 0.12f;
                        // Edge tape strips.
                        if (x < 11 || x > W - 12) c = new Color(0.93f, 0.91f, 0.85f);
                        // Main sticker panel (upper blade): accent gradient,
                        // white pinstripe border, diagonal slash, chevrons.
                        if (y > 348 && y < 472 && x > 14 && x < W - 15)
                        {
                            c = Color.Lerp(dark, accent, (y - 348) / 124f);
                            if (y < 356 || y > 464 || x < 22 || x > W - 23) c = Color.white;
                            else if ((x + (y - 348) * 2) % 72 < 13) c = Color.Lerp(accent, Color.white, 0.75f);
                            if (y % 18 < 2 && y > 390) c = Color.Lerp(c, Color.white, 0.35f); // sticker pinstripe
                            if (y > 366 && y < 384 && (x % 36) < 18) c = Color.white; // chevron row
                        }
                        // Lower accent band + model bars near the toe.
                        if (y > 52 && y < 86 && x > 14 && x < W - 15)
                        {
                            c = accent;
                            if (y > 62 && y < 76 && (x % 30) < 15) c = Color.white;
                        }
                        if (y < 16) c *= 0.78f; // toe guard shadow line
                        tex.SetPixel(x, y, c);
                    }
                // Block-letter "TC" maker mark centred on the sticker.
                DrawBlockLetter(tex, 'T', 74, 396, 9, Color.white);
                DrawBlockLetter(tex, 'C', 140, 396, 9, Color.white);
                tex.Apply(true); batTextures[key] = tex;
            }
            return MatLib.GetTextured("BatWood" + accent.GetHashCode(), tex, Vector2.one, 0.32f);
        }
        static void DrawBlockLetter(Texture2D tex, char ch, int ox, int oy, int px, Color col)
        {
            // Tiny 5x7 pixel font, only the letters the fictional mark needs.
            string[] rows = ch == 'T'
                ? new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }
                : new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" };
            for (int r = 0; r < 7; r++)
                for (int cx = 0; cx < 5; cx++)
                    if (rows[r][cx] == '1')
                        for (int dy = 0; dy < px; dy++)
                            for (int dx = 0; dx < px; dx++)
                                tex.SetPixel(ox + cx * px + dx, oy + (6 - r) * px + dy, col);
        }
        public static Material BallMaterial(bool white)
        {
            string key = white ? "white" : "red";
            Texture2D tex;
            if (!ballTextures.TryGetValue(key, out tex))
            {
                tex = new Texture2D(256, 128, TextureFormat.RGB24, true);
                var rng = new System.Random(white ? 131 : 137);
                var baseCol = white ? new Color(0.94f, 0.93f, 0.89f) : new Color(0.58f, 0.045f, 0.06f);
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 256; x++)
                    {
                        float n = (float)rng.NextDouble() * 0.055f - 0.027f;
                        var c = baseCol * (1f + n);
                        // Two curved seam lines with stitch dashes in UV space.
                        float seam1 = Mathf.Abs(y - (64 + Mathf.Sin(x * Mathf.PI / 128f) * 22f));
                        float seam2 = Mathf.Abs(y - (64 - Mathf.Sin(x * Mathf.PI / 128f) * 22f));
                        if ((seam1 < 2.2f || seam2 < 2.2f) && (x % 10 < 6))
                            c = white ? new Color(0.62f, 0.08f, 0.08f) : new Color(0.94f, 0.88f, 0.76f);
                        tex.SetPixel(x, y, c);
                    }
                tex.Apply(true); tex.wrapMode = TextureWrapMode.Repeat;
                ballTextures[key] = tex;
            }
            return MatLib.GetTextured(white ? "BallWhiteTex" : "BallRedTex", tex, Vector2.one, 0.52f);
        }

        GameObject Detail(GameObject g)
        {
            if (g == null) return null;
            MatLib.NoShadow(g);
            detailParts.Add(g);
            g.SetActive(detailVisible);
            return g;
        }
        GameObject Ell(string n, Vector3 p, Vector3 s, Material m, Transform parent, bool detail = false)
        {
            var g = MatLib.Ellipsoid(n, p, s, m, parent);
            return detail ? Detail(g) : g;
        }
        GameObject BoxR(string n, Vector3 p, Vector3 s, Material m, Transform parent, Vector3 euler, bool detail = false)
        {
            var g = MatLib.Box(n, p, s, m, parent);
            g.transform.localRotation = Quaternion.Euler(euler);
            return detail ? Detail(g) : g;
        }
        GameObject Seg(string n, Vector3 a, Vector3 b, float r, Material m, Transform parent, bool detail = true)
        {
            var g = MatLib.Segment(n, a, b, r, m, parent);
            return detail ? Detail(g) : g;
        }
        TextMesh AddText(string text, Vector3 pos, float charSize, Color col, Transform parent, float rotY = 0f)
        {
            var go = new GameObject("KitText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, rotY + 180f, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 128;
            tm.characterSize = charSize / 7f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            var r = go.GetComponent<MeshRenderer>();
            // Built-in font material depth-tests Always (back name/number
            // showed mirrored through the chest). Sprites/Default respects
            // depth and is pinned in Always Included Shaders for player.
            if (tm.font != null)
            {
                Material tm2;
                if (!kitTextMats.TryGetValue(col, out tm2))
                {
                    var sh = Shader.Find("Sprites/Default");
                    tm2 = sh != null ? new Material(sh) : tm.font.material;
                    tm2.mainTexture = tm.font.material.mainTexture;
                    tm2.color = col;
                    kitTextMats[col] = tm2;
                }
                r.sharedMaterial = tm2;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Detail(go);
            return tm;
        }
        static string Surname(string full)
        {
            if (string.IsNullOrEmpty(full)) return "PLAYER";
            var parts = full.Split(' ');
            return parts[parts.Length - 1].ToUpperInvariant();
        }

        void BuildBody()
        {
            if (body != null)
            {
                if (Application.isPlaying) Destroy(body.gameObject);
                else DestroyImmediate(body.gameObject);
            }
            detailParts.Clear();
            transform.localScale = Vector3.one * HeightScale;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            float w = Width;
            prop = ProportionsFor(identity != null ? identity.build : 1, IdHash);
            var shirt = ShirtMat();
            var trousers = kitRole == PlayerKitRole.Umpire
                ? MatLib.Get("UmpireTrousers", new Color(0.16f, 0.17f, 0.20f), 0.2f)
                : MatLib.GetTextured("TrouserFabric", fabricTex, new Vector2(2, 3), 0.16f);
            var accentM = MatLib.Get("Accent" + accent.GetHashCode(), accent, 0.34f);
            var accentDark = MatLib.Get("AccentDark" + accent.GetHashCode(), accent * 0.62f, 0.3f);
            int skinIdx = identity != null ? Mathf.Abs(identity.skin) % SkinTones.Length : 1;
            int hairIdx = identity != null ? Mathf.Abs(identity.hairColour) % HairTones.Length : 0;
            var skinM = MatLib.GetTexturedTinted("SkinTone" + skinIdx, SkinTexture(), SkinTones[skinIdx], new Vector2(2, 2), 0.42f);
            var hairM = MatLib.GetTexturedTinted("HairTone" + hairIdx, HairTexture(), HairTones[hairIdx], new Vector2(3, 2), 0.30f);
            var darkM = MatLib.Get("DarkKit", new Color(0.10f, 0.11f, 0.14f), 0.35f);
            var padM = MatLib.GetTextured("PadFabricWhite", fabricTex, new Vector2(1, 2), 0.22f);
            var gloveM = MatLib.GetPbr("GloveLeatherWhite", new Color(0.93f, 0.92f, 0.88f), 0f, 0.34f, "leather");
            var shoeM = MatLib.GetPbr("ShoeLeatherWhite", new Color(0.90f, 0.91f, 0.92f), 0f, 0.48f, "leather");

            hips = Joint("Hips", body, new Vector3(0, 0.96f, 0));
            Ell("Pelvis", new Vector3(0, 0.01f, 0), new Vector3(0.305f * w * prop.Hip, 0.23f, 0.215f), trousers, hips);
            foreach (float sx in new[] { -1f, 1f })
            {
                // Glute mass + hip bone hint: pelvis reads athletic, not oval.
                Ell("Glute", new Vector3(sx * 0.075f * w, -0.015f, -0.085f),
                    new Vector3(0.135f * w, 0.17f, 0.085f), trousers, hips, true);
                Ell("HipBone", new Vector3(sx * 0.125f * w * prop.Hip, 0.085f, 0.075f),
                    new Vector3(0.055f, 0.07f, 0.06f), trousers, hips, true);
            }
            Ell("Waistband", new Vector3(0, 0.115f, 0), new Vector3(0.30f * w, 0.055f, 0.21f),
                sweater ? accentDark : shirt, hips, true);
            // Bowler's towel tucked at the back waistband (identity-based:
            // bowling styles only), hanging with an accent stripe.
            string styleLc = identity != null ? (identity.style ?? "").ToLowerInvariant() : "";
            if (kitRole == PlayerKitRole.Fielder &&
                (styleLc.Contains("arm") || styleLc.Contains("spin") || styleLc.Contains("orthodox")))
            {
                float tx = (identity.shirtNumber % 2 == 0 ? 1f : -1f) * 0.125f * w;
                BoxR("Towel", new Vector3(tx, -0.10f, -0.125f), new Vector3(0.105f, 0.30f, 0.022f),
                    padM, hips, new Vector3(4f, 0, tx > 0 ? -5f : 5f), true);
                BoxR("TowelStripe", new Vector3(tx, -0.215f, -0.140f), new Vector3(0.105f, 0.045f, 0.024f),
                    accentM, hips, new Vector3(4f, 0, tx > 0 ? -5f : 5f), true);
                BoxR("TowelFold", new Vector3(tx, 0.045f, -0.115f), new Vector3(0.11f, 0.035f, 0.045f),
                    padM, hips, Vector3.zero, true);
            }
            // Trouser creases.
            Seg("CreaseL", new Vector3(-0.105f, 0.08f, 0.125f), new Vector3(-0.105f, -0.18f, 0.105f), 0.006f, accentM, hips);
            Seg("CreaseR", new Vector3(0.105f, 0.08f, 0.125f), new Vector3(0.105f, -0.18f, 0.105f), 0.006f, accentM, hips);

            torso = Joint("Torso", hips, new Vector3(0, 0.10f, 0));
            Ell("Abdomen", new Vector3(0, 0.22f, 0), new Vector3(0.315f * w, 0.54f, 0.22f), shirt, torso);
            chestBaseScale = new Vector3(0.345f * w * prop.Chest, 0.34f, 0.23f);
            chest = Ell("Chest", new Vector3(0, 0.40f, 0.005f), chestBaseScale, shirt, torso).transform;
            Ell("ShoulderYoke", new Vector3(0, 0.52f, 0), new Vector3(0.37f * w * prop.Shoulder, 0.15f, 0.215f), shirt, torso);
            // Clavicles + sternum notch line under the collar.
            foreach (float sx in new[] { -1f, 1f })
                Seg("Clavicle", new Vector3(sx * 0.018f, 0.545f, 0.105f),
                    new Vector3(sx * 0.155f * w * prop.Shoulder, 0.525f, 0.075f), 0.011f, shirt, torso);
            Ell("Sternum", new Vector3(0, 0.47f, 0.118f), new Vector3(0.035f, 0.11f, 0.025f), shirt, torso, true);
            // v1.4.0 body mass under the kit: pecs, traps, lats, waist taper
            // shading so the torso reads athletic, not a mannequin barrel.
            var foldM = MatLib.GetTexturedTinted("FabricFold", fabricTex,
                new Color(0.84f, 0.83f, 0.80f), new Vector2(2, 2), 0.14f);
            foreach (float sx in new[] { -1f, 1f })
            {
                if (kitRole != PlayerKitRole.Umpire)
                    Ell("Pec", new Vector3(sx * 0.085f * w, 0.435f, 0.068f),
                        new Vector3(0.150f * w, 0.130f, 0.085f), shirt, torso, true);
                Seg("Trap", new Vector3(sx * 0.055f, 0.575f, -0.01f),
                    new Vector3(sx * 0.20f * w, 0.505f, -0.01f), 0.038f * w, shirt, torso);
                Ell("Lat", new Vector3(sx * 0.145f * w, 0.30f, -0.055f),
                    new Vector3(0.085f, 0.30f, 0.13f), shirt, torso, true);
                // Fabric folds from armpit to waist + hem creases.
                Seg("TorsoFold", new Vector3(sx * 0.155f * w, 0.46f, 0.075f),
                    new Vector3(sx * 0.135f * w, 0.10f, 0.085f), 0.008f, foldM, torso);
                Seg("TorsoFold2", new Vector3(sx * 0.10f * w, 0.20f, 0.115f),
                    new Vector3(sx * 0.12f * w, 0.03f, 0.10f), 0.007f, foldM, torso);
            }
            Ell("WaistTaper", new Vector3(0, 0.10f, 0), new Vector3(0.295f * w, 0.16f, 0.205f), shirt, torso, true);
            if (sweater) // cable-knit columns down the front
                for (int i = -2; i <= 2; i++)
                    Seg("KnitCable", new Vector3(i * 0.055f * w, 0.36f, 0.128f),
                        new Vector3(i * 0.055f * w, 0.04f, 0.118f), 0.009f, foldM, torso);
            // Collar, placket and buttons / sweater V.
            var collar = MatLib.Torus("Collar", new Vector3(0, 0.565f, 0.01f), 0.105f, 0.022f,
                sweater ? accentM : accentDark, torso);
            collar.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Detail(collar);
            if (sweater)
            {
                Seg("SweaterVLeft", new Vector3(-0.105f, 0.565f, 0.125f), new Vector3(0, 0.39f, 0.145f), 0.018f, accentM, torso);
                Seg("SweaterVRight", new Vector3(0.105f, 0.565f, 0.125f), new Vector3(0, 0.39f, 0.145f), 0.018f, accentM, torso);
                Ell("SweaterHem", new Vector3(0, 0.015f, 0), new Vector3(0.32f * w, 0.06f, 0.225f), accentDark, torso, true);
            }
            else
            {
                BoxR("Placket", new Vector3(0, 0.40f, 0.138f), new Vector3(0.035f, 0.30f, 0.012f), shirt, torso, Vector3.zero, true);
                for (int i = 0; i < 3; i++)
                    Ell("Button", new Vector3(0, 0.50f - i * 0.09f, 0.148f), Vector3.one * 0.018f, darkM, torso, true);
            }
            // Side trim and original crest (no sponsor).
            BoxR("SideTrimL", new Vector3(-0.150f * w, 0.28f, 0.085f), new Vector3(0.014f, 0.38f, 0.018f), accentM, torso, Vector3.zero, true);
            BoxR("SideTrimR", new Vector3(0.150f * w, 0.28f, 0.085f), new Vector3(0.014f, 0.38f, 0.018f), accentM, torso, Vector3.zero, true);
            // v1.4.0 kit design per team (pattern from team mark): chest band,
            // diagonal sash, shoulder panels, double pinstripe, or yoke band.
            if (kitRole != PlayerKitRole.Umpire && !sweater)
            {
                int design = 0;
                foreach (char c in teamMark) design += c;
                switch (design % 6)
                {
                    case 0: // chest band
                        BoxR("KitChestBand", new Vector3(0, 0.345f, 0.118f), new Vector3(0.27f * w, 0.055f, 0.020f), accentM, torso, Vector3.zero, true);
                        BoxR("KitChestBandBack", new Vector3(0, 0.345f, -0.118f), new Vector3(0.27f * w, 0.055f, 0.020f), accentM, torso, Vector3.zero, true);
                        break;
                    case 1: // diagonal sash
                        BoxR("KitSash", new Vector3(0, 0.32f, 0.122f), new Vector3(0.34f * w, 0.065f, 0.016f), accentM, torso, new Vector3(0, 0, -24f), true);
                        break;
                    case 2: // shoulder panels
                        foreach (float sx in new[] { -1f, 1f })
                            Ell("KitShoulderPanel", new Vector3(sx * 0.135f * w, 0.505f, 0.02f),
                                new Vector3(0.17f * w, 0.11f, 0.20f), accentM, torso, true);
                        break;
                    case 3: // double pinstripe
                        foreach (float sx in new[] { -1f, 1f })
                        {
                            Seg("KitStripe", new Vector3(sx * 0.055f * w, 0.52f, 0.122f), new Vector3(sx * 0.055f * w, 0.05f, 0.112f), 0.009f, accentM, torso);
                            Seg("KitStripe2", new Vector3(sx * 0.085f * w, 0.52f, 0.118f), new Vector3(sx * 0.085f * w, 0.05f, 0.108f), 0.005f, accentM, torso);
                        }
                        break;
                    case 4: // yoke band + hem band
                        BoxR("KitYokeBand", new Vector3(0, 0.50f, 0.105f), new Vector3(0.30f * w, 0.045f, 0.030f), accentM, torso, Vector3.zero, true);
                        BoxR("KitHemBand", new Vector3(0, 0.035f, 0.105f), new Vector3(0.28f * w, 0.040f, 0.028f), accentM, torso, Vector3.zero, true);
                        break;
                    default: // centre panel
                        BoxR("KitCentrePanel", new Vector3(0, 0.28f, 0.120f), new Vector3(0.11f * w, 0.42f, 0.016f), accentM, torso, Vector3.zero, true);
                        break;
                }
            }
            if (kitRole != PlayerKitRole.Umpire)
            {
                var crest = MatLib.Plane("Crest", new Vector3(-0.095f * w, 0.43f, 0.122f),
                    new Vector2(0.085f, 0.105f), accentM, torso);
                crest.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(crest);
                AddText(teamMark, new Vector3(-0.095f * w, 0.43f, 0.130f), 0.030f, Color.white, torso);
                string surname = Surname(identity != null ? identity.name : name);
                var printCol = accent * 0.42f; // crisp print even for pale accents
                AddText(surname, new Vector3(0, 0.475f, -0.138f), surname.Length > 7 ? 0.032f : 0.038f,
                    printCol, torso, 180f);
                AddText((identity != null ? identity.shirtNumber : 1).ToString(),
                    new Vector3(0, 0.30f, -0.142f), 0.11f, printCol, torso, 180f);
                // v2.1.0 print outline (offset dark copy) + small front number.
                AddText(surname, new Vector3(0.004f, 0.471f, -0.136f),
                    surname.Length > 7 ? 0.032f : 0.038f, Color.white, torso, 180f);
                AddText((identity != null ? identity.shirtNumber : 1).ToString(),
                    new Vector3(0.095f * w, 0.43f, 0.130f), 0.034f, printCol, torso);
                // Stitched seams: shoulder piping, back yoke, side seams.
                foreach (float sx in new[] { -1f, 1f })
                {
                    Seg("ShoulderSeam", new Vector3(sx * 0.07f, 0.565f, 0.085f),
                        new Vector3(sx * 0.19f * w * prop.Shoulder, 0.545f, 0.045f), 0.006f, accentM, torso);
                    for (int i = 0; i < 5; i++)
                        Seg("SideStitch", new Vector3(sx * 0.158f * w, 0.42f - i * 0.085f, 0.055f),
                            new Vector3(sx * 0.158f * w, 0.385f - i * 0.085f, 0.055f), 0.0045f, accentM, torso);
                }
                Seg("BackYokeSeam", new Vector3(-0.14f * w, 0.535f, -0.108f),
                    new Vector3(0.14f * w, 0.535f, -0.108f), 0.006f, accentM, torso);
                if (sweater) // ribbed hem band over the knit
                    Ell("SweaterRibHem", new Vector3(0, -0.005f, 0),
                        new Vector3(0.325f * w, 0.045f, 0.23f), accentDark, torso, true);
            }
            if (kitRole == PlayerKitRole.Batter)
            {
                // Chest/rib guard: padded shell with horizontal rolls and a
                // side strap, worn over the shirt front.
                Ell("ChestGuard", new Vector3(0f, 0.31f, 0.105f),
                    new Vector3(0.26f * w, 0.30f, 0.080f), padM, torso, true);
                for (int i = 0; i < 3; i++)
                    Seg("ChestGuardRoll", new Vector3(-0.115f * w, 0.22f + i * 0.08f, 0.148f),
                        new Vector3(0.085f * w, 0.22f + i * 0.08f, 0.148f), 0.011f, padM, torso);
                BoxR("ChestGuardLogo", new Vector3(0f, 0.405f, 0.148f),
                    new Vector3(0.07f, 0.035f, 0.010f), accentM, torso, Vector3.zero, true);
                Seg("ChestGuardStrap", new Vector3(0.125f * w, 0.30f, 0.06f),
                    new Vector3(0.155f * w, 0.30f, -0.09f), 0.013f, darkM, torso);
            }
            else if (kitRole == PlayerKitRole.Umpire)
            {
                Ell("UmpireJacket", new Vector3(0, 0.30f, -0.015f), new Vector3(0.37f * w, 0.52f, 0.24f),
                    MatLib.Get("UmpireJacket", new Color(0.13f, 0.15f, 0.22f), 0.25f), torso);
                BoxR("UmpireShirtFront", new Vector3(0, 0.34f, 0.108f), new Vector3(0.17f, 0.40f, 0.025f),
                    MatLib.Get("UmpireShirt", new Color(0.72f, 0.80f, 0.88f), 0.25f), torso, Vector3.zero, true);
                BoxR("BallCounterPouch", new Vector3(0.17f, 0.02f, 0.10f), new Vector3(0.11f, 0.15f, 0.07f), darkM, torso, Vector3.zero, true);
            }

            neck = Joint("Neck", torso, new Vector3(0, 0.56f, 0.01f));
            MatLib.Cyl("NeckMesh", new Vector3(0, 0.035f, 0), 0.057f * prop.Neck, 0.12f, skinM, neck);
            foreach (float sx in new[] { -1f, 1f })
                Seg("NeckCord", new Vector3(sx * 0.045f * prop.Neck, 0.085f, 0.028f),
                    new Vector3(sx * 0.020f, -0.015f, 0.055f), 0.010f, skinM, neck);
            Ell("NeckTrapL", new Vector3(-0.075f, -0.01f, -0.02f), new Vector3(0.11f, 0.07f, 0.10f), skinM, neck, true);
            Ell("NeckTrapR", new Vector3(0.075f, -0.01f, -0.02f), new Vector3(0.11f, 0.07f, 0.10f), skinM, neck, true);
            Ell("AdamsApple", new Vector3(0, 0.055f, 0.052f), Vector3.one * 0.030f, skinM, neck, true);
            head = Joint("Head", neck, new Vector3(0, 0.075f, 0.005f));
            BuildHead(skinM, hairM, accentM, darkM);

            shoulderL = BuildArm(true, shirt, skinM, accentM, gloveM, padM, darkM, out elbowL, out wristL);
            shoulderR = BuildArm(false, shirt, skinM, accentM, gloveM, padM, darkM, out elbowR, out wristR);
            hipL = BuildLeg(true, trousers, skinM, accentM, padM, shoeM, darkM, out kneeL, out ankleL);
            hipR = BuildLeg(false, trousers, skinM, accentM, padM, shoeM, darkM, out kneeR, out ankleR);

            Bat = null;
            if (kitRole == PlayerKitRole.Batter) BuildBat(LeftHandBat ? wristL : wristR, accentM, darkM);
            RendererCount = GetComponentsInChildren<MeshRenderer>(true).Length;
            detailTimer = (IdHash % 10) * 0.035f; // stagger LOD checks across rigs
            ApplyPose(target, false);
            SetDetailVisible(detailVisible);
            RefreshSkinned();
        }

        void RefreshSkinned()
        {
            string key = identityKey + "|" + name;
            if (skinned != null && skinnedKey != key)
            {
                if (Application.isPlaying) Destroy(skinned.gameObject);
                else DestroyImmediate(skinned.gameObject);
                skinned = null;
            }
            if (skinned == null)
            {
                skinned = SkinnedPlayer.TryCreate(transform, identity, accent,
                    kitRole, teamMark, sweater, key);
                skinnedKey = key;
            }
            ApplySkinnedVisibility();
        }
        void ApplySkinnedVisibility()
        {
            bool show = skinned != null && skinned.Ready && WantSkinned;
            if (skinned != null) skinned.SetVisible(show);
            if (body != null)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
                    r.enabled = !show;
        }
        public JointSnapshot Snapshot()
        {
            Quaternion invRoot = Quaternion.Inverse(transform.rotation);
            var snap = new JointSnapshot
            {
                RootRot = transform.rotation,
                BodyRot = body != null ? body.localRotation : Quaternion.identity,
                HeadRot = head != null ? invRoot * head.rotation : Quaternion.identity,
                TorsoYaw = torso != null ? torso.localRotation.eulerAngles.y : 0f,
                Hips = hips != null ? hips.position : transform.position,
                Neck = neck != null ? neck.position : transform.position + Vector3.up * 1.5f,
                ElbowL = elbowL.position, ElbowR = elbowR.position,
                WristL = wristL.position, WristR = wristR.position,
                KneeL = kneeL.position, KneeR = kneeR.position,
                AnkleL = ankleL.position, AnkleR = ankleR.position,
                AnkleRotL = invRoot * ankleL.rotation,
                AnkleRotR = invRoot * ankleR.rotation,
                WristRotL = invRoot * wristL.rotation,
                WristRotR = invRoot * wristR.rotation,
                HasBat = Bat != null,
            };
            if (Bat != null)
            {
                snap.BatGrip = Bat.TransformPoint(new Vector3(0f, -0.02f, 0f));
                snap.BatRot = Bat.rotation;
            }
            return snap;
        }
        public void DriveSkinned()
        {
            if (SkinnedActive) skinned.Drive(Snapshot());
        }

        Transform Joint(string n, Transform parent, Vector3 pos)
        {
            var j = new GameObject(n).transform;
            j.SetParent(parent, false);
            j.localPosition = pos;
            return j;
        }

        void BuildHead(Material skinM, Material hairM, Material accentM, Material darkM)
        {
            // v1.4.0 face variety from identity hash: width, jaw, brow, nose.
            int h = IdHash;
            float faceW = 0.92f + (h % 5) * 0.045f;          // 0.92..1.10
            float jawW = 0.88f + ((h / 5) % 5) * 0.06f;      // narrow..square
            float browY = ((h / 25) % 3 - 1) * 0.006f;
            float noseLen = 0.9f + ((h / 75) % 4) * 0.09f;
            int skinIdx = identity != null ? Mathf.Abs(identity.skin) % SkinTones.Length : 1;
            var skinShade = MatLib.GetTexturedTinted("SkinShade" + skinIdx, SkinTexture(),
                SkinTones[skinIdx] * 0.86f, new Vector2(2, 2), 0.40f);
            var skinHi = MatLib.GetTexturedTinted("SkinHi" + skinIdx, SkinTexture(),
                SkinTones[skinIdx] * 1.07f, new Vector2(2, 2), 0.48f);
            Ell("Skull", new Vector3(0, 0.128f, -0.004f), new Vector3(0.19f * faceW, 0.248f, 0.212f), skinM, head);
            Ell("Forehead", new Vector3(0, 0.175f, 0.062f), new Vector3(0.165f * faceW, 0.13f, 0.11f), skinHi, head, true);
            Ell("Jaw", new Vector3(0, 0.038f, 0.028f), new Vector3(0.148f * jawW, 0.145f, 0.162f), skinM, head);
            Ell("Chin", new Vector3(0, -0.012f, 0.062f), new Vector3(0.075f * jawW, 0.055f, 0.07f), skinM, head, true);
            foreach (float sx in new[] { -1f, 1f })
            {
                Ell("Cheekbone", new Vector3(sx * 0.066f * faceW, 0.092f, 0.082f),
                    new Vector3(0.072f, 0.062f, 0.055f), skinHi, head, true);
                Ell("CheekShade", new Vector3(sx * 0.058f * faceW, 0.052f, 0.088f),
                    new Vector3(0.06f, 0.055f, 0.04f), skinShade, head, true);
                Ell("JawAngle", new Vector3(sx * 0.072f * jawW, 0.022f, 0.005f),
                    new Vector3(0.055f, 0.085f, 0.085f), skinM, head, true);
                Ell("Temple", new Vector3(sx * 0.082f * faceW, 0.155f, 0.045f),
                    new Vector3(0.05f, 0.09f, 0.08f), skinM, head, true);
                Seg("Jawline", new Vector3(sx * 0.078f * jawW, 0.045f, -0.01f),
                    new Vector3(sx * 0.030f, -0.005f, 0.070f), 0.013f, skinM, head);
                Ell("BrowRidge", new Vector3(sx * 0.044f * faceW, 0.168f, 0.100f),
                    new Vector3(0.052f, 0.020f, 0.028f), skinM, head, true);
                // Ears with inner-ear shading.
                Ell("Ear", new Vector3(sx * 0.104f * faceW, 0.112f, -0.002f),
                    new Vector3(0.032f, 0.068f, 0.048f), skinM, head, true);
                Ell("EarInner", new Vector3(sx * 0.118f * faceW, 0.112f, 0.004f),
                    new Vector3(0.014f, 0.04f, 0.028f), skinShade, head, true);
            }
            Ell("Occiput", new Vector3(0, 0.135f, -0.085f), new Vector3(0.16f * faceW, 0.20f, 0.09f), skinM, head, true);
            Seg("Philtrum", new Vector3(0, 0.068f, 0.108f), new Vector3(0, 0.052f, 0.112f), 0.006f, skinShade, head);
            // Nose: bridge, tip, nostril wings.
            Seg("NoseBridge", new Vector3(0, 0.152f, 0.098f),
                new Vector3(0, 0.098f, 0.118f * noseLen), 0.015f, skinHi, head);
            Ell("NoseTip", new Vector3(0, 0.088f, 0.122f * noseLen),
                new Vector3(0.038f, 0.034f, 0.034f), skinM, head, true);
            foreach (float sx in new[] { -1f, 1f })
                Ell("NostrilWing", new Vector3(sx * 0.021f, 0.078f, 0.112f * noseLen),
                    new Vector3(0.024f, 0.020f, 0.024f), skinShade, head, true);
            // Eyes: socket shade, white, iris colour, pupil, upper lid, brow.
            var eyeWhite = MatLib.Get("EyeWhite", new Color(0.97f, 0.96f, 0.93f), 0.6f);
            var irisM = MatLib.Get("Iris" + (h % IrisTones.Length), IrisTones[h % IrisTones.Length], 0.65f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Ell("EyeSocket", new Vector3(sx * 0.043f * faceW, 0.146f, 0.096f),
                    new Vector3(0.046f, 0.034f, 0.026f), skinShade, head, true);
                Ell("Eye", new Vector3(sx * 0.043f * faceW, 0.145f, 0.104f),
                    new Vector3(0.035f, 0.023f, 0.019f), eyeWhite, head, true);
                Ell("Iris", new Vector3(sx * 0.043f * faceW, 0.145f, 0.117f),
                    new Vector3(0.016f, 0.017f, 0.010f), irisM, head, true);
                Ell("Pupil", new Vector3(sx * 0.043f * faceW, 0.145f, 0.123f),
                    Vector3.one * 0.008f, darkM, head, true);
                BoxR("Eyelid", new Vector3(sx * 0.043f * faceW, 0.158f, 0.108f),
                    new Vector3(0.040f, 0.009f, 0.014f), skinShade, head,
                    new Vector3(0, 0, sx * -4f), true);
                BoxR("Brow", new Vector3(sx * 0.046f * faceW, 0.180f + browY, 0.106f),
                    new Vector3(0.054f, 0.011f, 0.013f), hairM, head,
                    new Vector3(0, sx * -8f, sx * -7f), true);
            }
            // Mouth: lips with a darker centre line.
            var lipM = MatLib.Get("Lip" + skinIdx,
                Color.Lerp(SkinTones[skinIdx], new Color(0.48f, 0.20f, 0.18f), 0.55f), 0.45f);
            Ell("UpperLip", new Vector3(0, 0.044f, 0.104f), new Vector3(0.052f, 0.016f, 0.022f), lipM, head, true);
            Ell("LowerLip", new Vector3(0, 0.030f, 0.104f), new Vector3(0.046f, 0.018f, 0.024f), lipM, head, true);
            BoxR("MouthLine", new Vector3(0, 0.037f, 0.114f), new Vector3(0.048f, 0.005f, 0.008f),
                MatLib.Get("MouthDark", new Color(0.30f, 0.14f, 0.12f), 0.3f), head, Vector3.zero, true);
            // Beard styles: 0 full, 1 trimmed, 2 stubble, 3 moustache, 4 clean.
            int beardStyle = identity != null && identity.beard ? h % 3
                : (h % 7 == 0 ? 2 : h % 11 == 0 ? 3 : 4);
            if (beardStyle == 0 || beardStyle == 1)
            {
                float bs = beardStyle == 0 ? 1f : 0.78f;
                Ell("Beard", new Vector3(0, 0.012f, 0.052f),
                    new Vector3(0.172f * jawW * bs + 0.02f, 0.165f * bs, 0.155f), hairM, head, true);
                Ell("BeardChin", new Vector3(0, -0.028f * bs, 0.070f),
                    new Vector3(0.10f * bs, 0.085f * bs, 0.09f), hairM, head, true);
                foreach (float sx in new[] { -1f, 1f })
                    Seg("Sideburn", new Vector3(sx * 0.096f * faceW, 0.135f, 0.030f),
                        new Vector3(sx * 0.090f * jawW, 0.045f, 0.045f), 0.020f * bs, hairM, head);
                Ell("Moustache", new Vector3(0, 0.060f, 0.108f),
                    new Vector3(0.088f, 0.028f, 0.036f), hairM, head, true);
                BoxR("MouthLineBeard", new Vector3(0, 0.037f, 0.124f),
                    new Vector3(0.044f, 0.007f, 0.008f), darkM, head, Vector3.zero, true);
            }
            else if (beardStyle == 2) // stubble: thin dark jaw shading
            {
                var stubbleM = MatLib.GetTexturedTinted("Stubble" + (h % HairTones.Length),
                    HairTexture(), Color.Lerp(SkinTones[skinIdx], HairTones[h % HairTones.Length], 0.55f),
                    new Vector2(4, 3), 0.25f);
                Ell("Stubble", new Vector3(0, 0.018f, 0.058f),
                    new Vector3(0.158f * jawW, 0.135f, 0.145f), stubbleM, head, true);
                Ell("StubbleMoustache", new Vector3(0, 0.058f, 0.106f),
                    new Vector3(0.075f, 0.020f, 0.030f), stubbleM, head, true);
            }
            else if (beardStyle == 3)
            {
                Ell("MoustacheOnly", new Vector3(0, 0.058f, 0.110f),
                    new Vector3(0.095f, 0.026f, 0.034f), hairM, head, true);
            }
            BuildHair(hairM);
            if (kitRole == PlayerKitRole.Batter || kitRole == PlayerKitRole.Keeper)
                BuildHelmet(accentM, darkM);
            else if (kitRole == PlayerKitRole.Umpire)
            {
                var hatM = MatLib.Get("UmpireHat", new Color(0.92f, 0.90f, 0.84f), 0.25f);
                var brim = MatLib.Cyl("HatBrim", new Vector3(0, 0.205f, 0.01f), 0.19f, 0.018f, hatM, head);
                Detail(brim);
                Ell("HatCrown", new Vector3(0, 0.245f, 0), new Vector3(0.22f, 0.15f, 0.23f), hatM, head);
                BoxR("HatBand", new Vector3(0, 0.205f, 0.105f), new Vector3(0.20f, 0.035f, 0.035f), darkM, head, Vector3.zero, true);
            }
            else if (identity != null && identity.shirtNumber % 4 == 1)
            {
                // Wide-brim sun hat (some fielders): floppy brim, band, cord.
                var hatM = MatLib.Get("SunHat", new Color(0.93f, 0.91f, 0.85f), 0.22f);
                var brim = MatLib.Cyl("SunHatBrim", new Vector3(0, 0.198f, 0.005f), 0.205f, 0.014f, hatM, head);
                brim.transform.localRotation = Quaternion.Euler(4f, 0, 2f);
                Detail(brim);
                Ell("SunHatCrown", new Vector3(0, 0.245f, -0.005f), new Vector3(0.225f, 0.16f, 0.235f), hatM, head);
                var band = MatLib.Torus("SunHatBand", new Vector3(0, 0.205f, -0.002f), 0.112f, 0.016f, accentM, head);
                band.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(band);
                AddText(teamMark, new Vector3(0, 0.208f, 0.128f), 0.024f, Color.white, head);
                Seg("HatCordL", new Vector3(-0.13f, 0.19f, 0.02f), new Vector3(-0.045f, -0.01f, 0.075f), 0.004f, darkM, head);
                Seg("HatCordR", new Vector3(0.13f, 0.19f, 0.02f), new Vector3(0.045f, -0.01f, 0.075f), 0.004f, darkM, head);
                BuildSunglasses(darkM);
            }
            else
            {
                Ell("CapCrown", new Vector3(0, 0.205f, -0.008f), new Vector3(0.215f, 0.14f, 0.225f), accentM, head);
                BoxR("CapPeak", new Vector3(0, 0.178f, 0.155f), new Vector3(0.19f, 0.016f, 0.15f), accentM, head,
                    new Vector3(7f, 0, 0), true);
                // Dark anti-glare peak underside + stitched edge.
                BoxR("CapPeakUnder", new Vector3(0, 0.168f, 0.158f), new Vector3(0.175f, 0.007f, 0.135f), darkM, head,
                    new Vector3(7f, 0, 0), true);
                Ell("CapButton", new Vector3(0, 0.285f, -0.008f), Vector3.one * 0.028f, accentM, head, true);
                for (int i = -1; i <= 1; i++)
                    Seg("CapPanel", new Vector3(0, 0.282f, -0.008f),
                        new Vector3(i * 0.045f, 0.185f, 0.105f - Mathf.Abs(i) * 0.018f), 0.004f, darkM, head);
                // Rear adjustment strap.
                BoxR("CapStrap", new Vector3(0, 0.175f, -0.118f), new Vector3(0.11f, 0.032f, 0.014f), darkM, head,
                    Vector3.zero, true);
                AddText(teamMark, new Vector3(0, 0.215f, 0.122f), 0.026f, Color.white, head);
                if (identity != null && identity.shirtNumber % 3 == 0) BuildSunglasses(darkM);
            }
        }

        void BuildSunglasses(Material darkM)
        {
            // Two wraparound lenses, bridge and temple arms.
            var lensM = MatLib.Get("LensDark", new Color(0.05f, 0.08f, 0.13f), 0.85f);
            foreach (float sx in new[] { -1f, 1f })
            {
                BoxR("Lens", new Vector3(sx * 0.046f, 0.148f, 0.116f), new Vector3(0.078f, 0.048f, 0.016f),
                    lensM, head, new Vector3(0, sx * -14f, 0), true);
                Seg("GlassesArm", new Vector3(sx * 0.088f, 0.158f, 0.105f),
                    new Vector3(sx * 0.112f, 0.152f, -0.025f), 0.0055f, darkM, head);
            }
            Seg("GlassesBridge", new Vector3(-0.018f, 0.162f, 0.122f),
                new Vector3(0.018f, 0.162f, 0.122f), 0.005f, darkM, head);
            Seg("GlassesBrowBar", new Vector3(-0.085f, 0.176f, 0.112f),
                new Vector3(0.085f, 0.176f, 0.112f), 0.005f, darkM, head);
        }

        void BuildHair(Material hairM)
        {
            // v1.4.0 styles: 0 crop, 1 curly, 2 long tied, 3 bald, 4 bun,
            // 5 fade, 6 buzz. Helmet/cap sit over the top correctly.
            int style = identity != null ? Mathf.Abs(identity.hairStyle) % 7 : 0;
            bool helmet = kitRole == PlayerKitRole.Batter || kitRole == PlayerKitRole.Keeper;
            if (style == 3) // bald: shine crown + side/back fringe only
            {
                if (!helmet)
                {
                    Ell("BaldSides", new Vector3(0, 0.155f, -0.060f),
                        new Vector3(0.205f, 0.15f, 0.15f), hairM, head, true);
                    foreach (float sx in new[] { -1f, 1f })
                        Seg("BaldSideburn", new Vector3(sx * 0.098f, 0.14f, 0.02f),
                            new Vector3(sx * 0.094f, 0.07f, 0.03f), 0.016f, hairM, head);
                }
                return;
            }
            float topY = helmet ? 0.195f : 0.190f;
            float topZ = helmet ? -0.028f : -0.040f;
            float thick = style == 6 ? 0.105f : style == 5 ? 0.135f : 0.16f;
            Ell("HairTop", new Vector3(0, topY, topZ),
                new Vector3(0.208f, thick, 0.222f), hairM, head, helmet);
            // Strand ridges over the crown (visible in close-up).
            if (!helmet && style != 6)
                for (int i = -2; i <= 2; i++)
                    Seg("HairStrand", new Vector3(i * 0.034f, topY + thick * 0.42f, 0.055f),
                        new Vector3(i * 0.038f, topY + thick * 0.30f, -0.115f), 0.009f, hairM, head);
            if (style == 1) // curly volume
                for (int i = 0; i < 9; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    Ell("Curl", new Vector3(Mathf.Cos(a) * 0.078f,
                        0.265f + Mathf.Sin(i * 2.3f) * 0.020f, Mathf.Sin(a) * 0.078f - 0.02f),
                        Vector3.one * (0.068f + (i % 3) * 0.010f), hairM, head, true);
                }
            else if (style == 2) // long tied: back mass + ponytail + tie
            {
                Ell("HairBack", new Vector3(0, 0.09f, -0.108f),
                    new Vector3(0.195f, 0.30f, 0.095f), hairM, head, true);
                Seg("Ponytail", new Vector3(0, 0.20f, -0.135f),
                    new Vector3(0, -0.10f, -0.165f), 0.034f, hairM, head);
                Ell("HairTie", new Vector3(0, 0.205f, -0.132f),
                    new Vector3(0.075f, 0.045f, 0.06f),
                    MatLib.Get("Accent" + accent.GetHashCode(), accent, 0.34f), head, true);
                foreach (float sx in new[] { -1f, 1f })
                    Seg("HairSideStrand", new Vector3(sx * 0.10f, 0.20f, -0.03f),
                        new Vector3(sx * 0.112f, -0.02f, -0.07f), 0.024f, hairM, head);
            }
            else if (style == 4) // bun / top knot
            {
                Ell("HairBun", new Vector3(0, 0.305f, -0.078f), Vector3.one * 0.10f, hairM, head, true);
                Seg("HairTie", new Vector3(-0.042f, 0.282f, -0.068f),
                    new Vector3(0.042f, 0.282f, -0.068f), 0.010f, hairM, head);
            }
            else if (style == 5) // fade: thin sides, textured top, sharp fringe line
            {
                foreach (float sx in new[] { -1f, 1f })
                    Ell("FadeSide", new Vector3(sx * 0.098f, 0.165f, -0.02f),
                        new Vector3(0.035f, 0.11f, 0.16f), hairM, head, true);
                if (!helmet)
                    BoxR("FadeFringe", new Vector3(0, 0.232f, 0.088f),
                        new Vector3(0.175f, 0.045f, 0.04f), hairM, head,
                        new Vector3(14f, 0, 0), true);
            }
            else if (!helmet) // crop / buzz fringe
                BoxR("Fringe", new Vector3(0, style == 6 ? 0.218f : 0.228f, 0.092f),
                    new Vector3(0.178f, style == 6 ? 0.035f : 0.055f, 0.042f), hairM, head,
                    new Vector3(12f, 0, 0), true);
        }

        void BuildHelmet(Material accentM, Material darkM)
        {
            bool keeper = kitRole == PlayerKitRole.Keeper;
            var shellM = MatLib.GetPbr("HelmetShell" + accent.GetHashCode(), accent, 0.05f, 0.68f, "leather");
            var steelM = MatLib.GetPbr("GrilleSteel", new Color(0.42f, 0.45f, 0.50f), 0.9f, 0.55f);
            // Keeper shell is rounder/wider with a shorter peak; batter shell
            // is longer front-to-back.
            Ell("HelmetShell", new Vector3(0, 0.185f, -0.018f),
                keeper ? new Vector3(0.255f, 0.235f, 0.255f) : new Vector3(0.24f, 0.23f, 0.265f), shellM, head);
            // Crown ridge + ventilation slots.
            Seg("HelmetRidge", new Vector3(0, 0.298f, 0.055f), new Vector3(0, 0.292f, -0.115f), 0.013f, shellM, head);
            Seg("HelmetStripe", new Vector3(0, 0.306f, 0.045f), new Vector3(0, 0.300f, -0.105f), 0.007f,
                MatLib.Get("GloveWhite", new Color(0.93f, 0.92f, 0.88f), 0.3f), head);
            var dial = MatLib.Cyl("HelmetDial", new Vector3(0, 0.10f, -0.148f), 0.026f, 0.018f, darkM, head);
            dial.transform.localRotation = Quaternion.Euler(90f, 0, 0); Detail(dial);
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                    BoxR("HelmetVent", new Vector3(sx * (0.062f + i * 0.012f), 0.272f - i * 0.020f,
                            0.045f - i * 0.052f),
                        new Vector3(0.030f, 0.009f, 0.052f), darkM, head,
                        new Vector3(18f + i * 14f, sx * 24f, sx * -18f), true);
            float peakLen = keeper ? 0.070f : 0.100f;
            BoxR("HelmetPeak", new Vector3(0, 0.188f, 0.105f + peakLen * 0.5f),
                new Vector3(0.175f, 0.016f, peakLen), shellM, head, new Vector3(10f, 0, 0), true);
            BoxR("HelmetPeakUnder", new Vector3(0, 0.178f, 0.108f + peakLen * 0.5f),
                new Vector3(0.165f, 0.007f, peakLen * 0.92f), darkM, head, new Vector3(10f, 0, 0), true);
            foreach (float sx in new[] { -1f, 1f })
            {
                Ell("EarGuard", new Vector3(sx * 0.128f, 0.095f, 0.01f),
                    new Vector3(0.045f, 0.13f, 0.15f), shellM, head, true);
                // Ear-guard hearing holes.
                for (int i = 0; i < 3; i++)
                    Ell("EarHole", new Vector3(sx * 0.152f, 0.075f + i * 0.032f, 0.01f),
                        Vector3.one * 0.013f, darkM, head, true);
                // Grille side mount + fixing screw.
                Ell("GrilleMount", new Vector3(sx * 0.126f, 0.155f, 0.095f),
                    new Vector3(0.030f, 0.055f, 0.060f), darkM, head, true);
                Ell("GrilleScrew", new Vector3(sx * 0.143f, 0.155f, 0.095f),
                    Vector3.one * 0.016f, steelM, head, true);
            }
            AddText(teamMark, new Vector3(0, 0.222f, 0.120f), 0.024f, Color.white, head);
            // Thicker steel grille: verticals, horizontals, curved chin bar.
            for (int i = -2; i <= 2; i++)
                Seg("GrilleV", new Vector3(i * 0.033f, 0.168f, 0.158f - Mathf.Abs(i) * 0.007f),
                    new Vector3(i * 0.037f, -0.018f, 0.148f - Mathf.Abs(i) * 0.007f), 0.0085f, steelM, head);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.145f - i * 0.052f;
                Seg("GrilleH", new Vector3(-0.118f, y, 0.140f), new Vector3(0.118f, y, 0.140f), 0.0085f, steelM, head);
            }
            Seg("GrilleChinL", new Vector3(-0.118f, -0.012f, 0.138f), new Vector3(0, -0.034f, 0.152f), 0.009f, steelM, head);
            Seg("GrilleChinR", new Vector3(0.118f, -0.012f, 0.138f), new Vector3(0, -0.034f, 0.152f), 0.009f, steelM, head);
            // Chin cup + straps with buckle.
            Ell("ChinCup", new Vector3(0, -0.038f, 0.085f), new Vector3(0.085f, 0.045f, 0.070f), darkM, head, true);
            Seg("ChinStrap", new Vector3(-0.122f, 0.085f, 0.03f), new Vector3(-0.02f, -0.032f, 0.085f), 0.010f, darkM, head);
            Seg("ChinStrapR", new Vector3(0.122f, 0.085f, 0.03f), new Vector3(0.02f, -0.032f, 0.085f), 0.010f, darkM, head);
            BoxR("StrapBuckle", new Vector3(0.128f, 0.045f, 0.055f), new Vector3(0.016f, 0.035f, 0.035f),
                steelM, head, Vector3.zero, true);
            // Segmented rear neck guard with accent stripe.
            Ell("NeckGuard", new Vector3(0, 0.045f, -0.135f), new Vector3(0.20f, 0.15f, 0.055f), shellM, head, true);
            BoxR("NeckGuardFlap", new Vector3(0, -0.045f, -0.125f), new Vector3(0.185f, 0.085f, 0.035f),
                shellM, head, new Vector3(-10f, 0, 0), true);
            BoxR("NeckGuardStripe", new Vector3(0, -0.045f, -0.148f), new Vector3(0.185f, 0.028f, 0.012f),
                accentM, head, new Vector3(-10f, 0, 0), true);
        }

        Transform BuildArm(bool left, Material shirt, Material skinM, Material accentM,
            Material gloveM, Material padM, Material darkM, out Transform elbow, out Transform wrist)
        {
            float side = left ? -1f : 1f;
            float w = Width;
            var shoulder = Joint(left ? "ShoulderL" : "ShoulderR", torso,
                new Vector3(side * 0.21f * w * prop.Shoulder, 0.50f, 0));
            Ell("Deltoid", new Vector3(side * 0.018f, -0.025f, 0),
                new Vector3(0.125f * w * prop.Limb, 0.155f, 0.125f), sweater ? shirt : skinM, shoulder);
            if (!sweater)
            {
                // Three deltoid heads + tricep sweep: tapered upper arm.
                Ell("DeltoidFront", new Vector3(side * 0.010f, -0.055f, 0.042f),
                    new Vector3(0.085f * w, 0.13f, 0.07f), skinM, shoulder, true);
                Ell("DeltoidBack", new Vector3(side * 0.010f, -0.055f, -0.042f),
                    new Vector3(0.085f * w, 0.13f, 0.07f), skinM, shoulder, true);
                Ell("Tricep", new Vector3(0, -0.205f, -0.032f),
                    new Vector3(0.078f * w * prop.Limb, 0.19f, 0.065f), skinM, shoulder, true);
            }
            // Short sleeve + accent cuff, or full sweater sleeve.
            MatLib.Capsule("Sleeve", new Vector3(0, sweater ? -0.15f : -0.085f, 0),
                0.058f * w, sweater ? 0.30f : 0.16f, shirt, shoulder);
            var cuff = MatLib.Torus("SleeveCuff", new Vector3(0, sweater ? -0.285f : -0.165f, 0),
                0.056f * w, 0.011f, accentM, shoulder);
            cuff.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Detail(cuff);
            if (!sweater)
                Ell("Bicep", new Vector3(0, -0.20f, 0.008f), new Vector3(0.09f * w, 0.20f, 0.09f), skinM, shoulder);
            elbow = Joint(left ? "ElbowL" : "ElbowR", shoulder, new Vector3(0, -0.30f, 0));
            Ell("ElbowBall", Vector3.zero, Vector3.one * 0.075f * w, sweater ? shirt : skinM, elbow, true);
            Ell("Forearm", new Vector3(0, -0.125f, 0.004f),
                new Vector3(0.08f * w, 0.27f, 0.08f), sweater ? shirt : skinM, elbow);
            if (!sweater) // forearm flexor mass + wrist taper (skin, not tube)
            {
                Ell("ForearmMuscle", new Vector3(0, -0.085f, 0.012f),
                    new Vector3(0.088f * w, 0.17f, 0.088f), skinM, elbow, true);
                Ell("WristTaper", new Vector3(0, -0.245f, 0.002f),
                    new Vector3(0.058f, 0.07f, 0.058f), skinM, elbow, true);
                // Tapered forearm stack (thick at elbow, slim at wrist).
                Ell("ForearmMid", new Vector3(0, -0.165f, 0.004f),
                    new Vector3(0.072f * w, 0.13f, 0.072f), skinM, elbow, true);
                Ell("ForearmLow", new Vector3(0, -0.225f, 0.002f),
                    new Vector3(0.058f * w, 0.09f, 0.058f), skinM, elbow, true);
            }
            bool leadingArm = LeftHandBat ? !left : left;
            if (kitRole == PlayerKitRole.Batter && leadingArm)
            {
                // Segmented forearm guard: three shells, elbow cup, two straps.
                for (int i = 0; i < 3; i++)
                    BoxR("ArmGuardSeg", new Vector3(0, -0.055f - i * 0.078f, 0.052f - i * 0.004f),
                        new Vector3(0.105f, 0.070f, 0.045f), padM, elbow,
                        new Vector3(i * 4f, 0, 0), true);
                Ell("ElbowCup", new Vector3(0, 0.01f, -0.045f), new Vector3(0.095f, 0.095f, 0.060f), padM, elbow, true);
                BoxR("ArmGuardLogo", new Vector3(0, -0.13f, 0.080f), new Vector3(0.045f, 0.045f, 0.010f),
                    accentM, elbow, Vector3.zero, true);
                foreach (float sy in new[] { -0.045f, -0.215f })
                {
                    Seg("ArmGuardStrap", new Vector3(-0.062f, sy, 0.025f), new Vector3(-0.062f, sy, -0.055f), 0.011f, darkM, elbow);
                    Seg("ArmGuardStrap", new Vector3(0.062f, sy, 0.025f), new Vector3(0.062f, sy, -0.055f), 0.011f, darkM, elbow);
                    Seg("ArmGuardStrapBack", new Vector3(-0.062f, sy, -0.055f), new Vector3(0.062f, sy, -0.055f), 0.011f, darkM, elbow);
                }
            }
            if (kitRole == PlayerKitRole.Fielder && !sweater &&
                identity != null && identity.shirtNumber % 4 == 2 && !left)
            {
                // Compression arm sleeve on one forearm (identity-based).
                var sleeve = MatLib.Capsule("ArmSleeve", new Vector3(0, -0.135f, 0.002f),
                    0.047f * w, 0.27f, MatLib.Get("AccentDark" + accent.GetHashCode(), accent * 0.62f, 0.3f), elbow);
                Detail(sleeve);
                var sleeveBand = MatLib.Torus("ArmSleeveBand", new Vector3(0, -0.025f, 0.002f),
                    0.049f * w, 0.010f, accentM, elbow);
                sleeveBand.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(sleeveBand);
            }
            if (kitRole == PlayerKitRole.Fielder && left)
            {
                var band = MatLib.Torus("Wristband", new Vector3(0, -0.235f, 0), 0.052f, 0.017f, accentM, elbow);
                band.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(band);
                var bandStripe = MatLib.Torus("WristbandStripe", new Vector3(0, -0.235f, 0), 0.056f, 0.006f,
                    MatLib.Get("GloveWhite", new Color(0.93f, 0.92f, 0.88f), 0.28f), elbow);
                bandStripe.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(bandStripe);
            }
            wrist = Joint(left ? "WristL" : "WristR", elbow, new Vector3(0, -0.27f, 0));
            BuildHand(left, skinM, gloveM, accentM, darkM, wrist);
            return shoulder;
        }

        void BuildHand(bool left, Material skinM, Material gloveM, Material accentM, Material darkM, Transform wrist)
        {
            float side = left ? -1f : 1f;
            if (kitRole == PlayerKitRole.Batter || kitRole == PlayerKitRole.Keeper)
            {
                bool keeper = kitRole == PlayerKitRole.Keeper;
                float s = keeper ? 1.30f : 1f;
                Ell("GlovePalm", new Vector3(0, -0.075f, 0.012f),
                    new Vector3(0.115f * s, 0.17f * s, 0.075f * s), gloveM, wrist);
                // Palm patch (batting) / deep cupped catching pocket (keeper).
                Ell(keeper ? "KeeperCup" : "PalmPatch", new Vector3(0, -0.085f, 0.048f * s),
                    new Vector3(0.095f * s, 0.135f * s, 0.035f * s),
                    keeper ? darkM : MatLib.Get("PalmLeather", new Color(0.82f, 0.78f, 0.70f), 0.45f),
                    wrist, true);
                // Knuckle guard bar across the finger bases.
                BoxR("KnuckleGuard", new Vector3(0, -0.128f * s, 0.048f),
                    new Vector3(0.115f * s, 0.035f, 0.040f), gloveM, wrist,
                    new Vector3(-12f, 0, 0), true);
                // Segmented finger rolls: 3 rolls per batting finger with a
                // natural curl, 2 thicker protection rolls for the keeper.
                int rolls = keeper ? 2 : 3;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * 0.027f * s;
                    float fingerLen = (i == 1 || i == 2 ? 1f : 0.88f);
                    for (int r = 0; r < rolls; r++)
                    {
                        float t = rolls == 1 ? 0f : r / (float)(rolls - 1);
                        BoxR("GloveFingerRoll",
                            new Vector3(x * (1f + t * 0.10f),
                                (-0.152f - r * (keeper ? 0.052f : 0.040f) * fingerLen) * s,
                                (0.040f + t * 0.030f) * s),
                            new Vector3(0.025f * s, (keeper ? 0.058f : 0.042f) * s,
                                (keeper ? 0.058f : 0.046f) * s),
                            r == rolls - 1 ? accentM : gloveM, wrist,
                            new Vector3(-10f - t * 38f, 0, (i - 1.5f) * 4f), true);
                    }
                    // Finger gusset web between adjacent rolls.
                    if (i < 3) BoxR("GloveGusset", new Vector3(x + 0.0135f * s, -0.175f * s, 0.045f * s),
                        new Vector3(0.008f, 0.075f * s, 0.030f), darkM, wrist, Vector3.zero, true);
                    // Accent seam between finger rolls.
                    Seg("GloveSeam", new Vector3(x - 0.013f * s, -0.172f * s, 0.062f * s),
                        new Vector3(x + 0.013f * s, -0.172f * s, 0.062f * s), 0.0045f, accentM, wrist);
                }
                // Two-segment thumb with protection shell.
                Seg("GloveThumb", new Vector3(side * 0.045f * s, -0.07f, 0.035f),
                    new Vector3(side * 0.072f * s, -0.115f * s, 0.052f), 0.022f * s, gloveM, wrist, false);
                Seg("GloveThumbTip", new Vector3(side * 0.072f * s, -0.115f * s, 0.052f),
                    new Vector3(side * 0.088f * s, -0.158f * s, 0.068f), 0.019f * s, accentM, wrist);
                // Cuff, wrist strap with buckle, logo.
                BoxR("GloveCuff", new Vector3(0, -0.005f, 0), new Vector3(0.115f * s, 0.075f, 0.095f * s),
                    accentM, wrist, Vector3.zero, true);
                BoxR("GloveStrap", new Vector3(0, 0.018f, 0.048f * s),
                    new Vector3(0.105f * s, 0.030f, 0.012f), gloveM, wrist, Vector3.zero, true);
                BoxR("GloveBuckle", new Vector3(side * 0.045f * s, 0.018f, 0.056f * s),
                    new Vector3(0.028f, 0.034f, 0.010f), darkM, wrist, Vector3.zero, true);
                AddText(teamMark, new Vector3(0, -0.018f, 0.052f * s), 0.020f, Color.white, wrist);
                if (keeper)
                {
                    // Webbing between thumb and index, with lacing.
                    var web = MatLib.Plane("KeeperWebbing", new Vector3(side * 0.068f, -0.135f, 0.048f),
                        new Vector2(0.095f, 0.14f), darkM, wrist);
                    web.transform.localRotation = Quaternion.Euler(90f, side * 18f, 0);
                    Detail(web);
                    for (int i = 0; i < 3; i++)
                        Seg("WebLace", new Vector3(side * (0.038f + i * 0.020f), -0.085f - i * 0.012f, 0.062f),
                            new Vector3(side * (0.052f + i * 0.020f), -0.150f - i * 0.010f, 0.062f),
                            0.004f, gloveM, wrist);
                    // Extra-long keeper wrist guard.
                    BoxR("KeeperWristGuard", new Vector3(0, 0.045f, 0.030f),
                        new Vector3(0.125f, 0.070f, 0.055f), gloveM, wrist,
                        new Vector3(8f, 0, 0), true);
                }
                return;
            }
            Ell("Palm", new Vector3(0, -0.065f, 0.005f), new Vector3(0.085f, 0.13f, 0.045f), skinM, wrist);
            Ell("HandBack", new Vector3(0, -0.055f, -0.012f), new Vector3(0.080f, 0.11f, 0.035f), skinM, wrist, true);
            // Thenar (thumb) + hypothenar palm pads, wrist bones.
            Ell("ThenarPad", new Vector3(side * 0.026f, -0.070f, 0.020f),
                new Vector3(0.042f, 0.085f, 0.032f), skinM, wrist, true);
            Ell("HypothenarPad", new Vector3(-side * 0.028f, -0.078f, 0.018f),
                new Vector3(0.036f, 0.075f, 0.030f), skinM, wrist, true);
            Ell("WristBone", new Vector3(side * 0.034f, -0.008f, -0.010f),
                Vector3.one * 0.024f, skinM, wrist, true);
            var nailM = MatLib.Get("Nail", new Color(0.92f, 0.80f, 0.74f), 0.55f);
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 0.020f;
                float len = i == 1 || i == 2 ? 0.088f : i == 0 ? 0.080f : 0.068f;
                // Three phalanges with a gentle natural curl + nail.
                Vector3 a = new Vector3(x, -0.12f, 0.012f);
                Vector3 b = new Vector3(x * 1.05f, -0.12f - len * 0.42f, 0.018f);
                Vector3 c = new Vector3(x * 1.12f, -0.12f - len * 0.74f, 0.028f);
                Vector3 d = new Vector3(x * 1.18f, -0.12f - len, 0.042f);
                Seg("Finger", a, b, 0.0105f, skinM, wrist);
                Seg("FingerMid", b, c, 0.0095f, skinM, wrist);
                Seg("FingerTip", c, d, 0.0082f, skinM, wrist);
                Ell("Knuckle", new Vector3(x, -0.122f, 0.006f), Vector3.one * 0.021f, skinM, wrist, true);
                Ell("FingerJoint", b, Vector3.one * 0.019f, skinM, wrist, true);
                BoxR("Nail", d + new Vector3(0, 0.004f, -0.006f), new Vector3(0.013f, 0.018f, 0.005f),
                    nailM, wrist, new Vector3(-24f, 0, 0), true);
            }
            Seg("Thumb", new Vector3(side * 0.038f, -0.055f, 0.018f),
                new Vector3(side * 0.064f, -0.098f, 0.032f), 0.012f, skinM, wrist);
            Seg("ThumbTip", new Vector3(side * 0.064f, -0.098f, 0.032f),
                new Vector3(side * 0.078f, -0.132f, 0.044f), 0.010f, skinM, wrist);
        }

        Transform BuildLeg(bool left, Material trousers, Material skinM, Material accentM,
            Material padM, Material shoeM, Material darkM, out Transform knee, out Transform ankle)
        {
            float side = left ? -1f : 1f;
            float w = Width;
            var hip = Joint(left ? "HipL" : "HipR", hips, new Vector3(side * 0.105f * w * prop.Hip, -0.045f, 0));
            Ell("Thigh", new Vector3(0, -0.20f, 0.005f), new Vector3(0.135f * w * prop.Limb, 0.43f, 0.145f), trousers, hip);
            Ell("Hamstring", new Vector3(0, -0.22f, -0.048f), new Vector3(0.115f * w, 0.36f, 0.085f), trousers, hip, true);
            Ell("VastusSweep", new Vector3(side * 0.038f, -0.31f, 0.038f),
                new Vector3(0.075f * w, 0.20f, 0.085f), trousers, hip, true);
            Ell("ThighTaper", new Vector3(0, -0.40f, 0.002f), new Vector3(0.105f * w, 0.14f, 0.115f), trousers, hip, true);
            Ell("Quad", new Vector3(0, -0.17f, 0.045f), new Vector3(0.125f * w, 0.34f, 0.10f), trousers, hip, true);
            if (kitRole != PlayerKitRole.Umpire)
            {
                Seg("TrouserSideStripe", new Vector3(side * 0.068f * w, -0.02f, 0.01f),
                    new Vector3(side * 0.058f * w, -0.42f, 0.01f), 0.007f, accentM, hip);
                Seg("PocketSeam", new Vector3(side * 0.030f, -0.015f, 0.082f),
                    new Vector3(side * 0.062f * w, -0.11f, 0.062f), 0.005f, accentM, hip);
            }
            Seg("TrouserFold", new Vector3(side * 0.045f, -0.06f, 0.075f),
                new Vector3(side * 0.035f, -0.38f, 0.065f), 0.007f, trousers, hip);
            if (kitRole == PlayerKitRole.Batter && (LeftHandBat ? !left : left))
            {
                // Segmented thigh guard: shell, horizontal rolls, inner
                // thigh pad, waist strap and logo stripe.
                BoxR("ThighGuard", new Vector3(side * 0.035f, -0.20f, 0.095f),
                    new Vector3(0.16f, 0.30f, 0.045f), padM, hip, new Vector3(0, side * 8f, 0), true);
                for (int i = 0; i < 3; i++)
                    Seg("ThighGuardRoll",
                        new Vector3(side * 0.035f - 0.068f, -0.11f - i * 0.09f, 0.122f),
                        new Vector3(side * 0.035f + 0.068f, -0.11f - i * 0.09f, 0.122f),
                        0.013f, padM, hip);
                BoxR("InnerThighPad", new Vector3(-side * 0.055f, -0.16f, 0.070f),
                    new Vector3(0.085f, 0.20f, 0.040f), padM, hip, new Vector3(0, -side * 18f, 0), true);
                BoxR("ThighGuardLogo", new Vector3(side * 0.035f, -0.085f, 0.124f),
                    new Vector3(0.06f, 0.032f, 0.010f), accentM, hip, new Vector3(0, side * 8f, 0), true);
                Seg("ThighGuardStrap", new Vector3(side * 0.035f, -0.045f, 0.10f),
                    new Vector3(side * 0.02f, 0.06f, 0.05f), 0.012f, darkM, hip);
            }
            knee = Joint(left ? "KneeL" : "KneeR", hip, new Vector3(0, -0.44f, 0));
            Ell("KneeBall", new Vector3(0, 0, 0.018f), Vector3.one * 0.10f * w, trousers, knee, true);
            Ell("Calf", new Vector3(0, -0.15f, -0.018f), new Vector3(0.108f * w, 0.30f, 0.118f), trousers, knee);
            Ell("CalfMuscle", new Vector3(0, -0.11f, -0.045f), new Vector3(0.10f * w, 0.22f, 0.09f), trousers, knee, true);
            Ell("Patella", new Vector3(0, -0.01f, 0.062f), new Vector3(0.055f, 0.065f, 0.035f), trousers, knee, true);
            foreach (float cx in new[] { -1f, 1f })
                Ell("CalfHead", new Vector3(cx * 0.032f, -0.10f, -0.052f),
                    new Vector3(0.058f * w, 0.17f, 0.065f), trousers, knee, true);
            Seg("Achilles", new Vector3(0, -0.24f, -0.045f), new Vector3(0, -0.42f, -0.028f),
                0.016f, trousers, knee);
            Ell("ShinTaper", new Vector3(0, -0.34f, 0.002f), new Vector3(0.075f * w, 0.16f, 0.085f), trousers, knee, true);
            MatLib.Capsule("Shin", new Vector3(0, -0.27f, 0.008f), 0.045f * w, 0.30f, trousers, knee);
            if (kitRole == PlayerKitRole.Batter || kitRole == PlayerKitRole.Keeper)
                BuildPad(knee, left, padM, accentM, darkM);
            ankle = Joint(left ? "AnkleL" : "AnkleR", knee, new Vector3(0, -0.43f, 0));
            foreach (float ax in new[] { -1f, 1f })
                Ell("AnkleBone", new Vector3(ax * 0.042f, -0.02f, 0.002f),
                    Vector3.one * 0.028f, skinM, ankle, true);
            MatLib.Cyl("Sock", new Vector3(0, -0.015f, 0), 0.047f, 0.09f,
                MatLib.Get("SockWhite", new Color(0.94f, 0.94f, 0.92f), 0.2f), ankle);
            // Shoe: sole, toe box, heel counter, accent flash, spikes.
            BoxR("ShoeSole", new Vector3(0, -0.072f, 0.05f), new Vector3(0.095f, 0.024f, 0.26f), darkM, ankle, Vector3.zero);
            Ell("ShoeToe", new Vector3(0, -0.045f, 0.145f), new Vector3(0.105f, 0.075f, 0.16f), shoeM, ankle);
            Ell("ShoeHeel", new Vector3(0, -0.035f, -0.045f), new Vector3(0.10f, 0.105f, 0.13f), shoeM, ankle);
            BoxR("ShoeMidsole", new Vector3(0, -0.060f, 0.05f), new Vector3(0.098f, 0.010f, 0.255f),
                accentM, ankle, Vector3.zero, true);
            Ell("ShoeToeScuff", new Vector3(0.018f, -0.038f, 0.205f), new Vector3(0.045f, 0.030f, 0.025f),
                MatLib.Get("ShoeScuff", new Color(0.62f, 0.58f, 0.50f), 0.3f), ankle, true);
            BoxR("ShoeFlash", new Vector3(side * 0.055f, -0.045f, 0.045f), new Vector3(0.012f, 0.035f, 0.19f),
                accentM, ankle, new Vector3(0, 0, side * 8f), true);
            // Tongue, accent toe cap and heel tab.
            BoxR("ShoeTongue", new Vector3(0, -0.008f, 0.045f), new Vector3(0.055f, 0.045f, 0.09f),
                shoeM, ankle, new Vector3(-18f, 0, 0), true);
            BoxR("ShoeToeCap", new Vector3(0, -0.052f, 0.185f), new Vector3(0.095f, 0.045f, 0.035f),
                accentM, ankle, new Vector3(10f, 0, 0), true);
            BoxR("ShoeHeelTab", new Vector3(0, -0.005f, -0.105f), new Vector3(0.035f, 0.055f, 0.014f),
                accentM, ankle, new Vector3(-12f, 0, 0), true);
            for (int i = 0; i < 4; i++)
            {
                float z = 0.020f + i * 0.032f;
                Seg("Lace", new Vector3(-0.034f, -0.006f - i * 0.004f, z),
                    new Vector3(0.034f, -0.006f - i * 0.004f, z + 0.016f), 0.0055f, darkM, ankle);
                Seg("LaceCross", new Vector3(0.034f, -0.006f - i * 0.004f, z),
                    new Vector3(-0.034f, -0.006f - i * 0.004f, z + 0.016f), 0.0055f, darkM, ankle);
            }
            foreach (var p in new[] { new Vector3(-0.035f, -0.095f, 0.165f), new Vector3(0.035f, -0.095f, 0.165f),
                                      new Vector3(-0.038f, -0.095f, 0.055f), new Vector3(0.038f, -0.095f, 0.055f),
                                      new Vector3(-0.035f, -0.095f, -0.060f), new Vector3(0.035f, -0.095f, -0.060f) })
            {
                var spike = MatLib.Cone("Spike", p, 0.011f, 0.028f, darkM, ankle);
                spike.transform.localRotation = Quaternion.Euler(180f, 0, 0);
                Detail(spike);
            }
            return hip;
        }

        void BuildPad(Transform knee, bool left, Material padM, Material accentM, Material darkM)
        {
            // Segmented pad: five vertical canes, horizontal rolls, knee
            // roll, top flap, instep cover, side wing, straps with buckles.
            // Keeper pads are slimmer for crouching/diving mobility.
            bool keeper = kitRole == PlayerKitRole.Keeper;
            float wf = keeper ? 0.80f : 1f;
            float side = left ? -1f : 1f;
            for (int i = -2; i <= 2; i++)
                BoxR("PadCane", new Vector3(i * 0.034f * wf, -0.20f, 0.072f - Mathf.Abs(i) * 0.008f),
                    new Vector3(0.034f * wf, 0.52f, 0.038f), padM, knee, new Vector3(0, i * -9f, 0));
            for (int i = 0; i < 4; i++)
            {
                float y = -0.03f - i * 0.11f;
                Seg("PadRoll", new Vector3(-0.078f * wf, y, 0.096f), new Vector3(0.078f * wf, y, 0.096f),
                    0.016f, padM, knee, false);
            }
            for (int i = 0; i < 6; i++)
                Seg("PadStitch", new Vector3(-0.070f * wf, -0.06f - i * 0.07f, 0.098f),
                    new Vector3(-0.045f * wf, -0.06f - i * 0.07f, 0.098f), 0.004f, accentM, knee);
            Ell("KneeRoll", new Vector3(0, 0.055f, 0.085f),
                new Vector3(0.165f * wf, 0.12f, 0.095f), padM, knee);
            Seg("KneeRollSeam", new Vector3(-0.07f * wf, 0.055f, 0.132f),
                new Vector3(0.07f * wf, 0.055f, 0.132f), 0.007f, accentM, knee);
            BoxR("PadTopFlap", new Vector3(0, 0.14f, 0.058f), new Vector3(0.15f * wf, 0.12f, 0.035f), padM, knee,
                new Vector3(-8f, 0, 0), true);
            BoxR("PadTopStripe", new Vector3(0, 0.185f, 0.072f), new Vector3(0.15f * wf, 0.028f, 0.012f),
                accentM, knee, new Vector3(-8f, 0, 0), true);
            // Instep/foot cover over the shoe front.
            BoxR("PadInstep", new Vector3(0, -0.475f, 0.085f), new Vector3(0.135f * wf, 0.16f, 0.035f),
                padM, knee, new Vector3(38f, 0, 0));
            BoxR("PadInstepStripe", new Vector3(0, -0.505f, 0.118f), new Vector3(0.135f * wf, 0.030f, 0.012f),
                accentM, knee, new Vector3(38f, 0, 0), true);
            // Outer side wing.
            BoxR("PadSideWing", new Vector3(side * 0.088f * wf, -0.20f, 0.035f),
                new Vector3(0.030f, 0.46f, 0.085f), padM, knee, new Vector3(0, side * 14f, 0), true);
            BoxR("PadLogo", new Vector3(0, -0.18f, 0.112f), new Vector3(0.062f, 0.062f, 0.010f), accentM, knee,
                Vector3.zero, true);
            AddText(teamMark, new Vector3(0, -0.18f, 0.122f), 0.026f, Color.white, knee);
            foreach (float y in new[] { -0.10f, -0.34f })
            {
                Seg("PadStrap", new Vector3(-0.085f * wf, y, 0.045f), new Vector3(-0.085f * wf, y, -0.075f), 0.012f, darkM, knee);
                Seg("PadStrap", new Vector3(0.085f * wf, y, 0.045f), new Vector3(0.085f * wf, y, -0.075f), 0.012f, darkM, knee);
                Seg("PadStrapBack", new Vector3(-0.085f * wf, y, -0.075f), new Vector3(0.085f * wf, y, -0.075f), 0.012f, darkM, knee);
                // Buckle on the outer side + loose strap end.
                BoxR("PadBuckle", new Vector3(side * 0.095f * wf, y, -0.01f),
                    new Vector3(0.018f, 0.042f, 0.055f), accentM, knee, Vector3.zero, true);
                Seg("PadStrapEnd", new Vector3(side * 0.095f * wf, y - 0.02f, -0.03f),
                    new Vector3(side * 0.10f * wf, y - 0.11f, -0.045f), 0.010f, darkM, knee);
            }
        }

        void BuildBat(Transform wrist, Material accentM, Material darkM)
        {
            Bat = new GameObject("Bat").transform;
            Bat.SetParent(wrist, false);
            Bat.localPosition = new Vector3(0, -0.10f, 0.035f);
            var wood = BatMat();
            var tapeM = MatLib.Get("BatEdgeTape", new Color(0.93f, 0.91f, 0.85f), 0.35f);
            // Blade with shaped shoulders, spine ridge, edges, toe guard.
            BoxR("BatBlade", new Vector3(0, -0.50f, 0), new Vector3(0.112f, 0.60f, 0.052f), wood, Bat, Vector3.zero);
            foreach (float sx in new[] { -1f, 1f })
            {
                // Shoulder taper from blade into the splice.
                BoxR("BatShoulder", new Vector3(sx * 0.038f, -0.185f, 0),
                    new Vector3(0.045f, 0.11f, 0.048f), wood, Bat, new Vector3(0, 0, sx * 22f), true);
                // Face edge-tape strip.
                BoxR("BatEdgeTape", new Vector3(sx * 0.052f, -0.50f, 0.028f),
                    new Vector3(0.009f, 0.56f, 0.006f), tapeM, Bat, Vector3.zero, true);
            }
            BoxR("BatToe", new Vector3(0, -0.815f, 0.002f), new Vector3(0.104f, 0.045f, 0.046f),
                MatLib.Get("BatToeGuard", new Color(0.16f, 0.14f, 0.12f), 0.4f), Bat, Vector3.zero, true);
            BoxR("BatToeFront", new Vector3(0, -0.795f, 0.028f), new Vector3(0.100f, 0.055f, 0.008f),
                MatLib.Get("BatToeGuard", new Color(0.16f, 0.14f, 0.12f), 0.4f), Bat, Vector3.zero, true);
            // Tapered spine ridge down the back.
            Seg("BatSpine", new Vector3(0, -0.24f, -0.040f), new Vector3(0, -0.52f, -0.042f), 0.019f, wood, Bat, false);
            Seg("BatSpineLow", new Vector3(0, -0.52f, -0.042f), new Vector3(0, -0.78f, -0.030f), 0.013f, wood, Bat);
            Seg("BatEdgeL", new Vector3(-0.058f, -0.24f, 0), new Vector3(-0.054f, -0.79f, 0), 0.010f, wood, Bat);
            Seg("BatEdgeR", new Vector3(0.058f, -0.24f, 0), new Vector3(0.054f, -0.79f, 0), 0.010f, wood, Bat);
            // (Maker mark is printed in the sticker texture itself.)
            // Splice V-insert, handle, textured grip rings and knob.
            BoxR("BatSplice", new Vector3(0, -0.185f, 0), new Vector3(0.055f, 0.10f, 0.045f), wood, Bat, Vector3.zero, true);
            BoxR("BatSpliceV", new Vector3(0, -0.225f, 0.026f), new Vector3(0.030f, 0.075f, 0.008f),
                accentM, Bat, Vector3.zero, true);
            MatLib.Cyl("BatHandle", new Vector3(0, -0.035f, 0), 0.017f, 0.31f, darkM, Bat);
            for (int i = 0; i < 7; i++)
            {
                var ring = MatLib.Torus("GripRing", new Vector3(0, -0.160f + i * 0.040f, 0),
                    0.0185f, 0.005f, i % 3 == 0 ? accentM : darkM, Bat);
                ring.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                Detail(ring);
            }
            Ell("BatKnob", new Vector3(0, 0.125f, 0), new Vector3(0.055f, 0.035f, 0.055f), darkM, Bat, true);
            var knobCap = MatLib.Cyl("BatKnobCap", new Vector3(0, 0.145f, 0), 0.020f, 0.012f, accentM, Bat);
            Detail(knobCap);
        }

        void ApplyPose(PoseDef pose, bool mirror)
        {
            // v2.1.0 weight shift: hips drift toward the loaded side as
            // the torso rotates, shoulders counter-roll a touch, and the
            // head stabilises against torso yaw (eyes stay on the ball).
            float yaw = Mathf.Sin(pose.TorsoY * Mathf.Deg2Rad);
            pose.HipsPos.x += yaw * 0.028f;
            pose.TorsoZ += yaw * -3.5f;
            pose.HeadY -= pose.TorsoY * 0.16f;
            target = mirror ? pose.Mirrored() : pose;
        }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        /// v2.1.0 animation easing (pure, unit-tested): smootherstep has
        /// zero velocity AND acceleration at both ends, so key poses
        /// settle instead of snapping; anticipation eases in slow then
        /// releases fast into contact; follow-through decelerates long.
        public static float EaseInOut(float t)
        { t = Mathf.Clamp01(t); return t * t * t * (t * (t * 6f - 15f) + 10f); }
        public static float EaseAnticipation(float t)
        { t = Mathf.Clamp01(t); return t * t * (2.2f - 1.2f * t); }
        public static float EaseFollowThrough(float t)
        { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        /// v3.1.0 contact timing per shot (pure, unit-tested): defensive
        /// shots meet the ball late with soft hands, horizontal-bat shots
        /// contact earlier, drives in between. Bowling/throw release use
        /// their own values via KeyBlend's contactAt parameter.
        public static float ContactPhase(int shot)
        {
            switch (shot)
            {
                case 0: case 8: return 0.74f;   // front/back defence: late, soft
                case 3: case 9: return 0.60f;   // pull/hook: early, in front
                case 2: case 5: return 0.64f;   // cut/late cut
                case 4: return 0.66f;           // sweep
                case 7: return 0.70f;           // loft: let it come, swing up
                default: return 0.68f;          // drives
            }
        }
        /// Anticipation dip curve: 0 at start/contact, peaks mid-load.
        public static float AnticipationDip(float phase, float contactAt)
        {
            float load = Mathf.Clamp01(phase / Mathf.Max(0.1f, contactAt));
            return Mathf.Sin(load * Mathf.PI) * (1f - load * 0.35f);
        }
        static PoseDef KeyBlend(PoseDef a, PoseDef b, PoseDef c, PoseDef d, float p)
        { return KeyBlend(a, b, c, d, p, 0.68f); }
        static PoseDef KeyBlend(PoseDef a, PoseDef b, PoseDef c, PoseDef d, float p, float contactAt)
        {
            // a->b anticipation (load), b->c strike/release (fast middle),
            // c->d follow-through (long decelerating settle).
            float loadEnd = Mathf.Max(0.15f, contactAt - 0.33f);
            if (p < loadEnd) return PoseDef.Lerp(a, b, EaseInOut(p / loadEnd));
            if (p < contactAt) return PoseDef.Lerp(b, c, EaseAnticipation((p - loadEnd) / (contactAt - loadEnd)));
            return PoseDef.Lerp(c, d, EaseFollowThrough((p - contactAt) / (1f - contactAt)));
        }

        public void Idle(float t)
        {
            var p = PoseDef.Base();
            float breath = Mathf.Sin(t * 1.7f + (identity != null ? identity.shirtNumber : 0));
            p.TorsoX = 4 + breath * 1.4f;
            p.HipsPos = new Vector3(Mathf.Sin(t * 0.55f) * 0.018f, 0.96f + breath * 0.004f, 0);
            p.ArmLX = -8 + breath * 2f; p.ArmRX = -8 - breath * 2f;
            p.ArmLZ = 9 + breath * 1.6f; p.ArmRZ = -9 - breath * 1.6f;
            p.TorsoZ = Mathf.Sin(t * 0.55f) * 1.8f; // weight rocking foot to foot
            p.HeadY = Mathf.Sin(t * 0.42f) * 9f;
            ApplyPose(p, false);
        }
        public void FieldReady(float t)
        {
            var p = PoseDef.Base();
            float creep = Mathf.Sin(t * 2.3f);
            p.HipsPos = new Vector3(creep * 0.025f, 0.79f, 0.02f);
            p.TorsoX = 27; p.HeadX = -16;
            p.ArmLX = -48 + creep * 5f; p.ArmLZ = 18; p.ArmRX = -48 - creep * 5f; p.ArmRZ = -18;
            p.ForeLX = -28; p.ForeRX = -28; p.WristLX = -18; p.WristRX = -18;
            p.LegLX = -28; p.LegLZ = 10; p.LegRX = 12; p.LegRZ = -10;
            p.KneeL = 48; p.KneeR = 34; p.AnkleL = -18; p.AnkleR = -10;
            ApplyPose(p, false);
        }
        public void KeeperCrouch(float t)
        {
            var p = PoseDef.Base();
            float sway = Mathf.Sin(t * 2.7f);
            float bounce = Mathf.Abs(Mathf.Sin(t * 5.4f));
            p.HipsPos = new Vector3(sway * 0.035f, 0.60f + bounce * 0.035f, -0.04f);
            p.TorsoZ = sway * 4f;
            p.TorsoX = 42; p.HeadX = -27;
            p.ArmLX = -58 + sway * 4f; p.ArmLZ = 13; p.ArmRX = -58 - sway * 4f; p.ArmRZ = -13;
            p.ForeLX = -22; p.ForeRX = -22; p.WristLX = -24; p.WristRX = -24;
            p.LegLX = -58; p.LegLZ = 17; p.LegRX = -58; p.LegRZ = -17;
            p.KneeL = 88; p.KneeR = 88; p.AnkleL = -28; p.AnkleR = -28;
            ApplyPose(p, false);
        }
        /// Taking guard: bat taps the crease, looks around the field,
        /// settles — used between balls / new batter arrival.
        public void TakingGuard(float t)
        {
            var p = StancePose(t);
            float tap = Mathf.Abs(Mathf.Sin(t * 4.2f));
            p.HipsPos.y = 0.88f + tap * 0.012f;
            p.TorsoX = 16; p.TorsoY = -26 + Mathf.Sin(t * 0.9f) * 14f;
            p.HeadY = 30 + Mathf.Sin(t * 0.9f) * 26f; p.HeadX = -6;
            p.ArmRX = -48 - tap * 14f; p.BatEuler = new Vector3(-14 - tap * 16f, -10, 8);
            ApplyPose(p, LeftHandBat);
        }
        /// Keeper standing up to the stumps (spin): upright, gloves
        /// together at waist height, weight on toes.
        public void KeeperStandUp(float t)
        {
            var p = PoseDef.Base();
            float sway = Mathf.Sin(t * 2.2f);
            p.HipsPos = new Vector3(sway * 0.02f, 0.80f, 0.02f);
            p.TorsoX = 24; p.HeadX = -14;
            p.ArmLX = -44 + sway * 3f; p.ArmLZ = 10; p.ArmRX = -44 - sway * 3f; p.ArmRZ = -10;
            p.ForeLX = -34; p.ForeRX = -34; p.WristLX = -20; p.WristRX = -20;
            p.LegLX = -26; p.LegLZ = 9; p.LegRX = -20; p.LegRZ = -9;
            p.KneeL = 42; p.KneeR = 38; p.AnkleL = -14; p.AnkleR = -14;
            ApplyPose(p, false);
        }
        public void KeeperTake() { KeeperTake(0f); }
        public void KeeperTake(float dir)
        {
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(dir * 0.10f, 0.74f, 0.03f);
            p.TorsoX = 30; p.TorsoY = dir * 18f; p.HeadX = -18; p.HeadY = dir * 12f;
            p.ArmLX = -82; p.ArmLZ = 8 - dir * 12f; p.ArmRX = -82; p.ArmRZ = -8 - dir * 12f;
            p.ForeLX = -10; p.ForeRX = -10; p.WristLX = -28; p.WristRX = -28;
            p.LegLX = -38; p.LegLZ = 13; p.LegRX = -30; p.LegRZ = -13;
            p.KneeL = 58; p.KneeR = 50;
            ApplyPose(p, false);
        }
        public void KeeperDive(float dir, float phase)
        {
            float s = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            var p = PoseDef.Base();
            p.BodyPos = new Vector3(dir * 0.55f * s, -0.22f * s, 0.08f * s);
            p.BodyEuler = new Vector3(18f * s, dir * 12f * s, dir * -58f * s);
            p.HipsPos = new Vector3(0, 0.72f, 0);
            p.TorsoX = 24; p.ArmLX = -105; p.ArmLZ = 22 - dir * 28f;
            p.ArmRX = -105; p.ArmRZ = -22 - dir * 28f;
            p.ForeLX = -8; p.ForeRX = -8;
            p.LegLX = -18; p.LegLZ = 18; p.LegRX = 24; p.LegRZ = -14;
            p.KneeL = 42; p.KneeR = 58;
            ApplyPose(p, false);
        }
        public void SlipCatch(float phase)
        {
            float s = Smooth(phase);
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(-0.08f * s, Mathf.Lerp(0.78f, 0.66f, s), 0.04f * s);
            p.TorsoX = Mathf.Lerp(28, 38, s); p.TorsoY = -18f * s; p.HeadX = -18;
            p.ArmLX = Mathf.Lerp(-46, -88, s); p.ArmLZ = Mathf.Lerp(16, 4, s);
            p.ArmRX = Mathf.Lerp(-46, -88, s); p.ArmRZ = Mathf.Lerp(-16, -4, s);
            p.ForeLX = -18; p.ForeRX = -18; p.WristLX = -26; p.WristRX = -26;
            p.LegLX = -34; p.LegLZ = 12; p.LegRX = 8; p.LegRZ = -12;
            p.KneeL = 58; p.KneeR = 42;
            ApplyPose(p, false);
        }

        PoseDef StancePose(float t)
        {
            var p = PoseDef.Base();
            float tap = Mathf.Sin(t * 3.4f);
            float trigger = Mathf.Sin(t * 1.15f) * 0.5f + 0.5f;
            p.HipsPos = new Vector3(0, 0.86f + tap * 0.006f, -0.03f - trigger * 0.035f);
            p.TorsoX = 24; p.TorsoY = -42; p.TorsoZ = -4; p.HeadX = -13; p.HeadY = 34;
            p.ArmLX = -42; p.ArmLZ = 30; p.ArmRX = -58 + tap * 5f; p.ArmRZ = -8;
            p.ForeLX = -48; p.ForeRX = -62; p.WristLX = -18; p.WristRX = -24;
            p.LegLX = -18; p.LegLZ = 7; p.LegRX = 12; p.LegRZ = -7;
            p.KneeL = 30; p.KneeR = 25; p.AnkleL = -12; p.AnkleR = -8;
            p.BatEuler = new Vector3(-18 + tap * 7f, -12, 10);
            p.BodyEuler = new Vector3(0, -8f - trigger * 5f, 0); // hips part-open
            return p;
        }
        public void BattingStance(float t) { ApplyPose(StancePose(t), LeftHandBat); }
        public void Leave(float t)
        {
            var p = StancePose(t);
            float sway = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            p.HipsPos += new Vector3(0.10f * sway, 0.025f * sway, 0.10f * sway);
            p.TorsoX = 12; p.TorsoY = -30; p.HeadY = 24;
            p.ArmLX = -118; p.ArmLZ = 22; p.ArmRX = -126; p.ArmRZ = -4;
            p.ForeLX = -18; p.ForeRX = -12;
            p.BatEuler = new Vector3(-150, -8, 8);
            ApplyPose(p, LeftHandBat);
        }
        public void DuckSway(float phase)
        {
            float s = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            var p = StancePose(phase * 2f);
            p.HipsPos = new Vector3(0.16f * s, 0.86f - 0.34f * s, 0.08f * s);
            p.BodyEuler = new Vector3(0, 0, -18f * s);
            p.TorsoX = 38; p.TorsoY = -28; p.HeadX = 8; p.HeadY = 20;
            p.ArmLX = -96; p.ArmLZ = 34; p.ArmRX = -104; p.ArmRZ = 6;
            p.ForeLX = -30; p.ForeRX = -22;
            p.LegLX = -42; p.LegRX = 18; p.KneeL = 72; p.KneeR = 48;
            p.BatEuler = new Vector3(-132, 10, 24);
            ApplyPose(p, LeftHandBat);
        }
        public static Vector3 FootworkOffset(int shot)
        {
            switch (shot)
            {
                case 1: case 6: case 7: return new Vector3(0, 0, -0.55f);
                case 4: return new Vector3(0.15f, 0, -0.45f);
                case 2: case 3: case 5: case 9: return new Vector3(0, 0, 0.38f);
                case 8: return new Vector3(0, 0, 0.30f);
                default: return new Vector3(0, 0, -0.18f);
            }
        }
        public void BattingSwing(float phase, int shot, float dirSign)
        {
            float p = Mathf.Clamp01(phase);
            var stance = StancePose(phase * 3f);
            var back = stance; var contact = stance; var follow = stance;
            float dir = dirSign == 0 ? -1f : Mathf.Sign(dirSign);
            // Backlift: hands rise, wrists cock, weight loads.
            back.HipsPos = new Vector3(0, 0.88f, 0.015f);
            back.TorsoX = 18; back.TorsoY = -52;
            back.ArmLX = -78; back.ArmLZ = 34; back.ArmRX = -92; back.ArmRZ = -2;
            back.ForeLX = -62; back.ForeRX = -74; back.WristLX = -34; back.WristRX = -42;
            back.BatEuler = new Vector3(-118, -18, 16);
            back.BodyEuler = new Vector3(0, -16f, 0); // hip-shoulder separation
            back.HeadY = 40; // head still, eyes level through the backlift
            switch (shot)
            {
                case 0: // Front-foot defence: bat and pad together, soft hands.
                    contact.HipsPos = new Vector3(0, 0.80f, -0.10f); contact.TorsoX = 34; contact.TorsoY = -34;
                    contact.ArmLX = -58; contact.ArmLZ = 24; contact.ArmRX = -66; contact.ArmRZ = -6;
                    contact.ForeLX = -38; contact.ForeRX = -42; contact.LegLX = -34; contact.KneeL = 48;
                    contact.BatEuler = new Vector3(-28, -4, 2);
                    follow = contact; follow.TorsoX = 30; follow.BatEuler = new Vector3(-42, -6, 4);
                    break;
                case 1: // Straight/cover drive: high elbow, full follow-through.
                    contact.HipsPos = new Vector3(0, 0.82f, -0.12f); contact.TorsoX = 28; contact.TorsoY = -18;
                    contact.ArmLX = -88; contact.ArmLZ = 18; contact.ArmRX = -76; contact.ArmRZ = -12;
                    contact.ForeLX = -22; contact.ForeRX = -48; contact.LegLX = -38; contact.KneeL = 52; contact.LegRX = 22;
                    contact.BatEuler = new Vector3(-72, -10, 4);
                    follow.TorsoX = 10; follow.TorsoY = 28; follow.ArmLX = -142; follow.ArmLZ = 28;
                    follow.ArmRX = -128; follow.ArmRZ = -28; follow.ForeLX = -28; follow.ForeRX = -64;
                    follow.LegRX = 34; follow.KneeR = 42; follow.BatEuler = new Vector3(-168, 18, 28);
                    break;
                case 2: // Cut: back foot, horizontal bat, wrists roll.
                    back.ArmLX = -104; back.ArmLZ = 48; back.BatEuler = new Vector3(-96, -52, 58);
                    contact.HipsPos = new Vector3(-0.05f, 0.84f, 0.08f); contact.TorsoX = 16; contact.TorsoY = -68;
                    contact.ArmLX = -96; contact.ArmLZ = 58; contact.ArmRX = -88; contact.ArmRZ = 18;
                    contact.ForeLX = -14; contact.ForeRX = -34; contact.LegLX = -8; contact.LegRX = 28; contact.KneeR = 44;
                    contact.BatEuler = new Vector3(-82, -78, 82);
                    follow.TorsoY = -18; follow.ArmLX = -118; follow.ArmLZ = -18; follow.ArmRX = -104; follow.ArmRZ = -52;
                    follow.BatEuler = new Vector3(-118, 28, 112);
                    break;
                case 3: // Pull/hook: swivel, bat around head height.
                    back.ArmLX = -112; back.ArmLZ = 42; back.BatEuler = new Vector3(-128, -34, 52);
                    contact.HipsPos = new Vector3(0.04f, 0.90f, 0.07f); contact.TorsoX = 8; contact.TorsoY = 18;
                    contact.ArmLX = -104; contact.ArmLZ = -8; contact.ArmRX = -96; contact.ArmRZ = -48;
                    contact.ForeLX = -24; contact.ForeRX = -38; contact.LegLX = -24; contact.KneeL = 38;
                    contact.LegRX = 18; contact.KneeR = 30; contact.BatEuler = new Vector3(-104, 54, 96);
                    follow.TorsoY = 58; follow.ArmLX = -128; follow.ArmLZ = -52; follow.ArmRX = -116; follow.ArmRZ = -76;
                    follow.LegLX = -38; follow.KneeL = 58; follow.BatEuler = new Vector3(-142, 92, 128);
                    break;
                case 4: // Sweep: kneel, head over ball, bat horizontal low.
                    back.HipsPos = new Vector3(0, 0.72f, -0.05f); back.TorsoX = 34; back.BatEuler = new Vector3(-72, -28, 48);
                    contact.HipsPos = new Vector3(0.08f, 0.55f, -0.08f); contact.TorsoX = 44; contact.TorsoY = 8;
                    contact.HeadX = -24; contact.ArmLX = -72; contact.ArmLZ = 28; contact.ArmRX = -64; contact.ArmRZ = -34;
                    contact.ForeLX = -18; contact.ForeRX = -28; contact.LegLX = -72; contact.KneeL = 104;
                    contact.LegRX = 34; contact.KneeR = 72; contact.BatEuler = new Vector3(-38, 58, 88);
                    follow.HipsPos = new Vector3(0.10f, 0.58f, -0.04f); follow.TorsoX = 36; follow.TorsoY = 48;
                    follow.ArmLX = -104; follow.ArmLZ = -24; follow.ArmRX = -92; follow.ArmRZ = -64;
                    follow.BatEuler = new Vector3(-86, 96, 118);
                    break;
                case 5: // Late cut: wait, open face, steer to third man.
                    back.ArmLX = -88; back.ArmLZ = 44; back.BatEuler = new Vector3(-84, -46, 42);
                    contact.HipsPos = new Vector3(-0.03f, 0.85f, 0.06f); contact.TorsoX = 18; contact.TorsoY = -58;
                    contact.ArmLX = -78; contact.ArmLZ = 52; contact.ArmRX = -70; contact.ArmRZ = 24;
                    contact.ForeLX = -28; contact.ForeRX = -44; contact.WristLX = -42; contact.WristRX = -36;
                    contact.LegRX = 26; contact.KneeR = 46; contact.BatEuler = new Vector3(-52, -88, 64);
                    follow.TorsoY = -34; follow.ArmLX = -92; follow.ArmLZ = 12; follow.ArmRX = -84; follow.ArmRZ = -18;
                    follow.BatEuler = new Vector3(-76, -42, 88);
                    break;
                case 6: // On-drive: front foot, wrists through mid-on.
                    contact.HipsPos = new Vector3(0.03f, 0.82f, -0.12f); contact.TorsoX = 27; contact.TorsoY = 2;
                    contact.ArmLX = -82; contact.ArmLZ = 8; contact.ArmRX = -72; contact.ArmRZ = -24;
                    contact.ForeLX = -30; contact.ForeRX = -52; contact.LegLX = -38; contact.KneeL = 52; contact.LegRX = 22;
                    contact.BatEuler = new Vector3(-68, 24, -8);
                    follow.TorsoX = 12; follow.TorsoY = 44; follow.ArmLX = -132; follow.ArmLZ = -8;
                    follow.ArmRX = -120; follow.ArmRZ = -54; follow.BatEuler = new Vector3(-158, 58, -24);
                    break;
                case 8: // Back-foot defence: rock back, bat close to body,
                        // soft hands dropping the ball dead at the feet.
                    back.ArmLX = -66; back.ArmLZ = 26; back.BatEuler = new Vector3(-92, -10, 10);
                    contact.HipsPos = new Vector3(0.02f, 0.84f, 0.10f); contact.TorsoX = 22; contact.TorsoY = -30;
                    contact.HeadX = -8; contact.HeadY = 30;
                    contact.ArmLX = -52; contact.ArmLZ = 18; contact.ArmRX = -60; contact.ArmRZ = -10;
                    contact.ForeLX = -46; contact.ForeRX = -52;
                    contact.LegLX = -10; contact.KneeL = 24; contact.LegRX = 26; contact.KneeR = 40;
                    contact.BatEuler = new Vector3(-34, -6, 6);
                    follow = contact; follow.TorsoX = 18; follow.BatEuler = new Vector3(-48, -8, 8);
                    break;
                case 9: // Hook: higher than the pull, head inside the line,
                        // wrists roll to keep it down, finer to fine leg.
                    back.ArmLX = -124; back.ArmLZ = 36; back.BatEuler = new Vector3(-142, -28, 64);
                    contact.HipsPos = new Vector3(-0.06f, 0.92f, 0.08f); contact.TorsoX = 2; contact.TorsoY = 26;
                    contact.HeadX = 6; contact.HeadY = 18;
                    contact.ArmLX = -118; contact.ArmLZ = -16; contact.ArmRX = -108; contact.ArmRZ = -56;
                    contact.ForeLX = -30; contact.ForeRX = -44; contact.WristLX = -38; contact.WristRX = -30;
                    contact.LegLX = -18; contact.KneeL = 30; contact.LegRX = 24; contact.KneeR = 36;
                    contact.BatEuler = new Vector3(-116, 66, 108);
                    follow.TorsoY = 72; follow.ArmLX = -140; follow.ArmLZ = -60;
                    follow.ArmRX = -128; follow.ArmRZ = -84;
                    follow.LegLX = -44; follow.KneeL = 64; follow.BatEuler = new Vector3(-154, 104, 140);
                    break;
                default: // Loft: big backlift, vertical bat, held pose.
                    back.ArmLX = -104; back.ArmLZ = 38; back.ArmRX = -116; back.ArmRZ = 4;
                    back.BatEuler = new Vector3(-146, -14, 12);
                    contact.HipsPos = new Vector3(0, 0.86f, -0.12f); contact.TorsoX = 20; contact.TorsoY = -8 + dir * 8f;
                    contact.ArmLX = -104; contact.ArmLZ = 16; contact.ArmRX = -96; contact.ArmRZ = -18;
                    contact.ForeLX = -18; contact.ForeRX = -36; contact.LegLX = -36; contact.KneeL = 48; contact.LegRX = 28;
                    contact.BatEuler = new Vector3(-104, dir * 10f, 2);
                    follow.HipsPos = new Vector3(0, 0.92f, -0.06f); follow.TorsoX = -4; follow.TorsoY = 34;
                    follow.ArmLX = -166; follow.ArmLZ = 24; follow.ArmRX = -154; follow.ArmRZ = -30;
                    follow.ForeLX = -24; follow.ForeRX = -48; follow.LegRX = 42; follow.KneeR = 58;
                    follow.BatEuler = new Vector3(-188, 24, 18);
                    break;
            }
            float contactAt = ContactPhase(shot);
            var pose = KeyBlend(stance, back, contact, follow, p, contactAt);
            // Anticipation: hips sink + extra coil while loading, released
            // into contact; head stays level (counter the torso coil).
            float dip = AnticipationDip(p, contactAt);
            pose.HipsPos.y -= dip * 0.035f;
            pose.TorsoY -= dip * 7f;
            pose.HeadY += dip * 5f;
            ApplyPose(pose, LeftHandBat);
        }

        public void BowlingRunup(float dt, bool spin, float speed01 = 1f)
        {
            runPhase += dt * (spin ? 6.2f : 8.6f) * Mathf.Clamp(speed01, 0.4f, 1.3f);
            float s = Mathf.Sin(runPhase), c = Mathf.Cos(runPhase);
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(c * 0.02f, 0.94f + Mathf.Abs(s) * 0.055f, 0);
            p.TorsoX = spin ? 12 : 17; p.TorsoY = s * 11f; p.TorsoZ = c * 4.5f;
            p.HeadX = -9; p.HeadY = -s * 4f;
            p.ArmLX = s * 58f; p.ArmLZ = 12f - s * 5f; p.ArmRX = -s * 58f; p.ArmRZ = -12f - s * 5f;
            p.ForeLX = -62 - c * 18f; p.ForeRX = -62 + c * 18f;
            p.LegLX = s * 62f; p.LegRX = -s * 62f;
            p.KneeL = 48 + Mathf.Max(0, -c) * 62f; p.KneeR = 48 + Mathf.Max(0, c) * 62f;
            p.AnkleL = -18 + s * 18f; p.AnkleR = -18 - s * 18f;
            ApplyPose(p, LeftArmBowl);
        }
        public void BowlingAction(float phase) { BowlingAction(phase, false); }
        public void BowlingAction(float phase, bool spin)
        {
            float p = Mathf.Clamp01(phase);
            var gather = PoseDef.Base();
            gather.HipsPos = new Vector3(0, 1.02f, 0); gather.TorsoX = 6; gather.TorsoY = -34;
            gather.ArmLX = -142; gather.ArmLZ = 24; gather.ArmRX = -96; gather.ArmRZ = -34;
            gather.ForeLX = -34; gather.ForeRX = -88; gather.WristRX = -36;
            gather.LegLX = -48; gather.KneeL = 66; gather.LegRX = 34; gather.KneeR = 52;
            gather.BodyEuler = new Vector3(0, -22f, spin ? 4f : -6f); // coiled hips
            gather.HipsPos = new Vector3(0, spin ? 0.98f : 1.04f, 0.03f); // jump gather
            var release = PoseDef.Base();
            release.HipsPos = new Vector3(0, spin ? 0.94f : 1.00f, -0.04f);
            release.TorsoX = spin ? 18 : 14; release.TorsoY = spin ? 18 : 6; release.TorsoZ = spin ? 8 : -6;
            release.HeadX = -8;
            release.ArmLX = -58; release.ArmLZ = 42;
            release.ArmRX = spin ? -148 : -176; release.ArmRZ = spin ? -24 : -8;
            release.ForeLX = -52; release.ForeRX = spin ? -42 : -6; release.WristRX = spin ? -58 : -18;
            release.LegLX = -42; release.KneeL = spin ? 42 : 18; release.LegRX = 38; release.KneeR = 58;
            var follow = PoseDef.Base();
            follow.HipsPos = new Vector3(0.04f, 0.80f, -0.10f);
            follow.TorsoX = 42; follow.TorsoY = 34; follow.HeadX = -18;
            follow.ArmLX = -28; follow.ArmLZ = 34; follow.ArmRX = 52; follow.ArmRZ = -42;
            follow.ForeLX = -44; follow.ForeRX = -28;
            follow.LegLX = -30; follow.KneeL = 48; follow.LegRX = -58; follow.KneeR = 76;
            follow.BodyEuler = new Vector3(0, 26f, -8f); // hips whip through
            follow.ArmLZ = 20; // front arm tucked after the pull-down
            var start = PoseDef.Base();
            start.TorsoX = 14; start.TorsoY = -18; start.ArmLX = -70; start.ArmRX = -70;
            start.ForeLX = -70; start.ForeRX = -70; start.LegLX = -34; start.LegRX = 24;
            var bowlPose = KeyBlend(start, gather, release, follow, p, spin ? 0.66f : 0.62f);
            bowlPose.HipsPos.y -= AnticipationDip(p, spin ? 0.66f : 0.62f) * 0.03f;
            ApplyPose(bowlPose, LeftArmBowl);
        }
        public void RunCycle(float dt, float speed01 = 1f)
        {
            runPhase += dt * (7f + 5f * Mathf.Clamp01(speed01));
            float s = Mathf.Sin(runPhase), c = Mathf.Cos(runPhase);
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(c * 0.022f, 0.94f + Mathf.Abs(Mathf.Sin(runPhase)) * 0.07f, 0);
            p.TorsoX = 11f + Mathf.Clamp01(speed01) * 7f; p.TorsoY = s * 10f; p.TorsoZ = c * 4f;
            p.HeadX = -8; p.HeadY = -s * 4f; // head steady against shoulder swing
            p.ArmLX = s * 56f; p.ArmLZ = 11f - s * 5f; p.ArmRX = -s * 56f; p.ArmRZ = -11f - s * 5f;
            p.ForeLX = -58 - c * 22f; p.ForeRX = -58 + c * 22f;
            p.LegLX = s * 60f; p.LegRX = -s * 60f;
            p.KneeL = 46 + Mathf.Max(0, -c) * 58f; p.KneeR = 46 + Mathf.Max(0, c) * 58f;
            p.AnkleL = -16 + s * 20f; p.AnkleR = -16 - s * 20f;
            ApplyPose(p, false);
        }
        public void WalkCycle(float dt, bool carryBat = false)
        {
            walkPhase += dt * 5.2f;
            float s = Mathf.Sin(walkPhase), c = Mathf.Cos(walkPhase);
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(Mathf.Sin(walkPhase) * 0.018f, 0.95f + Mathf.Abs(c) * 0.025f, 0);
            p.TorsoX = 7; p.TorsoY = s * 6f; p.HeadY = Mathf.Sin(walkPhase * 0.37f) * 8f;
            p.ArmLX = s * 34f; p.ArmRX = carryBat ? -18 : -s * 34f;
            p.ForeLX = -28 - c * 10f; p.ForeRX = carryBat ? -34 : -28 + c * 10f;
            p.LegLX = s * 38f; p.LegRX = -s * 38f;
            p.KneeL = 24 + Mathf.Max(0, -c) * 38f; p.KneeR = 24 + Mathf.Max(0, c) * 38f;
            p.BatEuler = new Vector3(-64, 8, 72);
            ApplyPose(p, carryBat && LeftHandBat);
        }
        public void RunBetweenWickets(float dt, float turnLean = 0f)
        {
            runPhase += dt * 10.5f;
            float s = Mathf.Sin(runPhase), c = Mathf.Cos(runPhase);
            var p = PoseDef.Base();
            p.BodyEuler = new Vector3(0, 0, turnLean * 14f);
            p.HipsPos = new Vector3(0, 0.93f + Mathf.Abs(s) * 0.075f, 0);
            p.TorsoX = 18; p.TorsoY = s * 10f; p.HeadX = -10;
            p.ArmLX = s * 48f; p.ArmLZ = 14; p.ArmRX = -24; p.ArmRZ = -20;
            p.ForeLX = -64 - c * 18f; p.ForeRX = -42;
            p.LegLX = s * 66f; p.LegRX = -s * 66f;
            p.KneeL = 52 + Mathf.Max(0, -c) * 64f; p.KneeR = 52 + Mathf.Max(0, c) * 64f;
            p.BatEuler = new Vector3(-58, 12, 82);
            ApplyPose(p, LeftHandBat);
        }
        public void DiveCrease(float phase)
        {
            float s = Smooth(phase);
            var p = PoseDef.Base();
            p.BodyPos = new Vector3(0, -0.38f * s, 0.35f * s);
            p.BodyEuler = new Vector3(58f * s, 0, 8f * s);
            p.HipsPos = new Vector3(0, 0.82f, 0);
            p.TorsoX = 34; p.HeadX = -24;
            p.ArmLX = -112; p.ArmLZ = 28; p.ArmRX = -128; p.ArmRZ = -8;
            p.ForeLX = -24; p.ForeRX = -8;
            p.LegLX = 42; p.LegRX = 58; p.KneeL = 52; p.KneeR = 72;
            p.BatEuler = new Vector3(-96, 0, 4);
            ApplyPose(p, LeftHandBat);
        }
        public void FieldPickup(float phase)
        {
            float s = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(0, 0.96f - 0.34f * s, 0.08f * s);
            p.TorsoX = 12 + 48f * s; p.TorsoY = -14f * s; p.HeadX = -18f * s;
            p.ArmLX = -28 - 58f * s; p.ArmLZ = 24; p.ArmRX = -18 - 78f * s; p.ArmRZ = -12;
            p.ForeLX = -36; p.ForeRX = -12;
            p.LegLX = -36 * s; p.LegRX = 24 * s; p.KneeL = 18 + 58f * s; p.KneeR = 18 + 42f * s;
            ApplyPose(p, false);
        }
        public void ThrowAction(float phase)
        {
            float p = Mathf.Clamp01(phase);
            var wind = PoseDef.Base();
            wind.TorsoX = 10; wind.TorsoY = -42; wind.ArmLX = -72; wind.ArmLZ = 38;
            wind.ArmRX = -148; wind.ArmRZ = -48; wind.ForeLX = -42; wind.ForeRX = -82;
            wind.LegLX = -34; wind.KneeL = 42; wind.LegRX = 28; wind.KneeR = 48;
            var release = PoseDef.Base();
            release.HipsPos = new Vector3(0, 0.92f, -0.04f); release.TorsoX = 24; release.TorsoY = 18;
            release.ArmLX = -38; release.ArmLZ = 44; release.ArmRX = -116; release.ArmRZ = -18;
            release.ForeLX = -48; release.ForeRX = -18; release.LegLX = -42; release.KneeL = 54;
            release.LegRX = 36; release.KneeR = 62;
            var follow = PoseDef.Base();
            follow.HipsPos = new Vector3(0, 0.84f, -0.08f); follow.TorsoX = 40; follow.TorsoY = 38;
            follow.ArmLX = -24; follow.ArmLZ = 30; follow.ArmRX = 44; follow.ArmRZ = -46;
            follow.ForeLX = -40; follow.ForeRX = -30; follow.LegLX = -28; follow.KneeL = 48;
            follow.LegRX = -46; follow.KneeR = 70;
            var gather = PoseDef.Base();
            gather.HipsPos = new Vector3(0, 0.86f, 0.02f); gather.TorsoX = 22;
            gather.LegLX = -26; gather.KneeL = 44; gather.LegRX = 18; gather.KneeR = 40;
            ApplyPose(KeyBlend(gather, wind, release, follow, p, 0.64f), LeftHandBat);
        }
        public void DiveCatch(float phase) { DiveCatch(phase, 1f); }
        public void DiveCatch(float phase, float dir)
        {
            float s = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            var p = PoseDef.Base();
            p.BodyPos = new Vector3(dir * 0.42f * s, -0.30f * s, 0.16f * s);
            p.BodyEuler = new Vector3(34f * s, dir * 14f * s, dir * -42f * s);
            p.HipsPos = new Vector3(0, 0.82f, 0);
            p.TorsoX = 28; p.HeadX = -16;
            p.ArmLX = -126; p.ArmLZ = 18 - dir * 18f; p.ArmRX = -126; p.ArmRZ = -18 - dir * 18f;
            p.ForeLX = -10; p.ForeRX = -10;
            p.LegLX = 30; p.LegLZ = 16; p.LegRX = 48; p.LegRZ = -12;
            p.KneeL = 48; p.KneeR = 66;
            ApplyPose(p, false);
        }
        public void Appeal(float t)
        {
            var p = PoseDef.Base();
            float j = Mathf.Abs(Mathf.Sin(t * 6f));
            p.HipsPos = new Vector3(0, 0.96f + j * 0.07f, 0);
            p.TorsoX = -5; p.HeadX = -8;
            p.ArmLX = -172; p.ArmLZ = 20; p.ArmRX = -172; p.ArmRZ = -20;
            p.ForeLX = -8; p.ForeRX = -8; p.LegLX = -8; p.LegRX = 8;
            p.KneeL = 16; p.KneeR = 16;
            ApplyPose(p, false);
        }
        public void Celebrate(float t)
        {
            var p = PoseDef.Base();
            int style = (identity != null ? identity.shirtNumber : 0) % 3;
            float j = Mathf.Abs(Mathf.Sin(t * 5.2f));
            p.HipsPos = new Vector3(0, 0.96f + j * (style == 1 ? 0.07f : 0.13f), 0);
            p.BodyEuler = new Vector3(0, Mathf.Sin(t * (style == 2 ? 4.2f : 2.6f)) * 14f, 0);
            p.TorsoX = -7; p.HeadX = -10;
            if (style == 1) // fist-pump variant
            {
                float pump = Mathf.Sin(t * 7f) * 22f;
                p.ArmLX = -52; p.ArmLZ = 34; p.ForeLX = -96 + pump;
                p.ArmRX = -168; p.ArmRZ = -18; p.ForeRX = -30 - pump;
            }
            else { p.ArmLX = -164; p.ArmLZ = 28; p.ArmRX = -164; p.ArmRZ = -28; }
            p.ForeLX = -16; p.ForeRX = -16; p.LegLX = -10; p.LegRX = 10;
            p.KneeL = 22; p.KneeR = 22;
            ApplyPose(p, false);
        }
        public void BatterMilestone(float t, bool hundred)
        {
            var p = StancePose(t);
            float lift = Smooth(Mathf.Clamp01(t));
            p.HipsPos = new Vector3(0, 0.94f + Mathf.Abs(Mathf.Sin(t * 3f)) * (hundred ? 0.05f : 0.02f), 0);
            p.TorsoX = -4; p.TorsoY = -12; p.HeadX = -12; p.HeadY = 10;
            p.ArmLX = Mathf.Lerp(-42, hundred ? -158 : -82, lift); p.ArmLZ = 30;
            p.ArmRX = Mathf.Lerp(-58, -176, lift); p.ArmRZ = -14;
            p.ForeLX = -24; p.ForeRX = -8;
            p.LegLX = -8; p.LegRX = 8; p.KneeL = 16; p.KneeR = 16;
            p.BatEuler = new Vector3(-176, 0, 6);
            ApplyPose(p, LeftHandBat);
        }
        public void BowlerCelebrate(float t)
        {
            var p = PoseDef.Base();
            float j = Mathf.Abs(Mathf.Sin(t * 6.4f));
            p.HipsPos = new Vector3(0, 0.96f + j * 0.10f, 0);
            p.BodyEuler = new Vector3(0, Mathf.Sin(t * 3.2f) * 18f, 0);
            p.TorsoX = -6; p.ArmLX = -150; p.ArmLZ = 42; p.ArmRX = -178; p.ArmRZ = -12;
            p.ForeLX = -28; p.ForeRX = -10; p.LegLX = -14; p.LegRX = 14;
            ApplyPose(p, LeftArmBowl);
        }
        public void UmpireOut()
        {
            var p = PoseDef.Base();
            p.HipsPos = new Vector3(0, 0.94f, 0);
            p.TorsoX = 2; p.TorsoY = -10; p.HeadX = -4; p.HeadY = 8;
            p.ArmLX = -10; p.ArmLZ = 10;
            p.ArmRX = -178; p.ArmRZ = -5; p.ForeRX = -3; p.WristRX = -8;
            ApplyPose(p, false);
        }
        public void UmpireNotOut(float t)
        {
            var p = PoseDef.Base();
            float w = Mathf.Sin(t * 7f) * 28f;
            p.ArmLX = -84 + w; p.ArmLZ = 48; p.ArmRX = -84 - w; p.ArmRZ = -48;
            p.ForeLX = -12; p.ForeRX = -12;
            ApplyPose(p, false);
        }
        public void UmpireNoBall()
        {
            var p = PoseDef.Base();
            p.ArmLX = -88; p.ArmLZ = 86; p.ForeLX = -4; p.ArmRX = -10; p.ArmRZ = -10;
            ApplyPose(p, false);
        }
        public void UmpireWide()
        {
            var p = PoseDef.Base();
            p.ArmLX = -88; p.ArmLZ = 88; p.ArmRX = -88; p.ArmRZ = -88;
            p.ForeLX = -4; p.ForeRX = -4;
            ApplyPose(p, false);
        }
        public void UmpireFour(float t)
        {
            var p = PoseDef.Base();
            float wave = Mathf.Sin(t * 6f) * 34f;
            p.ArmLX = -10; p.ArmLZ = 10; p.ArmRX = -88 + wave; p.ArmRZ = -52;
            p.ForeRX = -18;
            ApplyPose(p, false);
        }
        public void UmpireSix()
        {
            var p = PoseDef.Base();
            p.ArmLX = -176; p.ArmLZ = 18; p.ArmRX = -176; p.ArmRZ = -18;
            p.ForeLX = -5; p.ForeRX = -5;
            ApplyPose(p, false);
        }
        public void UmpireBye()
        {
            var p = PoseDef.Base();
            p.ArmLX = -10; p.ArmLZ = 10; p.ArmRX = -168; p.ArmRZ = -28;
            p.ForeRX = -58; p.WristRX = -20;
            ApplyPose(p, false);
        }
        public void UmpireLegBye()
        {
            var p = PoseDef.Base();
            p.LegRX = -58; p.KneeR = 72; p.HipsPos = new Vector3(0, 0.90f, 0);
            p.ArmLX = -12; p.ArmLZ = 12; p.ArmRX = -72; p.ArmRZ = -24; p.ForeRX = -28;
            ApplyPose(p, false);
        }

        public void LookTowards(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            lookYawTarget = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.4f, local.z)) * Mathf.Rad2Deg, -58f, 58f);
            float flat = new Vector2(local.x, local.z).magnitude;
            lookPitchTarget = Mathf.Clamp(-Mathf.Atan2(local.y - 1.55f, Mathf.Max(0.5f, flat)) * Mathf.Rad2Deg, -24f, 28f);
        }
        public void SetDetailVisible(bool visible)
        {
            detailVisible = visible;
            foreach (var g in detailParts) if (g != null) g.SetActive(visible);
        }

        /// Instantly apply the current target pose (screenshot capture).
        public void SnapPose()
        {
            if (body == null) return;
            body.localPosition = target.BodyPos;
            body.localRotation = Quaternion.Euler(target.BodyEuler);
            hips.localPosition = target.HipsPos;
            torso.localRotation = Quaternion.Euler(target.TorsoX, target.TorsoY, target.TorsoZ);
            neck.localRotation = Quaternion.Euler(target.HeadX * 0.35f, target.HeadY * 0.35f, 0);
            head.localRotation = Quaternion.Euler(target.HeadX * 0.65f, target.HeadY * 0.65f, 0);
            shoulderL.localRotation = Quaternion.Euler(target.ArmLX, 0, target.ArmLZ);
            shoulderR.localRotation = Quaternion.Euler(target.ArmRX, 0, target.ArmRZ);
            elbowL.localRotation = Quaternion.Euler(target.ForeLX, 0, 0);
            elbowR.localRotation = Quaternion.Euler(target.ForeRX, 0, 0);
            wristL.localRotation = Quaternion.Euler(target.WristLX, 0, target.WristLZ);
            wristR.localRotation = Quaternion.Euler(target.WristRX, 0, target.WristRZ);
            hipL.localRotation = Quaternion.Euler(target.LegLX, 0, target.LegLZ);
            hipR.localRotation = Quaternion.Euler(target.LegRX, 0, target.LegRZ);
            kneeL.localRotation = Quaternion.Euler(target.KneeL, 0, 0);
            kneeR.localRotation = Quaternion.Euler(target.KneeR, 0, 0);
            ankleL.localRotation = Quaternion.Euler(target.AnkleL, 0, 0);
            ankleR.localRotation = Quaternion.Euler(target.AnkleR, 0, 0);
            if (Bat != null) Bat.localRotation = Quaternion.Euler(target.BatEuler);
            DriveSkinned();
        }
        void Update()
        {
            if (body == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float k = 1f - Mathf.Exp(-15f * dt);
            float kSlow = 1f - Mathf.Exp(-8.5f * dt);
            float kTorso = 1f - Mathf.Exp(-10.5f * dt); // torso lags limbs
            float kHead = 1f - Mathf.Exp(-14f * dt);
            float kWrist = 1f - Mathf.Exp(-13f * dt);  // v3.1 bat hands track
            float kAnkle = 1f - Mathf.Exp(-11f * dt);
            body.localPosition = Vector3.Lerp(body.localPosition, target.BodyPos, kSlow);
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(target.BodyEuler), kSlow);
            hips.localPosition = Vector3.Lerp(hips.localPosition, target.HipsPos, k);
            lookYaw = Mathf.Lerp(lookYaw, lookYawTarget, 1f - Mathf.Exp(-10f * dt));
            lookPitch = Mathf.Lerp(lookPitch, lookPitchTarget, 1f - Mathf.Exp(-10f * dt));
            SetJoint(torso, target.TorsoX, target.TorsoY, target.TorsoZ, kTorso);
            // Head tracking yields while the torso is wound up (contact),
            // so look-at never fights the shot/bowling pose.
            float lookW = 1f - Mathf.Min(0.55f, Mathf.Abs(target.TorsoY) / 110f);
            SetJoint(neck, target.HeadX * 0.35f + lookPitch * 0.35f * lookW, target.HeadY * 0.35f + lookYaw * 0.35f * lookW, 0, kHead);
            SetJoint(head, target.HeadX * 0.65f + lookPitch * 0.65f * lookW, target.HeadY * 0.65f + lookYaw * 0.65f * lookW, 0, kHead);
            SetJoint(shoulderL, target.ArmLX, 0, target.ArmLZ, k);
            SetJoint(shoulderR, target.ArmRX, 0, target.ArmRZ, k);
            SetJoint(elbowL, target.ForeLX, 0, 0, k);
            SetJoint(elbowR, target.ForeRX, 0, 0, k);
            SetJoint(wristL, target.WristLX, 0, target.WristLZ, kWrist);
            SetJoint(wristR, target.WristRX, 0, target.WristRZ, kWrist);
            SetJoint(hipL, target.LegLX, 0, target.LegLZ, k);
            SetJoint(hipR, target.LegRX, 0, target.LegRZ, k);
            SetJoint(kneeL, target.KneeL, 0, 0, k);
            SetJoint(kneeR, target.KneeR, 0, 0, k);
            SetJoint(ankleL, target.AnkleL, 0, 0, kAnkle);
            SetJoint(ankleR, target.AnkleR, 0, 0, kAnkle);
            if (Bat != null)
                Bat.localRotation = Quaternion.Slerp(Bat.localRotation, Quaternion.Euler(target.BatEuler),
                    1f - Mathf.Exp(-19f * dt));
            if (chest != null)
            {
                float breath = 1f + Mathf.Sin(Time.time * 1.7f + (identity != null ? identity.shirtNumber : 0)) * 0.012f;
                chest.localScale = new Vector3(chestBaseScale.x * breath, chestBaseScale.y, chestBaseScale.z * breath);
            }
            // LOD-ish detail: face/finger/strap/spike parts only near camera.
            detailTimer -= dt;
            if (detailTimer <= 0f)
            {
                detailTimer = 0.35f;
                if (cachedMainCam == null) cachedMainCam = Camera.main;
                var cam = cachedMainCam;
                if (cam != null)
                {
                    bool near = Vector3.Distance(cam.transform.position, transform.position)
                        < GraphicsConfig.Current.PlayerDetailDistance;
                    if (near != detailVisible) SetDetailVisible(near);
                    if (skinned != null && skinned.IsVisible != WantSkinned)
                        ApplySkinnedVisibility();
                }
            }
        }
        static void SetJoint(Transform j, float x, float y, float z, float k)
        {
            if (j != null) j.localRotation = Quaternion.Slerp(j.localRotation, Quaternion.Euler(x, y, z), k);
        }
        // v2.0.0 IK pass: runs after pose blending (Update), never feeds
        // back into gameplay. Grounded feet when near-stationary, both
        // hands stay on the bat handle, optional glove reach to a target.
        void LateUpdate()
        {
            if (body == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            rootSpeed = Vector3.Distance(transform.position, lastRootPos) / dt;
            lastRootPos = transform.position;
            // Foot grounding: pull ankles to ground plane via leg IK when
            // standing/crouched (not mid run-cycle), small corrections only.
            if (rootSpeed < 2.4f && ankleL != null && ankleR != null)
            {
                GroundFoot(hipL, kneeL, ankleL);
                GroundFoot(hipR, kneeR, ankleR);
            }
            // Both hands on bat: non-bat wrist IKs to the handle so the
            // swing follow-through keeps a two-handed grip.
            if (Bat != null && kitRole == PlayerKitRole.Batter)
            {
                Vector3 handle = Bat.TransformPoint(new Vector3(0f, 0.02f, 0f));
                Vector3 pole = transform.TransformDirection(new Vector3(0f, -0.4f, -1f));
                if (LeftHandBat) IkSolver.ApplyTwoBone(shoulderR, elbowR, wristR, handle, pole, 0.85f);
                else IkSolver.ApplyTwoBone(shoulderL, elbowL, wristL, handle, pole, 0.85f);
            }
            // Glove/hand reach (keeper take, fielder pickup/catch).
            if (reachWeight > 0f)
            {
                Vector3 pole = transform.TransformDirection(new Vector3(0f, -1f, -0.3f));
                if (reachLeft) IkSolver.ApplyTwoBone(shoulderL, elbowL, wristL, reachTarget, pole, reachWeight);
                else IkSolver.ApplyTwoBone(shoulderR, elbowR, wristR, reachTarget, pole, reachWeight);
            }
            // v3.0.0: retarget final pose onto the skinned skeleton.
            DriveSkinned();
        }
        void GroundFoot(Transform hip, Transform knee, Transform ankle)
        {
            if (hip == null || knee == null || ankle == null) return;
            float ankleH = 0.09f;
            Vector3 a = ankle.position;
            float err = a.y - ankleH;
            if (Mathf.Abs(err) < 0.005f || Mathf.Abs(err) > (rootSpeed < 0.6f ? 0.16f : 0.07f)) return;
            Vector3 target = new Vector3(a.x, ankleH, a.z);
            Vector3 pole = transform.TransformDirection(Vector3.forward);
            IkSolver.ApplyTwoBone(hip, knee, ankle, target, pole, 0.65f);
        }
        public void MoveTowards(Vector3 dest, float dt, float speed)
        {
            Vector3 d = dest - transform.position; d.y = 0;
            if (d.magnitude < 0.05f) return;
            transform.position += d.normalized * Mathf.Min(d.magnitude, speed * dt);
            var look = Quaternion.LookRotation(d.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-10f * dt));
            if (kitRole == PlayerKitRole.Batter) RunBetweenWickets(dt);
            else RunCycle(dt, speed / 7f);
        }
        public void Face(Vector3 point)
        {
            Vector3 d = point - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(d.normalized), 0.25f);
            LookTowards(point);
        }
    }
}
