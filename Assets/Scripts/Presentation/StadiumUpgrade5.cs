using System;
using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// Stadium Update 5 (v1.2.0) visual layer, built by StadiumBuilder.Build
    /// after StadiumUpgrade4. Additive combined vertex-coloured meshes
    /// (Sprites/Default, pinned in Always Included Shaders — same approach
    /// as StadiumUpgrade3/4), no colliders, no shadow casting, ~8 draw calls:
    ///  - evening transformation: sunset sky band, lit stand/concourse/
    ///    hospitality/pavilion windows, stair lights, roof-rim strip,
    ///    big-screen brightness frame, floodlight pools + lamp halos, and
    ///    (at the Aurora Dome) translucent aurora curtains — all driven by
    ///    SetEvening(0..1) through a handful of static materials;
    ///  - close-up stand detail: crowd scarves / hats / held banners in the
    ///    lower tier, seat-row highlight lines, front railing, extra
    ///    standing players on the pavilion balcony;
    ///  - ground detail: boundary-rope highlights + cushion trim, covers /
    ///    roller accents, per-stadium mowing accent overlay (concentric
    ///    rings at Monsoon, diamond sheen at Aurora, stripes/rings else);
    ///  - new-ground identity: Monsoon terrace planters + flowers, palm
    ///    avenue silhouettes, mist bands, lantern string; Aurora ring-roof
    ///    inner glow rim, aurora curtains, snow caps.
    ///
    /// Evening API for GameController: call StadiumUpgrade5.SetEvening(v)
    /// with v = 0 (day) .. 1 (full evening) whenever the session/light
    /// changes. Build() resets it to 0, so re-apply after (re)building a
    /// stadium; calling it before any Build() is a safe no-op.
    public static class StadiumUpgrade5
    {
        public static int CombinedMeshCount { get; private set; }
        public static int AccessoryCount { get; private set; }
        /// Current evening amount last passed to SetEvening (0..1).
        public static float Evening { get; private set; }

        static StadiumDef D;
        static float BX, BZ, SS;
        static System.Random rng;
        static Transform root;

        // Evening-driven materials (static so SetEvening can reach them
        // without a scene reference; recreated on every Build).
        static Material sunsetMat, windowMat, screenMat, floodMat, auroraMat;

        static readonly Color[] TeamCols = {
            new Color(0.05f,0.55f,0.38f), new Color(0.78f,0.14f,0.18f),
            new Color(0.10f,0.35f,0.75f), new Color(0.95f,0.75f,0.25f),
            new Color(0.48f,0.30f,0.72f), new Color(0.35f,0.42f,0.48f) };
        static readonly Color[] Skins = {
            new Color(0.96f,0.80f,0.64f), new Color(0.85f,0.62f,0.44f),
            new Color(0.72f,0.50f,0.34f), new Color(0.55f,0.37f,0.24f),
            new Color(0.40f,0.26f,0.17f) };

        // ================= public API =================

        public static void Build(Transform parent, StadiumDef def)
        {
            if (parent == null || def == null) return;
            D = def; BX = def.BoundaryX; BZ = def.BoundaryZ; SS = def.StandScale;
            rng = new System.Random(StableHash(def.Id) * 104729 + 20261227);
            CombinedMeshCount = 0; AccessoryCount = 0;
            var go = new GameObject("StadiumUpgrade5");
            go.transform.SetParent(parent, false);
            root = go.transform;

            // (StadiumUpgrade4 builds no identity for Tropical/Aurora;
            // this layer's BuildIdentity covers those two grounds.)

            var opaque = new MB();  // accessories, railings, trim, identity
            var accent = new MB();  // transparent mowing overlay
            var sunset = new MB();  // evening sky band (gradient alpha)
            var windows = new MB(); // evening windows / stair lights / rim
            var screen = new MB();  // evening big-screen brightness
            var flood = new MB();   // evening floodlight pools + halos
            var aurora = new MB();  // aurora curtains (Aurora Dome only)
            var mist = new MB();    // constant-alpha mist bands

            BuildSunsetBand(sunset);
            BuildEveningWindows(windows);
            BuildScreenGlow(screen);
            BuildFloodGlow(flood);
            BuildCrowdAccessories(opaque);
            BuildStandDetail(opaque);
            BuildBalconyPlayers(opaque);
            BuildGroundDetail(opaque, accent);
            BuildIdentity(opaque, windows, mist, aurora);

            sunsetMat = SpriteMat("U5_Sunset", Color.white, 1900);
            windowMat = SpriteMat("U5_Windows", Color.white, 3060);
            screenMat = SpriteMat("U5_ScreenGlow", Color.white, 3070);
            floodMat = SpriteMat("U5_FloodGlow", Color.white, 3080);
            auroraMat = SpriteMat("U5_Aurora", Color.white, 1950);

            MakeMesh("U5_Detail", opaque, SpriteMat("U5_VertexColor", Color.white, 2000));
            MakeMesh("U5_MowingAccent", accent, SpriteMat("U5_Sheen", Color.white, 2910));
            MakeMesh("U5_SunsetBand", sunset, sunsetMat);
            MakeMesh("U5_EveningWindows", windows, windowMat);
            MakeMesh("U5_ScreenGlow", screen, screenMat);
            MakeMesh("U5_FloodGlow", flood, floodMat);
            MakeMesh("U5_AuroraCurtains", aurora, auroraMat);
            MakeMesh("U5_Mist", mist, SpriteMat("U5_Mist",
                new Color(0.92f, 0.96f, 0.97f, 1f), 3150));

            SetEvening(0f); // day state; GameController drives it per session
        }

        /// Evening transformation, 0 = day .. 1 = full evening. Fades in
        /// the sunset band, window/stair/screen light, floodlight pools
        /// and halos, and brightens the aurora curtains. Null-safe and a
        /// no-op before the first Build().
        public static void SetEvening(float v01)
        {
            Evening = Mathf.Clamp01(v01);
            float e = Evening;
            if (sunsetMat != null)
                sunsetMat.color = new Color(1f, 0.88f, 0.74f, e * 0.21f);
            if (windowMat != null)
                windowMat.color = new Color(1f, 0.88f, 0.62f, 0.10f + e * 0.90f);
            if (screenMat != null)
                screenMat.color = new Color(0.85f + e * 0.15f, 0.92f + e * 0.08f,
                    1f, 0.35f + e * 0.65f);
            if (floodMat != null)
                floodMat.color = new Color(1f, 0.96f, 0.82f, 0.04f + e * 0.30f);
            if (auroraMat != null)
                auroraMat.color = new Color(1f, 1f, 1f, 0.45f + e * 0.40f);
        }

        // ---------- helpers ----------
        static int StableHash(string s)
        {
            int h = 5381;
            if (s != null) for (int i = 0; i < s.Length; i++) h = h * 33 + s[i];
            return h & 0x3fffffff;
        }
        static Material SpriteMat(string name, Color tint, int queue)
        {
            var sh = Shader.Find("Sprites/Default"); // pinned in Always Included Shaders
            Material m = sh != null ? new Material(sh) { name = name }
                : new Material(MatLib.Get("U5Fallback", Color.white, 0f)) { name = name };
            m.color = tint; m.renderQueue = queue;
            return m;
        }
        static void MakeMesh(string name, MB mb, Material mat)
        {
            if (mb == null || mb.VertCount == 0) return;
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name + "Mesh");
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            CombinedMeshCount++;
        }
        static float R() { return (float)rng.NextDouble(); }
        static Color Pick(Color[] arr) { return arr[rng.Next(arr.Length)]; }
        static Vector3 Dir(float a) { return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        static Vector3 Tan(Vector3 d) { return new Vector3(-d.z, 0f, d.x); }
        static Vector3 At(Vector3 dir, float r, float y)
        { return new Vector3(dir.x * (BX + r), y, dir.z * (BZ + r)); }
        static float RoofY() { return (D.Tiers >= 3 ? 13.6f : 10.6f) * SS + 1.2f; }
        static void Sign(string text, Vector3 pos, float rotY, float size, Color col)
        {
            var tm = new GameObject("U5_Sign").AddComponent<TextMesh>();
            tm.transform.SetParent(root, false);
            tm.transform.localPosition = pos;
            tm.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            tm.text = text; tm.fontSize = 72; tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
            tm.color = col;
        }
        static bool CrowdSkip(Vector3 p)
        {
            if (p.x > BX + 7.6f && Mathf.Abs(p.z) < 16.5f) return true;        // pavilion
            if (p.x < -(BX + 8.2f) && p.z > -30f && p.z < -6f) return true;    // media box
            if (p.x < -(BX + 10.4f) && p.z > 15f && p.z < 37f) return true;    // big screen
            if (Mathf.Abs(p.x) < 11f && Mathf.Abs(p.z) > BZ + 4f) return true; // sightscreens
            return false;
        }

        // ---------- evening: sunset band ----------
        /// Gradient band around the horizon, strongest toward the sun
        /// azimuth; material alpha (SetEvening) fades the whole band in.
        static void BuildSunsetBand(MB sunset)
        {
            Vector3 sunDir = Quaternion.Euler(D.SunPitch, D.SunYaw, 0f) * Vector3.forward;
            float sunAz = Mathf.Atan2(-sunDir.z, -sunDir.x); // sun disc side
            float[] ys = { 4f, 22f, 44f, 72f };
            float[] af = { 0.85f, 0.45f, 0.15f, 0f };
            // Warm gradient: deep orange at the horizon cooling to a
            // dusky rose as it fades (material tint is near-white).
            Color[] rowCols = { new Color(1f, 0.40f, 0.14f),
                                new Color(1f, 0.52f, 0.22f),
                                new Color(0.96f, 0.46f, 0.34f),
                                new Color(0.80f, 0.42f, 0.48f) };
            int seg = 48;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                float f0 = 0.05f + 0.95f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a0 - sunAz)), 2f);
                float f1 = 0.05f + 0.95f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a1 - sunAz)), 2f);
                for (int row = 0; row < 3; row++)
                {
                    Vector3 b0 = new Vector3(Mathf.Cos(a0) * 335f, ys[row], Mathf.Sin(a0) * 335f);
                    Vector3 b1 = new Vector3(Mathf.Cos(a1) * 335f, ys[row], Mathf.Sin(a1) * 335f);
                    Vector3 t1 = new Vector3(Mathf.Cos(a1) * 335f, ys[row + 1], Mathf.Sin(a1) * 335f);
                    Vector3 t0 = new Vector3(Mathf.Cos(a0) * 335f, ys[row + 1], Mathf.Sin(a0) * 335f);
                    Color cb0 = rowCols[row];     cb0.a = af[row] * f0;
                    Color cb1 = rowCols[row];     cb1.a = af[row] * f1;
                    Color ct1 = rowCols[row + 1]; ct1.a = af[row + 1] * f1;
                    Color ct0 = rowCols[row + 1]; ct0.a = af[row + 1] * f0;
                    sunset.QuadC(b0, b1, t1, t0, cb0, cb1, ct1, ct0);
                }
            }
        }

        // ---------- evening: windows, stair lights, roof rim ----------
        static void BuildEveningWindows(MB eve)
        {
            Color warm = new Color(1f, 0.82f, 0.50f);
            Color pale = new Color(1f, 0.90f, 0.68f);
            int seg = 44;
            float roofY = RoofY();
            float rimR = D.RoofStyle == 5 ? 7.45f : 8.45f;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                // Concourse windows on the base wall.
                if (i % 2 == 0)
                    foreach (float off in new[] { -3.2f, 3.2f })
                        eve.Panel(At(dir, 5.22f, 1.05f) + tan * off, tan, Vector3.up,
                            1.5f, 0.85f, R() < 0.5f ? warm : pale, false);
                // Hospitality-box windows behind the glass band.
                if (D.Tiers >= 2)
                    foreach (float off in new[] { -4f, 0f, 4f })
                        eve.Panel(At(dir, 11.15f, 4.55f * SS) + tan * off, tan, Vector3.up,
                            1.8f, 0.70f, pale, false);
                // Stair lights up each aisle.
                if (i % 4 == 0)
                    for (int tier = 0; tier < D.Tiers; tier++)
                        for (int st = 0; st < 4; st++)
                        {
                            float r = 8.5f + tier * 4.6f - 1.8f + st * 1.2f;
                            float y = (2.4f + tier * 3.1f) * SS - 0.9f + st * 0.55f;
                            eve.Panel(At(dir, r, y) + tan * 5.45f, tan, Vector3.up,
                                0.34f, 0.12f, warm, false);
                        }
                // Roof-rim light strip (Aurora gets its ring glow instead).
                bool hasRoof = D.RoofStyle != 2 || dir.x > 0.15f;
                if (hasRoof && D.RoofStyle != 6)
                    eve.Panel(At(dir, rimR, roofY - 1.45f), tan, Vector3.up,
                        13.6f, 0.14f, Color.Lerp(warm, D.FasciaAccent, 0.35f), false);
            }
            // Pavilion windows (front face toward the pitch).
            float px = BX + 13f;
            for (int zi = 0; zi < 7; zi++)
                foreach (float y in new[] { 3.2f, 8.2f })
                    eve.Panel(new Vector3(px - 4.58f, y, -12f + zi * 4f),
                        Vector3.forward, Vector3.up, 2.2f, 1.4f,
                        (zi + (y > 5f ? 1 : 0)) % 2 == 0 ? warm : pale, false);
        }

        // ---------- evening: big-screen brightness ----------
        static void BuildScreenGlow(MB screen)
        {
            float sx = -(BX + 12f), sz = 26f;
            float x = sx + 0.92f; // just proud of the U4 LED bars (sx+0.86)
            // Soft brightness wash over the whole screen face.
            screen.Panel(new Vector3(x, 7.8f, sz), -Vector3.forward, Vector3.up,
                17.4f, 7.9f, new Color(0.35f, 0.65f, 1f, 0.16f), false);
            // Bright frame border.
            Color frame = new Color(0.55f, 0.90f, 1f);
            screen.Panel(new Vector3(x, 11.75f, sz), -Vector3.forward, Vector3.up, 17.6f, 0.22f, frame, false);
            screen.Panel(new Vector3(x, 3.85f, sz), -Vector3.forward, Vector3.up, 17.6f, 0.22f, frame, false);
            foreach (float dz in new[] { -8.7f, 8.7f })
                screen.Panel(new Vector3(x, 7.8f, sz + dz), -Vector3.forward, Vector3.up, 0.22f, 7.9f, frame, false);
            // Score ticker bars low on the screen (clear of the text lines).
            for (int i = 0; i < 4; i++)
                screen.Panel(new Vector3(x, 4.55f, sz - 6.4f + i * 4.3f),
                    -Vector3.forward, Vector3.up, 3.4f - i * 0.4f, 0.34f,
                    i % 2 == 0 ? new Color(0.75f, 0.92f, 1f) : new Color(1f, 0.85f, 0.45f), false);
        }

        // ---------- evening: floodlight pools + halos ----------
        static void BuildFloodGlow(MB flood)
        {
            // Subtle warm tint only: alpha cut ~70% and radii ~35% from
            // the v1.2.0 round-1 values, radially faded so there is no
            // hard-edged beige oval (Upgrade3's pools sit underneath).
            Color pool = new Color(1f, 0.94f, 0.78f, 0.14f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    flood.DiscFade(new Vector3(sx * BX * 0.55f, 0.07f, sz * BZ * 0.55f),
                        15f, 11f, pool, 24);
            flood.DiscFade(new Vector3(0f, 0.075f, 0f), 19.5f, 15f,
                new Color(1f, 0.94f, 0.78f, 0.09f), 28);
            // Crossed halo panels at each lamp head.
            foreach (var s in new[] { new Vector2(1, 1), new Vector2(1, -1),
                                      new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector3 head = new Vector3(s.x * (BX + 24f), 38.5f, s.y * (BZ + 24f));
                Vector3 dirIn = new Vector3(-head.x, 0f, -head.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dirIn).normalized;
                flood.Panel(head + dirIn * 0.6f, right, Vector3.up, 11f, 6f,
                    new Color(1f, 0.95f, 0.80f, 0.55f), false);
                flood.Panel(head + dirIn * 0.6f, dirIn, Vector3.up, 8f, 5f,
                    new Color(1f, 0.95f, 0.80f, 0.35f), false);
            }
        }

        // ---------- close-up: crowd scarves / hats / held banners ----------
        static void BuildCrowdAccessories(MB opaque)
        {
            // Front rows of the lower tier (same rows StadiumUpgrade3 fills
            // with seated figures); accessories sit at head/chest height.
            foreach (int row in new[] { 1, 3 })
            {
                float off = 6.2f + row * 0.85f;
                float yBase = (1.08f + row * 0.58f) * SS;
                float a = R() * 0.02f;
                while (a < Mathf.PI * 2f)
                {
                    Vector3 dir = Dir(a), tan = Tan(dir), f = -dir;
                    float rLocal = Mathf.Sqrt((BX + off) * (BX + off) * dir.x * dir.x
                                           + (BZ + off) * (BZ + off) * dir.z * dir.z);
                    a += 1.7f / Mathf.Max(20f, rLocal);
                    Vector3 p = At(dir, off, yBase);
                    if (CrowdSkip(p) || R() < 0.45f) continue;
                    AccessoryCount++;
                    Color col = Pick(TeamCols);
                    float kind = R();
                    if (kind < 0.38f)
                    {
                        // Scarf across the chest + hanging tails.
                        Vector3 c = p + Vector3.up * 0.98f + f * 0.20f;
                        opaque.Panel(c, tan, Vector3.up, 0.58f, 0.17f, col, false);
                        opaque.Panel(c + Vector3.up * 0.10f, tan, Vector3.up, 0.58f, 0.05f, Color.white, false);
                        opaque.Panel(c + tan * 0.18f - Vector3.up * 0.22f, tan, Vector3.up, 0.13f, 0.30f, col, false);
                        opaque.Panel(c - tan * 0.18f - Vector3.up * 0.18f, tan, Vector3.up, 0.13f, 0.24f, col * 0.85f, false);
                    }
                    else if (kind < 0.72f)
                    {
                        // Sun hat / cap variety.
                        Vector3 c = p + Vector3.up * 1.40f + f * 0.03f;
                        opaque.CylY(c, 0.21f, 0.045f, col, 8);
                        opaque.Ball(c + Vector3.up * 0.05f, tan, Vector3.up,
                            new Vector3(0.145f, 0.10f, 0.145f), col);
                        opaque.Panel(c + f * 0.20f - Vector3.up * 0.02f, tan, Vector3.up,
                            0.30f, 0.04f, col * 0.8f, false); // peak
                    }
                    else
                    {
                        // Held banner above the heads.
                        Vector3 c = p + Vector3.up * 1.92f + f * 0.10f;
                        opaque.Panel(c, tan, Vector3.up, 1.5f, 0.48f, col, false);
                        opaque.Panel(c, tan, Vector3.up, 1.5f, 0.14f, Color.white, false);
                        foreach (float side in new[] { -0.72f, 0.72f })
                            opaque.Beam(c + tan * side - Vector3.up * 0.75f,
                                        c + tan * side + Vector3.up * 0.30f, 0.035f,
                                        new Color(0.85f, 0.85f, 0.82f));
                    }
                }
            }
        }

        // ---------- close-up: seat highlights + front railing ----------
        static void BuildStandDetail(MB opaque)
        {
            int seg = 44;
            Color steel = new Color(0.55f, 0.60f, 0.65f);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                // Seat-row highlight line at each tier front.
                for (int tier = 0; tier < D.Tiers; tier++)
                {
                    Color seat = tier == 0 ? D.Seat0 : tier == 1 ? D.Seat1 : D.Seat2;
                    float r = 8.5f + tier * 4.6f - 2.95f;
                    float y = (2.4f + tier * 3.1f) * SS - 1.02f * SS;
                    opaque.Panel(At(dir, r, y), tan, Vector3.up, 13.6f, 0.10f,
                        Color.Lerp(seat, Color.white, 0.45f), false);
                }
                // Front railing atop the base wall (skip sightscreen gaps).
                float a1 = (i + 1) * Mathf.PI * 2f / seg;
                if (Mathf.Abs(Mathf.Sin(a)) < 0.965f && Mathf.Abs(Mathf.Sin(a1)) < 0.965f)
                {
                    Vector3 dir1 = Dir(a1);
                    foreach (float y in new[] { 2.38f, 2.78f })
                        opaque.Beam(At(dir, 5.25f, y), At(dir1, 5.25f, y), 0.055f, steel);
                    opaque.Box(At(dir, 5.25f, 2.38f), tan, Vector3.up,
                        new Vector3(0.045f, 0.42f, 0.045f), steel);
                }
            }
        }

        // ---------- pavilion balcony: extra standing players ----------
        static void BuildBalconyPlayers(MB opaque)
        {
            float px = BX + 13f;
            for (int i = 0; i < 6; i++)
            {
                float z = -7.5f + i * 3f; // between the seated figures
                Vector3 p = new Vector3(px - 4.9f, 6.58f, z);
                Color kit = i % 2 == 0 ? new Color(0.93f, 0.92f, 0.87f) : TeamCols[i % TeamCols.Length];
                foreach (float side in new[] { -0.11f, 0.11f })
                    opaque.Box(p + new Vector3(0f, 0.44f, side), Vector3.forward, Vector3.up,
                        new Vector3(0.09f, 0.44f, 0.10f),
                        i % 2 == 0 ? new Color(0.93f, 0.92f, 0.87f) : new Color(0.18f, 0.20f, 0.28f));
                opaque.Box(p + Vector3.up * 1.16f, Vector3.forward, Vector3.up,
                    new Vector3(0.24f, 0.34f, 0.15f), kit);
                opaque.Ball(p + Vector3.up * 1.68f, Vector3.forward, Vector3.up,
                    new Vector3(0.135f, 0.165f, 0.145f), Pick(Skins));
                opaque.CylY(p + Vector3.up * 1.80f, 0.19f, 0.045f,
                    TeamCols[(i + 2) % TeamCols.Length], 8); // team cap
                // Arms resting on the rail; two hold a bat.
                opaque.Beam(p + new Vector3(-0.10f, 1.40f, -0.27f),
                            p + new Vector3(-0.85f, 1.02f, -0.30f), 0.10f, kit);
                opaque.Beam(p + new Vector3(-0.10f, 1.40f, 0.27f),
                            p + new Vector3(-0.85f, 1.02f, 0.30f), 0.10f, kit);
                if (i % 3 == 1)
                    opaque.Beam(p + new Vector3(-0.80f, 1.05f, 0.30f),
                                p + new Vector3(-0.95f, 0.15f, 0.34f), 0.11f,
                                new Color(0.82f, 0.68f, 0.44f)); // bat blade hint
            }
        }

        // ---------- ground: rope trim, covers/roller, mowing accent ----------
        static void BuildGroundDetail(MB opaque, MB accent)
        {
            // Boundary cushion trim: inner top piping + highlight segments.
            int seg = 84;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * (BX - 0.16f), 0.40f, Mathf.Sin(a0) * (BZ - 0.16f));
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * (BX - 0.16f), 0.40f, Mathf.Sin(a1) * (BZ - 0.16f));
                opaque.Beam(p0, p1, 0.06f, i % 2 == 0 ? D.FasciaAccent : Color.white);
                if (i % 6 == 0) // bright highlight block on the inner face
                    opaque.Beam(new Vector3(p0.x, 0.20f, p0.z), new Vector3(p1.x, 0.20f, p1.z),
                        0.20f, D.FasciaAccent);
            }

            // Covers accents (rolled covers sit at (24,-50), axis along Z).
            foreach (float z in new[] { -52.6f, -50f, -47.4f })
            {
                opaque.Box(new Vector3(24f, 1.12f, z), Vector3.right, Vector3.up,
                    new Vector3(0.62f, 0.06f, 0.10f), D.FasciaAccent);
                foreach (float dx in new[] { -0.62f, 0.62f })
                    opaque.Box(new Vector3(24f + dx, 0.55f, z), Vector3.right, Vector3.up,
                        new Vector3(0.06f, 0.55f, 0.10f), D.FasciaAccent);
            }
            opaque.Ball(new Vector3(24f, 0.55f, -53.55f), Vector3.right, Vector3.up,
                new Vector3(0.55f, 0.55f, 0.12f), Color.Lerp(D.Fascia, Color.white, 0.35f));
            opaque.Beam(new Vector3(24f, 0.35f, -53.6f), new Vector3(24f, 0.35f, -55.2f),
                0.09f, new Color(0.35f, 0.38f, 0.42f)); // tow bar
            opaque.Beam(new Vector3(23.4f, 0.35f, -55.2f), new Vector3(24.6f, 0.35f, -55.2f),
                0.09f, new Color(0.20f, 0.22f, 0.25f));

            // Roller accents (drum at (-34,46), axis along X).
            foreach (float dx in new[] { -0.55f, 0f, 0.55f })
                opaque.Box(new Vector3(-34f + dx, 0.98f, 46f), Vector3.right, Vector3.up,
                    new Vector3(0.16f, 0.06f, 0.48f), D.FasciaAccent);
            opaque.Box(new Vector3(-34f, 1.02f, 47.9f), Vector3.right, Vector3.up,
                new Vector3(0.36f, 0.07f, 0.30f), D.FasciaAccent); // seat cushion
            foreach (float dx in new[] { -1.05f, 1.05f })
                opaque.Ball(new Vector3(-34f + dx, 0.85f, 48.55f), Vector3.right, Vector3.up,
                    new Vector3(0.11f, 0.11f, 0.11f), new Color(0.16f, 0.18f, 0.20f)); // grips

            // Per-stadium mowing accent overlay (subtle, above the grass).
            Color lite = new Color(1f, 1f, 0.95f, 0.055f);
            Color dark = new Color(0.10f, 0.25f, 0.12f, 0.055f);
            switch (D.MowPattern)
            {
                case 4: // Monsoon concentric rings at ground scale
                    foreach (float f in new[] { 0.34f, 0.52f, 0.70f, 0.88f })
                        accent.Ring(new Vector3(0f, 0.06f, 0f), BX * f, BZ * f, 1.5f,
                            f < 0.6f ? lite : dark, 64);
                    break;
                case 5: // Aurora diamond sheen
                    for (int i = -3; i <= 3; i++)
                        accent.Disc(new Vector3(i * 13f, 0.06f, -i * 13f), 5.5f, BZ * 0.62f,
                            i % 2 == 0 ? lite : dark, 20, 45f);
                    break;
                case 1: // stripes
                    for (int i = -3; i <= 3; i += 2)
                        accent.Disc(new Vector3(i * 11f, 0.06f, 0f), 5f, BZ * 0.80f, lite, 20);
                    break;
                case 2: // diagonal
                    for (int i = -3; i <= 3; i += 2)
                        accent.Disc(new Vector3(i * 12f, 0.06f, i * 6f), 5f, BZ * 0.70f, lite, 20, -32f);
                    break;
                case 3: // patchy
                    for (int i = 0; i < 14; i++)
                    {
                        float a = R() * Mathf.PI * 2f, rr = 0.35f + R() * 0.55f;
                        accent.Disc(new Vector3(Mathf.Cos(a) * BX * rr, 0.06f, Mathf.Sin(a) * BZ * rr),
                            3f + R() * 4f, 2f + R() * 3f, i % 2 == 0 ? lite : dark, 16, R() * 180f);
                    }
                    break;
                default: // checker grounds: two faint accent rings
                    accent.Ring(new Vector3(0f, 0.06f, 0f), BX * 0.55f, BZ * 0.55f, 1.4f, lite, 64);
                    accent.Ring(new Vector3(0f, 0.06f, 0f), BX * 0.85f, BZ * 0.85f, 1.4f, dark, 64);
                    break;
            }
        }

        // ---------- new-ground identity ----------
        static void BuildIdentity(MB opaque, MB eve, MB mist, MB aurora)
        {
            if (D.Backdrop == BackdropKind.Tropical) BuildMonsoon(opaque, eve, mist);
            else if (D.Backdrop == BackdropKind.Aurora) BuildAuroraDome(opaque, eve, mist, aurora);
        }

        static void BuildMonsoon(MB opaque, MB eve, MB mist)
        {
            float roofY = RoofY();
            int seg = 44;
            // Terrace planters + flowers on each canopy step (step radii /
            // heights match StadiumBuilder's RoofStyle 5 — keep in sync).
            float[] stepR = { 10.5f, 15.0f, 19.5f };
            float[] stepY = { -0.8f, 0.2f, 1.2f };
            Color[] flowerCols = { new Color(0.90f, 0.35f, 0.50f), new Color(0.98f, 0.70f, 0.18f),
                                   new Color(0.75f, 0.35f, 0.85f), new Color(0.95f, 0.45f, 0.22f) };
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                for (int step = 0; step < 3; step++)
                {
                    Vector3 c = At(dir, stepR[step] - 2.6f, roofY + stepY[step] + 0.62f);
                    opaque.Box(c, tan, Vector3.up, new Vector3(6.8f, 0.22f, 0.42f),
                        Color.Lerp(D.TreeCol, new Color(0.30f, 0.60f, 0.24f), R()));
                    if (step == 0)
                        foreach (float off in new[] { -4f, 0f, 4f })
                            opaque.Ball(c + tan * off + Vector3.up * 0.30f, tan, Vector3.up,
                                new Vector3(0.30f, 0.24f, 0.30f), Pick(flowerCols));
                }
                // Lantern string along the front terrace edge (evening).
                eve.Ball(At(dir, 7.6f, roofY - 1.95f), tan, Vector3.up,
                    new Vector3(0.22f, 0.26f, 0.22f), new Color(1f, 0.76f, 0.40f), false);
            }
            foreach (float a in new[] { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f })
            {
                Vector3 dir = Dir(a);
                Sign("MONSOON GARDENS", At(dir, 7.3f, roofY - 2.6f),
                    Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0.09f, D.FasciaAccent);
            }

            // Palm avenue silhouettes (dark, between the builder's avenues).
            Color palmDark = new Color(0.03f, 0.25f, 0.09f);
            Color trunkDark = new Color(0.28f, 0.20f, 0.13f);
            for (int av = 0; av < 6; av++)
            {
                float a = av * Mathf.PI * 2f / 6f + 0.35f;
                Vector3 dir = Dir(a), tan = Tan(dir);
                foreach (float rr in new[] { 33f, 46f })
                    foreach (float side in new[] { -8.5f, 8.5f })
                    {
                        Vector3 p = At(dir, rr, 0f) + tan * side;
                        float h = 10f + R() * 3f;
                        Vector3 top = p + dir * 1.2f + Vector3.up * h;
                        opaque.Beam(p, Vector3.Lerp(p, top, 0.55f), 0.34f, trunkDark);
                        opaque.Beam(Vector3.Lerp(p, top, 0.55f), top, 0.26f, trunkDark);
                        for (int f = 0; f < 7; f++)
                        {
                            float fa = f * Mathf.PI * 2f / 7f + R() * 0.2f;
                            Vector3 fd = new Vector3(Mathf.Cos(fa), -0.40f, Mathf.Sin(fa));
                            opaque.Beam(top, top + fd * 4.4f, 0.17f, palmDark);
                        }
                        opaque.Ball(top - Vector3.up * 0.3f, tan, Vector3.up,
                            new Vector3(0.38f, 0.32f, 0.38f), trunkDark);
                    }
            }

            // Mist bands drifting over the gardens / hill feet.
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f;
                Vector3 dir = Dir(a), tan = Tan(dir);
                mist.Panel(At(dir, 52f, 6f), tan, Vector3.up, 34f, 5f,
                    new Color(1f, 1f, 1f, 0.06f), false);
                mist.Panel(At(dir, 70f, 11f), tan, Vector3.up, 42f, 6.5f,
                    new Color(1f, 1f, 1f, 0.045f), false);
            }
        }

        static void BuildAuroraDome(MB opaque, MB eve, MB mist, MB aurora)
        {
            float roofY = RoofY();
            // Ring-roof inner glow rim (radius/height match StadiumBuilder's
            // RoofStyle 6 rim — keep in sync) + violet under-strip.
            int seg = 72;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = At(Dir(a0), 5.8f, roofY - 2.2f);
                Vector3 p1 = At(Dir(a1), 5.8f, roofY - 2.2f);
                eve.Beam(p0, p1, 0.16f, new Color(0.25f, 0.98f, 0.80f));
                eve.Beam(p0 - Vector3.up * 0.45f, p1 - Vector3.up * 0.45f, 0.09f,
                    new Color(0.55f, 0.40f, 0.98f));
            }

            // Aurora curtains: narrow wavy ribbons high in the sky, each
            // a short staggered arc (not a continuous wall), alpha fading
            // to zero at both top and bottom edges with a low peak;
            // SetEvening brightens them via auroraMat.
            Color[] curtainCols = { new Color(0.15f, 0.95f, 0.65f),
                                    new Color(0.20f, 0.85f, 0.95f),
                                    new Color(0.58f, 0.36f, 0.98f),
                                    new Color(0.25f, 0.90f, 0.55f) };
            for (int rib = 0; rib < 4; rib++)
            {
                float radius = 302f - rib * 12f;
                float baseY = 132f + rib * 20f;
                float height = 15f + rib * 3f;      // was 36-54: a slab
                float span = 2.3f;                  // was 5.1 rad all round
                float aStart = -2.4f + rib * 1.15f; // staggered arcs
                int cseg = 28;
                for (int i = 0; i < cseg; i++)
                {
                    float a0 = aStart + i * (span / cseg);
                    float a1 = aStart + (i + 1) * (span / cseg);
                    // Wavy centre line + breathing ribbon width; the arc
                    // ends also taper in alpha so ribbons dissolve.
                    float y0 = baseY + Mathf.Sin(i * 0.55f + rib * 1.7f) * 8f;
                    float y1 = baseY + Mathf.Sin((i + 1) * 0.55f + rib * 1.7f) * 8f;
                    float h0 = height * (0.75f + 0.25f * Mathf.Sin(i * 0.42f + rib));
                    float h1 = height * (0.75f + 0.25f * Mathf.Sin((i + 1) * 0.42f + rib));
                    float endFade0 = Mathf.Sin(Mathf.PI * i / cseg);
                    float endFade1 = Mathf.Sin(Mathf.PI * (i + 1) / cseg);
                    Vector3[] rows0 = new Vector3[3], rows1 = new Vector3[3];
                    for (int row = 0; row < 3; row++)
                    {
                        float f = row * 0.5f; // 0 bottom, 0.5 peak, 1 top
                        rows0[row] = new Vector3(Mathf.Cos(a0) * radius,
                            y0 + h0 * f, Mathf.Sin(a0) * radius);
                        rows1[row] = new Vector3(Mathf.Cos(a1) * radius,
                            y1 + h1 * f, Mathf.Sin(a1) * radius);
                    }
                    float[] rowA = { 0f, 0.30f, 0f }; // peak was 0.80 flat-bottom
                    for (int row = 0; row < 2; row++)
                    {
                        Color cb0 = curtainCols[rib]; cb0.a = rowA[row] * endFade0;
                        Color cb1 = curtainCols[rib]; cb1.a = rowA[row] * endFade1;
                        Color ct1 = curtainCols[rib]; ct1.a = rowA[row + 1] * endFade1;
                        Color ct0 = curtainCols[rib]; ct0.a = rowA[row + 1] * endFade0;
                        aurora.QuadC(rows0[row], rows1[row], rows1[row + 1],
                            rows0[row + 1], cb0, cb1, ct1, ct0);
                    }
                }
            }

            // Snow caps: ring-roof outer edge, sightscreens, flood heads.
            Color snow = new Color(0.94f, 0.96f, 0.98f);
            for (int i = 0; i < 44; i++)
            {
                float a = i * Mathf.PI * 2f / 44f;
                Vector3 dir = Dir(a), tan = Tan(dir);
                opaque.Box(At(dir, 21.8f, roofY + 1.95f), tan, Vector3.up,
                    new Vector3(6.9f, 0.18f, 0.85f), snow);
            }
            foreach (float s in new[] { 1f, -1f })
                opaque.Box(new Vector3(0f, 7.95f, s * (BZ + 5.0f)), Vector3.right, Vector3.up,
                    new Vector3(9.8f, 0.16f, 0.45f), snow);
            foreach (var s in new[] { new Vector2(1, 1), new Vector2(1, -1),
                                      new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector3 head = new Vector3(s.x * (BX + 24f), 40.55f, s.y * (BZ + 24f));
                Vector3 dirIn = new Vector3(-head.x, 0f, -head.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dirIn).normalized;
                opaque.Box(head, right, Vector3.up, new Vector3(3.6f, 0.14f, 0.35f), snow);
            }

            // Low snow-mist ring outside the bowl.
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                Vector3 dir = Dir(a), tan = Tan(dir);
                mist.Panel(At(dir, 44f, 3f), tan, Vector3.up, 36f, 5f,
                    new Color(1f, 1f, 1f, 0.08f), false);
            }
        }

        // ---------- combined-mesh builder (vertex colour, baked shade) ----------
        sealed class MB
        {
            static readonly Vector3 SunTo = new Vector3(-0.45f, 0.8f, 0.4f).normalized;
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();
            public int VertCount { get { return v.Count; } }

            Color Shade(Color col, Vector3 normal, bool shade)
            {
                if (!shade) return col;
                float f = 0.68f + 0.42f * Mathf.Clamp01(Vector3.Dot(normal, SunTo));
                return new Color(col.r * f, col.g * f, col.b * f, col.a);
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col, bool shade = true)
            { TriC(a, b, cc, Shade(col, Normal(a, b, cc), shade),
                        Shade(col, Normal(a, b, cc), shade),
                        Shade(col, Normal(a, b, cc), shade)); }
            static Vector3 Normal(Vector3 a, Vector3 b, Vector3 cc)
            {
                Vector3 normal = Vector3.Cross(b - a, cc - a);
                return normal.sqrMagnitude < 1e-8f ? Vector3.up : normal.normalized;
            }
            /// Triangle with per-vertex colours (gradients, alpha fades).
            public void TriC(Vector3 a, Vector3 b, Vector3 cc, Color ca, Color cb, Color ccc)
            {
                Vector3 normal = Normal(a, b, cc);
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(cc);
                n.Add(normal); n.Add(normal); n.Add(normal);
                c.Add(ca); c.Add(cb); c.Add(ccc);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, bool shade = true)
            { Tri(a, b, cc, col, shade); Tri(a, cc, d, col, shade); }
            public void QuadC(Vector3 a, Vector3 b, Vector3 cc, Vector3 d,
                Color ca, Color cb, Color ccc, Color cd)
            { TriC(a, b, cc, ca, cb, ccc); TriC(a, cc, d, ca, ccc, cd); }
            public void Panel(Vector3 centre, Vector3 right, Vector3 up,
                float w, float h, Color col, bool shade = true)
            {
                Vector3 r = right * (w * 0.5f), u = up * (h * 0.5f);
                Quad(centre - r - u, centre + r - u, centre + r + u, centre - r + u, col, shade);
            }
            public void Box(Vector3 centre, Vector3 right, Vector3 up, Vector3 half, Color col)
            {
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                Vector3 Rr = right * half.x, U = up * half.y, F = fwd * half.z;
                Quad(centre - Rr - U + F, centre + Rr - U + F, centre + Rr + U + F, centre - Rr + U + F, col);
                Quad(centre + Rr - U - F, centre - Rr - U - F, centre - Rr + U - F, centre + Rr + U - F, col);
                Quad(centre + Rr - U + F, centre + Rr - U - F, centre + Rr + U - F, centre + Rr + U + F, col);
                Quad(centre - Rr - U - F, centre - Rr - U + F, centre - Rr + U + F, centre - Rr + U - F, col);
                Quad(centre - Rr + U + F, centre + Rr + U + F, centre + Rr + U - F, centre - Rr + U - F, col);
                Quad(centre - Rr - U - F, centre + Rr - U - F, centre + Rr - U + F, centre - Rr - U + F, col);
            }
            public void Beam(Vector3 from, Vector3 to, float thick, Color col)
            {
                Vector3 fwd = to - from;
                float len = fwd.magnitude;
                if (len < 1e-4f) return;
                fwd /= len;
                Vector3 seed = Mathf.Abs(fwd.y) > 0.92f ? Vector3.right : Vector3.up;
                Vector3 right = Vector3.Cross(seed, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                Box((from + to) * 0.5f, up, right,
                    new Vector3(thick * 0.5f, thick * 0.5f, len * 0.5f), col);
            }
            public void Ball(Vector3 centre, Vector3 right, Vector3 up, Vector3 radii,
                Color col, bool shade = true)
            {
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                Vector3 top = centre + up * radii.y, bot = centre - up * radii.y;
                Vector3[] ring = { centre + right * radii.x, centre + fwd * radii.z,
                                   centre - right * radii.x, centre - fwd * radii.z };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % 4];
                    Tri(b, a, top, col, shade);
                    Tri(a, b, bot, col, shade);
                }
            }
            public void CylY(Vector3 centre, float radius, float height, Color col, int seg = 10)
            {
                float hy = height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Quad(centre + d1 * radius - Vector3.up * hy,
                         centre + d0 * radius - Vector3.up * hy,
                         centre + d0 * radius + Vector3.up * hy,
                         centre + d1 * radius + Vector3.up * hy, col);
                    Tri(centre + Vector3.up * hy, centre + d1 * radius + Vector3.up * hy,
                        centre + d0 * radius + Vector3.up * hy, col);
                }
            }
            /// Flat ellipse disc (normal +Y), optionally yawed.
            public void Disc(Vector3 centre, float rx, float rz, Color col,
                int seg = 24, float yawDeg = 0f)
            {
                float yaw = yawDeg * Mathf.Deg2Rad;
                Vector3 Rr = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
                Vector3 F = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = centre + Rr * (Mathf.Cos(a0) * rx) + F * (Mathf.Sin(a0) * rz);
                    Vector3 p1 = centre + Rr * (Mathf.Cos(a1) * rx) + F * (Mathf.Sin(a1) * rz);
                    Tri(centre, p1, p0, col, false);
                }
            }
            /// Flat ellipse disc fading from col.a at the centre to fully
            /// transparent at the rim (soft light pools, no hard edge).
            public void DiscFade(Vector3 centre, float rx, float rz, Color col, int seg = 24)
            {
                Color edge = col; edge.a = 0f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = centre + new Vector3(Mathf.Cos(a0) * rx, 0f, Mathf.Sin(a0) * rz);
                    Vector3 p1 = centre + new Vector3(Mathf.Cos(a1) * rx, 0f, Mathf.Sin(a1) * rz);
                    TriC(centre, p1, p0, col, edge, edge);
                }
            }
            public void Ring(Vector3 centre, float rx, float rz, float width, Color col, int seg = 48)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 o0 = centre + new Vector3(Mathf.Cos(a0) * rx, 0f, Mathf.Sin(a0) * rz);
                    Vector3 o1 = centre + new Vector3(Mathf.Cos(a1) * rx, 0f, Mathf.Sin(a1) * rz);
                    Vector3 i0 = centre + new Vector3(Mathf.Cos(a0) * (rx - width), 0f, Mathf.Sin(a0) * (rz - width));
                    Vector3 i1 = centre + new Vector3(Mathf.Cos(a1) * (rx - width), 0f, Mathf.Sin(a1) * (rz - width));
                    Quad(i0, i1, o1, o0, col, false);
                }
            }
            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n);
                mesh.SetColors(c); mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
