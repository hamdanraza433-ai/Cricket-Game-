using System;
using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// Stadium Update 4 (v1.1.0) visual layer, built by StadiumBuilder.Build
    /// after StadiumUpgrade3. Targets the weaknesses visible in the v1.0.0
    /// menu / v0.8.0 screenshots: flat washed surroundings, repeated roofs,
    /// plain sky, visible oval patch decals (softened in Upgrade3) and
    /// crowd-tier texture repetition.
    ///
    /// Additive combined vertex-coloured meshes (Sprites/Default, pinned in
    /// Always Included Shaders — same approach as StadiumUpgrade3):
    ///  - fake ambient-occlusion gradient bands under the roof rim and at
    ///    the base wall, so stands gain depth instead of flat texture;
    ///  - team-colour seat banners with lettering around the upper tier;
    ///  - a stronger identity silhouette per ground (Emerald crown ring +
    ///    corner pylons, Harbour sail membranes + marina masts, Highland
    ///    grass banks + timber lodge, Desert arch colonnade + dome drum +
    ///    slender tower, Heritage clock-tower trim + dormers + varied tree
    ///    canopies);
    ///  - big-screen LED content bars + sightscreen frame trim, boundary
    ///    cushion highlight piping.
    /// No colliders, no shadow casting, three draw calls + a few TextMeshes.
    public static class StadiumUpgrade4
    {
        public static int CombinedMeshCount { get; private set; }
        public static int BannerCount { get; private set; }

        static StadiumDef D;
        static float BX, BZ, SS;
        static System.Random rng;
        static Transform root;

        static readonly Color[] TeamCols = {
            new Color(0.05f,0.55f,0.38f), new Color(0.78f,0.14f,0.18f),
            new Color(0.10f,0.35f,0.75f), new Color(0.95f,0.75f,0.25f),
            new Color(0.48f,0.30f,0.72f), new Color(0.35f,0.42f,0.48f) };
        static readonly string[] TeamNames = {
            "EMERALD", "CRIMSON", "AZURE", "GOLDEN", "VIOLET", "SLATE" };

        public static void Build(Transform parent, StadiumDef def)
        {
            if (parent == null || def == null) return;
            D = def; BX = def.BoundaryX; BZ = def.BoundaryZ; SS = def.StandScale;
            rng = new System.Random(20261226 + def.Id.Length * 131);
            CombinedMeshCount = 0; BannerCount = 0;
            var go = new GameObject("StadiumUpgrade4");
            go.transform.SetParent(parent, false);
            root = go.transform;

            var opaque = new MB();   // identity architecture, banners, trim
            var glow = new MB();     // bright LED / lit panels (unshaded)
            var ao = new MB();       // transparent AO gradient bands

            BuildAoBands(ao);
            BuildBanners(opaque);
            BuildScreenContent(glow, opaque);
            BuildBoundaryTrim(opaque, glow);
            switch (D.Backdrop)
            {
                case BackdropKind.Sea: BuildHarbour(opaque, glow); break;
                case BackdropKind.Mountains: BuildHighland(opaque, glow); break;
                case BackdropKind.Desert: BuildDesert(opaque, glow); break;
                case BackdropKind.HeritageTown: BuildHeritage(opaque, glow); break;
                case BackdropKind.City: BuildEmerald(opaque, glow); break;
                // Tropical / Aurora: no Upgrade4 identity (Upgrade5 covers
                // them) — previously fell through to Emerald, putting its
                // media tower + crown ring on Monsoon/Aurora.
                default: break;
            }

            MakeMesh("U4_Identity", opaque, SpriteMat("U4_VertexColor", Color.white, 2000));
            MakeMesh("U4_Glow", glow, SpriteMat("U4_Glow", Color.white, 2050));
            MakeMesh("U4_AoBands", ao, SpriteMat("U4_Ao", Color.white, 2950));
        }

        // ---------- helpers ----------
        static Material SpriteMat(string name, Color tint, int queue)
        {
            var sh = Shader.Find("Sprites/Default");
            Material m = sh != null ? new Material(sh) { name = name }
                : new Material(MatLib.Get("U4Fallback", Color.white, 0f)) { name = name };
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
        static Vector3 Dir(float a) { return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        static Vector3 Tan(Vector3 d) { return new Vector3(-d.z, 0f, d.x); }
        static Vector3 At(Vector3 dir, float r, float y)
        { return new Vector3(dir.x * (BX + r), y, dir.z * (BZ + r)); }
        static float RoofY() { return (D.Tiers >= 3 ? 13.6f : 10.6f) * SS + 1.2f; }

        static void Sign(string text, Vector3 pos, float rotY, float size, Color col)
        {
            var tm = new GameObject("U4_Sign").AddComponent<TextMesh>();
            tm.transform.SetParent(root, false);
            tm.transform.localPosition = pos;
            tm.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            tm.text = text; tm.fontSize = 72; tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
            tm.color = col;
        }

        // ---------- AO gradient bands ----------
        /// Dark translucent bands under the roof rim (3 steps, fading down)
        /// and at the base wall: cheap contact shading that stops the crowd
        /// tiers reading as one flat textured slab.
        static void BuildAoBands(MB ao)
        {
            int seg = 44;
            float roofY = RoofY();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                bool hasRoof = D.RoofStyle != 2 || dir.x > 0.15f;
                if (hasRoof)
                {
                    // under-roof gradient over the top tier
                    float[] alphas = { 0.24f, 0.16f, 0.09f };
                    for (int b = 0; b < 3; b++)
                    {
                        float y = roofY - 1.6f - b * 1.15f;
                        float r = 9.2f + b * 0.9f;
                        ao.Panel(At(dir, r, y), tan, Vector3.up, 13.8f, 1.2f,
                            new Color(0.05f, 0.07f, 0.10f, alphas[b]), false);
                    }
                }
                // base-wall contact shadow
                ao.Panel(At(dir, 5.25f, 0.55f), tan, Vector3.up, 13.8f, 1.1f,
                    new Color(0.04f, 0.06f, 0.05f, 0.30f), false);
                // tier-front shadow line between tiers
                for (int tier = 1; tier < D.Tiers; tier++)
                {
                    float y = (2.4f + tier * 3.1f) * SS - 1.9f * SS;
                    ao.Panel(At(dir, 8.5f + tier * 4.6f - 2.7f, y), tan, Vector3.up,
                        13.8f, 0.7f, new Color(0.05f, 0.07f, 0.10f, 0.22f), false);
                }
            }
        }

        // ---------- seat banners ----------
        static void BuildBanners(MB opaque)
        {
            int seg = 44;
            int topTier = D.Tiers - 1;
            float r = 8.5f + topTier * 4.6f - 6.1f; // proud of raked tier face
            float y = (2.4f + topTier * 3.1f) * SS - 0.9f * SS;
            for (int i = 0; i < seg; i++)
            {
                if (i % 4 != 1) continue;
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                int t = (i / 4) % TeamCols.Length;
                Vector3 c = At(dir, r, y);
                opaque.Panel(c, tan, Vector3.up, 10.5f, 1.85f, TeamCols[t], false);
                opaque.Panel(c + Vector3.up * 1.02f, tan, Vector3.up, 10.5f, 0.18f,
                    Color.white, false);
                float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                Sign(TeamNames[t] + "  XI", c - dir * 0.18f, ang, 0.105f, Color.white);
                BannerCount++;
            }
        }

        // ---------- big screen + sightscreens ----------
        static void BuildScreenContent(MB glow, MB opaque)
        {
            float sx = -(BX + 12f), sz = 26f;
            // LED content: dark panel is existing; add bright score bars,
            // a gold header strip and a green live strip facing the pitch.
            glow.Panel(new Vector3(sx + 0.86f, 11.55f, sz), -Vector3.forward, Vector3.up,
                17.2f, 0.55f, D.FasciaAccent, false);
            glow.Panel(new Vector3(sx + 0.86f, 5.55f, sz), -Vector3.forward, Vector3.up,
                17.2f, 0.45f, new Color(0.15f, 0.85f, 0.45f), false);
            for (int i = 0; i < 5; i++)
                glow.Panel(new Vector3(sx + 0.86f, 9.7f - i * 0.62f, sz - 5.5f),
                    -Vector3.forward, Vector3.up, 5.5f - i * 0.7f, 0.30f,
                    new Color(0.75f, 0.88f, 1f), false);
            for (int i = 0; i < 4; i++)
                glow.Panel(new Vector3(sx + 0.86f, 9.7f - i * 0.62f, sz + 5.8f),
                    -Vector3.forward, Vector3.up, 4.6f - i * 0.8f, 0.30f,
                    new Color(1f, 0.85f, 0.45f), false);
            // sightscreen frame trim (dark border + top bar) both ends
            foreach (float s in new[] { 1f, -1f })
            {
                float z = s * (BZ + 5.0f);
                Vector3 face = new Vector3(0f, 0f, -s); // toward pitch
                Vector3 c = new Vector3(0f, 4.6f, z) + face * 0.22f;
                opaque.Panel(c + Vector3.up * 3.65f, Vector3.right * s, Vector3.up,
                    19.6f, 0.45f, new Color(0.14f, 0.18f, 0.16f), false);
                opaque.Panel(c - Vector3.up * 3.65f, Vector3.right * s, Vector3.up,
                    19.6f, 0.45f, new Color(0.14f, 0.18f, 0.16f), false);
                foreach (float x in new[] { -9.65f, 9.65f })
                    opaque.Panel(c + Vector3.right * x, Vector3.right * s, Vector3.up,
                        0.45f, 7.6f, new Color(0.14f, 0.18f, 0.16f), false);
            }
        }

        static void BuildBoundaryTrim(MB opaque, MB glow)
        {
            // Cushion highlight: bright top edge segments alternating team
            // colours, reads crisp from broadcast distance.
            int seg = 72;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * BX, 0.44f, Mathf.Sin(a0) * BZ);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * BX, 0.44f, Mathf.Sin(a1) * BZ);
                glow.Beam(p0, p1, 0.07f, i % 2 == 0 ? Color.white : D.FasciaAccent);
            }
        }

        // ---------- identity silhouettes ----------
        static void BuildEmerald(MB opaque, MB glow)
        {
            // Crown ring: gold/teal rim segments above the roof edge +
            // four corner pylons with lit caps — modern bowl identity.
            int seg = 44;
            float roofY = RoofY();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                opaque.Box(At(dir, 20.6f, roofY + 2.7f), tan, Vector3.up,
                    new Vector3(6.9f, 0.55f, 0.45f),
                    i % 2 == 0 ? D.FasciaAccent : D.Fascia);
            }
            foreach (var s in new[] { new Vector2(1,1), new Vector2(1,-1),
                                      new Vector2(-1,1), new Vector2(-1,-1) })
            {
                Vector3 p = new Vector3(s.x * (BX + 23f), 0f, s.y * (BZ + 23f));
                opaque.CylY(p + Vector3.up * (roofY * 0.62f), 0.85f, roofY * 1.24f,
                    new Color(0.30f, 0.42f, 0.48f), 10);
                glow.Ball(p + Vector3.up * (roofY * 1.28f), Vector3.right, Vector3.up,
                    new Vector3(1.15f, 0.8f, 1.15f), new Color(1f, 0.88f, 0.55f), false);
                opaque.Cone(p + Vector3.up * (roofY * 1.28f + 1.5f), 1.5f, 2.2f, D.Fascia);
            }
            // Media-centre glass tower behind the press box.
            Vector3 mp = new Vector3(-(BX + 30f), 0f, -18f);
            opaque.Box(mp + Vector3.up * 13f, Vector3.right, Vector3.up,
                new Vector3(5.5f, 13f, 8f), new Color(0.22f, 0.42f, 0.58f));
            for (int f = 0; f < 6; f++)
                glow.Panel(mp + new Vector3(5.56f, 4f + f * 3.6f, 0f),
                    -Vector3.forward, Vector3.up, 13.5f, 0.85f,
                    new Color(0.45f, 0.66f, 0.84f), false);
            opaque.Box(mp + Vector3.up * 26.6f, Vector3.right, Vector3.up,
                new Vector3(6.2f, 0.5f, 8.7f), D.Fascia);
            Sign("EMERALD OVAL", mp + new Vector3(5.7f, 24.5f, 0f), -90f, 0.11f,
                D.FasciaAccent);
        }

        static void BuildHarbour(MB opaque, MB glow)
        {
            // Six big sail membranes above the roof (white/teal triangles,
            // double-sided) + marina masts and hulls beyond the sea end.
            float roofY = RoofY();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.26f;
                Vector3 dir = Dir(a), tan = Tan(dir);
                Vector3 baseC = At(dir, 19f, roofY + 1.8f);
                Vector3 apex = At(dir, 22f, roofY + 13.5f);
                Vector3 left = baseC - tan * 9f, right = baseC + tan * 9f;
                Color col = i % 2 == 0 ? new Color(0.96f, 0.97f, 0.96f)
                                       : new Color(0.10f, 0.62f, 0.66f);
                opaque.Tri(left, right, apex, col, false);
                opaque.Tri(right, left, apex, col * 0.88f, false);
                opaque.Beam(apex, At(dir, 24f, roofY - 2f), 0.16f,
                    new Color(0.35f, 0.42f, 0.48f));
                glow.Ball(apex, tan, Vector3.up, new Vector3(0.4f, 0.4f, 0.4f),
                    new Color(1f, 0.85f, 0.5f), false);
            }
            // Marina: masts, booms, hulls, sails on the water.
            for (int i = 0; i < 16; i++)
            {
                float x = -120f + i * 16f + R() * 6f;
                float z = BZ + 62f + (i % 3) * 14f + R() * 6f;
                Vector3 p = new Vector3(x, 0f, z);
                opaque.Box(p + Vector3.up * 0.7f, Vector3.right, Vector3.up,
                    new Vector3(1.1f, 0.7f, 4.2f),
                    i % 3 == 0 ? new Color(0.80f, 0.20f, 0.18f) : Color.white);
                opaque.Beam(p + Vector3.up * 1f, p + Vector3.up * 11f, 0.14f,
                    new Color(0.40f, 0.44f, 0.48f));
                Vector3 sailTop = p + Vector3.up * 10.6f;
                Vector3 sailBack = p + new Vector3(0f, 1.6f, -3.6f);
                Vector3 sailFront = p + new Vector3(0f, 1.6f, 0.4f);
                opaque.Tri(sailFront, sailBack, sailTop,
                    new Color(0.97f, 0.97f, 0.94f), false);
                opaque.Tri(sailBack, sailFront, sailTop,
                    new Color(0.88f, 0.90f, 0.90f), false);
            }
        }

        static void BuildHighland(MB opaque, MB glow)
        {
            // Grass banks: sloped green ring segments outside the stands
            // (open side), timber lodge with stone chimney + lit windows.
            int seg = 44;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                if (dir.x > 0.55f) continue; // pavilion side stays open
                Vector3 inner = At(dir, 23f, 0.2f), outer = At(dir, 34f, 5.2f);
                Vector3 iL = inner - tan * 7f, iR = inner + tan * 7f;
                Vector3 oL = outer - tan * 7f, oR = outer + tan * 7f;
                Color grass = Color.Lerp(D.GrassDark, D.GrassLight, R());
                opaque.Quad(iL, iR, oR, oL, grass);
                opaque.Quad(iR, iL, oL, oR, grass * 0.9f);
                if (i % 3 == 0) // bank trees
                {
                    Vector3 tp = At(dir, 29f, 3.2f) + tan * (R() * 6f - 3f);
                    opaque.CylY(tp + Vector3.up * 1f, 0.22f, 2f,
                        new Color(0.32f, 0.23f, 0.15f), 6);
                    opaque.Cone(tp + Vector3.up * 4.6f, 2.1f, 5.4f, D.TreeCol);
                    opaque.Cone(tp + Vector3.up * 6.8f, 1.4f, 4f, D.TreeCol * 1.15f);
                }
            }
            // Timber lodge beyond the pavilion.
            Vector3 lp = new Vector3(BX + 34f, 0f, 16f);
            opaque.Box(lp + Vector3.up * 3.2f, Vector3.right, Vector3.up,
                new Vector3(5f, 3.2f, 8f), new Color(0.48f, 0.36f, 0.24f));
            opaque.Prism(lp + Vector3.up * 6.4f, Vector3.right, Vector3.forward,
                5.6f, 8.6f, 3.4f, new Color(0.28f, 0.20f, 0.14f));
            opaque.Box(lp + new Vector3(2.5f, 8.6f, -4f), Vector3.right, Vector3.up,
                new Vector3(0.8f, 2.2f, 0.8f), new Color(0.52f, 0.50f, 0.48f));
            for (int w = 0; w < 4; w++)
                glow.Panel(lp + new Vector3(-5.06f, 3.4f, -5.4f + w * 3.6f),
                    Vector3.forward, Vector3.up, 1.7f, 1.9f,
                    new Color(1f, 0.84f, 0.52f), false);
            Sign("HIGHLAND LODGE", lp + new Vector3(-5.2f, 6.9f, 0f), 90f, 0.08f,
                new Color(0.95f, 0.88f, 0.70f));
        }

        static void BuildDesert(MB opaque, MB glow)
        {
            // Arch colonnade around the upper rim, dome drum + bigger dome
            // silhouette, slender original tower with balcony + finial.
            int seg = 36;
            float roofY = RoofY();
            Color sand = new Color(0.82f, 0.66f, 0.44f);
            Color sandDark = new Color(0.66f, 0.50f, 0.32f);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), tan = Tan(dir);
                Vector3 p = At(dir, 22.5f, roofY + 1.2f);
                opaque.Box(p, tan, Vector3.up, new Vector3(0.55f, 2.4f, 0.55f), sand);
                Vector3 q = At(dir, 22.5f, roofY + 3.9f);
                opaque.Box(q, tan, Vector3.up, new Vector3(6.4f, 0.5f, 0.6f), sandDark);
                // arch curve hint: angled beams pillar-top to beam centre
                opaque.Beam(p + Vector3.up * 2.2f, q + tan * 3.2f - Vector3.up * 0.4f,
                    0.34f, sand);
                opaque.Beam(p + Vector3.up * 2.2f, q - tan * 3.2f - Vector3.up * 0.4f,
                    0.34f, sand);
                if (i % 3 == 0)
                    glow.Ball(q + Vector3.up * 0.9f, tan, Vector3.up,
                        new Vector3(0.32f, 0.32f, 0.32f),
                        new Color(1f, 0.82f, 0.45f), false);
            }
            float px = BX + 13f;
            opaque.CylY(new Vector3(px, 12.6f, 0f), 5.0f, 2.2f, sandDark, 14);
            opaque.Ball(new Vector3(px, 15.2f, 0f), Vector3.right, Vector3.up,
                new Vector3(5.0f, 3.4f, 5.0f), new Color(0.08f, 0.52f, 0.55f));
            glow.Ball(new Vector3(px, 18.9f, 0f), Vector3.right, Vector3.up,
                new Vector3(0.45f, 0.45f, 0.45f), new Color(0.95f, 0.76f, 0.30f), false);
            // Slender tower beyond the pavilion corner.
            Vector3 tp = new Vector3(BX + 27f, 0f, -40f);
            opaque.CylY(tp + Vector3.up * 15f, 2.3f, 30f, sand, 12);
            opaque.CylY(tp + Vector3.up * 30.8f, 3.3f, 1.1f, sandDark, 12);
            opaque.Cone(tp + Vector3.up * 34.5f, 2.8f, 6.2f,
                new Color(0.08f, 0.52f, 0.55f));
            glow.Ball(tp + Vector3.up * 38.1f, Vector3.right, Vector3.up,
                new Vector3(0.5f, 0.5f, 0.5f), new Color(0.95f, 0.76f, 0.30f), false);
            for (int w = 0; w < 4; w++)
                glow.Panel(tp + new Vector3(-2.14f, 7f + w * 5.5f, 0f),
                    Vector3.forward, Vector3.up, 1.1f, 2.0f,
                    new Color(1f, 0.84f, 0.52f), false);
        }

        static void BuildHeritage(MB opaque, MB glow)
        {
            float px = BX + 13f;
            // Clock-tower hero trim: gold band, corner quoins, lit belfry.
            opaque.Box(new Vector3(px, 17.6f, -19f), Vector3.right, Vector3.up,
                new Vector3(3.3f, 0.45f, 3.3f), new Color(0.92f, 0.78f, 0.42f));
            opaque.Box(new Vector3(px, 12.4f, -19f), Vector3.right, Vector3.up,
                new Vector3(3.25f, 0.35f, 3.25f), new Color(0.88f, 0.84f, 0.74f));
            foreach (float dz in new[] { -2.9f, 2.9f })
                opaque.Box(new Vector3(px - 3.05f, 9f, -19f + dz), Vector3.right,
                    Vector3.up, new Vector3(0.35f, 9f, 0.35f),
                    new Color(0.88f, 0.84f, 0.74f));
            glow.Panel(new Vector3(px - 3.12f, 15.5f, -19f), Vector3.forward,
                Vector3.up, 3.9f, 3.9f, new Color(0.98f, 0.94f, 0.82f), false);
            // Pavilion dormers + ridge crest.
            for (int i = 0; i < 4; i++)
            {
                float z = -11f + i * 7.3f;
                opaque.Box(new Vector3(px - 3.4f, 12.6f, z), Vector3.right,
                    Vector3.up, new Vector3(1.3f, 1.5f, 1.7f),
                    new Color(0.62f, 0.38f, 0.30f));
                opaque.Prism(new Vector3(px - 3.4f, 14.1f, z), Vector3.forward,
                    Vector3.right, 1.05f, 1.6f, 1.1f,
                    new Color(0.24f, 0.32f, 0.42f));
                glow.Panel(new Vector3(px - 4.76f, 12.6f, z), Vector3.forward,
                    Vector3.up, 1.15f, 1.5f, new Color(1f, 0.86f, 0.58f), false);
            }
            opaque.Box(new Vector3(px, 12.15f, 0f), Vector3.right, Vector3.up,
                new Vector3(0.35f, 0.45f, 15.5f), new Color(0.92f, 0.78f, 0.42f));
            // Varied mature tree canopies in the park ring (multi-blob,
            // varied hue/scale — breaks the repeated lollipop look).
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2f / 26f + R() * 0.14f;
                Vector3 dir = Dir(a);
                Vector3 p = At(dir, 30f + R() * 9f, 0f);
                float h = 5f + R() * 3.5f;
                opaque.CylY(p + Vector3.up * (h * 0.32f), 0.30f, h * 0.64f,
                    new Color(0.34f, 0.25f, 0.17f), 7);
                Color leaf = Color.Lerp(D.TreeCol, new Color(0.38f, 0.55f, 0.20f), R());
                int blobs = 3 + rng.Next(3);
                for (int b = 0; b < blobs; b++)
                {
                    Vector3 c = p + Vector3.up * (h + R() * 1.6f)
                        + new Vector3(R() * 3.4f - 1.7f, 0f, R() * 3.4f - 1.7f);
                    float rr = 1.7f + R() * 1.5f;
                    opaque.Ball(c, Vector3.right, Vector3.up,
                        new Vector3(rr, rr * 0.78f, rr), leaf * (0.82f + R() * 0.4f));
                }
            }
            // Church window glow.
            glow.Panel(new Vector3(-125.5f, 8f, 102f), -Vector3.forward, Vector3.up,
                3.2f, 6.5f, new Color(1f, 0.85f, 0.55f), false);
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
            {
                Vector3 normal = Vector3.Cross(b - a, cc - a);
                if (normal.sqrMagnitude < 1e-8f) return;
                normal.Normalize();
                Color sc = Shade(col, normal, shade);
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(cc);
                n.Add(normal); n.Add(normal); n.Add(normal);
                c.Add(sc); c.Add(sc); c.Add(sc);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, bool shade = true)
            { Tri(a, b, cc, col, shade); Tri(a, cc, d, col, shade); }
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
            public void Cone(Vector3 centre, float radius, float height, Color col, int seg = 12)
            {
                Vector3 apex = centre + Vector3.up * (height * 0.5f);
                Vector3 baseC = centre - Vector3.up * (height * 0.5f);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = baseC + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                    Vector3 p1 = baseC + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                    Tri(apex, p1, p0, col);
                }
            }
            /// Gable prism: ridge along fwd, slopes facing ±right.
            public void Prism(Vector3 baseCentre, Vector3 right, Vector3 fwd,
                float halfW, float halfD, float height, Color col)
            {
                Vector3 r0 = baseCentre + Vector3.up * height - fwd * halfD;
                Vector3 r1 = baseCentre + Vector3.up * height + fwd * halfD;
                Vector3 a0 = baseCentre - right * halfW - fwd * halfD;
                Vector3 a1 = baseCentre - right * halfW + fwd * halfD;
                Vector3 b0 = baseCentre + right * halfW - fwd * halfD;
                Vector3 b1 = baseCentre + right * halfW + fwd * halfD;
                Quad(a0, a1, r1, r0, col);
                Quad(b1, b0, r0, r1, col);
                Tri(a0, r0, b0, col);
                Tri(a1, b1, r1, col);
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
