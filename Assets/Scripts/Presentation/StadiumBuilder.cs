using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// Procedural original Test stadium (v0.1.2 rebuild): checker-mown outfield with
    /// procedural grass texture, worn square, detailed pitch with creases/footmarks,
    /// padded boundary rope, mowing ring, tiered bowl with crowd-textured tiers,
    /// aisles, roof canopy on columns, flags, floodlight pylons with lamp arrays,
    /// sightscreens, fictional ad boards, pavilion + media box, big screen,
    /// trees/cityscape backdrop and clouds. Textures are generated in code;
    /// materials are shared and object count is kept low for Android.
    /// Coordinates: pitch along Z, striker stumps z=+10.06, bowler stumps z=-10.06.
    public static class StadiumBuilder
    {
        public const float PitchHalf = 10.06f;
        public static float BoundaryX = 62f, BoundaryZ = 68f;
        static System.Random rng;
        static StadiumDef D;
        static TextMesh screenLine1, screenLine2;
        // v0.10.0 pitch overhaul: per-stadium texture cache (rebuilds on
        // preview must not regenerate 1024x2048 pitch art) + wear state.
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> TexCache
            = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static readonly System.Collections.Generic.List<Transform> WearPatches
            = new System.Collections.Generic.List<Transform>();
        static readonly System.Collections.Generic.List<Vector3> WearPatchBase
            = new System.Collections.Generic.List<Vector3>();
        static Material pitchMat, footmarkMat;
        static Color footmarkBase = new Color(0.60f, 0.50f, 0.34f);
        /// Match wear grows footmarks/rough and darkens them; morning
        /// moisture adds sheen (smoothness) and deepens the surface.
        public static void SetPitchWear(float wear01, float moisture01)
        {
            wear01 = Mathf.Clamp01(wear01); moisture01 = Mathf.Clamp01(moisture01);
            for (int i = 0; i < WearPatches.Count; i++)
            {
                if (WearPatches[i] == null) continue;
                float g = 0.45f + wear01 * 1.15f;
                var b = WearPatchBase[i];
                WearPatches[i].localScale = new Vector3(b.x * g, b.y, b.z * (0.6f + wear01 * 0.9f));
            }
            if (footmarkMat != null)
                footmarkMat.color = Color.Lerp(footmarkBase * 1.08f, footmarkBase * 0.62f, wear01);
            if (pitchMat != null)
            {
                if (pitchMat.HasProperty("_Smoothness"))
                    pitchMat.SetFloat("_Smoothness", 0.08f + moisture01 * 0.42f);
                pitchMat.color = Color.Lerp(Color.white, new Color(0.86f, 0.88f, 0.84f), moisture01);
            }
        }
        static Material lampGlowMat;
        // Stadium Update 2 ambient animation registries
        internal static readonly System.Collections.Generic.List<Transform> AnimFlags = new System.Collections.Generic.List<Transform>();
        internal static readonly System.Collections.Generic.List<Transform> AnimCars = new System.Collections.Generic.List<Transform>();
        internal static readonly System.Collections.Generic.List<Transform> AnimShips = new System.Collections.Generic.List<Transform>();
        internal static readonly System.Collections.Generic.List<Material> CrowdMats = new System.Collections.Generic.List<Material>();
        internal static Transform LighthouseBeam;
        internal static float CrowdWaveT;
        /// Mexican-wave shimmer through the crowd on wickets/boundaries.
        public static void CrowdWave() { CrowdWaveT = 2.6f; }
        /// Live big-screen text (score line + context line), updated by GameController.
        public static void SetScreenText(string line1, string line2)
        {
            if (screenLine1 != null) screenLine1.text = line1;
            if (screenLine2 != null) screenLine2.text = line2;
        }
        /// Floodlights come on as light fades (evening session / golden hour).
        public static void SetFloodlightGlow(float v01)
        {
            if (lampGlowMat == null) return;
            lampGlowMat.EnableKeyword("_EMISSION");
            if (lampGlowMat.HasProperty("_EmissionColor"))
                lampGlowMat.SetColor("_EmissionColor", new Color(1f, 0.96f, 0.82f) * (0.15f + v01 * 2.2f));
        }

        public static void Build(Transform parent) { Build(parent, StadiumDatabase.All[0]); }
        public static void Build(Transform parent, StadiumDef def)
        {
            D = def; BoundaryX = def.BoundaryX; BoundaryZ = def.BoundaryZ;
            AnimFlags.Clear(); AnimCars.Clear(); AnimShips.Clear(); CrowdMats.Clear();
            WearPatches.Clear(); WearPatchBase.Clear(); pitchMat = null; footmarkMat = null;
            LighthouseBeam = null; CrowdWaveT = 0f;
            rng = new System.Random(20251225 + def.Id.GetHashCode());
            MatLib.Prefix = def.Id + "_";
            var root = new GameObject("Stadium_" + def.Id).transform; root.SetParent(parent, false);
            BuildSky(root);
            BuildOutfield(root);
            BuildPitch(root);
            BuildBoundary(root);
            BuildStands(root);
            BuildPavilionAndScreen(root);
            BuildFloodlights(root);
            BuildBackdrop(root);
            StadiumUpgrade3.Build(root, def); // v0.8.0 Stadium Update 3 layer
            StadiumUpgrade4.Build(root, def); // v1.1.0 Stadium Update 4 layer
            StadiumUpgrade5.Build(root, def); // v1.2.0 Stadium Update 5 layer
            StadiumUpgrade6.Build(root, def); // v3.0.0 broadcast polish layer
            MatLib.Prefix = "";
        }

        // ---------- procedural textures ----------
        static Texture2D MakeTex(int w, int h, System.Func<int, int, Color> fn, bool repeat = true)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = fn(x, y);
            tex.SetPixels(px); tex.Apply(true);
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            return tex;
        }
        static float Noise(int x, int y, int seed)
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xffff) / 65535f;
        }
        static float SmoothNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
            return Mathf.Lerp(Mathf.Lerp(Noise(xi, yi, seed), Noise(xi + 1, yi, seed), u),
                              Mathf.Lerp(Noise(xi, yi + 1, seed), Noise(xi + 1, yi + 1, seed), u), v);
        }
        static float SmoothBand(float v) // 0..1 soft-edged mowing band
        {
            float f = v - Mathf.Floor(v);
            return Mathf.SmoothStep(0.08f, 0.30f, f) * (1f - Mathf.SmoothStep(0.70f, 0.92f, f));
        }
        static Texture2D GrassCheckerTex()
        {
            // 512px natural grass: soft mowing bands, blade streaks, worn patches.
            return MakeTex(1024, 1024, (x, y) =>
            {
                float band;
                switch (D.MowPattern)
                {
                    case 1: band = SmoothBand(x / 128f); break;
                    case 2: band = SmoothBand((x + y) / 150f); break;
                    case 3: band = Mathf.Clamp01(SmoothNoise(x / 90f, y / 90f, 13) * 1.5f - 0.25f); break;
                    case 4: // Monsoon: concentric-circle mowing (rings per tile;
                            // StadiumUpgrade5 adds ground-scale accent rings)
                        { float dx = (x - 512f) / 512f, dy = (y - 512f) / 512f;
                          band = SmoothBand(Mathf.Sqrt(dx * dx + dy * dy) * 5.0f); } break;
                    case 5: // Aurora: fine diamond checker (distinct from pattern 0)
                        band = SmoothBand((x + y) / 170f) * 0.5f
                             + SmoothBand((x - y + 1024f) / 170f) * 0.5f; break;
                    default: band = SmoothBand(x / 256f) * 0.5f + SmoothBand(y / 256f) * 0.5f; break;
                }
                var c = Color.Lerp(D.GrassDark, D.GrassLight, band);
                float blade = Noise(x / 2, y / 22, 7) * 0.045f;          // vertical blade streaks
                float fine = Noise(x, y, 11) * 0.038f;
                float patch = SmoothNoise(x / 130f, y / 130f, 17);         // large tonal patches
                float worn = SmoothNoise(x / 80f, y / 80f, 19);
                float dry = SmoothNoise(x / 46f, y / 46f, 23);
                if (dry > 0.82f) c = Color.Lerp(c, new Color(0.40f, 0.44f, 0.22f), (dry - 0.82f) * 0.8f);
                if (worn > 0.86f) c = Color.Lerp(c, new Color(0.44f, 0.47f, 0.26f), (worn - 0.86f) * 0.65f);
                if (D.MowPattern == 3 && worn > 0.84f) c = Color.Lerp(c, new Color(0.52f, 0.52f, 0.30f), 0.12f);
                float n = blade + fine + (patch - 0.5f) * 0.075f;
                var col = new Color(c.r + n * 0.45f, c.g + n, c.b + n * 0.35f);
                float grey = (col.r + col.g + col.b) / 3f;
                return Color.Lerp(col, new Color(grey, grey, grey), 0.17f) * 0.96f; // v3.1 deeper, less neon
            });
        }
        static Texture2D BrickTex(Color brick, int seed)
        {
            return MakeTex(256, 256, (x, y) =>
            {
                int row = y / 18; int off = (row % 2) * 32;
                bool mortar = (y % 18) < 3 || ((x + off) % 64) < 3;
                float n = Noise(x / 8, y / 8, seed) * 0.10f;
                if (mortar) return new Color(0.72f, 0.67f, 0.59f) * (0.88f + n);
                float bv = Noise((x + off) / 64, row, seed + 1);
                var bc = Color.Lerp(brick * 0.78f, brick * 1.22f, bv);
                if (bv > 0.82f) bc = Color.Lerp(bc, new Color(0.45f,0.24f,0.18f), 0.45f);
                float shade = (y % 18) > 14 ? 0.86f : (y % 18) < 5 ? 1.07f : 1f; // bevel light
                return bc * shade * (0.94f + n);
            });
        }
        static Texture2D SeaTex()
        {
            return MakeTex(256, 256, (x, y) =>
            {
                float wave = Mathf.Sin((x + Noise(x / 16, y / 16, 5) * 40f) * 0.22f) * 0.5f + 0.5f;
                float n = Noise(x, y, 23) * 0.05f;
                var c = Color.Lerp(new Color(0.05f, 0.34f, 0.55f), new Color(0.12f, 0.58f, 0.72f), wave);
                if (Noise(x / 3, y / 3, 29) > 0.96f) c = Color.Lerp(c, Color.white, 0.55f); // foam flecks
                return new Color(c.r + n, c.g + n, c.b + n);
            });
        }
        static Texture2D SandTex(Color baseCol)
        {
            return MakeTex(256, 256, (x, y) =>
            {
                float ripple = Mathf.Sin((y + Noise(x / 20, y / 20, 3) * 26f) * 0.35f) * 0.045f;
                float n = Noise(x, y, 37) * 0.05f;
                return baseCol * (0.94f + ripple + n);
            });
        }
        static Texture2D SquareTex()
        {
            return MakeTex(256, 256, (x, y) =>
            {
                float band = SmoothBand(x / 64f);
                float n = Noise(x, y, 21) * 0.05f;
                var c = Color.Lerp(D.SquareCol * 0.92f, D.SquareCol, band);
                float worn = SmoothNoise(x / 30f, y / 30f, 31);
                if (worn > 0.74f) c = Color.Lerp(c, new Color(0.56f, 0.50f, 0.30f), (worn - 0.74f) * 0.9f);
                return new Color(c.r + n, c.g + n, c.b + n * 0.5f);
            });
        }
        static Texture2D PitchTex()
        {
            // v0.10.0: 1024x2048 full-pitch art, distinct per ground.
            // u across 3.05m, v along 20.12m. Straw centre with rolling
            // stripes, grass tinge scaled by seam, crack network scaled
            // by spin (dry turner cracks most), footmark rough at both
            // ends, worn landing areas, dusty lightening on dry grounds.
            string key = "pitch_" + D.Id;
            Texture2D cached;
            if (TexCache.TryGetValue(key, out cached)) return cached;
            float crackAmt = Mathf.Clamp01((D.SpinMul - 0.65f) / 1.0f);   // desert 0.95, highland 0.10
            float grassAmt = Mathf.Clamp01((D.SeamMul - 0.6f) / 1.0f);    // highland 0.95, desert 0.10
            float dustAmt = Mathf.Clamp01((D.SpinMul - 0.8f) / 0.9f);
            var tex = MakeTex(1024, 2048, (x, y) =>
            {
                float u = x / 1023f, v = y / 2047f;
                float edge = Mathf.Abs(u - 0.5f) * 2f;              // 0 centre, 1 edge
                float endness = Mathf.Abs(v - 0.5f) * 2f;           // 0 middle, 1 ends
                var c = D.PitchCol;
                // Rolling stripes along the length + broad tonal drift.
                float stripe = SmoothBand(u * 7f) * 0.035f;
                float drift = (SmoothNoise(u * 5f, v * 14f, 61) - 0.5f) * 0.07f;
                float fine = Noise(x, y, 41) * 0.045f + Noise(x / 3, y / 6, 43) * 0.04f;
                float grain = Noise(x / 2, y / 28, 67) * 0.03f;      // vertical grain
                c = new Color(c.r + stripe + drift + fine + grain,
                              c.g + stripe * 0.9f + drift + fine + grain * 0.8f,
                              c.b + drift * 0.7f + fine * 0.6f);
                // Greener, lusher edges blending toward the square.
                c = Color.Lerp(c, D.PitchEdge, Mathf.Pow(edge, 3.2f) * (0.55f + grassAmt * 0.35f));
                // Grass tinge flecks (seam grounds keep a live covering).
                float tinge = SmoothNoise(u * 26f, v * 90f, 49);
                if (tinge > 1f - grassAmt * 0.38f)
                    c = Color.Lerp(c, new Color(0.42f, 0.52f, 0.27f), 0.28f);
                // Dry dust lightening toward the middle (turners).
                c = Color.Lerp(c, new Color(0.88f, 0.76f, 0.55f),
                    dustAmt * 0.20f * (1f - endness * endness));
                // Crack network: ridged noise lines, wider/darker when dry.
                float ridge = Mathf.Abs(SmoothNoise(u * 34f, v * 120f, 47) - 0.5f);
                float ridge2 = Mathf.Abs(SmoothNoise(u * 13f + 9f, v * 48f, 71) - 0.5f);
                float crackW = 0.0035f + crackAmt * 0.009f;
                if (ridge < crackW || ridge2 < crackW * 0.7f)
                    c *= 0.91f - crackAmt * 0.07f;
                else if (ridge < crackW * 2.2f)
                    c *= 0.96f; // faint crack shoulder
                // Worn landing areas (good length, both ends).
                float land = Mathf.Exp(-Mathf.Pow((endness - 0.72f) / 0.13f, 2f))
                           * (1f - edge * edge);
                float landN = Noise(x / 9, y / 22, 73);
                if (land > 0.45f && landN > 0.55f) c *= 0.88f;
                // Footmark rough: dark scuffed patches at both ends,
                // heavier outside the line where bowlers land.
                float rough = Mathf.Pow(endness, 7f)
                    * SmoothNoise(u * 16f, v * 70f, 53);
                if (rough > 0.34f) c = Color.Lerp(c, new Color(0.46f, 0.38f, 0.25f),
                    Mathf.Clamp01((rough - 0.34f) * 2.2f) * 0.75f);
                // Crease-end wear: pale scuffed batting blocks.
                float block = Mathf.Pow(endness, 12f) * (1f - edge);
                c = Color.Lerp(c, new Color(0.76f, 0.65f, 0.45f), block * 0.30f);
                return c * 0.94f; // v3.1 less washed-out under broadcast light
            }, repeat: false);
            tex.anisoLevel = 8;
            TexCache[key] = tex;
            return tex;
        }
        static Texture2D CreaseTex()
        {
            // Crisp white paint, worn/scuffed so it reads as real markings.
            string key = "crease";
            Texture2D cached;
            if (TexCache.TryGetValue(key, out cached)) return cached;
            var tex = MakeTex(256, 64, (x, y) =>
            {
                float wear = SmoothNoise(x / 22f, y / 9f, 83);
                var c = new Color(0.96f, 0.95f, 0.92f);
                if (wear > 0.72f) c = Color.Lerp(c, new Color(0.72f, 0.64f, 0.46f), (wear - 0.72f) * 2.4f);
                float n = Noise(x, y, 89) * 0.05f;
                return new Color(c.r - n, c.g - n, c.b - n);
            });
            TexCache[key] = tex;
            return tex;
        }
        static Texture2D CrowdTex(Color seatBase, int seed)
        {
            // Layered crowd v2: seat rows with depth shading, heads/hair/shoulders,
            // colour blocks, banner rows and realistic empty-seat patches (Test match).
            var shirts = new[] {
                new Color(0.84f,0.82f,0.78f), new Color(0.66f,0.28f,0.26f), new Color(0.26f,0.36f,0.62f),
                new Color(0.20f,0.46f,0.34f), new Color(0.82f,0.66f,0.32f), new Color(0.48f,0.34f,0.56f),
                new Color(0.30f,0.31f,0.35f), new Color(0.82f,0.52f,0.34f), new Color(0.36f,0.58f,0.72f),
                new Color(0.76f,0.46f,0.52f), new Color(0.58f,0.62f,0.58f), new Color(0.42f,0.30f,0.22f) };
            var skins = new[] { new Color(0.94f,0.74f,0.58f), new Color(0.78f,0.56f,0.40f),
                                new Color(0.56f,0.38f,0.26f), new Color(0.38f,0.25f,0.16f) };
            var hairs = new[] { new Color(0.10f,0.08f,0.06f), new Color(0.28f,0.18f,0.10f),
                                new Color(0.62f,0.50f,0.30f), new Color(0.78f,0.78f,0.80f) };
            return MakeTex(1024, 512, (x, y) =>
            {
                // v1.1.0: vertical aisle gaps + roof-shadow gradient at both
                // texture ends (orientation-safe) so tiers read with depth.
                float endShade = 0.62f + 0.38f * Mathf.Clamp01(Mathf.Min(y, 511 - y) / 90f);
                if ((x % 170) < 9) return new Color(0.16f,0.17f,0.19f) * endShade; // aisle
                if ((x % 170) < 12) return new Color(0.72f,0.74f,0.76f) * endShade; // aisle edge
                int row = y / 18;
                int col = (x + (row % 2) * 3) / 7;
                int yy = y % 18;
                float rowShade = (0.90f + (row % 6) * 0.028f) * endShade; // depth + roof shadow
                if (row == 14 && Noise(x / 110, 3, seed + 9) > 0.45f) // banner row
                {
                    var bc = shirts[(int)(Noise(x / 110, 3, seed + 10) * shirts.Length) % shirts.Length];
                    if ((x % 46) < 20 && yy > 5 && yy < 13) bc = Color.Lerp(bc, Color.white, 0.75f); // lettering hint
                    return bc * 1.02f;
                }
                // Empty-seat patches: whole blocks sparse, as at a Test match.
                float patch = Noise(col / 34, row / 5, seed + 30);
                float occupancy = patch > 0.82f ? 0.52f : patch > 0.66f ? 0.78f : 0.95f;
                if (row % 9 == 4) occupancy = Mathf.Min(occupancy, 0.30f); // seat-colour pattern row
                float person = Noise(col, row, seed);
                if (person > occupancy)
                {
                    // Visible seat: backrest + shadow gap.
                    if (yy >= 13) return seatBase * 0.55f * rowShade;
                    return seatBase * (0.92f + Noise(x, y, seed + 1) * 0.25f) * rowShade;
                }
                float block = Noise(col / 30, row / 4, seed + 20);
                if (yy >= 15) return hairs[(int)(Noise(col, row, seed + 5) * 4f) % 4] * rowShade;      // hair
                if (yy >= 12) return skins[(int)(Noise(col, row, seed + 2) * 4f) % 4] * rowShade;      // head
                if (yy <= 1) return seatBase * 0.45f * rowShade;                                      // row shadow
                int shirt = block > 0.70f ? (int)(block * 40f) % shirts.Length
                                          : (int)(Noise(col, row, seed + 3) * shirts.Length) % shirts.Length;
                float shoulder = yy >= 9 ? 1.06f : 0.94f;
                var sc = shirts[shirt] * shoulder * rowShade * (0.92f + Noise(x, y, seed + 4) * 0.30f);
                float sg = (sc.r + sc.g + sc.b) / 3f;
                return Color.Lerp(sc, new Color(sg, sg, sg), 0.16f); // v3.1 muted crowd
            });
        }
        static Texture2D ConcreteTex(Color baseCol, int seed)
        {
            return MakeTex(256, 256, (x, y) =>
            {
                float n = Noise(x, y, seed) * 0.07f + Noise(x / 16, y / 16, seed + 1) * 0.06f;
                float joint = (x % 64 < 2 || y % 64 < 2) ? 0.62f : ((x % 64) == 2 || (y % 64) == 2) ? 1.10f : 1f;
                float stain = Noise(x / 22, y / 6, seed + 2); // rain streaks running down
                float dark = stain > 0.86f ? 0.88f : 1f;
                return baseCol * (0.92f + n) * joint * dark;
            });
        }
        static Texture2D RoofTex(Color baseCol, int seed)
        {
            // Corrugated / standing-seam roof sheeting.
            return MakeTex(256, 256, (x, y) =>
            {
                float seam = (x % 32) < 3 ? 0.58f : (x % 32) < 6 ? 1.14f : 1f;
                float rib = 0.92f + Mathf.Sin(x * 0.8f) * 0.07f;
                float panel = (y % 85) < 3 ? 0.72f : 1f;
                float n = Noise(x / 18, y / 18, seed) * 0.07f;
                var rc = baseCol * seam * rib * panel * (0.93f + n);
                return Color.Lerp(rc, D.Sky, 0.10f); // fake sky reflection sheen
            });
        }
        static Texture2D GlassTex(Color tint, int seed)
        {
            // Curtain-wall glass: mullion grid, sky reflection gradient, lit rooms.
            return MakeTex(256, 256, (x, y) =>
            {
                bool mullion = (x % 42) < 3 || (y % 64) < 4;
                if (mullion) return new Color(0.16f, 0.20f, 0.24f);
                float grad = y / 255f;
                var c = Color.Lerp(tint * 0.45f, tint * 1.35f, grad);
                float streak = Mathf.Abs(((x + y * 0.55f) % 150f) - 75f);
                if (streak < 16f) c = Color.Lerp(c, Color.white, 0.28f * (1f - streak / 16f)); // sky streak
                if (Noise(x / 42, y / 64, seed) > 0.72f) c = Color.Lerp(c, new Color(0.98f, 0.88f, 0.66f), 0.55f);
                // Interior hint: seated silhouettes behind the glass.
                int cellX = x % 42, cellY = y % 64;
                if (cellY > 34 && cellY < 58 && cellX > 14 && cellX < 28
                    && Noise(x / 42, y / 64, seed + 7) > 0.45f)
                    c = Color.Lerp(c, new Color(0.14f, 0.16f, 0.20f), 0.72f);
                return c * (0.92f + Noise(x, y, seed + 1) * 0.14f);
            });
        }
        static Texture2D TimberTex(Color baseCol, int seed)
        {
            return MakeTex(256, 256, (x, y) =>
            {
                float grain = Mathf.Sin((x + Noise(x / 8, y / 30, seed) * 18f) * 0.55f) * 0.07f;
                float plank = (x % 52) < 3 ? 0.72f : 1f;
                return baseCol * (0.92f + grain + Noise(x, y, seed + 1) * 0.05f) * plank;
            });
        }
        static Texture2D WoodTex()
        {
            // Stump wood: pale ash with grain + darker bands.
            return MakeTex(64, 256, (x, y) =>
            {
                float grain = Mathf.Sin((x + Noise(x / 4, y / 24, 67) * 8f) * 1.1f) * 0.06f;
                var c = new Color(0.94f, 0.76f, 0.34f) * (0.94f + grain);
                if (y % 86 < 7) c = new Color(0.10f, 0.25f, 0.55f);
                return c;
            });
        }
        static Texture2D LeafTex(Color baseCol, int seed)
        {
            return MakeTex(128, 128, (x, y) =>
            {
                float cluster = SmoothNoise(x / 18f, y / 18f, seed + 5);
                float n = Noise(x / 3, y / 3, seed) * 0.26f + Noise(x, y, seed + 1) * 0.12f;
                var lc = baseCol * (0.66f + n + cluster * 0.38f);
                if (cluster > 0.78f) lc = Color.Lerp(lc, new Color(0.45f,0.62f,0.22f), 0.35f); // sunlit tips
                return lc;
            });
        }
        static Texture2D WindowsTex(Color wall, Color glass, int seed)
        {
            return MakeTex(256, 256, (x, y) =>
            {
                bool frame = (x % 32) >= 4 && (x % 32) < 28 && (y % 42) >= 8 && (y % 42) < 36;
                bool win = (x % 32) >= 6 && (x % 32) < 26 && (y % 42) >= 10 && (y % 42) < 34;
                if (frame && !win) return wall * 0.55f;
                if (win)
                {
                    float glint = Noise(x / 32, y / 42, seed);
                    if ((x % 32) == 15 || (y % 42) == 21) return wall * 0.6f; // mullion cross
                    if (glint > 0.86f) return new Color(0.98f,0.86f,0.58f); // lit room
                    return glass * (0.62f + glint * 0.85f);
                }
                float n = Noise(x, y, seed + 1) * 0.05f;
                return wall * (0.95f + n);
            });
        }
        static Texture2D LampTex()
        {
            return MakeTex(128, 64, (x, y) =>
            {
                bool lamp = (x % 16) >= 3 && (x % 16) < 13 && (y % 16) >= 3 && (y % 16) < 13;
                return lamp ? new Color(1f, 0.99f, 0.92f) : new Color(0.16f, 0.18f, 0.22f);
            }, repeat: false);
        }
        static Texture2D SightTex()
        {
            return MakeTex(128, 128, (x, y) =>
            {
                float slat = (y % 10) < 2 ? 0.68f : (y % 10) == 5 ? 0.92f : 1f;
                if (x < 5 || x > 122 || y < 5 || y > 122) slat *= 0.55f; // frame border
                float n = Noise(x, y, 61) * 0.035f;
                return D.SightCol * slat * (0.95f + n);
            });
        }

        // ---------- sky ----------
        static void BuildSky(Transform root)
        {
            // Gradient sky dome (horizon -> zenith) + sun glow spot.
            float sunU = Mathf.Repeat(0.5f - D.SunYaw / 360f, 1f);
            var skyTex = MakeTex(512, 256, (x, y) =>
            {
                float v = y / 255f; float u = x / 511f;
                // 3-stop gradient: warm horizon -> mid -> deep zenith.
                var mid = Color.Lerp(D.SkyHorizon, D.Sky, 0.45f);
                var c = v < 0.58f ? Color.Lerp(D.SkyHorizon, mid, Mathf.SmoothStep(0.44f, 0.58f, v))
                                  : Color.Lerp(mid, D.Sky, Mathf.SmoothStep(0.58f, 0.90f, v));
                float du = Mathf.Abs(u - sunU); du = Mathf.Min(du, 1f - du);
                float glow = Mathf.Exp(-(du * du) / 0.012f) * Mathf.Exp(-Mathf.Pow(v - 0.56f, 2f) / 0.010f);
                c = Color.Lerp(c, D.SunCol, Mathf.Clamp01(glow) * 0.55f); // sun glow in dome
                float band = SmoothNoise(u * 9f, v * 22f, 211);
                if (v > 0.55f && band > 0.68f) c = Color.Lerp(c, Color.white, (band - 0.68f) * 0.55f);
                return c;
            }, repeat: false);
            // Unlit sprite shader (pinned in Always Included Shaders): no fog
            // wash-out, true gradient colours.
            var skyShader = Shader.Find("Sprites/Default");
            Material skyMat;
            if (skyShader != null)
            {
                skyMat = new Material(skyShader) { name = "SkyDome" };
                skyMat.mainTexture = skyTex;
                skyMat.color = Color.white;
                skyMat.renderQueue = 1000;
            }
            else
            {
                skyMat = new Material(MatLib.Get("SkyDome_base", Color.black, 0f)) { name = "SkyDome" };
                skyMat.EnableKeyword("_EMISSION");
                if (skyMat.HasProperty("_EmissionMap")) skyMat.SetTexture("_EmissionMap", skyTex);
                if (skyMat.HasProperty("_EmissionColor")) skyMat.SetColor("_EmissionColor", Color.white * 1.15f);
                skyMat.mainTexture = skyTex;
            }
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SkyDome"; dome.transform.SetParent(root, false);
            dome.transform.localScale = Vector3.one * 760f;
            Object.Destroy(dome.GetComponent<Collider>());
            var r = dome.GetComponent<MeshRenderer>();
            r.sharedMaterial = skyMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // Flip normals by negative X scale so the inside faces render.
            dome.transform.localScale = new Vector3(-760f, 760f, 760f);
            // Sun disc + halo in the sun direction
            Vector3 sunDir = Quaternion.Euler(D.SunPitch, D.SunYaw, 0f) * Vector3.forward;
            var sunDisc = MatLib.Sph("SunDisc", -sunDir * 330f + Vector3.up * 40f, 13f,
                MatLib.GetEmissive("SunDisc", new Color(1f, 0.97f, 0.88f), new Color(1f, 0.93f, 0.78f), 2.4f), root);
            MatLib.NoShadow(sunDisc); sunDisc.GetComponent<MeshRenderer>().receiveShadows = false;
            var halo = MatLib.Sph("SunHalo", -sunDir * 335f + Vector3.up * 40f, 30f,
                MatLib.GetEmissive("SunHalo", D.SkyHorizon, D.SunCol, 0.55f), root);
            MatLib.NoShadow(halo); halo.GetComponent<MeshRenderer>().receiveShadows = false;
            // v2.1.0 cheap cloud puffs: flattened ellipsoid pairs high over
            // the ground, unlit-soft, no shadows (14 renderers total).
            var cloudM = MatLib.GetEmissive("CloudPuff",
                Color.Lerp(Color.white, D.SkyHorizon, 0.25f),
                Color.Lerp(Color.white, D.SkyHorizon, 0.35f), 0.35f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.399f + D.SunYaw * Mathf.Deg2Rad; // golden-angle spread
                float cr = 210f + (i % 3) * 55f;
                float y = 95f + (i % 4) * 22f;
                var centre = new Vector3(Mathf.Cos(a) * cr, y, Mathf.Sin(a) * cr);
                float wdt = 46f + (i % 3) * 16f;
                var c1 = MatLib.Ellipsoid("Cloud", centre, new Vector3(wdt, 7f, wdt * 0.42f), cloudM, root);
                var c2 = MatLib.Ellipsoid("CloudTop", centre + new Vector3(wdt * 0.18f, 4.5f, 0f),
                    new Vector3(wdt * 0.55f, 6f, wdt * 0.34f), cloudM, root);
                foreach (var c in new[] { c1, c2 })
                {
                    MatLib.NoShadow(c);
                    c.GetComponent<MeshRenderer>().receiveShadows = false;
                    c.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                }
            }
        }

        /// Flat ellipse disc with planar UVs (proper grass texture mapping).
        static GameObject Disc(string name, float rx, float rz, float y, Material mat, Transform parent, int seg = 72)
        {
            var verts = new System.Collections.Generic.List<Vector3> { Vector3.zero };
            var uvs = new System.Collections.Generic.List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                verts.Add(new Vector3(cx * rx, 0f, cz * rz));
                uvs.Add(new Vector2(cx * 0.5f + 0.5f, cz * 0.5f + 0.5f));
            }
            for (int i = 0; i < seg; i++) { tris.Add(0); tris.Add(i + 2); tris.Add(i + 1); }
            var mesh = new Mesh { name = name + "Mesh" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0f, y, 0f);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return g;
        }

        // ---------- outfield & pitch ----------
        static void BuildOutfield(Transform root)
        {
            // Surrounding land (grass / sand) stretching to the backdrop
            var landTex = D.Backdrop == BackdropKind.Desert || D.Backdrop == BackdropKind.Sea
                        || D.Backdrop == BackdropKind.Aurora // snowfield around the dome
                ? SandTex(D.GroundCol) : GrassCheckerTex();
            Disc("Land", 340f, 340f, -0.12f,
                MatLib.GetTextured("LandTex", landTex, new Vector2(46f, 46f)), root, 48);
            // Apron beyond the rope (worn, darker) then the playing outfield disc.
            Disc("Apron", BoundaryX + 7f, BoundaryZ + 7f, 0.0f,
                MatLib.GetTextured("Apron", SquareTex(), new Vector2(16f, 16f)), root);
            Disc("Outfield", BoundaryX, BoundaryZ, 0.02f,
                MatLib.GetTextured("GrassChecker", GrassCheckerTex(), new Vector2(15f, 15f)), root);
            // Worn ring just inside the rope where fielders patrol.
            var wornM = MatLib.GetTextured("WornRing", SquareTex(), new Vector2(20f, 20f));
            int wseg = 72;
            for (int i = 0; i < wseg; i++)
            {
                float a0 = i * Mathf.PI * 2f / wseg, a1 = (i + 1) * Mathf.PI * 2f / wseg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * (BoundaryX - 2.2f), 0.032f, Mathf.Sin(a0) * (BoundaryZ - 2.2f));
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * (BoundaryX - 2.2f), 0.032f, Mathf.Sin(a1) * (BoundaryZ - 2.2f));
                float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
                var strip = MatLib.Box("WornRing", (p0 + p1) / 2f,
                    new Vector3(3.4f, 0.012f, Vector3.Distance(p0, p1) + 0.1f), wornM, root, ang);
                MatLib.NoShadow(strip);
            }
            // v3.1.0: no white 30-yard circle — that is a limited-overs
            // marking and does not belong in Test cricket. A faint darker
            // mowing ring at the same radius keeps ground scale readable.
            var ringM = MatLib.Get("MowRing", Color.Lerp(D.GrassDark, D.GrassLight, 0.25f) * 0.92f);
            int seg = 72;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 p = new Vector3(Mathf.Cos(a) * 27.43f, 0.033f, Mathf.Sin(a) * 27.43f);
                float ang = Mathf.Atan2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Rad2Deg;
                var dash = MatLib.Box("MowRing", p, new Vector3(0.55f, 0.008f, 2.45f), ringM, root, ang + 90f);
                MatLib.NoShadow(dash);
            }
            // Square with visible adjacent strips
            var square = MatLib.Box("Square", new Vector3(0f, 0.035f, 0f), new Vector3(15f, 0.04f, 23.5f),
                MatLib.GetTextured("SquareTex", SquareTex(), new Vector2(2.5f, 5f)), root);
            MatLib.NoShadow(square);
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                var stripLine = MatLib.Box("SquareStrip", new Vector3(i * 3.05f, 0.062f, 0f),
                    new Vector3(0.05f, 0.01f, 24f), MatLib.Get("SquareLine", new Color(0.82f, 0.86f, 0.72f)), root);
                MatLib.NoShadow(stripLine);
            }
        }

        static void BuildPitch(Transform root)
        {
            // Blend apron: pitch edges melt into the square, no hard slab.
            var apron = MatLib.Box("PitchApron", new Vector3(0f, 0.045f, 0f),
                new Vector3(4.9f, 0.05f, 22.6f),
                MatLib.GetTextured("PitchApronTex", SquareTex(), new Vector2(1.6f, 7f)), root);
            MatLib.NoShadow(apron);
            pitchMat = MatLib.GetTextured("PitchTex", PitchTex(), Vector2.one, 0.10f);
            var pitch = MatLib.Box("Pitch", new Vector3(0f, 0.065f, 0f),
                new Vector3(3.05f, 0.06f, 20.12f), pitchMat, root);
            MatLib.NoShadow(pitch);
            var white = MatLib.GetTextured("CreasePaint", CreaseTex(), new Vector2(6f, 1f), 0.05f);
            footmarkBase = Color.Lerp(D.PitchCol, new Color(0.48f, 0.40f, 0.27f), 0.42f);
            footmarkMat = MatLib.Get("Footmarks", footmarkBase);
            foreach (float s in new[] { 1f, -1f })
            {
                float z = s * PitchHalf;
                // Correct Laws markings: bowling crease 2.64m through the
                // stumps, popping crease 1.22m in front (3.66m long),
                // return creases 1.32m either side of middle stump.
                MatLib.Box("BowlingCrease", new Vector3(0f, 0.102f, z), new Vector3(2.64f, 0.012f, 0.06f), white, root);
                MatLib.Box("PoppingCrease", new Vector3(0f, 0.102f, z - s * 1.22f), new Vector3(3.66f, 0.012f, 0.06f), white, root);
                foreach (float x in new[] { -1.32f, 1.32f })
                    MatLib.Box("ReturnCrease", new Vector3(x, 0.102f, z - s * 0.46f), new Vector3(0.06f, 0.012f, 2.14f), white, root);
                // Footmark rough patches (grow/darken with match wear).
                for (int i = 0; i < 14; i++)
                {
                    float fx = (float)(rng.NextDouble() - 0.5) * 2.1f;
                    float fz = z - s * (0.4f + (float)rng.NextDouble() * 3.1f);
                    var fm = MatLib.Box("Footmark", new Vector3(fx, 0.098f, fz),
                        new Vector3(0.11f + (float)rng.NextDouble() * 0.18f, 0.007f,
                                    0.24f + (float)rng.NextDouble() * 0.36f),
                        footmarkMat, root, (float)(rng.NextDouble() - 0.5) * 36f);
                    MatLib.NoShadow(fm);
                    WearPatches.Add(fm.transform);
                    WearPatchBase.Add(fm.transform.localScale);
                }
                // Bowler landing scuffs in the delivery stride.
                for (int i = 0; i < 5; i++)
                {
                    float fx = 0.45f + (float)(rng.NextDouble() - 0.5) * 0.7f;
                    float fz = z + s * (0.5f + (float)rng.NextDouble() * 1.3f);
                    var sc = MatLib.Box("LandingScuff", new Vector3(fx, 0.075f, fz),
                        new Vector3(0.22f + (float)rng.NextDouble() * 0.2f, 0.006f,
                                    0.4f + (float)rng.NextDouble() * 0.4f),
                        footmarkMat, root, (float)(rng.NextDouble() - 0.5) * 24f);
                    MatLib.NoShadow(sc);
                    WearPatches.Add(sc.transform);
                    WearPatchBase.Add(sc.transform.localScale);
                }
                BuildStumps(root, z);
                // Worn bowler run-up: pale worn lane with scuffed centre.
                var runup = MatLib.Box("RunupWear", new Vector3(0.45f, 0.040f, z + s * 6.4f),
                    new Vector3(1.5f, 0.010f, 11.5f),
                    MatLib.GetTextured("RunupTex", SquareTex(), new Vector2(0.8f, 6f)), root);
                MatLib.NoShadow(runup);
                var runupCore = MatLib.Box("RunupCore", new Vector3(0.45f, 0.047f, z + s * 6.4f),
                    new Vector3(0.62f, 0.008f, 11.5f),
                    MatLib.Get("RunupCore", Color.Lerp(D.SquareCol, new Color(0.62f, 0.54f, 0.34f), 0.55f)), root);
                MatLib.NoShadow(runupCore);
            }
            // Adjacent square strips: distinct tint/mow per strip so the
            // square reads as several prepared pitches, match strip centre.
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                var strip = MatLib.Box("SquareStripPitch", new Vector3(i * 3.05f, 0.052f, 0f),
                    new Vector3(2.95f, 0.03f, 20.8f),
                    MatLib.GetTextured("SquareStripTex" + i, SquareTex(),
                        new Vector2(1.2f, 8f)), root);
                strip.GetComponent<MeshRenderer>().sharedMaterial.color =
                    i % 2 == 0 ? new Color(0.66f, 0.78f, 0.62f) : new Color(0.78f, 0.86f, 0.70f);
                MatLib.NoShadow(strip);
            }
            // v2.1.0 surface cracks: thin dark lines in the worn centre,
            // registered as wear patches so they open up as the match ages.
            var crackM = MatLib.Get("PitchCrack", Color.Lerp(D.PitchCol, new Color(0.36f, 0.28f, 0.18f), 0.42f));
            for (int i = 0; i < 14; i++)
            {
                float cx = (float)(rng.NextDouble() - 0.5) * 2.2f;
                float cz = (float)(rng.NextDouble() - 0.5) * 15f;
                var crack = MatLib.Box("PitchCrack", new Vector3(cx, 0.100f, cz),
                    new Vector3(0.014f, 0.006f, 0.28f + (float)rng.NextDouble() * 0.45f),
                    crackM, root, (float)(rng.NextDouble() - 0.5) * 70f);
                MatLib.NoShadow(crack);
                WearPatches.Add(crack.transform);
                WearPatchBase.Add(crack.transform.localScale);
            }
            // Mowing sheen bands across the square (alternating tone).
            for (int i = -2; i <= 2; i++)
            {
                var sheen = MatLib.Box("SquareSheen", new Vector3(i * 3.05f, 0.058f, 0f),
                    new Vector3(2.95f, 0.008f, 23.4f),
                    MatLib.Get(i % 2 == 0 ? "SquareSheenLight" : "SquareSheenDark",
                        i % 2 == 0 ? new Color(0.47f, 0.63f, 0.41f) : new Color(0.43f, 0.59f, 0.38f)),
                    root);
                MatLib.NoShadow(sheen);
            }
            SetPitchWear(0f, 0.35f); // fresh pitch, slight morning moisture
            // Rolled pitch covers at the side of the square
            var coverM = MatLib.Get("Covers", D.Fascia, 0.5f);
            var cover = MatLib.Cyl("PitchCovers", new Vector3(24f, 0.55f, -50f), 0.55f, 7f, coverM, root);
            cover.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            MatLib.Box("CoverFrame", new Vector3(24f, 0.18f, -50f), new Vector3(1.5f, 0.36f, 7.4f),
                MatLib.Get("CoverFrame", new Color(0.35f, 0.38f, 0.42f), 0.6f), root);
            foreach (float dz in new[] { -3.1f, 3.1f })
                foreach (float dx in new[] { -0.62f, 0.62f })
                {
                    var cw = MatLib.Cyl("CoverWheel", new Vector3(24f + dx, 0.30f, -50f + dz), 0.30f, 0.14f,
                        MatLib.Get("CoverWheel", new Color(0.14f, 0.15f, 0.17f), 0.5f), root);
                    cw.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    MatLib.NoShadow(cw);
                }
            AddSign(root, "COVERS", new Vector3(23.35f, 0.85f, -50f), 90f, 0.07f, Color.white);
            // Roller near boundary
            var roller = MatLib.Cyl("Roller", new Vector3(-34f, 0.5f, 46f), 0.5f, 1.8f,
                MatLib.Get("Roller", new Color(0.30f, 0.42f, 0.30f), 0.45f), root);
            roller.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            var rollerFrameM = MatLib.Get("RollerFrame", new Color(0.22f, 0.30f, 0.24f), 0.55f);
            foreach (float dx in new[] { -1.0f, 1.0f })
                MatLib.Box("RollerArm", new Vector3(-34f + dx, 0.55f, 47.3f), new Vector3(0.12f, 0.12f, 2.6f), rollerFrameM, root);
            MatLib.Box("RollerHandle", new Vector3(-34f, 0.85f, 48.55f), new Vector3(2.1f, 0.10f, 0.10f), rollerFrameM, root);
            MatLib.Box("RollerSeat", new Vector3(-34f, 0.95f, 47.9f), new Vector3(0.7f, 0.10f, 0.6f), rollerFrameM, root);
        }

        // v1.3.0 equipment: Laws wicket — stumps 0.71m total (base y=0,
        // top y=0.71; previously centred at 0.45 so the top sat at 0.805),
        // 0.194m between outer centres (9in overall width), wood grain,
        // fictional "TC" sponsor band, LED band + LED bails (barrel +
        // spigots) on a per-end emissive material instance so
        // EquipmentAssets.FlashWicket can light one end and fly its bails
        // off. Bails/stumps live under a per-end root for that animation.
        static void BuildStumps(Transform root, float z)
        {
            float sign = z >= 0f ? 1f : -1f;
            var wicket = new GameObject(sign > 0f ? "WicketStriker" : "WicketBowler").transform;
            wicket.SetParent(root, false);
            wicket.localPosition = new Vector3(0f, 0f, z);
            var stumpM = MatLib.GetTextured("StumpWood", EquipmentAssets.StumpWoodTexture(), Vector2.one, 0.38f);
            var sponsorM = MatLib.GetTextured("StumpSponsorTC", EquipmentAssets.SponsorBandTexture(), Vector2.one, 0.45f);
            var ledM = EquipmentAssets.CreateLedMaterial(); // instance per end
            var grooveM = MatLib.Get("StumpGroove", new Color(0.40f, 0.28f, 0.14f), 0.3f);
            var metalM = MatLib.Get("StumpBaseMetal", new Color(0.32f, 0.34f, 0.38f), 0.65f);
            foreach (float x in new[] { -0.097f, 0f, 0.097f })
            {
                MatLib.Cyl("Stump", new Vector3(x, 0.355f, 0f), 0.018f, 0.71f, stumpM, wicket);
                // Sponsor wrap + LED ring, slightly proud of the wood.
                MatLib.Cyl("StumpSponsor", new Vector3(x, 0.46f, 0f), 0.0195f, 0.17f, sponsorM, wicket);
                MatLib.Cyl("StumpLedBand", new Vector3(x, 0.625f, 0f), 0.0195f, 0.028f, ledM, wicket);
                // Bail grooves near the top.
                foreach (float gy in new[] { 0.688f, 0.668f })
                    MatLib.Cyl("StumpGroove", new Vector3(x, gy, 0f), 0.0186f, 0.009f, grooveM, wicket);
                // Base socket plate on the pitch + collar + ground spike.
                MatLib.Cyl("StumpBasePlate", new Vector3(x, 0.098f, 0f), 0.032f, 0.010f, metalM, wicket);
                MatLib.Cyl("StumpBaseCollar", new Vector3(x, 0.112f, 0f), 0.021f, 0.028f, metalM, wicket);
                var spike = MatLib.Cone("StumpSpike", new Vector3(x, -0.02f, 0f), 0.011f, 0.09f, metalM, wicket);
                spike.transform.localRotation = Quaternion.Euler(180f, 0f, 0f); // point down
                MatLib.NoShadow(spike);
            }
            // Bails: LED barrel + wooden collars/spigots resting in the
            // grooves (spigot ends just past each stump centre).
            var bailWoodM = MatLib.GetTextured("BailWood", WoodTex(), Vector2.one, 0.4f);
            var bails = new System.Collections.Generic.List<Transform>();
            foreach (float bx in new[] { -0.0485f, 0.0485f })
            {
                var bail = new GameObject("Bail").transform;
                bail.SetParent(wicket, false);
                bail.localPosition = new Vector3(bx, 0.716f, 0f);
                var barrel = MatLib.Cyl("BailBarrel", Vector3.zero, 0.0155f, 0.052f, ledM, bail);
                barrel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var collar = MatLib.Cyl("BailCollar", new Vector3(sx * 0.028f, 0f, 0f), 0.0105f, 0.009f, bailWoodM, bail);
                    collar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var spigot = MatLib.Cyl("BailSpigot", new Vector3(sx * 0.040f, 0f, 0f), 0.006f, 0.030f, bailWoodM, bail);
                    spigot.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                bails.Add(bail);
            }
            EquipmentAssets.RegisterWicket(sign, wicket.gameObject, bails, ledM);
        }
        /// Wicket broken at an end (zSign +1 striker / -1 bowler): LED
        /// flash + bails fly off. Reset via EquipmentAssets.ResetWickets.
        public static void FlashWicket(float zSign) { EquipmentAssets.FlashWicket(zSign); }

        // ---------- boundary ----------
        static void BuildBoundary(Transform root)
        {
            // Padded rope: alternating red/white cushion segments
            var red = MatLib.Get("RopeRed", D.RopeA, 0.45f);
            var white = MatLib.Get("RopeWhite", D.RopeB, 0.45f);
            int seg = 84;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * BoundaryX, 0.18f, Mathf.Sin(a0) * BoundaryZ);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * BoundaryX, 0.18f, Mathf.Sin(a1) * BoundaryZ);
                Vector3 mid = (p0 + p1) / 2f; float len = Vector3.Distance(p0, p1);
                float ang = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
                var cushion = MatLib.Box("Rope", mid, new Vector3(0.30f, 0.34f, len + 0.05f), i % 2 == 0 ? red : white, root, ang);
                MatLib.NoShadow(cushion);
                if (i % 7 == 3)
                {
                    Vector3 inward = -new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var ct = new GameObject("CushionText").AddComponent<TextMesh>();
                    ct.transform.SetParent(root, false);
                    ct.transform.position = mid + inward * 0.20f + Vector3.up * 0.02f;
                    ct.transform.rotation = Quaternion.Euler(0f, ang + 90f, 0f);
                    ct.text = "TEST CRICKET"; ct.fontSize = 72; ct.characterSize = 0.045f;
                    ct.anchor = TextAnchor.MiddleCenter; ct.fontStyle = FontStyle.Bold;
                    ct.color = i % 2 == 0 ? Color.white : D.RopeA;
                }
            }
            BuildAdBoards(root);
            // Sightscreens both ends with frame + slats
            var sightM = MatLib.GetTextured("Sightscreen", SightTex(), new Vector2(4f, 2f));
            var frameM = MatLib.Get("SightFrame", new Color(0.22f, 0.28f, 0.24f), 0.5f);
            foreach (float s in new[] { 1f, -1f })
            {
                float z = s * (BoundaryZ + 5.0f);
                MatLib.Box("Sightscreen", new Vector3(0f, 3.9f, z), new Vector3(19f, 7.2f, 0.35f), sightM, root);
                MatLib.Box("SightTop", new Vector3(0f, 7.7f, z), new Vector3(19.6f, 0.4f, 0.65f), frameM, root);
                MatLib.Box("SightSkirt", new Vector3(0f, 0.35f, z), new Vector3(19f, 0.7f, 0.4f), frameM, root);
                foreach (float x in new[] { -9.5f, 9.5f })
                    MatLib.Box("SightSide", new Vector3(x, 3.9f, z), new Vector3(0.4f, 7.6f, 0.5f), frameM, root);
                // v2.1.0 slat shadow lines + panel seams on the face.
                for (int i = 0; i < 5; i++)
                {
                    var slat = MatLib.Box("SightSlat", new Vector3(0f, 1.4f + i * 1.25f, z - s * 0.20f),
                        new Vector3(18.6f, 0.07f, 0.04f), frameM, root);
                    MatLib.NoShadow(slat);
                }
                foreach (float x in new[] { -4.75f, 0f, 4.75f })
                {
                    var seam = MatLib.Box("SightSeam", new Vector3(x, 3.9f, z - s * 0.20f),
                        new Vector3(0.07f, 7.0f, 0.04f), frameM, root);
                    MatLib.NoShadow(seam);
                }
                foreach (float x in new[] { -8.8f, 0f, 8.8f })
                    MatLib.Cyl("SightPost", new Vector3(x, 3.9f, z + s * 0.55f), 0.15f, 7.6f, frameM, root);
                foreach (float x in new[] { -7.5f, 7.5f })
                {
                    var wheel = MatLib.Cyl("SightWheel", new Vector3(x, 0.42f, z + s * 0.8f), 0.42f, 0.22f, frameM, root);
                    wheel.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                }
                // Diagonal cross braces on the back frame.
                foreach (float bx in new[] { -4.7f, 4.7f })
                {
                    Vector3 bFrom = new Vector3(bx - 4.2f, 0.7f, z + s * 0.62f);
                    Vector3 bTo = new Vector3(bx + 4.2f, 7.1f, z + s * 0.62f);
                    var brace = MatLib.Cyl("SightBrace", (bFrom + bTo) / 2f, 0.07f,
                        Vector3.Distance(bFrom, bTo), frameM, root);
                    brace.transform.rotation = Quaternion.FromToRotation(Vector3.up, (bTo - bFrom).normalized);
                    MatLib.NoShadow(brace);
                }
            }
        }

        static void BuildAdBoards(Transform root)
        {
            string[] brands = { "SKYLINE", "NOVA COLA", "PEAK GEAR", "ORBIT BANK", "VELOCE", "HARBOUR AIR", "TEST CRICKET", "EMERALD" };
            Color[] cols = { new Color(0.05f, 0.25f, 0.55f), new Color(0.75f, 0.10f, 0.12f), new Color(0.05f, 0.45f, 0.30f),
                             new Color(0.10f, 0.10f, 0.38f), new Color(0.85f, 0.52f, 0.05f), new Color(0.08f, 0.52f, 0.68f),
                             new Color(0.06f, 0.16f, 0.28f), new Color(0.05f, 0.55f, 0.38f) };
            int seg = 36;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                if (Mathf.Abs(Mathf.Sin(a)) > 0.965f) continue; // sightscreen gaps
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = new Vector3(dir.x * (BoundaryX + 3.0f), 0.62f, dir.z * (BoundaryZ + 3.0f));
                float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                int b = i % brands.Length;
                var board = MatLib.BoxRot("AdBoard", p, new Vector3(11.5f, 1.3f, 0.22f),
                    MatLib.GetEmissive("Ad" + b, cols[b], cols[b] * 0.55f, 0.55f), root, Quaternion.Euler(-8f, ang, 0f));
                MatLib.NoShadow(board);
                var topStrip = MatLib.Box("AdTop", p + Vector3.up * 0.72f - dir * 0.06f,
                    new Vector3(11.5f, 0.14f, 0.3f),
                    MatLib.GetEmissive("AdLed" + b, cols[b] * 1.15f, cols[b], 0.85f), root, ang);
                MatLib.NoShadow(topStrip);
                var divider = MatLib.Box("AdDivider", p - dir * 0.10f,
                    new Vector3(0.14f, 1.34f, 0.26f),
                    MatLib.Get("AdLeg", new Color(0.30f, 0.33f, 0.37f), 0.6f), root, ang);
                MatLib.NoShadow(divider);
                var adShadow = MatLib.Box("AdShadow", p - dir * 0.85f + Vector3.down * 0.58f,
                    new Vector3(11.5f, 0.02f, 1.5f),
                    MatLib.Get("AdGroundShadow", new Color(0.16f, 0.24f, 0.14f)), root, ang);
                MatLib.NoShadow(adShadow);
                foreach (float off in new[] { -4.6f, 4.6f })
                {
                    Vector3 legP = p + new Vector3(-dir.z, 0f, dir.x) * off + dir * 0.45f;
                    var leg = MatLib.Box("AdLeg", new Vector3(legP.x, 0.3f, legP.z),
                        new Vector3(0.16f, 0.65f, 0.16f), MatLib.Get("AdLeg", new Color(0.30f, 0.33f, 0.37f), 0.6f), root, ang);
                    MatLib.NoShadow(leg);
                }
                var tm = new GameObject("AdText").AddComponent<TextMesh>();
                tm.transform.SetParent(root, false);
                tm.transform.position = p - dir * 0.22f + Vector3.up * 0.08f;
                tm.transform.rotation = Quaternion.Euler(0f, ang, 0f);
                tm.text = brands[b]; tm.fontSize = 72; tm.characterSize = 0.085f; tm.anchor = TextAnchor.MiddleCenter;
                tm.color = Color.white; tm.fontStyle = FontStyle.Bold;
            }
        }

        // ---------- stands bowl ----------
        static void BuildStands(Transform root)
        {
            var crowdMats = new[]
            {
                MatLib.GetTextured("CrowdTier0", CrowdTex(D.Seat0, 101), new Vector2(2.6f, 1.0f)),
                MatLib.GetTextured("CrowdTier1", CrowdTex(D.Seat1, 202), new Vector2(2.6f, 1.0f)),
                MatLib.GetTextured("CrowdTier2", CrowdTex(D.Seat2, 303), new Vector2(2.6f, 1.0f)),
            };
            CrowdMats.AddRange(crowdMats);
            var fasciaM = MatLib.Get("Fascia", D.Fascia, 0.5f);
            var fasciaGold = MatLib.Get("FasciaGold", D.FasciaAccent, 0.5f);
            var wallTex = D.Backdrop == BackdropKind.HeritageTown ? BrickTex(D.WallCol, 71)
                        : D.Backdrop == BackdropKind.Desert ? SandTex(D.WallCol)
                        : D.Backdrop == BackdropKind.Tropical ? TimberTex(D.WallCol, 71)
                        : ConcreteTex(D.WallCol, 71); // Aurora: pale ice-concrete
            var concreteM = MatLib.GetTextured("Concrete", wallTex, new Vector2(4f, 1f));
            var roofM = MatLib.GetTextured("RoofTex", RoofTex(D.RoofCol, 73), new Vector2(8f, 3f), 0.5f);
            var columnM = MatLib.Get("Column", new Color(0.45f, 0.48f, 0.52f), 0.6f);
            var aisleM = MatLib.Get("Aisle", new Color(0.78f, 0.80f, 0.82f));
            var bannerCols = new[] { new Color(0.05f, 0.55f, 0.38f), new Color(0.78f, 0.14f, 0.18f),
                                     new Color(0.95f, 0.75f, 0.25f), new Color(0.10f, 0.35f, 0.75f) };

            var ringGlassM = D.RoofStyle == 6
                ? MatLib.GetTextured("RingGlass", GlassTex(new Color(0.35f, 0.80f, 0.82f), 99),
                    new Vector2(2f, 1f), 0.85f)
                : null;
            int seg = 44;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 tangent = new Vector3(-dir.z, 0f, dir.x);
                float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                // raked crowd tiers (count/height vary per ground)
                for (int tier = 0; tier < D.Tiers; tier++)
                {
                    float rx = BoundaryX + 8.5f + tier * 4.6f, rz = BoundaryZ + 8.5f + tier * 4.6f;
                    float y = (2.4f + tier * 3.1f) * D.StandScale;
                    Vector3 p = new Vector3(dir.x * rx, y, dir.z * rz);
                    // Raked seating bank leaning back like a real stand.
                    var b = MatLib.BoxRot("StandTier" + tier, p, new Vector3(13.6f, 3.6f * D.StandScale, 5.2f), crowdMats[tier], root,
                        Quaternion.Euler(0f, ang, 0f) * Quaternion.Euler(-16f, 0f, 0f));
                    MatLib.NoShadow(b);
                    // Layered depth: seat-row ledge + front crowd lip offset toward pitch.
                    var seatCol = tier == 0 ? D.Seat0 : tier == 1 ? D.Seat1 : D.Seat2;
                    Vector3 ledgeP = new Vector3(dir.x * (rx - 2.75f), y - 1.28f * D.StandScale, dir.z * (rz - 2.75f));
                    var ledge = MatLib.Box("SeatLedge", ledgeP, new Vector3(13.6f, 0.22f, 0.55f),
                        MatLib.Get("SeatLedge" + tier, seatCol * 0.85f, 0.35f), root, ang);
                    MatLib.NoShadow(ledge);
                    // Hospitality / executive-box glass band above the first tier.
                    if (tier == 0 && D.Tiers >= 2)
                    {
                        Vector3 hp = new Vector3(dir.x * (rx + 2.9f), y + 2.15f * D.StandScale, dir.z * (rz + 2.9f));
                        var hosp = MatLib.Box("Hospitality", hp, new Vector3(13.6f, 1.15f, 0.35f),
                            MatLib.GetTextured("HospGlass", GlassTex(new Color(0.45f, 0.66f, 0.82f), 97), new Vector2(2f, 0.5f), 0.8f), root, ang);
                        MatLib.NoShadow(hosp);
                    }
                    // Vomitory (dark tunnel opening) every 4 segments.
                    if (i % 4 == 2)
                    {
                        Vector3 vp = new Vector3(dir.x * (rx - 2.45f), y - 0.5f, dir.z * (rz - 2.45f));
                        var vom = MatLib.Box("Vomitory", vp, new Vector3(2.0f, 2.3f, 0.3f),
                            MatLib.Get("VomitoryDark", new Color(0.05f, 0.06f, 0.08f)), root, ang);
                        MatLib.NoShadow(vom);
                    }
                    // fascia band at front of each tier
                    Vector3 fp = new Vector3(dir.x * (rx - 2.6f), y - 1.55f * D.StandScale, dir.z * (rz - 2.6f));
                    var f = MatLib.Box("Fascia", fp, new Vector3(13.6f, 0.55f, 0.25f), tier == 1 ? fasciaGold : fasciaM, root, ang);
                    MatLib.NoShadow(f);
                }
                // base wall + concourse
                Vector3 wp = new Vector3(dir.x * (BoundaryX + 5.6f), 1.0f, dir.z * (BoundaryZ + 5.6f));
                var wall = MatLib.Box("BaseWall", wp, new Vector3(13.6f, 2.0f, 0.6f), concreteM, root, ang);
                MatLib.NoShadow(wall);
                if (i % 8 == 4)
                {
                    float signR = D.Tiers >= 2 ? 11.4f : 8.5f;
                    Vector3 sp2 = new Vector3(dir.x * (BoundaryX + signR), (2.4f + 3.1f) * D.StandScale - 1.55f * D.StandScale,
                        dir.z * (BoundaryZ + signR));
                    var signTm = new GameObject("FasciaSign").AddComponent<TextMesh>();
                    signTm.transform.SetParent(root, false);
                    signTm.transform.position = sp2 - dir * 0.35f;
                    signTm.transform.rotation = Quaternion.Euler(0f, ang, 0f);
                    signTm.text = D.Name.ToUpperInvariant();
                    signTm.fontSize = 72; signTm.characterSize = 0.075f;
                    signTm.anchor = TextAnchor.MiddleCenter; signTm.fontStyle = FontStyle.Bold;
                    signTm.color = D.FasciaAccent;
                }
                // Fan banner draped on the tier front occasionally.
                if (i % 6 == 3)
                {
                    Vector3 bp = new Vector3(dir.x * (BoundaryX + 5.95f), 2.9f * D.StandScale, dir.z * (BoundaryZ + 5.95f));
                    var banner = MatLib.Box("FanBanner", bp, new Vector3(6.5f, 1.5f, 0.12f),
                        MatLib.Get("Banner" + (i / 6 % 4), bannerCols[i / 6 % 4], 0.25f), root, ang);
                    MatLib.NoShadow(banner);
                }
                // aisle stairs every 4 segments
                if (i % 4 == 0)
                {
                    for (int tier = 0; tier < D.Tiers; tier++)
                    {
                        float rx = BoundaryX + 8.5f + tier * 4.6f, rz = BoundaryZ + 8.5f + tier * 4.6f;
                        Vector3 p = new Vector3(dir.x * rx, (2.45f + tier * 3.1f) * D.StandScale, dir.z * rz) + tangent * 6.2f;
                        var aisle = MatLib.Box("Aisle", p, new Vector3(1.1f, 3.5f * D.StandScale, 5.1f), aisleM, root, ang);
                        MatLib.NoShadow(aisle);
                        // Stair railings both sides of the aisle.
                        foreach (float sideOff in new[] { -0.62f, 0.62f })
                        {
                            Vector3 rFrom = p + tangent * sideOff - dir * 2.4f + Vector3.up * (-0.9f * D.StandScale);
                            Vector3 rTo = p + tangent * sideOff + dir * 2.4f + Vector3.up * (1.5f * D.StandScale);
                            var rail = MatLib.Cyl("AisleRail", (rFrom + rTo) / 2f, 0.045f,
                                Vector3.Distance(rFrom, rTo), columnM, root);
                            rail.transform.rotation = Quaternion.FromToRotation(Vector3.up, (rTo - rFrom).normalized);
                            MatLib.NoShadow(rail);
                        }
                    }
                }
                // roof: style varies per ground
                float roofY = (D.Tiers >= 3 ? 13.6f : 10.6f) * D.StandScale + 1.2f;
                bool hasRoof = D.RoofStyle != 2 || dir.x > 0.15f; // Highland: roof one side only
                if (hasRoof && D.RoofStyle == 3)
                {
                    // Desert pergola: sandstone slats
                    for (int slat = 0; slat < 4; slat++)
                    {
                        float rr = 10.5f + slat * 3.4f;
                        Vector3 sp = new Vector3(dir.x * (BoundaryX + rr), roofY, dir.z * (BoundaryZ + rr));
                        var sl = MatLib.BoxRot("Pergola", sp, new Vector3(14.2f, 0.28f, 1.5f), roofM, root,
                            Quaternion.Euler(0f, ang, 0f));
                        MatLib.NoShadow(sl);
                    }
                }
                else if (hasRoof && D.RoofStyle == 5)
                {
                    // Monsoon terraced canopy: three planted steps rising
                    // away from the pitch (radii/heights shared with the
                    // StadiumUpgrade5 planter layer — keep in sync).
                    var terraceM = MatLib.Get("TerraceGreen", D.TreeCol, 0.3f);
                    float[] stepR = { 10.5f, 15.0f, 19.5f };
                    float[] stepY = { -0.8f, 0.2f, 1.2f };
                    for (int step = 0; step < 3; step++)
                    {
                        Vector3 sp = new Vector3(dir.x * (BoundaryX + stepR[step]),
                            roofY + stepY[step], dir.z * (BoundaryZ + stepR[step]));
                        var slab = MatLib.BoxRot("TerraceCanopy", sp,
                            new Vector3(14.2f, 0.30f, 5.6f), roofM, root,
                            Quaternion.Euler(0f, ang, 0f) * Quaternion.Euler(-6f, 0f, 0f));
                        MatLib.NoShadow(slab);
                        // Planted green lip on the front edge of each terrace.
                        Vector3 lipP = new Vector3(dir.x * (BoundaryX + stepR[step] - 2.6f),
                            roofY + stepY[step] + 0.28f, dir.z * (BoundaryZ + stepR[step] - 2.6f));
                        var lip = MatLib.Box("TerraceLip", lipP,
                            new Vector3(14.2f, 0.42f, 0.7f), terraceM, root, ang);
                        MatLib.NoShadow(lip);
                    }
                    Vector3 edgeP5 = new Vector3(dir.x * (BoundaryX + 7.6f), roofY - 1.15f,
                        dir.z * (BoundaryZ + 7.6f));
                    var edge5 = MatLib.Box("RoofEdge", edgeP5, new Vector3(14.2f, 0.65f, 0.4f), fasciaM, root, ang);
                    MatLib.NoShadow(edge5);
                    Vector3 trussFrom5 = new Vector3(dir.x * (BoundaryX + 20.5f), roofY * 0.55f, dir.z * (BoundaryZ + 20.5f));
                    var truss5 = MatLib.Cyl("RoofTruss", (trussFrom5 + edgeP5) / 2f, 0.13f,
                        Vector3.Distance(trussFrom5, edgeP5), columnM, root);
                    truss5.transform.rotation = Quaternion.FromToRotation(Vector3.up, (edgeP5 - trussFrom5).normalized);
                    MatLib.NoShadow(truss5);
                }
                else if (hasRoof && D.RoofStyle == 6)
                {
                    // Aurora enclosed ring roof: deep inward-sloping ring,
                    // glowing inner rim, translucent panel inlays alternating
                    // segments (rim radius/height shared with StadiumUpgrade5).
                    Vector3 rp6 = new Vector3(dir.x * (BoundaryX + 14.0f), roofY + 0.4f,
                        dir.z * (BoundaryZ + 14.0f));
                    var ring = MatLib.BoxRot("RingRoof", rp6, new Vector3(14.2f, 0.35f, 18.0f), roofM, root,
                        Quaternion.Euler(0f, ang, 0f) * Quaternion.Euler(-13f, 0f, 0f));
                    MatLib.NoShadow(ring);
                    if (i % 2 == 0)
                    {
                        // Translucent-feel glass panel inlay on the ring.
                        Vector3 pp6 = new Vector3(dir.x * (BoundaryX + 16.0f), roofY + 0.85f,
                            dir.z * (BoundaryZ + 16.0f));
                        var panel = MatLib.BoxRot("RingPanel", pp6, new Vector3(12.0f, 0.12f, 7.0f), ringGlassM, root,
                            Quaternion.Euler(0f, ang, 0f) * Quaternion.Euler(-13f, 0f, 0f));
                        MatLib.NoShadow(panel);
                    }
                    Vector3 rimP = new Vector3(dir.x * (BoundaryX + 5.8f), roofY - 2.2f,
                        dir.z * (BoundaryZ + 5.8f));
                    var rim = MatLib.Box("RingRim", rimP, new Vector3(14.2f, 0.55f, 0.45f),
                        MatLib.GetEmissive("AuroraRim", D.FasciaAccent, D.FasciaAccent, 0.9f), root, ang);
                    MatLib.NoShadow(rim);
                    // Radial spokes tying the inner rim back to the columns.
                    foreach (float tOff in new[] { -4.6f, 4.6f })
                    {
                        Vector3 sFrom = new Vector3(dir.x * (BoundaryX + 21.5f), roofY + 1.6f,
                            dir.z * (BoundaryZ + 21.5f)) + tangent * tOff;
                        Vector3 sTo = rimP + Vector3.up * 0.4f + tangent * tOff;
                        var spoke = MatLib.Cyl("RingSpoke", (sFrom + sTo) / 2f, 0.09f,
                            Vector3.Distance(sFrom, sTo), columnM, root);
                        spoke.transform.rotation = Quaternion.FromToRotation(Vector3.up, (sTo - sFrom).normalized);
                        MatLib.NoShadow(spoke);
                    }
                }
                else if (hasRoof)
                {
                    float tilt = D.RoofStyle == 1 ? (i % 2 == 0 ? -17f : -5f) : -9f; // Harbour sails alternate
                    float lift = D.RoofStyle == 1 && i % 2 == 0 ? 1.6f : 0f;
                    Vector3 rp = new Vector3(dir.x * (BoundaryX + 15.5f), roofY + lift, dir.z * (BoundaryZ + 15.5f));
                    var roof = MatLib.BoxRot("Roof", rp, new Vector3(14.2f, 0.30f, 14.5f), roofM, root,
                        Quaternion.Euler(0f, ang, 0f) * Quaternion.Euler(tilt, 0f, 0f));
                    MatLib.NoShadow(roof);
                    // Roof front edge beam in fascia colour + diagonal truss to column.
                    Vector3 edgeP = new Vector3(dir.x * (BoundaryX + 8.6f), roofY + lift - 1.05f, dir.z * (BoundaryZ + 8.6f));
                    var edge = MatLib.Box("RoofEdge", edgeP, new Vector3(14.2f, 0.65f, 0.4f), fasciaM, root, ang);
                    MatLib.NoShadow(edge);
                    Vector3 trussFrom = new Vector3(dir.x * (BoundaryX + 20.5f), roofY * 0.55f, dir.z * (BoundaryZ + 20.5f));
                    Vector3 trussTo = edgeP + Vector3.up * 0.4f;
                    Vector3 trussMid = (trussFrom + trussTo) / 2f;
                    float trussLen = Vector3.Distance(trussFrom, trussTo);
                    var truss = MatLib.Cyl("RoofTruss", trussMid, 0.13f, trussLen, columnM, root);
                    truss.transform.rotation = Quaternion.FromToRotation(Vector3.up, (trussTo - trussFrom).normalized);
                    MatLib.NoShadow(truss);
                    // Roof underside radial beams (contact shading structure).
                    foreach (float tOff in new[] { -4.6f, 0f, 4.6f })
                    {
                        Vector3 bFrom = new Vector3(dir.x * (BoundaryX + 21.5f), roofY + lift + 0.55f, dir.z * (BoundaryZ + 21.5f)) + tangent * tOff;
                        Vector3 bTo = edgeP + Vector3.up * 0.55f + tangent * tOff;
                        var beam = MatLib.Cyl("RoofBeam", (bFrom + bTo) / 2f, 0.09f,
                            Vector3.Distance(bFrom, bTo), columnM, root);
                        beam.transform.rotation = Quaternion.FromToRotation(Vector3.up, (bTo - bFrom).normalized);
                        MatLib.NoShadow(beam);
                    }
                }
                if (hasRoof)
                {
                    Vector3 cp = new Vector3(dir.x * (BoundaryX + 20.5f), roofY / 2f, dir.z * (BoundaryZ + 20.5f));
                    var col = MatLib.Cyl("RoofColumn", cp, 0.28f, roofY, columnM, root);
                    MatLib.NoShadow(col);
                }
                // flag on roof rim every 2 segments
                if (i % 2 == 0)
                {
                    Vector3 poleBase = new Vector3(dir.x * (BoundaryX + 21.5f), roofY + 0.6f, dir.z * (BoundaryZ + 21.5f));
                    MatLib.Cyl("FlagPole", poleBase + Vector3.up * 1.6f, 0.05f, 3.2f, columnM, root);
                    var flag = MatLib.Box("Flag", poleBase + Vector3.up * 2.75f + tangent * 0.75f,
                        new Vector3(1.5f, 0.85f, 0.04f), MatLib.Get("Flag" + (i / 2 % 4), bannerCols[i / 2 % 4], 0.3f), root,
                        ang + 18f);
                    MatLib.NoShadow(flag);
                    AnimFlags.Add(flag.transform);
                }
            }
        }

        // ---------- pavilion, media box, big screen ----------
        static void BuildPavilionAndScreen(Transform root)
        {
            var pavTex = D.Backdrop == BackdropKind.HeritageTown ? BrickTex(D.PavilionWall, 81)
                       : D.Backdrop == BackdropKind.Desert ? SandTex(D.PavilionWall)
                       : D.Backdrop == BackdropKind.Tropical ? TimberTex(D.PavilionWall, 81)
                       : D.Backdrop == BackdropKind.Aurora
                           ? WindowsTex(D.PavilionWall, new Color(0.20f, 0.62f, 0.66f), 81)
                       : WindowsTex(D.PavilionWall, new Color(0.18f, 0.32f, 0.45f), 81);
            var wallM = MatLib.GetTextured("PavilionWall", pavTex, new Vector2(3f, 1.2f));
            var roofM = MatLib.Get("PavRoof", D.PavilionRoof, 0.5f);
            float px = BoundaryX + 13f;
            MatLib.Box("Pavilion", new Vector3(px, 5.5f, 0f), new Vector3(9f, 11f, 30f), wallM, root);
            MatLib.Box("PavilionRoof", new Vector3(px, 11.4f, 0f), new Vector3(10.5f, 0.7f, 32f), roofM, root);
            // balcony + railing facing pitch
            MatLib.Box("Balcony", new Vector3(px - 5.4f, 6.4f, 0f), new Vector3(2.2f, 0.35f, 26f),
                MatLib.GetTextured("Concrete", ConcreteTex(new Color(0.62f, 0.64f, 0.66f), 71), new Vector2(4f, 1f)), root);
            MatLib.Box("BalconyRail", new Vector3(px - 6.4f, 7.1f, 0f), new Vector3(0.12f, 1.0f, 26f),
                MatLib.Get("Rail", new Color(0.25f, 0.30f, 0.34f), 0.6f), root);
            // dressing-room entrance + steps
            MatLib.Box("PavilionDoor", new Vector3(px - 4.6f, 1.6f, 0f), new Vector3(0.3f, 3.2f, 4.2f),
                MatLib.Get("Door", new Color(0.12f, 0.16f, 0.20f)), root);
            for (int i = 0; i < 3; i++)
                MatLib.Box("PavilionStep", new Vector3(px - 5.2f - i * 0.55f, 0.18f + (2 - i) * 0.16f, 0f),
                    new Vector3(0.6f, 0.32f, 5.5f), MatLib.Get("Step", new Color(0.70f, 0.70f, 0.68f)), root);
            // Dressing-room balcony: seated player silhouettes watching.
            var silM = MatLib.Get("BalconyFigure", new Color(0.16f, 0.18f, 0.22f), 0.3f);
            var silKit = MatLib.Get("BalconyKit", new Color(0.92f, 0.91f, 0.86f), 0.3f);
            for (int i = 0; i < 7; i++)
            {
                float fz = -9f + i * 3f;
                MatLib.Capsule("BalconyFigure", new Vector3(px - 5.7f, 7.15f, fz), 0.21f, 0.75f,
                    i % 2 == 0 ? silKit : silM, root);
                MatLib.Sph("BalconyHead", new Vector3(px - 5.7f, 7.85f, fz), 0.17f,
                    MatLib.Get("BalconySkin", new Color(0.72f, 0.52f, 0.38f), 0.35f), root);
            }
            AddSign(root, D.Name.ToUpperInvariant(), new Vector3(px - 4.75f, 9.6f, 0f), 90f, 0.085f, D.Fascia);
            BuildPavilionVariant(root, px);
            // clock on pavilion
            var clock = MatLib.Cyl("Clock", new Vector3(px - 4.7f, 10.2f, 9f), 0.85f, 0.18f,
                MatLib.Get("ClockFace", new Color(0.96f, 0.95f, 0.90f)), root);
            clock.transform.rotation = Quaternion.Euler(0f, 0f, 90f);

            // Media / press box opposite
            var glassM = MatLib.GetTextured("MediaGlass",
                WindowsTex(new Color(0.20f, 0.26f, 0.34f), new Color(0.45f, 0.68f, 0.85f), 91), new Vector2(3f, 1f), 0.7f);
            MatLib.Box("MediaBox", new Vector3(-px, 7.5f, -18f), new Vector3(8f, 7f, 22f), glassM, root);
            MatLib.Box("MediaRoof", new Vector3(-px, 11.3f, -18f), new Vector3(9.5f, 0.6f, 24f), roofM, root);
            AddSign(root, "MEDIA CENTRE", new Vector3(-px + 4.2f, 10.2f, -18f), -90f, 0.09f, Color.white);

            // Big screen / scoreboard
            float sx = -(BoundaryX + 12f), sz = 26f;
            MatLib.Box("ScreenFrame", new Vector3(sx, 7.5f, sz), new Vector3(1.2f, 9.5f, 19f),
                MatLib.Get("ScreenFrame", new Color(0.08f, 0.10f, 0.14f), 0.6f), root);
            var screen = MatLib.Box("BigScreen", new Vector3(sx + 0.7f, 7.8f, sz), new Vector3(0.25f, 8.2f, 17.6f),
                MatLib.GetEmissive("ScreenGlow", new Color(0.04f, 0.14f, 0.30f), new Color(0.05f, 0.20f, 0.45f), 0.9f), root);
            MatLib.NoShadow(screen);
            foreach (float dz in new[] { -7f, 7f })
                MatLib.Cyl("ScreenPost", new Vector3(sx, 1.6f, sz + dz), 0.35f, 3.2f,
                    MatLib.Get("Column", new Color(0.45f, 0.48f, 0.52f), 0.6f), root);
            AddSign(root, D.Name.ToUpperInvariant(), new Vector3(sx + 0.95f, 10.6f, sz), -90f, 0.11f, new Color(0.95f, 0.78f, 0.30f));
            screenLine1 = AddSign(root, "EMERALD XI  v  CRIMSON XI", new Vector3(sx + 0.95f, 8.6f, sz), -90f, 0.10f, Color.white);
            screenLine2 = AddSign(root, "DAY 1  -  SESSION 1", new Vector3(sx + 0.95f, 6.9f, sz), -90f, 0.09f, new Color(0.55f, 0.90f, 0.75f));
        }

        static TextMesh AddSign(Transform root, string text, Vector3 pos, float rotY, float charSize, Color col)
        {
            var tm = new GameObject("Sign_" + text).AddComponent<TextMesh>();
            tm.transform.SetParent(root, false);
            tm.transform.position = pos;
            tm.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            tm.text = text; tm.fontSize = 72; tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter; tm.color = col; tm.fontStyle = FontStyle.Bold;
            return tm;
        }

        // ---------- floodlights ----------
        static void BuildFloodlights(Transform root)
        {
            var poleM = MatLib.Get("Pole", new Color(0.52f, 0.55f, 0.60f), 0.65f);
            lampGlowMat = new Material(MatLib.GetTextured("LampArray", LampTex(), Vector2.one, 0.6f)) { name = "LampArrayGlow" };
            var lampM = lampGlowMat;
            SetFloodlightGlow(D.Backdrop == BackdropKind.Aurora ? 0.85f
                            : D.Backdrop == BackdropKind.Desert ? 0.55f
                            : D.Backdrop == BackdropKind.HeritageTown ? 0.35f
                            : D.Backdrop == BackdropKind.Tropical ? 0.30f : 0.08f);
            var frameM = MatLib.Get("LampFrame", new Color(0.18f, 0.20f, 0.24f), 0.6f);
            foreach (var s in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector3 p = new Vector3(s.x * (BoundaryX + 24f), 0f, s.y * (BoundaryZ + 24f));
                MatLib.Cyl("FloodBase", p + Vector3.up * 1f, 1.1f, 2f, frameM, root);
                MatLib.Cyl("FloodPole", p + Vector3.up * 19f, 0.36f, 38f, poleM, root);
                float ang = Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg;
                Vector3 head = p + Vector3.up * 38.5f;
                MatLib.Box("FloodFrame", head, new Vector3(7.2f, 3.8f, 0.45f), frameM, root, ang);
                Vector3 toPitch = (-p).normalized;
                var lamps = MatLib.Box("FloodLamps", head + toPitch * 0.32f, new Vector3(6.8f, 3.4f, 0.18f), lampM, root, ang);
                MatLib.NoShadow(lamps);
            }
        }

        // ---------- pavilion variants ----------
        static void BuildPavilionVariant(Transform root, float px)
        {
            if (D.Backdrop == BackdropKind.HeritageTown)
            {
                // Clock tower with spire beside the brick pavilion
                var brickM = MatLib.GetTextured("TowerBrick", BrickTex(D.PavilionWall, 83), new Vector2(1.5f, 3f));
                MatLib.Box("ClockTower", new Vector3(px, 9f, -19f), new Vector3(6f, 18f, 6f), brickM, root);
                var spire = MatLib.Cone("Spire", new Vector3(px, 21.5f, -19f), 4.6f, 7f,
                    MatLib.Get("Spire", D.PavilionRoof, 0.5f), root);
                MatLib.NoShadow(spire);
                var clock = MatLib.Cyl("TowerClock", new Vector3(px - 3.15f, 15.5f, -19f), 1.7f, 0.22f,
                    MatLib.Get("ClockFace", new Color(0.96f, 0.95f, 0.90f)), root);
                clock.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                MatLib.Box("ClockHandH", new Vector3(px - 3.32f, 15.9f, -19f), new Vector3(0.06f, 0.85f, 0.12f),
                    MatLib.Get("ClockHands", new Color(0.08f, 0.08f, 0.10f)), root);
                MatLib.Box("ClockHandM", new Vector3(px - 3.32f, 15.5f, -18.55f), new Vector3(0.06f, 0.12f, 0.95f),
                    MatLib.Get("ClockHands", new Color(0.08f, 0.08f, 0.10f)), root);
                // Traditional manual scoreboard
                float sx2 = BoundaryX + 10f;
                MatLib.Box("OldScoreboard", new Vector3(sx2, 4.6f, 24f), new Vector3(1.0f, 7.5f, 13f),
                    MatLib.Get("OldBoard", new Color(0.10f, 0.22f, 0.16f), 0.4f), root);
                AddSign(root, "SCOREBOARD", new Vector3(sx2 - 0.6f, 7.6f, 24f), 90f, 0.09f, Color.white);
                AddSign(root, "EMERALD  0 - 0", new Vector3(sx2 - 0.6f, 5.9f, 24f), 90f, 0.085f, new Color(0.95f, 0.88f, 0.60f));
                AddSign(root, "CRIMSON  TO BAT", new Vector3(sx2 - 0.6f, 4.3f, 24f), 90f, 0.085f, Color.white);
                for (int gi = 0; gi < 5; gi++)
                    MatLib.Box("ScoreGrid", new Vector3(sx2 - 0.55f, 2.4f + gi * 1.05f, 24f),
                        new Vector3(0.06f, 0.07f, 12.2f), MatLib.Get("ScoreGrid", new Color(0.85f, 0.82f, 0.70f)), root);
                AddSign(root, "LAST MAN  0   OVERS  0   WKT  0", new Vector3(sx2 - 0.6f, 2.9f, 24f), 90f, 0.07f, new Color(0.85f, 0.90f, 0.80f));
            }
            else if (D.Backdrop == BackdropKind.Desert)
            {
                // Sandstone arches across the pavilion front
                var archM = MatLib.Get("ArchDark", new Color(0.30f, 0.20f, 0.12f), 0.3f);
                for (int i = 0; i < 5; i++)
                {
                    float z = -11f + i * 5.5f;
                    MatLib.Box("Arch", new Vector3(px - 4.62f, 3.4f, z), new Vector3(0.25f, 5.6f, 3.0f), archM, root);
                    var archTop = MatLib.Cyl("ArchTop", new Vector3(px - 4.62f, 6.2f, z), 1.5f, 0.25f, archM, root);
                    archTop.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                }
                // Dome on the pavilion roof
                var dome = MatLib.Sph("Dome", new Vector3(px, 11.8f, 0f), 4.2f,
                    MatLib.Get("Dome", new Color(0.10f, 0.52f, 0.55f), 0.65f), root);
                dome.transform.localScale = new Vector3(dome.transform.localScale.x,
                    dome.transform.localScale.y * 0.62f, dome.transform.localScale.z);
                MatLib.Cyl("DomeFinial", new Vector3(px, 15.2f, 0f), 0.09f, 1.6f,
                    MatLib.Get("Finial", new Color(0.90f, 0.72f, 0.28f), 0.7f), root);
            }
            else if (D.Backdrop == BackdropKind.Sea)
            {
                // Glass front + teal fins
                var glassM = MatLib.GetTextured("PavGlass",
                    WindowsTex(new Color(0.75f, 0.88f, 0.92f), new Color(0.25f, 0.62f, 0.75f), 87), new Vector2(4f, 1.4f), 0.8f);
                MatLib.Box("PavGlassFront", new Vector3(px - 4.62f, 5.2f, 0f), new Vector3(0.25f, 8.6f, 27f), glassM, root);
                for (int i = 0; i < 7; i++)
                    MatLib.Box("PavFin", new Vector3(px - 5.1f, 5.6f, -12f + i * 4f), new Vector3(1.1f, 9.6f, 0.35f),
                        MatLib.Get("PavFin", D.Fascia, 0.55f), root);
            }
            else if (D.Backdrop == BackdropKind.Mountains)
            {
                // Timber beams + pitched roof
                var timberM = MatLib.Get("Timber", new Color(0.32f, 0.22f, 0.14f), 0.35f);
                for (int i = 0; i < 8; i++)
                    MatLib.Box("TimberBeam", new Vector3(px - 4.62f, 5.5f, -13f + i * 3.7f),
                        new Vector3(0.3f, 11f, 0.45f), timberM, root);
                var pitch1 = MatLib.BoxRot("PitchedRoof", new Vector3(px - 2.4f, 12.9f, 0f),
                    new Vector3(6.4f, 0.35f, 31f), MatLib.Get("PavRoof", D.PavilionRoof, 0.5f), root,
                    Quaternion.Euler(0f, 0f, 26f));
                var pitch2 = MatLib.BoxRot("PitchedRoof", new Vector3(px + 2.4f, 12.9f, 0f),
                    new Vector3(6.4f, 0.35f, 31f), MatLib.Get("PavRoof", D.PavilionRoof, 0.5f), root,
                    Quaternion.Euler(0f, 0f, -26f));
                MatLib.NoShadow(pitch1); MatLib.NoShadow(pitch2);
            }
            else if (D.Backdrop == BackdropKind.Tropical)
            {
                // Open garden veranda: timber columns, pitched canopy,
                // hanging lanterns and planter boxes along the front.
                var timberM = MatLib.Get("PavTimber", new Color(0.42f, 0.30f, 0.18f), 0.35f);
                for (int i = 0; i < 7; i++)
                {
                    float z = -12f + i * 4f;
                    MatLib.Cyl("VerandaColumn", new Vector3(px - 5.6f, 4.2f, z), 0.18f, 8.4f, timberM, root);
                    var lantern = MatLib.Sph("Lantern", new Vector3(px - 5.6f, 7.9f, z + 2f), 0.34f,
                        MatLib.GetEmissive("LanternGlow", new Color(1f, 0.78f, 0.42f),
                            new Color(1f, 0.68f, 0.30f), 1.1f), root);
                    MatLib.NoShadow(lantern);
                }
                var canopy1 = MatLib.BoxRot("VerandaRoof", new Vector3(px - 3.2f, 12.6f, 0f),
                    new Vector3(7.6f, 0.32f, 31f), MatLib.Get("PavRoof", D.PavilionRoof, 0.5f), root,
                    Quaternion.Euler(0f, 0f, 20f));
                var canopy2 = MatLib.BoxRot("VerandaRoof", new Vector3(px + 3.2f, 12.6f, 0f),
                    new Vector3(7.6f, 0.32f, 31f), MatLib.Get("PavRoof", D.PavilionRoof, 0.5f), root,
                    Quaternion.Euler(0f, 0f, -20f));
                MatLib.NoShadow(canopy1); MatLib.NoShadow(canopy2);
                var planterM = MatLib.Get("PlanterGreen", D.TreeCol, 0.3f);
                for (int i = 0; i < 5; i++)
                    MatLib.Box("PavPlanter", new Vector3(px - 5.9f, 0.55f, -10f + i * 5f),
                        new Vector3(0.9f, 1.1f, 3.6f), planterM, root);
            }
            else if (D.Backdrop == BackdropKind.Aurora)
            {
                // Aurora Dome pavilion: teal glass front, snow-capped roof,
                // glowing teal fins and dome sign.
                var glassM = MatLib.GetTextured("PavGlass",
                    WindowsTex(new Color(0.70f, 0.86f, 0.90f), new Color(0.16f, 0.60f, 0.66f), 87),
                    new Vector2(4f, 1.4f), 0.85f);
                MatLib.Box("PavGlassFront", new Vector3(px - 4.62f, 5.2f, 0f),
                    new Vector3(0.25f, 8.6f, 27f), glassM, root);
                for (int i = 0; i < 7; i++)
                {
                    var fin = MatLib.Box("PavFin", new Vector3(px - 5.1f, 5.6f, -12f + i * 4f),
                        new Vector3(1.1f, 9.6f, 0.35f),
                        MatLib.GetEmissive("AuroraFin", D.Fascia, D.FasciaAccent, 0.55f), root);
                    MatLib.NoShadow(fin);
                }
                var snowCap = MatLib.Box("PavSnowCap", new Vector3(px, 11.95f, 0f),
                    new Vector3(10.9f, 0.42f, 32.4f),
                    MatLib.Get("SnowCap", new Color(0.94f, 0.96f, 0.98f), 0.35f), root);
                MatLib.NoShadow(snowCap);
                AddSign(root, D.PavilionSign, new Vector3(px - 4.85f, 10.4f, 0f), 90f, 0.10f,
                    D.FasciaAccent);
            }
        }

        // ---------- backdrop: surroundings, trees, clouds ----------
        static void BuildBackdrop(Transform root)
        {
            switch (D.Backdrop)
            {
                case BackdropKind.Sea: BuildSea(root); break;
                case BackdropKind.Mountains: BuildMountains(root); BuildRiver(root); break;
                case BackdropKind.Desert: BuildDunes(root); break;
                case BackdropKind.HeritageTown:
                    BuildHeritageTown(root);
                    Disc("ParkLawn", BoundaryX + 30f, BoundaryZ + 30f, -0.05f,
                        MatLib.GetTextured("ParkGrass", GrassCheckerTex(), new Vector2(20f, 20f)), root, 64);
                    break;
                case BackdropKind.Tropical:
                    BuildTropical(root);
                    Disc("GardenLawn", BoundaryX + 30f, BoundaryZ + 30f, -0.05f,
                        MatLib.GetTextured("GardenGrass", GrassCheckerTex(), new Vector2(20f, 20f)), root, 64);
                    break;
                case BackdropKind.Aurora: BuildAurora(root); break;
                default: BuildCity(root); break;
            }
            BuildTrees(root);
            BuildClouds(root);
        }

        static void BuildCity(Transform root)
        {
            var cityMats = new[]
            {
                MatLib.GetTextured("CityA", WindowsTex(new Color(0.62f, 0.68f, 0.78f), new Color(0.86f, 0.90f, 0.88f), 111), new Vector2(2f, 3f), 0.5f),
                MatLib.GetTextured("CityB", WindowsTex(new Color(0.72f, 0.66f, 0.58f), new Color(0.55f, 0.68f, 0.80f), 113), new Vector2(2f, 2f), 0.5f),
                MatLib.GetTextured("CityC", GlassTex(new Color(0.42f, 0.62f, 0.80f), 115), new Vector2(2f, 3f), 0.8f),
                MatLib.GetTextured("CityD", BrickTex(new Color(0.60f, 0.40f, 0.32f), 117), new Vector2(2f, 2f)),
            };
            var roofM = MatLib.Get("CityRoof", new Color(0.34f, 0.36f, 0.40f), 0.5f);
            for (int i = 0; i < 34; i++)
            {
                float a = i * Mathf.PI * 2f / 34f + (float)rng.NextDouble() * 0.10f;
                float r = 155f + (float)rng.NextDouble() * 85f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float w = 11f + (float)rng.NextDouble() * 13f;
                float h = 12f + (float)rng.NextDouble() * 26f;
                var b = MatLib.Box("CityBlock", p + Vector3.up * (h / 2f),
                    new Vector3(w, h, 11f + (float)rng.NextDouble() * 8f), cityMats[i % 4], root, a * Mathf.Rad2Deg);
                MatLib.NoShadow(b);
                var cap = MatLib.Box("CityRoofCap", p + Vector3.up * (h + 0.5f),
                    new Vector3(w + 0.8f, 1.0f, 12f), roofM, root, a * Mathf.Rad2Deg);
                MatLib.NoShadow(cap);
                if (i % 3 == 0) // setback penthouse tier breaks the slab silhouette
                {
                    var pent = MatLib.Box("CityPenthouse", p + Vector3.up * (h + 2.2f),
                        new Vector3(w * 0.55f, 3.6f, 7f), cityMats[(i + 1) % 4], root, a * Mathf.Rad2Deg);
                    MatLib.NoShadow(pent);
                }
                if (i % 5 == 0) // rooftop water tank / antenna
                    MatLib.Cyl("RoofTank", p + Vector3.up * (h + 2.4f), 1.6f, 2.8f, roofM, root);
                if (i % 4 == 1)
                    MatLib.Cyl("CityAntenna", p + Vector3.up * (h + 4.5f), 0.09f, 7f, roofM, root);
            }
            // City billboards on rooftops / roadside.
            string[] billTexts = { "SKYLINE", "NOVA COLA", "ORBIT BANK", "VELOCE" };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + 0.35f;
                Vector3 bp = new Vector3(Mathf.Cos(a) * (BoundaryX + 62f), 13f, Mathf.Sin(a) * (BoundaryZ + 62f));
                float bang = Mathf.Atan2(-bp.x, -bp.z) * Mathf.Rad2Deg;
                var bill = MatLib.Box("Billboard", bp, new Vector3(13f, 4.6f, 0.4f),
                    MatLib.GetEmissive("Bill" + i % 4, new Color(0.10f, 0.22f, 0.42f), new Color(0.08f, 0.20f, 0.42f), 0.7f), root, bang);
                MatLib.NoShadow(bill);
                MatLib.Cyl("BillPole", bp - Vector3.up * 7.4f, 0.22f, 10.5f, roofM, root);
                AddSign(root, billTexts[i % 4], bp - new Vector3(bp.x, 0, bp.z).normalized * 0.35f, bang + 180f, 0.13f, Color.white);
            }
            // Ring road with lane markings + tiny cars
            var roadM = MatLib.GetTextured("Road", ConcreteTex(new Color(0.20f, 0.21f, 0.24f), 119), new Vector2(30f, 1f));
            Disc("RingRoad", BoundaryX + 34f, BoundaryZ + 34f, -0.04f, roadM, root, 64);
            Disc("RingRoadInner", BoundaryX + 29f, BoundaryZ + 29f, -0.03f,
                MatLib.GetTextured("RoadsideGrass", GrassCheckerTex(), new Vector2(18f, 18f)), root, 64);
            var carCols = new[] { new Color(0.85f,0.85f,0.88f), new Color(0.75f,0.18f,0.16f),
                                  new Color(0.15f,0.35f,0.75f), new Color(0.12f,0.12f,0.14f), new Color(0.90f,0.70f,0.20f) };
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float lane = i % 2 == 0 ? 31.2f : 32.8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * (BoundaryX + lane), 0.35f, Mathf.Sin(a) * (BoundaryZ + lane));
                float ang = Mathf.Atan2(-Mathf.Sin(a), Mathf.Cos(a)) * Mathf.Rad2Deg;
                var carRoot = new GameObject("CarMoving").transform;
                carRoot.SetParent(root, false); carRoot.position = p;
                carRoot.rotation = Quaternion.Euler(0f, ang, 0f);
                var car = MatLib.Box("Car", Vector3.zero, new Vector3(1.8f, 0.65f, 4.2f),
                    MatLib.Get("Car" + i % 5, carCols[i % 5], 0.8f), carRoot);
                MatLib.NoShadow(car);
                var cab = MatLib.Box("CarCab", Vector3.up * 0.5f, new Vector3(1.6f, 0.5f, 2.0f),
                    MatLib.Get("CarGlass", new Color(0.16f, 0.24f, 0.34f), 0.9f), carRoot);
                MatLib.NoShadow(cab);
                AnimCars.Add(carRoot);
            }
        }

        static void BuildSea(Transform root)
        {
            // Sea beyond the far (+Z) end, beach strip, ships, lighthouse
            var sea = MatLib.Box("Sea", new Vector3(0f, -0.25f, BoundaryZ + 150f),
                new Vector3(640f, 0.3f, 270f),
                MatLib.GetTextured("SeaTex", SeaTex(), new Vector2(26f, 12f), 0.85f), root);
            MatLib.NoShadow(sea);
            var beach = MatLib.Box("Beach", new Vector3(0f, -0.05f, BoundaryZ + 38f),
                new Vector3(560f, 0.18f, 16f),
                MatLib.GetTextured("BeachSand", SandTex(new Color(0.88f, 0.80f, 0.60f)), new Vector2(30f, 2f)), root);
            MatLib.NoShadow(beach);
            // Lighthouse on a rocky point, far left of the sea view
            var rockM = MatLib.GetTextured("Rock", ConcreteTex(new Color(0.42f, 0.44f, 0.46f), 121), new Vector2(3f, 2f));
            Vector3 lh = new Vector3(-96f, 0f, BoundaryZ + 78f);
            var rock = MatLib.Sph("LighthouseRock", lh + Vector3.up * 1f, 13f, rockM, root);
            rock.transform.localScale = new Vector3(rock.transform.localScale.x, 5f, rock.transform.localScale.z);
            MatLib.NoShadow(rock);
            for (int i = 0; i < 5; i++)
            {
                var band = MatLib.Cyl("Lighthouse", lh + Vector3.up * (5f + i * 5.2f), 3.4f - i * 0.28f, 5.2f,
                    MatLib.Get(i % 2 == 0 ? "LHWhite" : "LHRed",
                        i % 2 == 0 ? new Color(0.95f, 0.95f, 0.93f) : new Color(0.80f, 0.16f, 0.14f), 0.5f), root);
                MatLib.NoShadow(band);
            }
            MatLib.Cyl("LighthouseLamp", lh + Vector3.up * 32.5f, 2.0f, 3.2f,
                MatLib.GetEmissive("LHLamp", new Color(1f, 0.92f, 0.60f), new Color(1f, 0.85f, 0.40f), 1.6f), root);
            // Rotating lighthouse beam (ambient-animated).
            var beamRoot = new GameObject("LighthouseBeam").transform;
            beamRoot.SetParent(root, false); beamRoot.position = lh + Vector3.up * 32.5f;
            var beam = MatLib.Cone("Beam", new Vector3(0f, 0f, 27f), 3.6f, 54f,
                MatLib.GetEmissive("BeamGlow", new Color(1f, 0.94f, 0.70f), new Color(1f, 0.88f, 0.52f), 0.40f), beamRoot);
            beam.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            MatLib.NoShadow(beam);
            LighthouseBeam = beamRoot;
            var lhRoof = MatLib.Cone("LighthouseRoof", lh + Vector3.up * 36f, 2.9f, 4f,
                MatLib.Get("LHRoof", new Color(0.16f, 0.20f, 0.26f), 0.5f), root);
            MatLib.NoShadow(lhRoof);
            // Promenade between beach and ground, with beach umbrellas.
            var prom = MatLib.Box("Promenade", new Vector3(0f, 0.02f, BoundaryZ + 28f),
                new Vector3(420f, 0.16f, 7f),
                MatLib.GetTextured("PromenadeTex", ConcreteTex(new Color(0.78f, 0.74f, 0.68f), 123), new Vector2(40f, 1f)), root);
            MatLib.NoShadow(prom);
            var umbCols = new[] { new Color(0.85f,0.25f,0.22f), new Color(0.95f,0.75f,0.25f),
                                  new Color(0.10f,0.55f,0.65f), new Color(0.95f,0.95f,0.92f) };
            for (int i = 0; i < 22; i++)
            {
                float x = -150f + i * 14f + (float)rng.NextDouble() * 6f;
                Vector3 up = new Vector3(x, 0f, BoundaryZ + 36f + (float)rng.NextDouble() * 6f);
                MatLib.Cyl("UmbrellaPole", up + Vector3.up * 1.3f, 0.05f, 2.6f,
                    MatLib.Get("UmbPole", new Color(0.85f, 0.85f, 0.82f)), root);
                var umb = MatLib.Cone("BeachUmbrella", up + Vector3.up * 2.9f, 2.1f, 1.1f,
                    MatLib.Get("Umb" + i % 4, umbCols[i % 4], 0.3f), root);
                MatLib.NoShadow(umb);
            }
            // Ships: cargo vessel + sailboats
            BuildShip(root, new Vector3(64f, 0f, BoundaryZ + 104f), 24f, true);
            BuildShip(root, new Vector3(-34f, 0f, BoundaryZ + 88f), -14f, false);
            BuildShip(root, new Vector3(128f, 0f, BoundaryZ + 88f), 40f, false);
            BuildShip(root, new Vector3(18f, 0f, BoundaryZ + 168f), 8f, true);
        }
        static void BuildShip(Transform parent, Vector3 p, float rotY, bool cargo)
        {
            var shipRoot = new GameObject(cargo ? "CargoShip" : "Sailboat").transform;
            shipRoot.SetParent(parent, false); shipRoot.position = p;
            var root = shipRoot; p = Vector3.zero;
            AnimShips.Add(shipRoot);
            var hullM = MatLib.Get(cargo ? "HullCargo" : "HullSail",
                cargo ? new Color(0.16f, 0.24f, 0.38f) : new Color(0.92f, 0.92f, 0.90f), 0.55f);
            float len = cargo ? 34f : 11f, beam = cargo ? 7f : 3.2f;
            var hull = MatLib.Box("ShipHull", p + Vector3.up * 1.6f, new Vector3(beam, 3.2f, len), hullM, root, rotY);
            MatLib.NoShadow(hull);
            var bow = MatLib.Cone("ShipBow", p + Quaternion.Euler(0f, rotY, 0f) * new Vector3(0f, 1.6f, len / 2f + beam * 0.4f),
                beam * 0.5f, 3.2f, hullM, root);
            bow.transform.rotation = Quaternion.Euler(90f, rotY, 0f);
            MatLib.NoShadow(bow);
            if (cargo)
            {
                var contCols = new[] { new Color(0.78f, 0.30f, 0.18f), new Color(0.14f, 0.45f, 0.62f),
                                       new Color(0.16f, 0.55f, 0.34f), new Color(0.88f, 0.62f, 0.18f) };
                for (int i = 0; i < 6; i++)
                {
                    Vector3 off = Quaternion.Euler(0f, rotY, 0f) * new Vector3(0f, 4.6f, -len / 2f + 5f + i * 4.6f);
                    var cont = MatLib.Box("Container", p + off, new Vector3(beam * 0.85f, 2.6f, 4.2f),
                        MatLib.Get("Cont" + i % 4, contCols[i % 4], 0.5f), root, rotY);
                    MatLib.NoShadow(cont);
                }
                Vector3 bridgeOff = Quaternion.Euler(0f, rotY, 0f) * new Vector3(0f, 7f, len / 2f - 4f);
                MatLib.Box("ShipBridge", p + bridgeOff, new Vector3(beam * 0.9f, 7f, 5f),
                    MatLib.Get("Bridge", new Color(0.92f, 0.93f, 0.94f), 0.5f), root, rotY);
            }
            else
            {
                MatLib.Cyl("Mast", p + Vector3.up * 8f, 0.14f, 13f,
                    MatLib.Get("Mast", new Color(0.45f, 0.38f, 0.30f)), root);
                var sail = MatLib.BoxRot("Sail", p + Quaternion.Euler(0f, rotY, 0f) * new Vector3(0f, 8.2f, -1.8f),
                    new Vector3(0.12f, 10.5f, 4.6f), MatLib.Get("Sail", new Color(0.97f, 0.96f, 0.92f), 0.3f), root,
                    Quaternion.Euler(0f, rotY, 0f) * Quaternion.Euler(-8f, 0f, 0f));
                MatLib.NoShadow(sail);
            }
        }

        static void BuildMountains(Transform root)
        {
            var rockM = MatLib.GetTextured("MountainRock",
                ConcreteTex(new Color(0.40f, 0.46f, 0.56f), 131), new Vector2(6f, 4f));
            var rock2M = MatLib.GetTextured("MountainRock2",
                ConcreteTex(new Color(0.34f, 0.42f, 0.50f), 133), new Vector2(6f, 4f));
            var snowM = MatLib.Get("Snow", new Color(0.93f, 0.95f, 0.98f), 0.35f);
            var slopeM = MatLib.GetTextured("PineSlope", ConcreteTex(new Color(0.16f, 0.34f, 0.20f), 137), new Vector2(10f, 6f));
            for (int i = 0; i < 22; i++)
            {
                float a = i * Mathf.PI * 2f / 22f + (float)rng.NextDouble() * 0.16f;
                float r = 245f + (float)rng.NextDouble() * 80f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = 46f + (float)rng.NextDouble() * 38f;
                float rad = 52f + (float)rng.NextDouble() * 34f;
                var mtn = MatLib.Cone("Mountain", p + Vector3.up * (h / 2f - 2f), rad, h,
                    i % 2 == 0 ? rockM : rock2M, root);
                mtn.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
                MatLib.NoShadow(mtn);
                float snowH = h * 0.34f;
                var snow = MatLib.Cone("SnowCap", p + Vector3.up * (h - 2f - snowH / 2f), rad * 0.34f, snowH, snowM, root);
                MatLib.NoShadow(snow);
                // forested foothill
                float a2 = a + 0.14f;
                Vector3 fp = new Vector3(Mathf.Cos(a2) * (r - 78f), 0f, Mathf.Sin(a2) * (r - 78f));
                var hill = MatLib.Cone("Foothill", fp + Vector3.up * 10f, 46f, 24f, slopeM, root);
                MatLib.NoShadow(hill);
            }
        }

        static void BuildRiver(Transform root)
        {
            // River winding past the ground on the -X side.
            var riverM = MatLib.GetTextured("RiverTex", SeaTex(), new Vector2(3f, 24f), 0.9f);
            for (int i = 0; i < 16; i++)
            {
                float z = -170f + i * 22f;
                float x = -(BoundaryX + 52f) + Mathf.Sin(i * 0.7f) * 16f;
                var seg = MatLib.BoxRot("River", new Vector3(x, -0.02f, z), new Vector3(13f, 0.14f, 24f),
                    riverM, root, Quaternion.Euler(0f, Mathf.Cos(i * 0.7f) * 22f, 0f));
                MatLib.NoShadow(seg);
            }
        }
        static void BuildDunes(Transform root)
        {
            var duneM = MatLib.GetTextured("DuneSand", SandTex(new Color(0.86f, 0.72f, 0.48f)), new Vector2(14f, 6f));
            var dune2M = MatLib.GetTextured("DuneSand2", SandTex(new Color(0.80f, 0.65f, 0.42f)), new Vector2(14f, 6f));
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2f / 20f + (float)rng.NextDouble() * 0.2f;
                float r = 150f + (float)rng.NextDouble() * 65f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float rad = 34f + (float)rng.NextDouble() * 30f;
                var dune = MatLib.Sph("Dune", p - Vector3.up * rad * 0.38f, rad, i % 2 == 0 ? duneM : dune2M, root);
                dune.transform.localScale = new Vector3(dune.transform.localScale.x * 1.5f,
                    dune.transform.localScale.y * 0.58f, dune.transform.localScale.z);
                dune.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                MatLib.NoShadow(dune);
            }
            // Oasis: pond + palm cluster on the -X side.
            Disc("OasisPond", 17f, 12f, 0.0f,
                MatLib.GetTextured("OasisTex", SeaTex(), new Vector2(4f, 3f), 0.9f), root, 40)
                .transform.localPosition = new Vector3(-(BoundaryX + 44f), 0.0f, 34f);
            // Rocky outcrops
            var rockM = MatLib.GetTextured("DesertRock", ConcreteTex(new Color(0.62f, 0.44f, 0.30f), 141), new Vector2(3f, 3f));
            for (int i = 0; i < 15; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 118f + (float)rng.NextDouble() * 52f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var rock = MatLib.BoxRot("Outcrop", p + Vector3.up * 3f,
                    new Vector3(9f + (float)rng.NextDouble() * 9f, 6f + (float)rng.NextDouble() * 7f, 8f),
                    rockM, root, Quaternion.Euler((float)rng.NextDouble() * 14f, a * Mathf.Rad2Deg, (float)rng.NextDouble() * 14f));
                MatLib.NoShadow(rock);
            }
        }

        static void BuildHeritageTown(Transform root)
        {
            var brickM = MatLib.GetTextured("TownBrick", BrickTex(new Color(0.58f, 0.34f, 0.27f), 151), new Vector2(2f, 2f));
            var brick2M = MatLib.GetTextured("TownBrick2", BrickTex(new Color(0.66f, 0.42f, 0.32f), 153), new Vector2(2f, 2f));
            var townWinM = MatLib.GetTextured("TownWindows",
                WindowsTex(new Color(0.62f,0.40f,0.31f), new Color(0.55f,0.68f,0.80f), 157), new Vector2(2f, 2f));
            var slateM = MatLib.Get("Slate", new Color(0.24f, 0.32f, 0.44f), 0.45f);
            var roofMats = new[] { slateM,
                MatLib.Get("TownRoofTerra", new Color(0.55f,0.28f,0.20f), 0.4f),
                MatLib.Get("TownRoofBrown", new Color(0.38f,0.28f,0.20f), 0.4f),
                MatLib.Get("TownRoofGreen", new Color(0.22f,0.38f,0.30f), 0.4f) };
            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2f / 30f + (float)rng.NextDouble() * 0.1f;
                float r = 118f + (float)rng.NextDouble() * 36f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float w = 10f + (float)rng.NextDouble() * 9f, h = 7f + (float)rng.NextDouble() * 9f;
                float depth = 8f + (float)rng.NextDouble() * 4f;
                var house = MatLib.Box("TownHouse", p + Vector3.up * (h / 2f), new Vector3(w, h, depth),
                    i % 3 == 0 ? townWinM : (i % 2 == 0 ? brickM : brick2M), root, a * Mathf.Rad2Deg);
                MatLib.NoShadow(house);
                // v1.1.0 varied gable roof: two slabs + ridge, colour/height
                // vary per house (no more repeated pyramid roofs).
                float rh = 2.6f + (float)rng.NextDouble() * 2.4f;
                float slope = Mathf.Atan2(rh, depth * 0.5f) * Mathf.Rad2Deg;
                float slabLen = Mathf.Sqrt(rh * rh + depth * depth * 0.25f) + 0.7f;
                var rm = roofMats[i % roofMats.Length];
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 off = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) *
                        new Vector3(0f, h + rh * 0.5f, side * depth * 0.25f);
                    var slab = MatLib.BoxRot("TownGable", p + off,
                        new Vector3(w + 0.9f, 0.28f, slabLen), rm, root,
                        Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * Quaternion.Euler(side * slope, 0f, 0f));
                    MatLib.NoShadow(slab);
                }
                Vector3 ridgeOff = Vector3.up * (h + rh + 0.1f);
                var ridge = MatLib.Box("TownRidge", p + ridgeOff, new Vector3(w + 0.9f, 0.3f, 0.5f),
                    rm, root, a * Mathf.Rad2Deg);
                MatLib.NoShadow(ridge);
                if (i % 3 == 0) // dormer
                {
                    Vector3 doff = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) *
                        new Vector3(w * 0.22f, h + rh * 0.45f, -depth * 0.30f);
                    MatLib.Box("TownDormer", p + doff, new Vector3(1.6f, 1.8f, 1.4f), brick2M, root, a * Mathf.Rad2Deg);
                }
                Vector3 choff = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) *
                    new Vector3(w * 0.30f, h + rh + 0.9f, 0f);
                MatLib.Box("Chimney", p + choff, new Vector3(1.1f, 3.0f, 1.1f), brickM, root, a * Mathf.Rad2Deg);
                MatLib.Box("ChimneyCap", p + choff + Vector3.up * 1.65f, new Vector3(1.4f, 0.3f, 1.4f),
                    slateM, root, a * Mathf.Rad2Deg);
            }
            // Park paths, benches and lamps around the ground.
            var pathM = MatLib.GetTextured("ParkPath", ConcreteTex(new Color(0.76f, 0.72f, 0.64f), 155), new Vector2(24f, 1f));
            Disc("ParkPathRing", BoundaryX + 26f, BoundaryZ + 26f, -0.02f, pathM, root, 64);
            Disc("ParkPathInner", BoundaryX + 23.5f, BoundaryZ + 23.5f, -0.01f,
                MatLib.GetTextured("ParkGrass2", GrassCheckerTex(), new Vector2(18f, 18f)), root, 64);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f + 0.2f;
                Vector3 pp = new Vector3(Mathf.Cos(a) * (BoundaryX + 24.8f), 0f, Mathf.Sin(a) * (BoundaryZ + 24.8f));
                float pang = Mathf.Atan2(-pp.x, -pp.z) * Mathf.Rad2Deg;
                if (i % 2 == 0)
                {
                    MatLib.Box("ParkBench", pp + Vector3.up * 0.45f, new Vector3(1.9f, 0.12f, 0.55f),
                        MatLib.Get("BenchWood", new Color(0.42f, 0.30f, 0.18f), 0.35f), root, pang);
                    MatLib.Box("ParkBenchBack", pp + Vector3.up * 0.85f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.28f,
                        new Vector3(1.9f, 0.55f, 0.10f), MatLib.Get("BenchWood", new Color(0.42f, 0.30f, 0.18f), 0.35f), root, pang);
                }
                else
                {
                    MatLib.Cyl("ParkLampPole", pp + Vector3.up * 1.9f, 0.07f, 3.8f,
                        MatLib.Get("LampPole", new Color(0.16f, 0.20f, 0.18f), 0.55f), root);
                    MatLib.Sph("ParkLamp", pp + Vector3.up * 3.95f, 0.30f,
                        MatLib.GetEmissive("ParkLampGlow", new Color(1f, 0.92f, 0.70f), new Color(1f, 0.85f, 0.50f), 0.9f), root);
                }
            }
            // Church spire on the skyline
            Vector3 ch = new Vector3(-132f, 0f, 96f);
            MatLib.Box("Church", ch + Vector3.up * 7f, new Vector3(13f, 14f, 20f), brick2M, root, 24f);
            MatLib.Box("ChurchTower", ch + new Vector3(6f, 13f, 8f), new Vector3(6.5f, 26f, 6.5f), brickM, root, 24f);
            var spire = MatLib.Cone("ChurchSpire", ch + new Vector3(6f, 31f, 8f), 4.8f, 11f, slateM, root);
            MatLib.NoShadow(spire);
        }

        /// One palm: leaning trunk, frond boxes, coconut cluster.
        /// Shared by the tropical avenues and the tree ring.
        static void BuildPalmTree(Transform root, Vector3 p, float h, float lean,
            Material trunkM, Material[] leafMats)
        {
            Vector3 top = p + new Vector3(lean * h * 0.4f, h, 0f);
            var trunk = MatLib.Cyl("PalmTrunk", (p + top) / 2f, 0.26f, h, trunkM, root);
            trunk.transform.rotation = Quaternion.Euler(0f, 0f, -lean * 24f);
            MatLib.NoShadow(trunk);
            for (int f = 0; f < 7; f++)
            {
                float fa = f * Mathf.PI * 2f / 7f;
                Vector3 dir = new Vector3(Mathf.Cos(fa), -0.38f, Mathf.Sin(fa));
                var frond = MatLib.BoxRot("Frond", top + dir * 2.7f, new Vector3(0.65f, 0.07f, 5.6f),
                    leafMats[f % 3], root, Quaternion.LookRotation(dir.normalized));
                MatLib.NoShadow(frond);
            }
            MatLib.Sph("Coconuts", top - Vector3.up * 0.35f, 0.42f, trunkM, root);
        }

        static void BuildTropical(Transform root)
        {
            // Misty green hills ringing the gardens (two depth layers).
            var hillM = MatLib.GetTextured("TropicHill",
                LeafTex(new Color(0.07f, 0.47f, 0.17f), 171), new Vector2(8f, 4f));
            var hill2M = MatLib.GetTextured("TropicHill2",
                LeafTex(new Color(0.11f, 0.58f, 0.21f), 173), new Vector2(8f, 4f));
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2f / 20f + (float)rng.NextDouble() * 0.18f;
                float r = 215f + (float)rng.NextDouble() * 70f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float rad = 55f + (float)rng.NextDouble() * 35f;
                var hill = MatLib.Sph("MistyHill", p - Vector3.up * rad * 0.30f, rad,
                    i % 2 == 0 ? hillM : hill2M, root);
                hill.transform.localScale = new Vector3(hill.transform.localScale.x * 1.45f,
                    hill.transform.localScale.y * 0.62f, hill.transform.localScale.z);
                hill.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                MatLib.NoShadow(hill);
                // Nearer forested shoulder.
                float a2 = a + 0.16f;
                Vector3 fp = new Vector3(Mathf.Cos(a2) * (r - 85f), 0f, Mathf.Sin(a2) * (r - 85f));
                var shoulder = MatLib.Cone("HillShoulder", fp + Vector3.up * 11f, 44f, 26f, hill2M, root);
                MatLib.NoShadow(shoulder);
            }
            // Palm avenues radiating from the ground (both sides of 6 paths).
            var trunkM = MatLib.Get("Trunk", new Color(0.35f, 0.25f, 0.16f));
            var leafMats = new[] { MatLib.GetTextured("Leaf1", LeafTex(D.TreeCol, 161), new Vector2(3f, 3f)),
                                   MatLib.GetTextured("Leaf2", LeafTex(D.TreeCol * 1.18f, 163), new Vector2(3f, 3f)),
                                   MatLib.GetTextured("Leaf3", LeafTex(D.TreeCol * 0.82f, 167), new Vector2(3f, 3f)) };
            for (int av = 0; av < 6; av++)
            {
                float a = av * Mathf.PI * 2f / 6f + 0.35f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 tan = new Vector3(-dir.z, 0f, dir.x);
                for (int step = 0; step < 5; step++)
                {
                    float rr = 40f + step * 13f;
                    foreach (float side in new[] { -5f, 5f })
                    {
                        Vector3 p = new Vector3(dir.x * (BoundaryX + rr), 0f, dir.z * (BoundaryZ + rr))
                                  + tan * side;
                        BuildPalmTree(root, p, 9.5f + (float)rng.NextDouble() * 3f,
                            (float)(rng.NextDouble() - 0.5) * 0.45f, trunkM, leafMats);
                    }
                }
            }
            // Lily pond + flower beds in the gardens.
            Disc("LilyPond", 15f, 11f, 0.0f,
                MatLib.GetTextured("PondTex", SeaTex(), new Vector2(4f, 3f), 0.9f), root, 40)
                .transform.localPosition = new Vector3(-(BoundaryX + 46f), 0.0f, 38f);
            var bedCols = new[] { new Color(0.85f, 0.30f, 0.45f), new Color(0.95f, 0.65f, 0.15f),
                                  new Color(0.70f, 0.30f, 0.80f), new Color(0.90f, 0.40f, 0.20f) };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + 0.22f;
                var bed = Disc("FlowerBed", 6.5f, 3.6f, 0.01f,
                    MatLib.GetTextured("FlowerBed" + i % 4,
                        LeafTex(bedCols[i % 4], 177 + i), new Vector2(3f, 2f)), root, 28);
                bed.transform.localPosition = new Vector3(Mathf.Cos(a) * (BoundaryX + 36f), 0.01f,
                    Mathf.Sin(a) * (BoundaryZ + 36f));
                bed.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            }
        }

        static void BuildAurora(Transform root)
        {
            // Snow hills on the horizon + a ploughed path ring in the snow.
            var snowM = MatLib.GetTextured("SnowHill",
                SandTex(new Color(0.92f, 0.95f, 0.98f)), new Vector2(10f, 5f));
            var rockM = MatLib.GetTextured("AuroraRock",
                ConcreteTex(new Color(0.54f, 0.62f, 0.72f), 179), new Vector2(6f, 4f));
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f + (float)rng.NextDouble() * 0.16f;
                float r = 278f + (float)rng.NextDouble() * 66f; // pushed farther
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = 24f + (float)rng.NextDouble() * 20f;   // ~40% lower
                float rad = 30f + (float)rng.NextDouble() * 19f; // ~40% narrower
                var hill = MatLib.Cone("SnowHill", p + Vector3.up * (h / 2f - 2f), rad, h,
                    i % 4 == 0 ? rockM : snowM, root); // mostly snow, little rock
                hill.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
                MatLib.NoShadow(hill);
                if (i % 4 == 0) // deep snow cap over the rocky peaks
                {
                    float capH = h * 0.58f;
                    var cap = MatLib.Cone("SnowCap", p + Vector3.up * (h - 2f - capH / 2f),
                        rad * 0.58f, capH, snowM, root);
                    MatLib.NoShadow(cap);
                }
            }
            var pathM = MatLib.GetTextured("SnowPath", ConcreteTex(new Color(0.62f, 0.68f, 0.74f), 181),
                new Vector2(24f, 1f));
            Disc("SnowPathRing", BoundaryX + 30f, BoundaryZ + 30f, -0.04f, pathM, root, 64);
            Disc("SnowPathInner", BoundaryX + 26.5f, BoundaryZ + 26.5f, -0.03f,
                MatLib.GetTextured("SnowInner", SandTex(D.GroundCol), new Vector2(18f, 18f)), root, 64);

            // Aurora ribbons high in the teal sky (faint static layer;
            // StadiumUpgrade5 adds evening-driven translucent curtains).
            var ribbonCols = new[] { new Color(0.15f, 0.95f, 0.70f),
                                     new Color(0.20f, 0.85f, 0.95f),
                                     new Color(0.55f, 0.35f, 0.95f) };
            for (int rib = 0; rib < 3; rib++)
            {
                var ribM = MatLib.GetEmissive("AuroraRibbon" + rib, ribbonCols[rib],
                    ribbonCols[rib], 0.32f);
                float baseY = 146f + rib * 26f;
                float radius = 300f - rib * 18f;
                for (int segI = 0; segI < 26; segI++)
                {
                    float a = -2.35f + segI * (4.7f / 25f) + rib * 0.35f;
                    float y = baseY + Mathf.Sin(segI * 0.55f + rib * 1.7f) * 13f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    float ang = Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg;
                    var segBox = MatLib.BoxRot("AuroraRibbon", p,
                        new Vector3(38f, 3.6f + rib * 1.1f, 0.4f), ribM, root,
                        Quaternion.Euler(14f, ang, Mathf.Cos(segI * 0.55f + rib) * 10f));
                    MatLib.NoShadow(segBox);
                    segBox.GetComponent<MeshRenderer>().receiveShadows = false;
                }
            }
            // Early stars in the evening sky.
            var starM = MatLib.GetEmissive("Star", Color.white, Color.white, 1.4f);
            for (int i = 0; i < 42; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float y = 95f + (float)rng.NextDouble() * 130f;
                float r = 315f;
                var star = MatLib.Sph("Star", new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r),
                    0.9f + (float)rng.NextDouble() * 0.9f, starM, root);
                MatLib.NoShadow(star);
                star.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            // Ring-roof support masts + stay cables outside the bowl.
            float roofY = (D.Tiers >= 3 ? 13.6f : 10.6f) * D.StandScale + 1.2f;
            var mastM = MatLib.Get("RingMast", new Color(0.40f, 0.48f, 0.56f), 0.65f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + 0.20f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 baseP = new Vector3(dir.x * (BoundaryX + 27f), 0f, dir.z * (BoundaryZ + 27f));
                MatLib.Cyl("RingMastBase", baseP + Vector3.up * 1f, 1.0f, 2f, mastM, root);
                MatLib.Cyl("RingMast", baseP + Vector3.up * ((roofY + 7f) / 2f), 0.34f, roofY + 7f, mastM, root);
                Vector3 mastTop = baseP + Vector3.up * (roofY + 7f);
                var beacon = MatLib.Sph("MastBeacon", mastTop + Vector3.up * 0.5f, 0.42f,
                    MatLib.GetEmissive("Beacon", D.FasciaAccent, D.FasciaAccent, 1.2f), root);
                MatLib.NoShadow(beacon);
                foreach (float rimR in new[] { 5.8f, 14.0f })
                {
                    Vector3 rimP = new Vector3(dir.x * (BoundaryX + rimR),
                        roofY + (rimR < 10f ? -2.0f : 0.8f), dir.z * (BoundaryZ + rimR));
                    var cable = MatLib.Cyl("RingCable", (mastTop + rimP) / 2f, 0.06f,
                        Vector3.Distance(mastTop, rimP), mastM, root);
                    cable.transform.rotation = Quaternion.FromToRotation(Vector3.up,
                        (rimP - mastTop).normalized);
                    MatLib.NoShadow(cable);
                }
            }
        }

        static void BuildTrees(Transform root)
        {
            var trunkM = MatLib.Get("Trunk", new Color(0.35f, 0.25f, 0.16f));
            var leafMats = new[] { MatLib.GetTextured("Leaf1", LeafTex(D.TreeCol, 161), new Vector2(3f, 3f)),
                                   MatLib.GetTextured("Leaf2", LeafTex(D.TreeCol * 1.18f, 163), new Vector2(3f, 3f)),
                                   MatLib.GetTextured("Leaf3", LeafTex(D.TreeCol * 0.82f, 167), new Vector2(3f, 3f)) };
            int count = D.Backdrop == BackdropKind.Aurora ? 96
                      : D.Backdrop == BackdropKind.Mountains ? 92
                      : D.Backdrop == BackdropKind.Tropical ? 72
                      : D.Backdrop == BackdropKind.HeritageTown ? 56
                      : D.Backdrop == BackdropKind.Desert ? 26 : 42;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + (float)rng.NextDouble() * 0.12f;
                float rx = BoundaryX + 34f + (float)rng.NextDouble() * 20f;
                float rz = BoundaryZ + 34f + (float)rng.NextDouble() * 20f;
                Vector3 p = new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                if (D.Backdrop == BackdropKind.Sea && p.z > BoundaryZ + 26f) continue; // keep sea view open
                if (D.Backdrop == BackdropKind.Mountains || D.Backdrop == BackdropKind.Aurora)
                {
                    // Pines; at Aurora each layer carries a snow cap.
                    float h = 7f + (float)rng.NextDouble() * 6f;
                    MatLib.Cyl("PineTrunk", p + Vector3.up * 1.2f, 0.20f, 2.4f, trunkM, root);
                    for (int layer = 0; layer < 3; layer++)
                    {
                        float ly = 2.6f + layer * (h * 0.26f);
                        var cone = MatLib.Cone("Pine", p + Vector3.up * ly,
                            2.5f - layer * 0.62f, h * 0.42f, leafMats[layer % 3], root);
                        MatLib.NoShadow(cone);
                        if (D.Backdrop == BackdropKind.Aurora)
                        {
                            var snow = MatLib.Cone("PineSnow", p + Vector3.up * (ly + h * 0.13f),
                                (2.5f - layer * 0.62f) * 0.62f, h * 0.20f,
                                MatLib.Get("SnowCap", new Color(0.94f, 0.96f, 0.98f), 0.35f), root);
                            MatLib.NoShadow(snow);
                        }
                    }
                }
                else if (D.Backdrop == BackdropKind.Desert || D.Backdrop == BackdropKind.Sea
                      || D.Backdrop == BackdropKind.Tropical)
                {
                    // Palm: leaning trunk + fronds (shared helper)
                    float h = 6.5f + (float)rng.NextDouble() * 3f;
                    float lean = (float)(rng.NextDouble() - 0.5) * 0.5f;
                    BuildPalmTree(root, p, h, lean, trunkM, leafMats);
                }
                else
                {
                    float h = 4.5f + (float)rng.NextDouble() * 3.5f;
                    MatLib.Cyl("TreeTrunk", p + Vector3.up * (h * 0.3f), 0.22f, h * 0.6f, trunkM, root);
                    var canopy = MatLib.Sph("TreeCanopy", p + Vector3.up * h, 2.2f + (float)rng.NextDouble() * 1.4f,
                        leafMats[i % 3], root);
                    canopy.transform.localScale = new Vector3(canopy.transform.localScale.x,
                        canopy.transform.localScale.y * 0.82f, canopy.transform.localScale.z);
                    MatLib.NoShadow(canopy);
                    var canopy2 = MatLib.Sph("TreeCanopy", p + Vector3.up * (h + 1.1f) + Vector3.right * 1.1f,
                        1.6f + (float)rng.NextDouble(), leafMats[(i + 1) % 3], root);
                    MatLib.NoShadow(canopy2);
                }
            }
        }

        static void BuildClouds(Transform root)
        {
            var cloudRoot = new GameObject("Clouds").transform;
            cloudRoot.SetParent(root, false);
            var cloudM = MatLib.GetEmissive("Cloud", D.CloudCol, D.CloudCol, 0.55f);
            var cloudShadeM = MatLib.GetEmissive("CloudShade",
                Color.Lerp(D.CloudCol, new Color(0.45f,0.55f,0.72f), 0.45f),
                Color.Lerp(D.CloudCol, new Color(0.45f,0.55f,0.72f), 0.45f), 0.35f);
            for (int i = 0; i < D.CloudCount; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 110f + (float)rng.NextDouble() * 190f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 74f + (float)rng.NextDouble() * 36f, Mathf.Sin(a) * r);
                int puffs = 6 + rng.Next(4);
                for (int j = 0; j < puffs; j++)
                {
                    var puff = MatLib.Sph("Cloud", p + new Vector3((j - puffs / 2f) * 7.5f,
                        (float)rng.NextDouble() * 2.5f, (float)(rng.NextDouble() - 0.5) * 7f),
                        6f + (float)rng.NextDouble() * 5.5f, j % 3 == 2 ? cloudShadeM : cloudM, cloudRoot); // shaded base puffs
                    puff.transform.localScale = new Vector3(puff.transform.localScale.x * 1.55f,
                        puff.transform.localScale.y * 0.36f, puff.transform.localScale.z);
                    MatLib.NoShadow(puff);
                    puff.GetComponent<MeshRenderer>().receiveShadows = false;
                }
            }
            // A few distant birds circling (simple flapping V shapes).
            var birdRoot = new GameObject("Birds").transform;
            birdRoot.SetParent(root, false);
            var birdM = MatLib.Get("Bird", new Color(0.12f, 0.14f, 0.18f));
            for (int i = 0; i < 13; i++)
            {
                float a = i * 0.55f;
                Vector3 p = new Vector3(Mathf.Cos(a) * (70f + i * 6f), 46f + i * 2.2f, Mathf.Sin(a) * (70f + i * 6f));
                foreach (float side in new[] { -1f, 1f })
                {
                    var wing = MatLib.BoxRot("BirdWing", p + new Vector3(side * 0.85f, 0.22f, 0f),
                        new Vector3(1.8f, 0.06f, 0.42f), birdM, birdRoot,
                        Quaternion.Euler(0f, -a * Mathf.Rad2Deg, side * 24f));
                    MatLib.NoShadow(wing);
                }
            }
            var anim = root.gameObject.AddComponent<StadiumAmbient>();
            anim.Clouds = cloudRoot; anim.Birds = birdRoot;
        }
    }

    /// Ambient motion: clouds, birds, sea flow, waving flags, moving cars/ships,
    /// rotating lighthouse beam and Mexican-wave crowd shimmer.
    public class StadiumAmbient : MonoBehaviour
    {
        public Transform Clouds, Birds;
        Material seaMat;
        float[] flagBase, carAngle, carLane, shipBaseX;
        void Start()
        {
            var sea = GameObject.Find("Sea");
            if (sea != null) seaMat = sea.GetComponent<MeshRenderer>().sharedMaterial;
            flagBase = new float[StadiumBuilder.AnimFlags.Count];
            for (int i = 0; i < flagBase.Length; i++)
                if (StadiumBuilder.AnimFlags[i] != null) flagBase[i] = StadiumBuilder.AnimFlags[i].localEulerAngles.y;
            carAngle = new float[StadiumBuilder.AnimCars.Count];
            carLane = new float[StadiumBuilder.AnimCars.Count];
            for (int i = 0; i < carAngle.Length; i++)
            {
                var c = StadiumBuilder.AnimCars[i];
                if (c == null) continue;
                carAngle[i] = Mathf.Atan2(c.position.z / (StadiumBuilder.BoundaryZ + 32f),
                                          c.position.x / (StadiumBuilder.BoundaryX + 32f));
                carLane[i] = i % 2 == 0 ? 31.2f : 32.8f;
            }
            shipBaseX = new float[StadiumBuilder.AnimShips.Count];
            for (int i = 0; i < shipBaseX.Length; i++)
                if (StadiumBuilder.AnimShips[i] != null) shipBaseX[i] = StadiumBuilder.AnimShips[i].position.x;
        }
        void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            if (Clouds != null) Clouds.Rotate(0f, dt * 0.55f, 0f);
            if (Birds != null)
            {
                Birds.Rotate(0f, dt * 3.2f, 0f);
                Birds.position = new Vector3(0f, Mathf.Sin(t * 0.7f) * 1.6f, 0f);
            }
            if (seaMat != null && seaMat.HasProperty("_BaseMap"))
            {
                var off = seaMat.GetTextureOffset("_BaseMap");
                off.x = (off.x + dt * 0.006f) % 1f;
                off.y = (off.y + dt * 0.002f) % 1f;
                seaMat.SetTextureOffset("_BaseMap", off);
                seaMat.mainTextureOffset = off;
            }
            // Flags wave in the breeze.
            for (int i = 0; i < StadiumBuilder.AnimFlags.Count && i < flagBase.Length; i++)
            {
                var f = StadiumBuilder.AnimFlags[i];
                if (f == null) continue;
                var e = f.localEulerAngles;
                e.y = flagBase[i] + Mathf.Sin(t * 2.6f + i * 1.37f) * 16f;
                e.z = Mathf.Sin(t * 3.4f + i * 2.1f) * 5f;
                f.localEulerAngles = e;
            }
            // Cars circulate the ring road (opposite lanes, opposite directions).
            for (int i = 0; i < StadiumBuilder.AnimCars.Count && i < carAngle.Length; i++)
            {
                var c = StadiumBuilder.AnimCars[i];
                if (c == null) continue;
                float dir = i % 2 == 0 ? 1f : -1f;
                carAngle[i] += dt * 0.055f * dir;
                float a = carAngle[i];
                c.position = new Vector3(Mathf.Cos(a) * (StadiumBuilder.BoundaryX + carLane[i]), 0.35f,
                                         Mathf.Sin(a) * (StadiumBuilder.BoundaryZ + carLane[i]));
                float ang = Mathf.Atan2(-Mathf.Sin(a) * dir, Mathf.Cos(a) * dir) * Mathf.Rad2Deg;
                c.rotation = Quaternion.Euler(0f, ang, 0f);
            }
            // Ships drift slowly and bob.
            for (int i = 0; i < StadiumBuilder.AnimShips.Count && i < shipBaseX.Length; i++)
            {
                var sh = StadiumBuilder.AnimShips[i];
                if (sh == null) continue;
                var pos = sh.position;
                pos.x = shipBaseX[i] + Mathf.Sin(t * 0.018f + i * 1.9f) * 14f;
                pos.y = Mathf.Sin(t * 0.55f + i * 2.3f) * 0.22f;
                sh.position = pos;
                sh.rotation = Quaternion.Euler(Mathf.Sin(t * 0.4f + i) * 0.8f, 0f,
                                               Mathf.Cos(t * 0.33f + i * 1.4f) * 1.1f);
            }
            if (StadiumBuilder.LighthouseBeam != null)
                StadiumBuilder.LighthouseBeam.Rotate(0f, dt * 14f, 0f);
            // Mexican-wave shimmer: crowd texture ripples after wickets/boundaries.
            if (StadiumBuilder.CrowdWaveT > 0f)
            {
                StadiumBuilder.CrowdWaveT -= dt;
                float amp = Mathf.Clamp01(StadiumBuilder.CrowdWaveT / 2.6f) * 0.012f;
                for (int i = 0; i < StadiumBuilder.CrowdMats.Count; i++)
                {
                    var m = StadiumBuilder.CrowdMats[i];
                    if (m == null || !m.HasProperty("_BaseMap")) continue;
                    var off = m.GetTextureOffset("_BaseMap");
                    off.y = Mathf.Sin(t * 7f + i * 1.8f) * amp;
                    m.SetTextureOffset("_BaseMap", off);
                    m.mainTextureOffset = off;
                }
                if (StadiumBuilder.CrowdWaveT <= 0f)
                    foreach (var m in StadiumBuilder.CrowdMats)
                        if (m != null && m.HasProperty("_BaseMap"))
                        { m.SetTextureOffset("_BaseMap", Vector2.zero); m.mainTextureOffset = Vector2.zero; }
            }
        }
    }
}
