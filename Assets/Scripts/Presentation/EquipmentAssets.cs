using System.Collections.Generic;
using UnityEngine;

namespace TestCricket.Presentation
{
    /// v1.3.0 equipment upgrade: LED wicket (bails fly off + stump/bail
    /// flash on bowled/stumped/run-out), stump sponsor/wood art and the
    /// leather ball material with age wear. All art is procedural and
    /// original (fictional "TC" mark, no real brands). StadiumBuilder is a
    /// static class, so the per-end animation lives on a tiny component
    /// (WicketAnimator) attached to each wicket root; this static class is
    /// the registry/API GameController talks to.
    public static class EquipmentAssets
    {
        // ---------- LED wicket registry ----------
        static readonly Dictionary<int, WicketAnimator> Wickets =
            new Dictionary<int, WicketAnimator>();

        /// Called by StadiumBuilder.BuildStumps for each end (zSign +1 =
        /// striker end z=+10.06, -1 = bowler end). Re-registering replaces
        /// the previous end (stadium rebuild); the old animator unregisters
        /// itself on destroy only if it is still the registered one.
        public static void RegisterWicket(float zSign, GameObject root,
            List<Transform> bails, Material ledMaterial)
        {
            if (root == null) return;
            int key = zSign >= 0f ? 1 : -1;
            var anim = root.AddComponent<WicketAnimator>();
            anim.Init(key, bails, ledMaterial);
            Wickets[key] = anim;
        }

        /// Wicket broken at this end: bails fly off on a simple physics arc
        /// and the LED bands/bail barrels flash red-orange. Safe to call
        /// when no wicket is registered (menu/preview transitions).
        public static void FlashWicket(float zSign)
        {
            int key = zSign >= 0f ? 1 : -1;
            WicketAnimator anim;
            if (Wickets.TryGetValue(key, out anim) && anim != null)
            {
                anim.BreakWicket();
                Debug.Log("TC_WICKET_LED flash sign=" + key);
            }
        }

        /// Bails back on, LED back to its dim idle glow. Called from
        /// GameController.ResetPositions (every ball reset / innings /
        /// menu) and again at BowlDelivery start, so a broken wicket can
        /// never carry into the next delivery.
        public static void ResetWickets()
        {
            foreach (var kv in Wickets)
                if (kv.Value != null) kv.Value.ResetWicket();
        }

        public static bool WicketBroken(float zSign)
        {
            WicketAnimator anim;
            return Wickets.TryGetValue(zSign >= 0f ? 1 : -1, out anim)
                && anim != null && anim.Broken;
        }

        internal static void Unregister(int key, WicketAnimator anim)
        {
            WicketAnimator cur;
            if (Wickets.TryGetValue(key, out cur) && cur == anim)
                Wickets.Remove(key);
        }

        /// Fresh emissive material instance per end (never the shared
        /// MatLib cache) so one end can flash without lighting the other.
        public static Material CreateLedMaterial()
        {
            var m = new Material(MatLib.Get("WicketLedBase",
                new Color(0.98f, 0.62f, 0.16f), 0.35f)) { name = "WicketLed" };
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", WicketAnimator.IdleEmission);
            return m;
        }

        // ---------- stump art ----------
        static Texture2D stumpTex, sponsorTex;

        /// Pale ash stump wood: vertical grain streaks + knots, no bands
        /// (the sponsor band is separate geometry).
        public static Texture2D StumpWoodTexture()
        {
            if (stumpTex != null) return stumpTex;
            stumpTex = MakeTex(128, 256, (x, y) =>
            {
                float grain = Mathf.Sin((x + Noise(x / 4, y / 28, 67) * 9f) * 1.15f) * 0.055f;
                float streak = Noise(x / 3, 0, 71) * 0.10f;
                var c = new Color(0.93f, 0.74f, 0.36f) * (0.90f + grain + streak);
                // Occasional darker knot.
                float dx = x - 38f, dy = y - 176f;
                if (dx * dx + dy * dy * 4f < 42f) c *= 0.72f;
                dx = x - 92f; dy = y - 64f;
                if (dx * dx + dy * dy * 4f < 30f) c *= 0.78f;
                return c * (0.97f + Noise(x, y, 73) * 0.06f);
            });
            return stumpTex;
        }

        /// Original fictional sponsor band: navy wrap, gold pinstripes and
        /// a white "TC" mark twice around the stump (front/back).
        public static Texture2D SponsorBandTexture()
        {
            if (sponsorTex != null) return sponsorTex;
            const int w = 256, h = 128;
            var px = new Color[w * h];
            var navy = new Color(0.07f, 0.16f, 0.42f);
            var gold = new Color(0.95f, 0.72f, 0.22f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = navy * (0.94f + Noise(x, y, 79) * 0.10f);
                    if (y < 7 || y >= h - 7) c = gold;
                    else if (y < 12 || y >= h - 12) c = Color.white * 0.92f;
                    px[y * w + x] = c;
                }
            DrawText(px, w, h, "TC", 64, h / 2, 4, Color.white);
            DrawText(px, w, h, "TC", 192, h / 2, 4, Color.white);
            sponsorTex = FinishTex(w, h, px);
            return sponsorTex;
        }

        // ---------- ball leather + age wear ----------
        static Texture2D redBallTex, whiteBallTex;
        static Material redBallMat, whiteBallMat;

        /// Ball material instance (one per colour, reused by the single
        /// match ball) with age wear applied: a new ball is bright and
        /// shiny, an 80-over ball is dark, scuffed and matte. ageBalls is
        /// TestMatch.BallAgeBalls (legal balls since the new ball); pass 0
        /// for practice/nets.
        public static Material BallMaterial(bool white, int ageBalls)
        {
            Material m = white ? whiteBallMat : redBallMat;
            if (m == null)
            {
                m = new Material(MatLib.Get("EquipmentBallBase", Color.white, 0.55f))
                    { name = white ? "BallWhite" : "BallRed" };
                var tex = BallTexture(white);
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
                if (m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", MatLib.ProceduralNormal("leather"));
                    m.SetFloat("_BumpScale", 0.22f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (white) whiteBallMat = m; else redBallMat = m;
            }
            float age01 = Age01(ageBalls);
            // Tint multiplies the leather art: red darkens toward a dull
            // brown-red, white greys/yellows like a scuffed practice ball.
            m.color = white
                ? Color.Lerp(Color.white, new Color(0.74f, 0.70f, 0.60f), age01)
                : Color.Lerp(Color.white, new Color(0.58f, 0.44f, 0.40f), age01);
            if (m.HasProperty("_Smoothness"))
                m.SetFloat("_Smoothness", Mathf.Lerp(white ? 0.55f : 0.64f, 0.27f, age01));
            return m;
        }

        /// Raised-seam ring/stitch colour, dulled with the same age curve.
        public static Color SeamColour(bool white, int ageBalls)
        {
            float age01 = Age01(ageBalls);
            return white
                ? Color.Lerp(new Color(0.78f, 0.26f, 0.22f), new Color(0.52f, 0.30f, 0.26f), age01)
                : Color.Lerp(new Color(0.96f, 0.90f, 0.78f), new Color(0.66f, 0.58f, 0.46f), age01);
        }

        static float Age01(int ageBalls)
        {
            // sqrt curve: visible wear inside the first spell, full wear
            // by the 80-over new-ball mark (480 legal balls).
            return Mathf.Sqrt(Mathf.Clamp01(ageBalls / 480f));
        }

        /// Leather art in sphere UV space: grain + pores, the seam as two
        /// angled stitch rows either side of the equator groove (matching
        /// the raised torus rings GameController builds), and a small
        /// fictional "TC" maker's stamp on each hemisphere.
        static Texture2D BallTexture(bool white)
        {
            Texture2D cached = white ? whiteBallTex : redBallTex;
            if (cached != null) return cached;
            const int w = 512, h = 256;
            var px = new Color[w * h];
            var baseCol = white ? new Color(0.94f, 0.93f, 0.89f)
                                : new Color(0.60f, 0.045f, 0.055f);
            var stitchCol = white ? new Color(0.66f, 0.09f, 0.09f)
                                  : new Color(0.95f, 0.89f, 0.76f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float grain = Noise(x / 2, y / 2, white ? 131 : 137) * 0.09f - 0.045f;
                    float blotch = Noise(x / 36, y / 36, 139) * 0.07f - 0.035f;
                    var c = baseCol * (1f + grain + blotch);
                    if (x < w / 2) c = Color.Lerp(c, Color.white, 0.045f); // polished hemisphere
                    if (Noise(x, y, 141) > 0.986f) c *= 0.78f;          // pore
                    if (Noise(x, y, 143) > 0.992f) c = Color.Lerp(c, Color.white, 0.35f); // scuff fleck
                    int dy = y - h / 2;
                    if (Mathf.Abs(dy) <= 3) c *= 0.72f;                  // seam groove
                    // Two stitch rows each side of the groove, angled dashes.
                    foreach (int row in new[] { -17, -9, 9, 17 })
                    {
                        if (Mathf.Abs(dy - row) <= 2)
                        {
                            int xx = x + (dy - row) * 2 + (row > 0 ? 9 : 0);
                            if (((xx % 18) + 18) % 18 < 10) c = stitchCol;
                        }
                    }
                    px[y * w + x] = c;
                }
            var stamp = white ? new Color(0.55f, 0.10f, 0.10f)
                              : new Color(0.92f, 0.74f, 0.34f);
            DrawText(px, w, h, "TC", 128, 58, 2, stamp);
            DrawText(px, w, h, "TC", 384, h - 58, 2, stamp);
            var tex = FinishTex(w, h, px);
            if (white) whiteBallTex = tex; else redBallTex = tex;
            return tex;
        }

        // ---------- procedural texture helpers ----------
        static Texture2D MakeTex(int w, int h, System.Func<int, int, Color> fn)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = fn(x, y);
            return FinishTex(w, h, px);
        }

        static Texture2D FinishTex(int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            tex.SetPixels(px); tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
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

        // Tiny 5x7 bitmap font, only the letters the fictional mark needs.
        static readonly string[] GlyphT =
            { "11111", "00100", "00100", "00100", "00100", "00100", "00100" };
        static readonly string[] GlyphC =
            { "01110", "10001", "10000", "10000", "10000", "10001", "01110" };

        static void DrawText(Color[] px, int w, int h, string text,
            int centreX, int centreY, int scale, Color col)
        {
            int charW = 6 * scale;
            int x0 = centreX - (text.Length * charW - scale) / 2;
            int y0 = centreY - 7 * scale / 2;
            for (int i = 0; i < text.Length; i++)
            {
                string[] glyph = text[i] == 'T' ? GlyphT : GlyphC;
                for (int gy = 0; gy < 7; gy++)
                    for (int gx = 0; gx < 5; gx++)
                    {
                        if (glyph[6 - gy][gx] != '1') continue;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int x = x0 + i * charW + gx * scale + sx;
                                int y = y0 + gy * scale + sy;
                                if (x >= 0 && x < w && y >= 0 && y < h)
                                    px[y * w + x] = col;
                            }
                    }
            }
        }
    }

    /// Per-end LED wicket animation: flash decay + bail flight/bounce.
    /// Attached to the wicket root by EquipmentAssets.RegisterWicket;
    /// bails are children of that root, so all motion is local (root sits
    /// at (0,0,±10.06), unrotated — local Y is world height).
    public class WicketAnimator : MonoBehaviour
    {
        public static readonly Color IdleEmission = new Color(1f, 0.55f, 0.08f) * 0.55f;
        const float FloorY = 0.115f;   // pitch slab top (~0.095) + bail radius
        const float FlashSeconds = 1.7f;

        int key;
        Material led;
        Transform[] bails;
        Vector3[] homePos, vel, angVel;
        Quaternion[] homeRot;
        float flashT;
        public bool Broken { get; private set; }

        internal void Init(int signKey, List<Transform> bailList, Material ledMaterial)
        {
            key = signKey; led = ledMaterial;
            bails = bailList.ToArray();
            homePos = new Vector3[bails.Length];
            homeRot = new Quaternion[bails.Length];
            vel = new Vector3[bails.Length];
            angVel = new Vector3[bails.Length];
            for (int i = 0; i < bails.Length; i++)
            {
                homePos[i] = bails[i].localPosition;
                homeRot[i] = bails[i].localRotation;
            }
            SetEmission(IdleEmission);
        }

        internal void BreakWicket()
        {
            flashT = FlashSeconds;
            if (Broken) return; // already off: just re-flash the LEDs
            Broken = true;
            for (int i = 0; i < bails.Length; i++)
            {
                float outward = i == 0 ? -1f : 1f;
                // Ball/throw travels toward this end (striker end +z,
                // bowler end -z), so bails carry on past the stumps,
                // kicked up and outward — deterministic per end/bail.
                vel[i] = new Vector3(outward * (0.75f + 0.35f * i),
                                     2.5f + 0.55f * i,
                                     key * (1.7f - 0.45f * i));
                angVel[i] = new Vector3(420f + 160f * i, outward * 240f,
                                        key * (300f - 90f * i));
            }
        }

        internal void ResetWicket()
        {
            Broken = false; flashT = 0f;
            if (bails != null)
                for (int i = 0; i < bails.Length; i++)
                {
                    if (bails[i] == null) continue;
                    bails[i].localPosition = homePos[i];
                    bails[i].localRotation = homeRot[i];
                    vel[i] = Vector3.zero; angVel[i] = Vector3.zero;
                }
            SetEmission(IdleEmission);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (flashT > 0f)
            {
                flashT -= dt;
                float pulse = 2.6f + 1.7f * Mathf.Sin(Time.time * 34f);
                float fade = Mathf.Clamp01(flashT / 0.55f);
                SetEmission(Color.Lerp(IdleEmission,
                    new Color(1f, 0.17f, 0.02f) * pulse, fade));
                if (flashT <= 0f) SetEmission(IdleEmission);
            }
            if (!Broken || bails == null) return;
            for (int i = 0; i < bails.Length; i++)
            {
                if (bails[i] == null) continue;
                Vector3 p = bails[i].localPosition;
                if (p.y <= FloorY + 0.001f && vel[i].sqrMagnitude < 0.02f)
                    continue; // settled on the pitch
                vel[i].y -= 9.81f * dt;
                p += vel[i] * dt;
                if (p.y < FloorY)
                {
                    p.y = FloorY;
                    vel[i].y = Mathf.Abs(vel[i].y) > 0.55f ? -vel[i].y * 0.38f : 0f;
                    vel[i].x *= 0.55f; vel[i].z *= 0.55f;
                    angVel[i] *= 0.45f;
                }
                bails[i].localPosition = p;
                bails[i].localRotation =
                    Quaternion.Euler(angVel[i] * dt) * bails[i].localRotation;
            }
        }

        void SetEmission(Color c)
        {
            if (led != null && led.HasProperty("_EmissionColor"))
                led.SetColor("_EmissionColor", c);
        }

        void OnDestroy() { EquipmentAssets.Unregister(key, this); }
    }
}
