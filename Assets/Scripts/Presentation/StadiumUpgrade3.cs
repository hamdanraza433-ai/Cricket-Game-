using System;
using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// Stadium Update 3 (v0.8.0) visual layer, built by StadiumBuilder.Build
    /// after the existing stadium. Everything is additive geometry parented
    /// under one "StadiumUpgrade3" node: a real 3D low-poly crowd (combined
    /// vertex-coloured meshes, 8 bouncing sectors x 3 density row-bands),
    /// architecture detail (gangways, EXIT signs, hospitality interiors,
    /// press desks, pavilion life, roof purlins, floodlight lattice, LED
    /// fascia tickers, big-screen side panels), ground detail, per-backdrop
    /// surroundings and a lighting layer (cloud shadows, sun shafts,
    /// floodlight pools). One animator MonoBehaviour drives all motion.
    ///
    /// Vertex colours: URP Lit ignores vertex colour, so combined meshes use
    /// the pinned Sprites/Default shader (Always Included Shaders, same as
    /// the sky dome) which multiplies vertex colour x material colour.
    /// Fake directional shading is baked per-face at build time so the
    /// unlit crowd/architecture still reads as 3D. Animated emissive items
    /// (ad-board LEDs, billboards) use URP Lit clones via MatLib instead.
    /// No colliders anywhere; shadow casting off; shared materials.
    public static class StadiumUpgrade3
    {
        // ---- public stats (last Build) ----
        public static int CrowdFigureCount { get; private set; }
        public static int AmbientFigureCount { get; private set; }
        public static int CombinedMeshCount { get; private set; }
        public static int TextCount { get; private set; }

        static StadiumDef D;
        static float BX, BZ, SS;               // boundary radii, stand scale
        static System.Random rng;
        static Transform root;                  // StadiumUpgrade3 node
        static StadiumUpgrade3Animator anim;
        static float density = 1f;
        static float floodPools = -1f;          // -1 = backdrop default
        static readonly List<GameObject> densityGroups = new List<GameObject>();
        static readonly List<float> densityThresholds = new List<float>();
        static Material vcOpaque, vcGlass, vcSheen, poolMat, haloMat, shaftMat;
        static Material shadowMat, foamMat, mistMat, smokeMat;
        static Mesh unitDiscMesh, crownMesh, palmCrownMesh, puffMesh;

        static readonly Color[] Shirts = {
            new Color(0.85f,0.22f,0.20f), new Color(0.12f,0.35f,0.80f), new Color(0.95f,0.80f,0.18f),
            new Color(0.15f,0.65f,0.35f), new Color(0.94f,0.94f,0.92f), new Color(0.95f,0.50f,0.12f),
            new Color(0.55f,0.25f,0.75f), new Color(0.10f,0.65f,0.75f), new Color(0.90f,0.40f,0.60f),
            new Color(0.20f,0.22f,0.28f), new Color(0.65f,0.15f,0.25f), new Color(0.30f,0.55f,0.20f),
            new Color(0.98f,0.92f,0.80f), new Color(0.25f,0.45f,0.65f), new Color(0.80f,0.65f,0.45f) };
        static readonly Color[] Skins = {
            new Color(0.96f,0.80f,0.64f), new Color(0.85f,0.62f,0.44f), new Color(0.72f,0.50f,0.34f),
            new Color(0.55f,0.37f,0.24f), new Color(0.40f,0.26f,0.17f) };
        static readonly Color[] Pants = {
            new Color(0.16f,0.18f,0.30f), new Color(0.25f,0.25f,0.28f), new Color(0.45f,0.38f,0.28f),
            new Color(0.20f,0.30f,0.45f), new Color(0.55f,0.55f,0.58f), new Color(0.35f,0.22f,0.18f) };

        // ================= public API =================

        public static void Build(Transform parent, StadiumDef def)
        {
            if (parent == null || def == null) return;
            D = def; BX = def.BoundaryX; BZ = def.BoundaryZ; SS = def.StandScale;
            rng = new System.Random(StableHash(def.Id) * 7919 + 20261225);
            CrowdFigureCount = 0; AmbientFigureCount = 0;
            CombinedMeshCount = 0; TextCount = 0;
            densityGroups.Clear(); densityThresholds.Clear();

            var go = new GameObject("StadiumUpgrade3");
            go.transform.SetParent(parent, false);
            root = go.transform;
            anim = go.AddComponent<StadiumUpgrade3Animator>();
            anim.BoundX = BX;

            MakeMaterials();
            // Fake-light direction (toward the sun), matching BuildSky.
            Vector3 sunDir = Quaternion.Euler(D.SunPitch, D.SunYaw, 0f) * Vector3.forward;
            MB.SunTo = (-sunDir).normalized;

            var arch = new MB();    // opaque architecture / structures
            var glow = new MB();    // unshaded bright panels, screens, signs
            var glass = new MB();   // transparent glass / panels
            var ground = new MB();  // opaque ground detail
            var sheen = new MB();   // transparent ground overlays
            var sur = new MB();     // opaque surroundings
            var halo = new MB();    // floodlight lamp halos (opacity-controlled)

            BuildCrowd();
            BuildArchitecture(arch, glow, glass, halo);
            BuildGround(ground, sheen, arch);
            BuildSurroundings(sur, glow, glass);
            BuildLighting();

            MakeMesh("U3_Architecture", arch, vcOpaque, root);
            MakeMesh("U3_GlowPanels", glow, vcOpaque, root);
            MakeMesh("U3_Glass", glass, vcGlass, root);
            var gnd = MakeMesh("U3_GroundDetail", ground, vcOpaque, root);
            if (gnd != null) gnd.GetComponent<MeshRenderer>().receiveShadows = true;
            MakeMesh("U3_GroundSheen", sheen, vcSheen, root);
            MakeMesh("U3_Surroundings", sur, vcOpaque, root);
            MakeMesh("U3_LampHalos", halo, haloMat, root);

            ApplyDensity();
            ApplyFloodPools(floodPools >= 0f ? floodPools
                : D.Backdrop == BackdropKind.Desert ? 0.55f
                : D.Backdrop == BackdropKind.HeritageTown ? 0.35f : 0.12f);
        }

        /// 0 = empty lower tier, 1 = full. Toggles sector row-band groups
        /// (front rows survive longest, back rows empty first).
        public static void SetCrowdDensity(float v01)
        {
            density = Mathf.Clamp01(v01);
            ApplyDensity();
        }

        /// Crowd bounce + travelling wave for a few seconds (wicket/boundary).
        public static void CrowdCelebrate()
        {
            if (anim != null) anim.CelebrateT = 3.4f;
        }

        /// Floodlight light-pool / lamp-halo opacity, 0..1 (evening fade-in).
        public static void SetFloodlightPools(float v01)
        {
            floodPools = Mathf.Clamp01(v01);
            ApplyFloodPools(floodPools);
        }

        static void ApplyDensity()
        {
            for (int i = 0; i < densityGroups.Count; i++)
                if (densityGroups[i] != null)
                    densityGroups[i].SetActive(density > densityThresholds[i]);
        }

        static void ApplyFloodPools(float v)
        {
            if (poolMat != null) poolMat.color = new Color(1f, 0.96f, 0.82f, v * 0.035f); // v1.2.0: was 0.085, giant beige ovals
            if (haloMat != null) haloMat.color = new Color(1f, 0.95f, 0.80f, 0.025f + v * 0.20f);
        }

        static int StableHash(string s)
        {
            int h = 5381;
            if (s != null) for (int i = 0; i < s.Length; i++) h = h * 33 + s[i];
            return h & 0x3fffffff;
        }

        // ================= materials / shared meshes =================

        static Material SpriteMat(string name, Color tint, int queue)
        {
            var sh = Shader.Find("Sprites/Default"); // pinned in Always Included Shaders
            Material m;
            if (sh != null) m = new Material(sh) { name = name };
            else m = new Material(MatLib.Get("U3Fallback", Color.white, 0f)) { name = name };
            m.color = tint;
            m.renderQueue = queue;
            return m;
        }

        static void MakeMaterials()
        {
            vcOpaque = SpriteMat("U3_VertexColor", Color.white, 2000);
            vcGlass = SpriteMat("U3_Glass", Color.white, 3100);
            vcSheen = SpriteMat("U3_Sheen", Color.white, 2900);
            poolMat = SpriteMat("U3_FloodPools", new Color(1f, 0.96f, 0.82f, 0.1f), 2950);
            haloMat = SpriteMat("U3_LampHalos", new Color(1f, 0.95f, 0.80f, 0.3f), 3200);
            float shaftA = D.Backdrop == BackdropKind.Desert ? 0.038f : 0.014f;
            shaftMat = SpriteMat("U3_SunShafts", new Color(1f, 0.92f, 0.72f, shaftA), 3050);
            shadowMat = SpriteMat("U3_CloudShadows", new Color(0.10f, 0.14f, 0.20f, 0.052f), 2920); // v1.1.0 soft
            foamMat = SpriteMat("U3_Foam", new Color(0.98f, 0.99f, 1f, 0.80f), 3000);
            mistMat = SpriteMat("U3_Mist", new Color(0.92f, 0.95f, 0.98f, 0.10f), 3150);
            smokeMat = SpriteMat("U3_Smoke", new Color(0.88f, 0.88f, 0.90f, 0.34f), 3150);
            if (anim != null) { anim.ShaftMat = shaftMat; anim.ShaftBaseAlpha = shaftA; }

            var disc = new MB();
            disc.Disc(Vector3.zero, 1f, 1f, Color.white, 28);
            unitDiscMesh = disc.ToMesh("U3_UnitDisc");

            var crown = new MB();
            Color leaf = D.TreeCol;
            crown.Ball(new Vector3(0f, 0.4f, 0f), Vector3.right, Vector3.up,
                new Vector3(1.5f, 1.15f, 1.5f), leaf);
            crown.Ball(new Vector3(0.9f, 1.0f, 0.3f), Vector3.right, Vector3.up,
                new Vector3(1.0f, 0.8f, 1.0f), leaf * 1.18f);
            crown.Ball(new Vector3(-0.9f, 0.9f, -0.4f), Vector3.right, Vector3.up,
                new Vector3(0.95f, 0.75f, 0.95f), leaf * 0.85f);
            crownMesh = crown.ToMesh("U3_TreeCrown");

            var palm = new MB();
            for (int f = 0; f < 8; f++)
            {
                float a = f * Mathf.PI * 2f / 8f;
                Vector3 dir = new Vector3(Mathf.Cos(a), -0.42f, Mathf.Sin(a)).normalized;
                Vector3 mid = dir * 1.7f + Vector3.up * 0.25f;
                palm.Beam(Vector3.zero, mid, 0.16f, leaf * 1.05f);
                palm.Beam(mid, dir * 3.1f - Vector3.up * 0.7f, 0.11f, leaf * 0.9f);
            }
            palm.Ball(new Vector3(0f, -0.25f, 0f), Vector3.right, Vector3.up,
                new Vector3(0.34f, 0.3f, 0.34f), new Color(0.35f, 0.25f, 0.16f));
            palmCrownMesh = palm.ToMesh("U3_PalmCrown");

            var puff = new MB();
            puff.Ball(Vector3.zero, Vector3.right, Vector3.up, Vector3.one, Color.white);
            puffMesh = puff.ToMesh("U3_Puff");
        }

        static GameObject MakeMesh(string name, MB mb, Material mat, Transform parent)
        {
            if (mb == null || mb.VertCount == 0) return null;
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name + "Mesh");
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            CombinedMeshCount++;
            return g;
        }

        static GameObject MeshGO(string name, Mesh mesh, Material mat, Transform parent,
            Vector3 pos, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        /// Same orientation convention as StadiumBuilder.AddSign: rotY points
        /// local +Z away from the intended viewer (readable side faces -Z).
        static TextMesh Sign(string text, Vector3 pos, float rotY, float charSize, Color col)
        {
            var tm = new GameObject("U3_Sign").AddComponent<TextMesh>();
            tm.transform.SetParent(root, false);
            tm.transform.localPosition = pos;
            tm.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            tm.text = text; tm.fontSize = 72; tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
            tm.color = col;
            TextCount++;
            return tm;
        }

        static float R() { return (float)rng.NextDouble(); }
        static float Range(float a, float b) { return a + R() * (b - a); }
        static Color Pick(Color[] arr) { return arr[rng.Next(arr.Length)]; }
        static Vector3 Dir(float a) { return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        static Vector3 Tan(Vector3 dir) { return new Vector3(-dir.z, 0f, dir.x); }
        static float AngOf(Vector3 dir) { return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }

        // ================= figures =================

        /// Seated spectator: seat hint, thighs, torso, octahedron head, arms
        /// by variant (0 down, 1 both up, 2 one up, 3 clap, 4 phone).
        /// p = seat base centre, dirOut = radial direction away from pitch.
        static void FigureSeated(MB mb, Vector3 p, Vector3 dirOut, float s,
            Color shirt, Color skin, Color pants, int variant, bool hat, Color seatCol, bool withSeat)
        {
            Vector3 t = Tan(dirOut), f = -dirOut;
            Func<float, float, float, Vector3> L =
                (x, y, z) => p + t * (x * s) + Vector3.up * (y * s) + f * (z * s);
            if (withSeat)
            {
                mb.Box(L(0f, 0.24f, -0.04f), t, Vector3.up, new Vector3(0.27f, 0.05f, 0.25f) * s, seatCol);
                mb.Box(L(0f, 0.58f, -0.27f), t, Vector3.up, new Vector3(0.27f, 0.34f, 0.05f) * s, seatCol * 0.9f);
            }
            mb.Box(L(0f, 0.34f, 0.18f), t, Vector3.up, new Vector3(0.22f, 0.09f, 0.27f) * s, pants); // thighs
            mb.Box(L(-0.12f, 0.14f, 0.38f), t, Vector3.up, new Vector3(0.08f, 0.16f, 0.08f) * s, pants);
            mb.Box(L(0.12f, 0.14f, 0.38f), t, Vector3.up, new Vector3(0.08f, 0.16f, 0.08f) * s, pants);
            Vector3 upLean = (Vector3.up + f * 0.10f).normalized;
            mb.Box(L(0f, 0.74f, -0.02f), t, upLean, new Vector3(0.24f, 0.32f, 0.15f) * s, shirt); // torso
            mb.Ball(L(0f, 1.22f, 0.03f), t, Vector3.up, new Vector3(0.135f, 0.165f, 0.145f) * s, skin);
            if (hat)
            {
                Color hatCol = Pick(Shirts);
                mb.CylY(L(0f, 1.34f, 0.03f), 0.19f * s, 0.045f * s, hatCol, 8);
                mb.Ball(L(0f, 1.38f, 0.03f), t, Vector3.up, new Vector3(0.14f, 0.09f, 0.14f) * s, hatCol);
            }
            Arms(mb, L, s, shirt, skin, variant, 0.94f);
        }

        static void FigureStanding(MB mb, Vector3 p, Vector3 dirOut, float s,
            Color shirt, Color skin, Color pants, int variant, bool hat)
        {
            Vector3 t = Tan(dirOut), f = -dirOut;
            Func<float, float, float, Vector3> L =
                (x, y, z) => p + t * (x * s) + Vector3.up * (y * s) + f * (z * s);
            mb.Box(L(-0.11f, 0.44f, 0f), t, Vector3.up, new Vector3(0.09f, 0.44f, 0.10f) * s, pants);
            mb.Box(L(0.11f, 0.44f, 0f), t, Vector3.up, new Vector3(0.09f, 0.44f, 0.10f) * s, pants);
            mb.Box(L(0f, 1.16f, 0f), t, Vector3.up, new Vector3(0.24f, 0.34f, 0.15f) * s, shirt);
            mb.Ball(L(0f, 1.68f, 0.01f), t, Vector3.up, new Vector3(0.135f, 0.165f, 0.145f) * s, skin);
            if (hat)
            {
                Color hatCol = Pick(Shirts);
                mb.CylY(L(0f, 1.80f, 0.01f), 0.19f * s, 0.045f * s, hatCol, 8);
                mb.Ball(L(0f, 1.84f, 0.01f), t, Vector3.up, new Vector3(0.14f, 0.09f, 0.14f) * s, hatCol);
            }
            Arms(mb, L, s, shirt, skin, variant, 1.40f);
        }

        static void Arms(MB mb, Func<float, float, float, Vector3> L, float s,
            Color shirt, Color skin, int variant, float shoulderY)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 sh = L(0.27f * side, shoulderY, 0f);
                Vector3 el, ha;
                int v = variant;
                if (v == 2 && side < 0) v = 0; // one arm up only
                switch (v)
                {
                    case 1: el = L(0.40f * side, shoulderY + 0.30f, 0.06f);
                            ha = L(0.45f * side, shoulderY + 0.62f, 0.12f); break;
                    case 3: el = L(0.37f * side, shoulderY - 0.26f, 0.20f);
                            ha = L(0.07f * side, shoulderY - 0.06f, 0.42f); break;
                    case 4: el = L(0.34f * side, shoulderY - 0.30f, 0.16f);
                            ha = L(0.10f * side, shoulderY + 0.02f, 0.44f); break;
                    default: el = L(0.35f * side, shoulderY - 0.32f, 0.08f);
                             ha = L(0.31f * side, shoulderY - 0.52f, 0.30f); break;
                }
                mb.Beam(sh, el, 0.115f * s, shirt);
                mb.Beam(el, ha, 0.095f * s, skin);
            }
        }

        // ================= combined-mesh builder =================

        /// Vertex-coloured mesh accumulator with baked fake directional
        /// shading. Axes convention: Box(right, up) with fwd = right x up.
        sealed class MB
        {
            public static Vector3 SunTo = Vector3.up;
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();
            public int VertCount { get { return v.Count; } }

            Color Shade(Color col, Vector3 normal, bool shade)
            {
                if (!shade) return col;
                float f = 0.66f + 0.44f * Mathf.Clamp01(Vector3.Dot(normal, SunTo));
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
            {
                Tri(a, b, cc, col, shade);
                Tri(a, cc, d, col, shade);
            }

            /// Flat panel centred at centre, spanning right x up.
            public void Panel(Vector3 centre, Vector3 right, Vector3 up,
                float w, float h, Color col, bool shade = true)
            {
                Vector3 r = right * (w * 0.5f), u = up * (h * 0.5f);
                Quad(centre - r - u, centre + r - u, centre + r + u, centre - r + u, col, shade);
            }

            public void Box(Vector3 centre, Vector3 right, Vector3 up, Vector3 half, Color col)
            {
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                Vector3 R = right * half.x, U = up * half.y, F = fwd * half.z;
                Quad(centre - R - U + F, centre + R - U + F, centre + R + U + F, centre - R + U + F, col);
                Quad(centre + R - U - F, centre - R - U - F, centre - R + U - F, centre + R + U - F, col);
                Quad(centre + R - U + F, centre + R - U - F, centre + R + U - F, centre + R + U + F, col);
                Quad(centre - R - U - F, centre - R - U + F, centre - R + U + F, centre - R + U - F, col);
                Quad(centre - R + U + F, centre + R + U + F, centre + R + U - F, centre - R + U - F, col);
                Quad(centre - R - U - F, centre + R - U - F, centre + R - U + F, centre - R - U + F, col);
            }

            public void BoxY(Vector3 centre, Vector3 size, float rotYDeg, Color col)
            {
                float a = rotYDeg * Mathf.Deg2Rad;
                Box(centre, new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)), Vector3.up, size * 0.5f, col);
            }

            /// Square-section beam between two points.
            public void Beam(Vector3 from, Vector3 to, float thick, Color col)
            {
                Vector3 fwd = to - from;
                float len = fwd.magnitude;
                if (len < 1e-4f) return;
                fwd /= len;
                Vector3 seed = Mathf.Abs(fwd.y) > 0.92f ? Vector3.right : Vector3.up;
                Vector3 right = Vector3.Cross(seed, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                // Box() derives fwd = right x up; use right' = up, up' = right
                // so derived fwd matches the beam direction.
                Box((from + to) * 0.5f, up, right, new Vector3(thick * 0.5f, thick * 0.5f, len * 0.5f), col);
            }

            /// Octahedron ball (heads, crowns, halos, puffs).
            public void Ball(Vector3 centre, Vector3 right, Vector3 up, Vector3 radii, Color col, bool shade = true)
            {
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                Vector3 top = centre + up * radii.y, bot = centre - up * radii.y;
                Vector3[] ring = {
                    centre + right * radii.x, centre + fwd * radii.z,
                    centre - right * radii.x, centre - fwd * radii.z };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % 4];
                    Tri(b, a, top, col, shade);
                    Tri(a, b, bot, col, shade);
                }
            }

            public void CylY(Vector3 centre, float radius, float height, Color col, int seg = 8)
            {
                float hy = height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Quad(centre + d1 * radius - Vector3.up * hy, centre + d0 * radius - Vector3.up * hy,
                         centre + d0 * radius + Vector3.up * hy, centre + d1 * radius + Vector3.up * hy, col);
                    Tri(centre + Vector3.up * hy, centre + d1 * radius + Vector3.up * hy,
                        centre + d0 * radius + Vector3.up * hy, col);
                }
            }

            /// Flat ellipse disc (normal +Y), optionally yawed.
            public void Disc(Vector3 centre, float rx, float rz, Color col, int seg = 24, float yawDeg = 0f)
            {
                float yaw = yawDeg * Mathf.Deg2Rad;
                Vector3 R = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
                Vector3 F = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = centre + R * (Mathf.Cos(a0) * rx) + F * (Mathf.Sin(a0) * rz);
                    Vector3 p1 = centre + R * (Mathf.Cos(a1) * rx) + F * (Mathf.Sin(a1) * rz);
                    Tri(centre, p1, p0, col, false);
                }
            }

            public void Ring(Vector3 centre, float rx, float rz, float width, Color col, int seg = 28)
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

            /// Open cone (sun shafts, roofs): apex to circular base.
            public void ConeOpen(Vector3 apex, Vector3 baseCentre, float radius, Color col, int seg = 12)
            {
                Vector3 axis = (baseCentre - apex).normalized;
                Vector3 seed = Mathf.Abs(axis.y) > 0.92f ? Vector3.right : Vector3.up;
                Vector3 R = Vector3.Cross(seed, axis).normalized;
                Vector3 F = Vector3.Cross(axis, R).normalized;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = baseCentre + (R * Mathf.Cos(a0) + F * Mathf.Sin(a0)) * radius;
                    Vector3 p1 = baseCentre + (R * Mathf.Cos(a1) + F * Mathf.Sin(a1)) * radius;
                    Tri(apex, p1, p0, col, false);
                }
            }

            public void Pyramid(Vector3 baseCentre, Vector3 right, Vector3 fwd,
                float halfW, float halfD, float height, Color col)
            {
                Vector3 apex = baseCentre + Vector3.up * height;
                Vector3 c0 = baseCentre - right * halfW - fwd * halfD;
                Vector3 c1 = baseCentre + right * halfW - fwd * halfD;
                Vector3 c2 = baseCentre + right * halfW + fwd * halfD;
                Vector3 c3 = baseCentre - right * halfW + fwd * halfD;
                Tri(c1, c0, apex, col); Tri(c2, c1, apex, col);
                Tri(c3, c2, apex, col); Tri(c0, c3, apex, col);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetColors(c);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // ================= 3D crowd =================

        /// ~2.5-3.2k seated figures in the lower tier's front 6 rows,
        /// split into 8 sector parents (bounce) x 3 row-band meshes
        /// (density). Gaps at gangways, vomitories, pavilion, media box,
        /// big screen and sightscreens.
        static void BuildCrowd()
        {
            var crowdRoot = new GameObject("U3_Crowd").transform;
            crowdRoot.SetParent(root, false);
            var bands = new MB[8, 3];
            var sectorRoots = new Transform[8];
            for (int s = 0; s < 8; s++)
            {
                var sg = new GameObject("U3_CrowdSector" + s);
                sg.transform.SetParent(crowdRoot, false);
                sectorRoots[s] = sg.transform;
                anim.Sectors.Add(sg.transform);
                for (int b = 0; b < 3; b++) bands[s, b] = new MB();
            }

            Color[] seatCols = { D.Seat0, D.Seat0 * 1.12f, D.Seat1, D.Seat2 };
            for (int row = 0; row < 6; row++)
            {
                float off = 6.2f + row * 0.85f;
                float rx = BX + off, rz = BZ + off;
                float yBase = (1.08f + row * 0.58f) * SS;
                float a = R() * 0.01f;
                while (a < Mathf.PI * 2f)
                {
                    Vector3 dir = Dir(a);
                    float rLocal = Mathf.Sqrt(rx * rx * dir.x * dir.x + rz * rz * dir.z * dir.z);
                    a += 0.80f / Mathf.Max(20f, rLocal);
                    Vector3 p = new Vector3(dir.x * rx, yBase, dir.z * rz);
                    if (CrowdSkip(p, a, row, rLocal)) continue;
                    if (R() > 0.90f) continue; // scattered empty seats
                    int sector = (int)(a / (Mathf.PI * 0.25f)) % 8;
                    MB mb = bands[sector, row / 2];
                    int variant = R() < 0.16f ? 1 : R() < 0.34f ? 2 : R() < 0.52f ? 3 : R() < 0.62f ? 4 : 0;
                    CrowdFigureCount++;
                    if (CrowdFigureCount % 41 == 0) variant = 1; // flag wavers
                    float s = Range(0.92f, 1.06f);
                    FigureSeated(mb, p, dir, s, Pick(Shirts), Pick(Skins), Pick(Pants),
                        variant, R() < 0.30f, seatCols[row % seatCols.Length], true);
                    Vector3 t = Tan(dir), f = -dir;
                    if (CrowdFigureCount % 41 == 0)
                    {
                        Color flagCol = Pick(Shirts);
                        Vector3 hand = p + t * 0.45f + Vector3.up * 1.56f + f * 0.12f;
                        mb.Beam(hand - Vector3.up * 0.35f, hand + Vector3.up * 1.05f, 0.035f,
                            new Color(0.85f, 0.85f, 0.82f));
                        mb.Panel(hand + Vector3.up * 0.82f + t * 0.44f, t, Vector3.up, 0.88f, 0.52f, flagCol, false);
                        mb.Panel(hand + Vector3.up * 0.82f + t * 0.44f + f * 0.012f, t, Vector3.up,
                            0.88f, 0.17f, Color.white, false);
                    }
                    if (CrowdFigureCount % 97 == 0)
                    {
                        Color banCol = Pick(Shirts);
                        Vector3 bc = p + f * 0.62f + Vector3.up * 0.72f;
                        mb.Panel(bc, t, Vector3.up, 2.5f, 0.68f, banCol, false);
                        mb.Panel(bc + f * 0.012f, t, Vector3.up, 2.5f, 0.20f, Color.white, false);
                        mb.Panel(bc + f * 0.02f, t, Vector3.up, 1.5f, 0.34f, Pick(Shirts), false);
                    }
                }
            }

            for (int s = 0; s < 8; s++)
                for (int b = 0; b < 3; b++)
                {
                    var g = MakeMesh("U3_Crowd_S" + s + "_B" + b, bands[s, b], vcOpaque, sectorRoots[s]);
                    if (g == null) continue;
                    densityGroups.Add(g);
                    // Front band threshold ~0.02-0.16, mid 0.35-0.49, back 0.68-0.82.
                    densityThresholds.Add(0.02f + b * 0.33f + s * 0.02f);
                }
        }

        static bool CrowdSkip(Vector3 p, float a, int row, float rLocal)
        {
            if (p.x > BX + 7.6f && Mathf.Abs(p.z) < 16.5f) return true;          // pavilion
            if (p.x < -(BX + 8.2f) && p.z > -30f && p.z < -6f) return true;       // media box
            if (p.x < -(BX + 10.4f) && p.z > 15f && p.z < 37f) return true;       // big screen
            if (Mathf.Abs(p.x) < 11f && Mathf.Abs(p.z) > BZ + 4f) return true;    // sightscreens
            float step = Mathf.PI * 2f / 44f;
            float aisleA = Mathf.Round(a / step) * step + 6.2f / rLocal;          // gangway gaps
            if (Mathf.Abs(WrapAngle(a - aisleA)) < 0.011f) return true;
            if (row < 2)
            {
                float vomA = (Mathf.Round((a / step - 2f) / 4f) * 4f + 2f) * step; // vomitories i%4==2
                if (Mathf.Abs(WrapAngle(a - vomA)) < 0.014f) return true;
            }
            return false;
        }

        static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= Mathf.PI * 2f;
            while (a < -Mathf.PI) a += Mathf.PI * 2f;
            return a;
        }

        // ================= architecture =================

        static void BuildArchitecture(MB arch, MB glow, MB glass, MB halo)
        {
            Color steel = new Color(0.45f, 0.48f, 0.52f);
            Color darkSteel = new Color(0.22f, 0.25f, 0.29f);
            Color concrete = new Color(0.72f, 0.73f, 0.74f);
            float roofY = (D.Tiers >= 3 ? 13.6f : 10.6f) * SS + 1.2f;
            int seg = 44;

            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = Dir(a), t = Tan(dir);
                float ang = AngOf(dir);
                bool hasRoof = D.RoofStyle != 2 || dir.x > 0.15f;

                // --- gangway steps + handrails over each aisle, per tier ---
                if (i % 4 == 0)
                    for (int tier = 0; tier < D.Tiers; tier++)
                    {
                        float off = 8.5f + tier * 4.6f;
                        float y = (2.4f + tier * 3.1f) * SS;
                        Vector3 c = new Vector3(dir.x * (BX + off), y, dir.z * (BZ + off)) + t * 6.2f;
                        for (int st = 0; st < 6; st++)
                        {
                            float u = -2.1f + st * 0.84f; // radial position along rake
                            Vector3 sp = c + dir * u + Vector3.up * (u * 0.82f * SS - 0.10f * SS);
                            arch.Box(sp, t, Vector3.up, new Vector3(0.55f, 0.09f, 0.42f), concrete);
                        }
                        foreach (float side in new[] { -0.62f, 0.62f })
                        {
                            Vector3 r0 = c + t * side - dir * 2.4f - Vector3.up * (0.15f * SS);
                            Vector3 r1 = c + t * side + dir * 2.4f + Vector3.up * (2.35f * SS);
                            arch.Beam(r0, r1, 0.07f, steel);
                            for (int post = 0; post < 4; post++)
                            {
                                Vector3 pp = Vector3.Lerp(r0, r1, post / 3f);
                                arch.Beam(pp - Vector3.up * 0.85f, pp, 0.055f, steel);
                            }
                        }
                    }

                // --- EXIT signs over vomitories (i%4==2, per tier) ---
                if (i % 4 == 2)
                    for (int tier = 0; tier < D.Tiers; tier++)
                    {
                        float off = 8.5f + tier * 4.6f - 2.45f;
                        float y = (2.4f + tier * 3.1f) * SS - 0.5f;
                        Vector3 vp = new Vector3(dir.x * (BX + off), y, dir.z * (BZ + off));
                        Vector3 signC = vp - dir * 0.28f + Vector3.up * 1.42f;
                        arch.Box(signC, t, Vector3.up, new Vector3(0.85f, 0.30f, 0.09f),
                            new Color(0.05f, 0.35f, 0.16f));
                        glow.Panel(signC - dir * 0.10f, t, Vector3.up, 1.58f, 0.50f,
                            new Color(0.10f, 0.85f, 0.35f), false);
                        Sign("EXIT", signC - dir * 0.16f, ang, 0.058f, Color.white);
                        // tunnel glow slit + step lights
                        glow.Panel(vp - dir * 0.20f - Vector3.up * 0.9f, t, Vector3.up, 1.7f, 0.14f,
                            new Color(1f, 0.80f, 0.45f), false);
                    }

                // --- hospitality interior: warm panel, tables, silhouettes ---
                if (D.Tiers >= 2)
                {
                    float y = 2.4f * SS + 2.15f * SS; // glass band centre height
                    Vector3 gc = new Vector3(dir.x * (BX + 11.4f), y, dir.z * (BZ + 11.4f));
                    glow.Panel(gc - dir * 0.22f, t, Vector3.up, 13.2f, 1.05f,
                        new Color(0.98f, 0.72f, 0.42f), false); // lit interior backdrop
                    glass.Panel(gc - dir * 0.42f, t, Vector3.up, 13.2f, 1.05f,
                        new Color(0.65f, 0.85f, 0.95f, 0.28f), false); // glass sheen line
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 tp = gc - dir * 0.55f + t * (k * 3.4f) - Vector3.up * 0.18f;
                        arch.CylY(tp, 0.55f, 0.07f, new Color(0.92f, 0.90f, 0.85f), 10); // table top
                        arch.CylY(tp - Vector3.up * 0.35f, 0.06f, 0.65f, darkSteel, 6);
                        glow.Ball(tp + Vector3.up * 0.16f, t, Vector3.up,
                            new Vector3(0.09f, 0.13f, 0.09f), new Color(1f, 0.85f, 0.55f), false); // table lamp
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 fp = tp + t * (side * 0.95f) - Vector3.up * 0.55f;
                            FigureSeated(arch, fp, dir, 0.92f,
                                new Color(0.14f, 0.15f, 0.20f), Pick(Skins) * 0.8f,
                                new Color(0.12f, 0.12f, 0.16f), 3, false, D.Seat1, false);
                            AmbientFigureCount++;
                        }
                    }
                }

                // --- LED ticker ribbon on the base wall + scrolling text ---
                // (every 2 segs; skipped across the pavilion front)
                if (i % 2 == 0 && dir.x < 0.90f)
                {
                    Vector3 tc = new Vector3(dir.x * (BX + 5.15f), 1.55f * SS + 0.2f,
                        dir.z * (BZ + 5.15f));
                    arch.Box(tc, t, Vector3.up, new Vector3(6.4f, 0.34f, 0.10f),
                        new Color(0.04f, 0.05f, 0.08f));
                    glow.Panel(tc - dir * 0.11f, t, Vector3.up, 12.6f, 0.56f,
                        new Color(0.10f, 0.06f, 0.02f), false);
                    var tm = Sign("TEST CRICKET - LIVE - ", tc - dir * 0.20f, ang, 0.052f,
                        new Color(1f, 0.72f, 0.20f));
                    anim.TickerTexts.Add(tm.transform);
                    anim.TickerBase.Add(tm.transform.localPosition);
                    anim.TickerDir.Add(t);
                    anim.TickerPhase.Add(i * 0.37f);
                }

                // --- roof purlins along each segment + Harbour translucent panels ---
                if (hasRoof)
                {
                    float lift = D.RoofStyle == 1 && i % 2 == 0 ? 1.6f : 0f;
                    for (int p = 0; p < 5; p++)
                    {
                        float off = 9.3f + p * 3.1f;
                        float py = roofY + lift - 0.42f + (off - 15.5f) * 0.158f;
                        Vector3 pc = new Vector3(dir.x * (BX + off), py, dir.z * (BZ + off));
                        arch.Beam(pc - t * 6.9f, pc + t * 6.9f, 0.17f, steel);
                        if (D.RoofStyle == 1 && p < 4 && i % 2 == 1)
                        {
                            float off2 = off + 3.1f;
                            float py2 = roofY + lift - 0.30f + (off2 - 15.5f) * 0.158f;
                            Vector3 q0 = new Vector3(dir.x * (BX + off), py + 0.14f, dir.z * (BZ + off));
                            Vector3 q1 = new Vector3(dir.x * (BX + off2), py2 + 0.14f, dir.z * (BZ + off2));
                            glass.Quad(q0 - t * 6.8f, q0 + t * 6.8f, q1 + t * 6.8f, q1 - t * 6.8f,
                                new Color(0.55f, 0.85f, 0.92f, 0.42f), false);
                        }
                    }
                    // fascia gutter + downpipes at segment joints
                    Vector3 gut = new Vector3(dir.x * (BX + 8.6f), roofY + lift - 1.45f, dir.z * (BZ + 8.6f));
                    arch.Beam(gut - t * 6.9f, gut + t * 6.9f, 0.14f, darkSteel);
                    if (i % 4 == 0)
                    {
                        Vector3 dp = new Vector3(dir.x * (BX + 20.9f), 0f, dir.z * (BZ + 20.9f));
                        arch.Beam(dp + Vector3.up * 0.4f, dp + Vector3.up * (roofY - 0.6f), 0.13f, darkSteel);
                    }
                }
            }

            BuildPressBox(arch, glow, glass);
            BuildPavilionLife(arch, glow);
            BuildScreenPanels(arch, glow);
            BuildFloodlightLattice(arch, glow, halo);
        }

        static void BuildPressBox(MB arch, MB glow, MB glass)
        {
            float px = BX + 13f;                 // media box centre x = -px, z = -18
            float frontX = -(px - 4f);           // pitch-facing wall
            Color deskCol = new Color(0.30f, 0.24f, 0.18f);
            // long desk row just inside the glass line
            arch.Box(new Vector3(frontX + 0.55f, 5.15f, -18f), Vector3.forward, Vector3.up,
                new Vector3(10.5f, 0.10f, 0.55f), deskCol);
            arch.Box(new Vector3(frontX + 0.55f, 4.65f, -18f), Vector3.forward, Vector3.up,
                new Vector3(10.5f, 0.42f, 0.08f), deskCol * 0.8f);
            glass.Panel(new Vector3(frontX + 1.15f, 7.6f, -18f), Vector3.forward, Vector3.up,
                21f, 5.6f, new Color(0.60f, 0.82f, 0.95f, 0.20f), false);
            for (int k = 0; k < 9; k++)
            {
                float z = -26.4f + k * 2.1f;
                // monitor: dark shell + glowing screen facing the desk/pitch glass
                arch.Box(new Vector3(frontX + 0.45f, 5.85f, z), Vector3.forward, Vector3.up,
                    new Vector3(0.62f, 0.42f, 0.06f), new Color(0.08f, 0.09f, 0.12f));
                glow.Panel(new Vector3(frontX + 0.53f, 5.85f, z), Vector3.forward, Vector3.up,
                    1.10f, 0.70f, k % 3 == 0 ? new Color(0.35f, 0.85f, 0.55f)
                        : k % 3 == 1 ? new Color(0.40f, 0.70f, 1f) : new Color(1f, 0.80f, 0.40f), false);
                arch.Beam(new Vector3(frontX + 0.45f, 5.25f, z), new Vector3(frontX + 0.45f, 5.5f, z),
                    0.07f, new Color(0.15f, 0.16f, 0.20f));
                // seated journalist silhouette behind the desk
                FigureSeated(arch, new Vector3(frontX - 0.35f, 4.55f, z), new Vector3(-1f, 0f, 0f),
                    0.95f, new Color(0.16f, 0.17f, 0.22f), Pick(Skins) * 0.85f,
                    new Color(0.13f, 0.13f, 0.17f), 4, false, D.Seat2, false);
                AmbientFigureCount++;
                // desk lamp + papers hint
                glow.Ball(new Vector3(frontX + 0.75f, 5.55f, z + 0.75f), Vector3.right, Vector3.up,
                    new Vector3(0.10f, 0.12f, 0.10f), new Color(1f, 0.88f, 0.60f), false);
                arch.Box(new Vector3(frontX + 0.70f, 5.28f, z - 0.55f), Vector3.forward, Vector3.up,
                    new Vector3(0.30f, 0.02f, 0.22f), new Color(0.94f, 0.93f, 0.88f));
            }
            // commentary window mullions + ON AIR sign
            for (int k = 0; k <= 10; k++)
                arch.Box(new Vector3(frontX + 1.18f, 7.6f, -28.5f + k * 2.1f), Vector3.forward, Vector3.up,
                    new Vector3(0.07f, 2.9f, 0.07f), new Color(0.18f, 0.20f, 0.24f));
            arch.Box(new Vector3(frontX + 0.35f, 10.55f, -18f), Vector3.forward, Vector3.up,
                new Vector3(2.4f, 0.42f, 0.10f), new Color(0.45f, 0.06f, 0.06f));
            Sign("ON AIR", new Vector3(frontX + 0.52f, 10.55f, -18f), -90f, 0.062f, Color.white);
        }

        static void BuildPavilionLife(MB arch, MB glow)
        {
            float px = BX + 13f;
            Color kit = new Color(0.93f, 0.92f, 0.87f);
            Color kit2 = new Color(0.20f, 0.30f, 0.55f);
            // extra balcony players at both ends (existing 7 sit z=-9..9)
            float[] zs = { -12.6f, -11.2f, 11.2f, 12.6f };
            for (int i = 0; i < zs.Length; i++)
            {
                FigureStanding(arch, new Vector3(px - 5.85f, 6.58f, zs[i]), new Vector3(1f, 0f, 0f),
                    1f, i % 2 == 0 ? kit : kit2, Pick(Skins), kit, i == 1 ? 2 : 3, i % 2 == 0);
                AmbientFigureCount++;
            }
            // padded-up batter waiting by the dressing-room door, bat in hand
            FigureStanding(arch, new Vector3(px - 5.6f, 0.35f, 3.4f), new Vector3(1f, 0f, 0f),
                1f, kit, Pick(Skins), kit, 0, true);
            AmbientFigureCount++;
            arch.Box(new Vector3(px - 6.05f, 0.85f, 3.95f), Vector3.forward, Vector3.up,
                new Vector3(0.11f, 0.55f, 0.05f), new Color(0.85f, 0.72f, 0.50f)); // bat blade
            arch.Beam(new Vector3(px - 6.05f, 1.38f, 3.95f), new Vector3(px - 6.05f, 1.72f, 3.95f),
                0.06f, new Color(0.25f, 0.20f, 0.16f));
            // coach / analyst with laptop on the balcony
            FigureSeated(arch, new Vector3(px - 5.7f, 6.58f, -5.2f), new Vector3(1f, 0f, 0f),
                0.95f, new Color(0.16f, 0.20f, 0.30f), Pick(Skins), Pants[0], 4, false, D.Seat0, false);
            AmbientFigureCount++;
            glow.Panel(new Vector3(px - 6.25f, 7.55f, -5.2f), Vector3.forward, Vector3.up,
                0.55f, 0.38f, new Color(0.55f, 0.85f, 1f), false);

            // lit dressing-room windows (two rows, avoiding door/sign/clock)
            Color frame = new Color(0.20f, 0.22f, 0.26f);
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 3.1f : 8.55f;
                for (int k = 0; k < 7; k++)
                {
                    float z = -12.6f + k * 4.2f;
                    if (row == 0 && Mathf.Abs(z) < 2.6f) continue;      // door
                    if (row == 1 && Mathf.Abs(z - 9f) < 2.4f) continue; // clock
                    arch.Box(new Vector3(px - 4.56f, y, z), Vector3.forward, Vector3.up,
                        new Vector3(1.05f, 0.95f, 0.07f), frame);
                    glow.Panel(new Vector3(px - 4.64f, y, z), Vector3.forward, Vector3.up,
                        1.85f, 1.65f, (k + row) % 3 == 0 ? new Color(0.65f, 0.82f, 0.95f)
                            : new Color(1f, 0.82f, 0.52f), false);
                    arch.Box(new Vector3(px - 4.66f, y, z), Vector3.forward, Vector3.up,
                        new Vector3(0.05f, 0.85f, 0.04f), frame); // mullion
                }
            }

            // moving hands on the pavilion clock (face at px-4.7, 10.2, 9, r 0.85)
            AddClockHands(new Vector3(px - 4.86f, 10.2f, 9f), 0.68f, 0.45f);
            if (D.Backdrop == BackdropKind.HeritageTown)
                AddClockHands(new Vector3(px - 3.36f, 15.5f, -19f), 1.35f, 0.92f); // tower clock
        }

        static void AddClockHands(Vector3 centre, float minuteLen, float hourLen)
        {
            var handMat = MatLib.Get("U3ClockHands", new Color(0.08f, 0.08f, 0.10f), 0.4f);
            foreach (bool minute in new[] { true, false })
            {
                float len = minute ? minuteLen : hourLen;
                var pivot = new GameObject(minute ? "U3_ClockMinute" : "U3_ClockHour").transform;
                pivot.SetParent(root, false);
                pivot.localPosition = centre;
                var hand = MatLib.Box("Hand", new Vector3(0f, len * 0.5f, 0f),
                    new Vector3(0.05f, len, minute ? 0.09f : 0.13f), handMat, pivot);
                MatLib.NoShadow(hand);
                MatLib.Sph("ClockPin", Vector3.zero, 0.07f, handMat, pivot);
                if (minute) anim.ClockMinutes.Add(pivot); else anim.ClockHours.Add(pivot);
            }
        }

        static void BuildScreenPanels(MB arch, MB glow)
        {
            float sx = -(BX + 12f), sz = 26f;
            // side content panels flanking the big screen
            foreach (float side in new[] { -1f, 1f })
            {
                float pz = sz + side * 10.6f;
                arch.Box(new Vector3(sx + 0.35f, 7.6f, pz), Vector3.forward, Vector3.up,
                    new Vector3(1.55f, 4.3f, 0.30f), new Color(0.07f, 0.09f, 0.13f));
                glow.Panel(new Vector3(sx + 0.68f, 7.6f, pz), Vector3.forward, Vector3.up,
                    2.75f, 8.1f, side < 0f ? new Color(0.05f, 0.22f, 0.42f)
                        : new Color(0.30f, 0.10f, 0.38f), false);
                // stat bars / replay timeline hints
                for (int b = 0; b < 6; b++)
                {
                    float w = 0.9f + ((b * 37 + (side < 0f ? 11 : 23)) % 10) * 0.16f;
                    glow.Panel(new Vector3(sx + 0.72f, 9.6f - b * 0.85f, pz - 1.15f + w * 0.5f),
                        Vector3.forward, Vector3.up, w, 0.34f,
                        b % 2 == 0 ? new Color(0.45f, 0.90f, 0.65f) : new Color(0.95f, 0.80f, 0.35f), false);
                }
                Sign(side < 0f ? "BATTER\nCARD" : "REPLAY", new Vector3(sx + 0.80f, 11.0f, pz),
                    -90f, 0.058f, Color.white);
                Sign(side < 0f ? "RUNS  BALLS\n4s  6s  SR" : "LAST WICKET\nHAWKEYE",
                    new Vector3(sx + 0.80f, 4.6f, pz), -90f, 0.042f, new Color(0.75f, 0.90f, 1f));
            }
            // screen under-glow strip + sponsor rail
            glow.Panel(new Vector3(sx + 0.85f, 3.45f, sz), Vector3.forward, Vector3.up,
                17.6f, 0.35f, new Color(0.20f, 0.75f, 0.95f), false);
        }

        static void BuildFloodlightLattice(MB arch, MB glow, MB halo)
        {
            Color steel = new Color(0.50f, 0.53f, 0.58f);
            Color dark = new Color(0.24f, 0.27f, 0.31f);
            foreach (var s in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector3 p = new Vector3(s.x * (BX + 24f), 0f, s.y * (BZ + 24f));
                // lattice: 4 corner legs tapering in, zig-zag braces, ring frames
                int levels = 9;
                Vector3[,] corners = new Vector3[levels + 1, 4];
                for (int l = 0; l <= levels; l++)
                {
                    float y = 1.5f + l * 4.0f;
                    float r = Mathf.Lerp(1.55f, 0.55f, l / (float)levels);
                    for (int cn = 0; cn < 4; cn++)
                    {
                        float ca = cn * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        corners[l, cn] = p + new Vector3(Mathf.Cos(ca) * r, y, Mathf.Sin(ca) * r);
                    }
                }
                for (int l = 0; l < levels; l++)
                    for (int cn = 0; cn < 4; cn++)
                    {
                        arch.Beam(corners[l, cn], corners[l + 1, cn], 0.13f, steel);            // leg
                        arch.Beam(corners[l, cn], corners[l + 1, (cn + 1) % 4], 0.075f, dark);  // diagonal
                        arch.Beam(corners[l, cn], corners[l, (cn + 1) % 4], 0.075f, dark);      // ring
                    }
                // maintenance platform + ladder rungs
                arch.Box(p + Vector3.up * 36.6f, Vector3.right, Vector3.up,
                    new Vector3(1.7f, 0.12f, 1.7f), dark);
                for (int rung = 0; rung < 16; rung++)
                    arch.Beam(p + new Vector3(-0.28f, 2.5f + rung * 2.1f, 0.85f),
                              p + new Vector3(0.28f, 2.5f + rung * 2.1f, 0.85f), 0.05f, steel);
                // lamp glow halo: flattened translucent ball facing the pitch
                Vector3 head = p + Vector3.up * 38.5f;
                Vector3 toPitch = (-p).normalized;
                Vector3 t = Tan(toPitch);
                halo.Ball(head + toPitch * 1.1f, t, Vector3.up,
                    new Vector3(5.2f, 3.0f, 1.4f), Color.white, false);
                glow.Panel(head + toPitch * 0.55f, t, Vector3.up, 6.9f, 3.5f,
                    new Color(1f, 0.96f, 0.84f), false);
            }
        }

        // ================= ground =================

        static void BuildGround(MB ground, MB sheen, MB arch)
        {
            // mowing sheen strips across the outfield (clipped to the ellipse)
            for (int i = -6; i <= 6; i++)
            {
                if (i % 2 != 0) continue;
                float x = i * 9.5f;
                float k = 1f - (x * x) / (BX * BX);
                if (k <= 0.05f) continue;
                float len = 2f * BZ * Mathf.Sqrt(k) * 0.965f;
                sheen.Disc(new Vector3(x, 0.045f, 0f), 4.4f, len * 0.5f,
                    new Color(1f, 1f, 0.95f, 0.016f), 20);
            }
            // worn patches scattered on the outfield (off the square)
            for (int i = 0; i < 24; i++) // v1.1.0 fewer, fainter worn decals
            {
                float a = R() * Mathf.PI * 2f;
                float rr = Range(0.38f, 0.94f);
                Vector3 p = new Vector3(Mathf.Cos(a) * BX * rr, 0.05f, Mathf.Sin(a) * BZ * rr);
                if (Mathf.Abs(p.x) < 10f && Mathf.Abs(p.z) < 17f) continue;
                Color worn = Color.Lerp(new Color(0.55f, 0.48f, 0.28f, 0.055f),
                    new Color(0.30f, 0.42f, 0.20f, 0.045f), R());
                sheen.Disc(p, Range(1.6f, 4.2f), Range(1.1f, 2.8f), worn, 14, Range(0f, 180f));
            }
            // square: extra mowing bands + neighbouring strip ends
            for (int i = -4; i <= 4; i++)
            {
                if (i == 0) continue;
                sheen.Disc(new Vector3(i * 1.62f, 0.068f, 0f), 0.78f, 12.6f,
                    new Color(i % 2 == 0 ? 1f : 0.2f, i % 2 == 0 ? 1f : 0.35f, 0.9f, 0.038f), 12);
                ground.Box(new Vector3(i * 3.05f, 0.075f, 11.6f), Vector3.right, Vector3.up,
                    new Vector3(1.35f, 0.012f, 0.55f), Color.Lerp(D.PitchCol, D.SquareCol, 0.55f));
                ground.Box(new Vector3(i * 3.05f, 0.075f, -11.6f), Vector3.right, Vector3.up,
                    new Vector3(1.35f, 0.012f, 0.55f), Color.Lerp(D.PitchCol, D.SquareCol, 0.62f));
            }
            // crease marker discs (bowling/popping/return crease ends)
            Color marker = new Color(0.97f, 0.97f, 0.94f);
            foreach (float s in new[] { 1f, -1f })
            {
                float z = s * 10.06f;
                foreach (float x in new[] { -1.32f, 1.32f })
                    ground.Disc(new Vector3(x, 0.115f, z), 0.14f, 0.14f, marker, 10);
                foreach (float x in new[] { -1.83f, 1.83f })
                {
                    ground.Disc(new Vector3(x, 0.115f, z - s * 1.22f), 0.14f, 0.14f, marker, 10);
                    ground.Disc(new Vector3(x * 0.72f, 0.115f, z - s * 0.61f), 0.10f, 0.10f,
                        new Color(0.95f, 0.75f, 0.25f), 10);
                }
                // wide-line markers + keeper standing spot wear
                foreach (float x in new[] { -0.89f, 0.89f })
                    ground.Disc(new Vector3(x, 0.115f, z - s * 1.22f), 0.09f, 0.09f,
                        new Color(0.35f, 0.65f, 0.95f), 10);
                sheen.Disc(new Vector3(0f, 0.055f, z + s * 6.5f), 1.6f, 2.4f,
                    new Color(0.58f, 0.50f, 0.32f, 0.28f), 14);
            }
            // fielding position discs (slips, gully, point, covers, mids, legs)
            Vector2[] fieldPos = {
                new Vector2(2.2f, 13.5f), new Vector2(4.2f, 14.5f), new Vector2(7.5f, 13f),
                new Vector2(16f, 8f), new Vector2(19f, -2f), new Vector2(13f, -13f),
                new Vector2(-13f, -13f), new Vector2(-19f, -2f), new Vector2(-16f, 8f),
                new Vector2(-7.5f, 13f), new Vector2(0f, -34f), new Vector2(24f, 26f),
                new Vector2(-24f, 26f), new Vector2(30f, -30f), new Vector2(-30f, -30f) };
            for (int i = 0; i < fieldPos.Length; i++)
            {
                Vector3 p = new Vector3(fieldPos[i].x, 0.052f, fieldPos[i].y);
                ground.Ring(p, 0.42f, 0.42f, 0.13f,
                    i % 3 == 0 ? new Color(0.95f, 0.80f, 0.30f) : new Color(0.94f, 0.94f, 0.90f), 16);
                sheen.Disc(p, 0.30f, 0.30f, new Color(0.45f, 0.40f, 0.25f, 0.22f), 12);
            }

            // boundary cushion top piping + vertical seams
            int seg = 84;
            Color pipe = new Color(0.96f, 0.90f, 0.70f);
            Color seam = new Color(0.16f, 0.16f, 0.18f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * BX, 0.385f, Mathf.Sin(a0) * BZ);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * BX, 0.385f, Mathf.Sin(a1) * BZ);
                arch.Beam(p0, p1, 0.075f, pipe);
                Vector3 dir = Dir(a0);
                arch.Box(new Vector3(dir.x * BX, 0.18f, dir.z * BZ) - dir * 0.17f,
                    Tan(dir), Vector3.up, new Vector3(0.035f, 0.17f, 0.02f), seam);
            }

            // ad-board LED pulse strips (emissive URP Lit clones, animated)
            Color[] ledCols = { new Color(0.10f,0.45f,1f), new Color(1f,0.20f,0.22f),
                new Color(0.15f,0.90f,0.50f), new Color(0.35f,0.35f,1f), new Color(1f,0.65f,0.10f),
                new Color(0.15f,0.85f,0.95f), new Color(0.30f,0.60f,1f), new Color(0.20f,0.95f,0.60f) };
            var ledMB = new MB[ledCols.Length];
            for (int i = 0; i < ledMB.Length; i++) ledMB[i] = new MB();
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f;
                if (Mathf.Abs(Mathf.Sin(a)) > 0.965f) continue;
                Vector3 dir = Dir(a);
                Vector3 p = new Vector3(dir.x * (BX + 3.0f), 1.42f, dir.z * (BZ + 3.0f)) - dir * 0.10f;
                ledMB[i % ledCols.Length].Box(p, Tan(dir), Vector3.up,
                    new Vector3(5.7f, 0.09f, 0.10f), Color.white);
            }
            for (int i = 0; i < ledCols.Length; i++)
            {
                var mat = new Material(MatLib.GetEmissive("U3Led" + i, ledCols[i], ledCols[i], 1f))
                    { name = "U3LedPulse" + i };
                mat.EnableKeyword("_EMISSION");
                MakeMesh("U3_AdLed" + i, ledMB[i], mat, root);
                anim.LedMats.Add(mat);
                anim.LedCols.Add(ledCols[i]);
            }

            // sightscreen top rail + posts + counterweight hint
            foreach (float s in new[] { 1f, -1f })
            {
                float z = s * (BZ + 5.0f);
                arch.Beam(new Vector3(-9.8f, 8.15f, z), new Vector3(9.8f, 8.15f, z), 0.11f,
                    new Color(0.30f, 0.34f, 0.32f));
                foreach (float x in new[] { -9.5f, -4.75f, 0f, 4.75f, 9.5f })
                    arch.Beam(new Vector3(x, 7.55f, z), new Vector3(x, 8.15f, z), 0.07f,
                        new Color(0.30f, 0.34f, 0.32f));
                arch.Box(new Vector3(0f, 0.55f, z + s * 1.15f), Vector3.right, Vector3.up,
                    new Vector3(3.2f, 0.5f, 0.45f), new Color(0.35f, 0.37f, 0.40f));
            }
        }

        // ================= surroundings =================

        static void BuildSurroundings(MB sur, MB glow, MB glass)
        {
            switch (D.Backdrop)
            {
                case BackdropKind.City: BuildCityExtra(sur, glow); break;
                case BackdropKind.Sea: BuildSeaExtra(sur, glow); break;
                case BackdropKind.Mountains: BuildMountainExtra(sur, glow); break;
                case BackdropKind.Desert: BuildDesertExtra(sur, glow); break;
                case BackdropKind.HeritageTown: BuildHeritageExtra(sur, glow); break;
            }
        }

        static void SwayTree(Vector3 p, float scale, bool palm)
        {
            var crown = MeshGO(palm ? "U3_PalmCrown" : "U3_TreeCrown",
                palm ? palmCrownMesh : crownMesh, vcOpaque, root,
                p, Vector3.one * scale);
            anim.Sway.Add(crown.transform);
            anim.SwayPhase.Add(R() * Mathf.PI * 2f);
            anim.SwayAmp.Add(palm ? 3.2f : 1.6f);
        }

        static void BuildCityExtra(MB sur, MB glow)
        {
            // second, taller skyline layer behind the existing blocks
            Color[] towers = { new Color(0.42f,0.52f,0.68f), new Color(0.55f,0.55f,0.62f),
                new Color(0.36f,0.48f,0.62f), new Color(0.62f,0.58f,0.52f) };
            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2f / 30f + Range(-0.05f, 0.05f);
                Vector3 dir = Dir(a), t = Tan(dir);
                float r = Range(258f, 330f);
                Vector3 p = dir * r;
                float w = Range(16f, 28f), h = Range(34f, 78f), dep = Range(14f, 22f);
                sur.Box(p + Vector3.up * (h * 0.5f), t, Vector3.up,
                    new Vector3(w * 0.5f, h * 0.5f, dep * 0.5f), towers[i % towers.Length]);
                sur.Box(p + Vector3.up * (h + 0.8f), t, Vector3.up,
                    new Vector3(w * 0.5f + 0.5f, 0.8f, dep * 0.5f + 0.5f), new Color(0.30f, 0.32f, 0.36f));
                if (i % 4 == 0) // antenna + aircraft warning light
                {
                    sur.Beam(p + Vector3.up * h, p + Vector3.up * (h + 9f), 0.22f,
                        new Color(0.35f, 0.37f, 0.40f));
                    glow.Ball(p + Vector3.up * (h + 9.3f), t, Vector3.up,
                        new Vector3(0.55f, 0.55f, 0.55f), new Color(1f, 0.25f, 0.20f), false);
                }
                // lit windows facing the ground
                int rows = (int)(h / 7f);
                for (int wy = 0; wy < rows; wy++)
                    for (int wx = -2; wx <= 2; wx++)
                    {
                        if (R() > 0.42f) continue;
                        Vector3 wp = p - dir * (dep * 0.5f + 0.08f) + t * (wx * w * 0.18f)
                            + Vector3.up * (6f + wy * 7f);
                        glow.Panel(wp, t, Vector3.up, 1.7f, 2.3f,
                            R() < 0.6f ? new Color(1f, 0.85f, 0.55f) : new Color(0.75f, 0.88f, 1f), false);
                    }
            }
            // changing billboards (colour-cycling emissive panels)
            string[] texts = { "NOVA COLA", "ORBIT BANK", "VELOCE", "SKYLINE", "PEAK GEAR", "HARBOUR AIR" };
            Color[] billCols = { new Color(0.80f,0.12f,0.16f), new Color(0.10f,0.25f,0.70f),
                new Color(0.90f,0.55f,0.08f), new Color(0.08f,0.45f,0.35f),
                new Color(0.45f,0.20f,0.70f), new Color(0.10f,0.60f,0.75f) };
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.62f;
                Vector3 dir = Dir(a), t = Tan(dir);
                Vector3 bp = new Vector3(dir.x * (BX + 50f), 15f, dir.z * (BZ + 50f));
                var mat = new Material(MatLib.GetEmissive("U3Bill" + i, billCols[i], billCols[i], 0.8f))
                    { name = "U3Billboard" + i };
                mat.EnableKeyword("_EMISSION");
                var panelMB = new MB();
                panelMB.Box(bp, t, Vector3.up, new Vector3(8.5f, 2.9f, 0.25f), Color.white);
                MakeMesh("U3_Billboard" + i, panelMB, mat, root);
                anim.BillboardMats.Add(mat);
                anim.BillboardCols.Add(billCols[i]);
                sur.Beam(bp - Vector3.up * 2.9f, bp - Vector3.up * 15f, 0.45f,
                    new Color(0.35f, 0.37f, 0.40f));
                Sign(texts[i], bp - dir * 0.45f, AngOf(dir), 0.14f, Color.white);
            }
            // swaying foreground trees inside the ring road
            Color trunk = new Color(0.35f, 0.25f, 0.16f);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f + 0.18f;
                Vector3 dir = Dir(a);
                Vector3 p = new Vector3(dir.x * (BX + 26.5f), 0f, dir.z * (BZ + 26.5f));
                float h = Range(3.6f, 5.2f);
                sur.CylY(p + Vector3.up * (h * 0.5f), 0.22f, h, trunk, 7);
                SwayTree(p + Vector3.up * h, Range(1.15f, 1.6f), false);
            }
        }

        static void BuildSeaExtra(MB sur, MB glow)
        {
            // animated foam strips at the waterline (beach z ~ BZ+30..46)
            for (int i = 0; i < 6; i++)
            {
                float z = BZ + 45f + i * 3.4f;
                var foam = MeshGO("U3_Foam", unitDiscMesh, foamMat, root,
                    new Vector3(Range(-30f, 30f), 0.06f, z), new Vector3(150f, 1f, 1.5f));
                anim.Foam.Add(foam.transform);
                anim.FoamBase.Add(foam.transform.localPosition);
                anim.FoamPhase.Add(i * 1.13f);
            }
            // beach people + towels + windbreaks
            for (int i = 0; i < 34; i++)
            {
                float x = Range(-140f, 140f);
                float z = BZ + Range(33f, 43f);
                Vector3 p = new Vector3(x, 0.05f, z);
                Color towel = Pick(Shirts);
                sur.Box(p + Vector3.up * 0.03f, Vector3.right, Vector3.up,
                    new Vector3(0.55f, 0.03f, 1.05f), towel);
                if (i % 3 == 0)
                {
                    FigureStanding(sur, p + Vector3.right * 0.9f, new Vector3(0f, 0f, 1f),
                        Range(0.9f, 1.02f), Pick(Shirts), Pick(Skins), Pick(Pants),
                        i % 4 == 0 ? 1 : 0, R() < 0.4f);
                }
                else
                {
                    // lying sunbather: flat torso + head + legs
                    Color skin = Pick(Skins);
                    sur.Box(p + Vector3.up * 0.16f, Vector3.right, Vector3.up,
                        new Vector3(0.24f, 0.11f, 0.55f), Pick(Shirts));
                    sur.Ball(p + new Vector3(0f, 0.20f, -0.78f), Vector3.right, Vector3.up,
                        new Vector3(0.14f, 0.15f, 0.14f), skin);
                    sur.Box(p + new Vector3(-0.12f, 0.12f, 0.85f), Vector3.right, Vector3.up,
                        new Vector3(0.09f, 0.09f, 0.45f), skin);
                    sur.Box(p + new Vector3(0.12f, 0.12f, 0.85f), Vector3.right, Vector3.up,
                        new Vector3(0.09f, 0.09f, 0.45f), skin);
                }
                AmbientFigureCount++;
            }
            // swaying palms along the promenade
            Color trunk = new Color(0.42f, 0.32f, 0.20f);
            for (int i = 0; i < 12; i++)
            {
                float x = -132f + i * 24f + Range(-4f, 4f);
                Vector3 p = new Vector3(x, 0f, BZ + 27f);
                float h = Range(6.5f, 8.5f);
                Vector3 top = p + new Vector3(Range(-1f, 1f), h, 0f);
                sur.Beam(p, top, 0.34f, trunk);
                SwayTree(top, Range(0.95f, 1.25f), true);
            }
            // lifeguard tower
            Vector3 lt = new Vector3(46f, 0f, BZ + 40f);
            foreach (float dx in new[] { -1.1f, 1.1f })
                foreach (float dz in new[] { -1.1f, 1.1f })
                    sur.Beam(lt + new Vector3(dx, 0f, dz), lt + new Vector3(dx * 0.7f, 4.2f, dz * 0.7f),
                        0.16f, new Color(0.88f, 0.86f, 0.80f));
            sur.Box(lt + Vector3.up * 5.0f, Vector3.right, Vector3.up,
                new Vector3(1.5f, 0.85f, 1.5f), new Color(0.90f, 0.30f, 0.22f));
            sur.Pyramid(lt + Vector3.up * 5.85f, Vector3.right, Vector3.forward,
                1.9f, 1.9f, 1.1f, new Color(0.95f, 0.93f, 0.88f));
            FigureStanding(sur, lt + Vector3.up * 4.25f, new Vector3(0f, 0f, 1f),
                0.95f, new Color(0.95f, 0.75f, 0.15f), Pick(Skins), new Color(0.85f, 0.20f, 0.18f), 2, true);
            AmbientFigureCount++;
        }

        static void BuildMountainExtra(MB sur, MB glow)
        {
            // mist bands drifting across the foothills
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f + Range(-0.1f, 0.1f);
                Vector3 dir = Dir(a);
                float r = Range(155f, 225f);
                Vector3 p = dir * r + Vector3.up * Range(16f, 42f);
                var mist = MeshGO("U3_Mist", puffMesh, mistMat, root, p,
                    new Vector3(Range(46f, 72f), Range(3.2f, 5.5f), Range(10f, 16f)));
                mist.transform.rotation = Quaternion.Euler(0f, AngOf(dir) + 90f, 0f);
                anim.Mist.Add(mist.transform);
                anim.MistBase.Add(p);
                anim.MistPhase.Add(i * 0.83f);
            }
            // river sparkle strips (river runs x ~ -(BX+52) + sin, z -170..160)
            for (int i = 0; i < 20; i++)
            {
                float z = -165f + i * 17f + Range(-4f, 4f);
                float x = -(BX + 52f) + Mathf.Sin((z + 170f) / 22f * 0.7f) * 16f + Range(-3.5f, 3.5f);
                var sp = MeshGO("U3_RiverSparkle", unitDiscMesh, foamMat, root,
                    new Vector3(x, 0.10f, z), new Vector3(Range(2.2f, 4.2f), 1f, Range(0.5f, 0.9f)));
                anim.Pulse.Add(sp.transform);
                anim.PulseBaseScale.Add(sp.transform.localScale);
                anim.PulsePhase.Add(i * 0.71f);
            }
            // rock strata slabs stacked on the foothills
            Color[] strata = { new Color(0.52f,0.48f,0.44f), new Color(0.42f,0.44f,0.48f),
                new Color(0.60f,0.54f,0.46f), new Color(0.36f,0.40f,0.44f) };
            for (int i = 0; i < 22; i++)
            {
                float a = i * Mathf.PI * 2f / 22f + 0.14f;
                Vector3 dir = Dir(a), t = Tan(dir);
                float r = Range(150f, 185f);
                Vector3 p = dir * r;
                for (int layer = 0; layer < 3; layer++)
                {
                    float w = Range(20f, 34f) - layer * 5f;
                    sur.Box(p + Vector3.up * (2.2f + layer * 3.4f) + t * Range(-3f, 3f),
                        t, Vector3.up, new Vector3(w * 0.5f, 1.55f, Range(5f, 8f)),
                        strata[(i + layer) % strata.Length]);
                }
            }
            // extra pines with sway near the ground
            Color trunk = new Color(0.32f, 0.23f, 0.15f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f + 0.31f;
                Vector3 dir = Dir(a);
                Vector3 p = new Vector3(dir.x * (BX + 30f), 0f, dir.z * (BZ + 30f));
                float h = Range(4.5f, 6.5f);
                sur.CylY(p + Vector3.up * (h * 0.4f), 0.20f, h * 0.8f, trunk, 7);
                SwayTree(p + Vector3.up * h, Range(0.85f, 1.2f), false);
            }
        }

        static void BuildDesertExtra(MB sur, MB glow)
        {
            // dune ridge lines: bright crest beams along arcs
            Color crest = new Color(0.96f, 0.84f, 0.58f);
            for (int i = 0; i < 16; i++)
            {
                float a0 = R() * Mathf.PI * 2f;
                float r = Range(145f, 220f);
                float y = Range(7f, 17f);
                int steps = 9;
                Vector3 prev = Vector3.zero;
                for (int st = 0; st <= steps; st++)
                {
                    float a = a0 + st * 0.045f;
                    Vector3 p = Dir(a) * (r + Mathf.Sin(st * 0.9f + i) * 5f)
                        + Vector3.up * (y + Mathf.Sin(st * 0.7f + i * 2f) * 2.2f);
                    if (st > 0) sur.Beam(prev, p, 0.55f, crest);
                    prev = p;
                }
            }
            // oasis reflection + sparkle (pond at -(BX+44), 34)
            Vector3 oasis = new Vector3(-(BX + 44f), 0.06f, 34f);
            var refl = MeshGO("U3_OasisReflection", unitDiscMesh,
                SpriteMat("U3_OasisRefl", new Color(0.85f, 0.92f, 0.98f, 0.38f), 2960),
                root, oasis, new Vector3(13f, 1f, 8.5f));
            anim.Pulse.Add(refl.transform);
            anim.PulseBaseScale.Add(refl.transform.localScale);
            anim.PulsePhase.Add(0.4f);
            for (int i = 0; i < 10; i++)
            {
                var sp = MeshGO("U3_OasisSparkle", unitDiscMesh, foamMat, root,
                    oasis + new Vector3(Range(-11f, 11f), 0.05f, Range(-7f, 7f)),
                    new Vector3(Range(1.6f, 3.2f), 1f, 0.45f));
                anim.Pulse.Add(sp.transform);
                anim.PulseBaseScale.Add(sp.transform.localScale);
                anim.PulsePhase.Add(i * 0.93f);
            }
            // more palms: oasis ring + scattered, all swaying
            Color trunk = new Color(0.45f, 0.34f, 0.20f);
            for (int i = 0; i < 18; i++)
            {
                Vector3 p;
                if (i < 12)
                {
                    float a = i * Mathf.PI * 2f / 12f + Range(-0.1f, 0.1f);
                    p = oasis + new Vector3(Mathf.Cos(a) * Range(16f, 21f), 0f, Mathf.Sin(a) * Range(12f, 16f));
                }
                else
                {
                    float a = R() * Mathf.PI * 2f;
                    Vector3 dir = Dir(a);
                    p = new Vector3(dir.x * (BX + Range(30f, 44f)), 0f, dir.z * (BZ + Range(30f, 44f)));
                }
                float h = Range(6f, 9f);
                Vector3 top = p + new Vector3(Range(-1.2f, 1.2f), h, Range(-0.6f, 0.6f));
                sur.Beam(p, top, 0.36f, trunk);
                SwayTree(top, Range(1f, 1.35f), true);
            }
            // camel train silhouette on a far dune (simple, distant)
            Vector3 cp = new Vector3(BX + 95f, 6.5f, -70f);
            Color camel = new Color(0.55f, 0.40f, 0.24f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 b = cp + new Vector3(i * 7f, Mathf.Sin(i * 1.7f) * 0.8f, i * 2.2f);
                sur.Box(b + Vector3.up * 2.1f, Vector3.right, Vector3.up,
                    new Vector3(1.5f, 0.62f, 0.5f), camel);
                sur.Ball(b + Vector3.up * 2.95f, Vector3.right, Vector3.up,
                    new Vector3(0.55f, 0.42f, 0.45f), camel); // hump
                sur.Beam(b + new Vector3(1.4f, 2.4f, 0f), b + new Vector3(2.1f, 3.5f, 0f), 0.34f, camel);
                sur.Ball(b + new Vector3(2.35f, 3.6f, 0f), Vector3.right, Vector3.up,
                    new Vector3(0.42f, 0.26f, 0.26f), camel);
                foreach (float lx in new[] { -1.1f, 1.1f })
                    foreach (float lz in new[] { -0.32f, 0.32f })
                        sur.Beam(b + new Vector3(lx, 1.7f, lz), b + new Vector3(lx, 0f, lz), 0.20f, camel);
            }
        }

        static void BuildHeritageExtra(MB sur, MB glow)
        {
            // extra cottages with lit windows + smoking chimneys
            Color[] walls = { new Color(0.62f,0.38f,0.30f), new Color(0.70f,0.46f,0.34f),
                new Color(0.58f,0.36f,0.28f), new Color(0.76f,0.64f,0.50f) };
            Color slate = new Color(0.28f, 0.32f, 0.38f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f + 0.22f + Range(-0.04f, 0.04f);
                Vector3 dir = Dir(a), t = Tan(dir);
                float r = Range(104f, 124f);
                Vector3 p = dir * r;
                float w = Range(10f, 15f), h = Range(7f, 11f), dep = 9f;
                sur.Box(p + Vector3.up * (h * 0.5f), t, Vector3.up,
                    new Vector3(w * 0.5f, h * 0.5f, dep * 0.5f), walls[i % walls.Length]);
                sur.Pyramid(p + Vector3.up * h, t, -dir, w * 0.58f, dep * 0.62f, Range(3f, 4.6f), slate);
                // lit windows facing the ground
                for (int wy = 0; wy < 2; wy++)
                    for (int wx = -1; wx <= 1; wx++)
                    {
                        if (R() > 0.75f) continue;
                        Vector3 wp = p - dir * (dep * 0.5f + 0.08f) + t * (wx * w * 0.28f)
                            + Vector3.up * (2.4f + wy * 3.1f);
                        glow.Panel(wp, t, Vector3.up, 1.25f, 1.7f,
                            R() < 0.7f ? new Color(1f, 0.82f, 0.50f) : new Color(0.80f, 0.90f, 1f), false);
                    }
                // chimney + animated smoke puffs
                Vector3 chim = p + t * (w * 0.28f) + Vector3.up * (h + 2.6f);
                sur.Box(chim, t, Vector3.up, new Vector3(0.55f, 1.7f, 0.55f), walls[(i + 1) % walls.Length]);
                if (i % 2 == 0)
                    for (int puff = 0; puff < 3; puff++)
                    {
                        var sm = MeshGO("U3_Smoke", puffMesh, smokeMat, root,
                            chim + Vector3.up * 1.9f, Vector3.one * 0.8f);
                        anim.Smoke.Add(sm.transform);
                        anim.SmokeBase.Add(chim + Vector3.up * 1.9f);
                        anim.SmokePhase.Add(puff / 3f + i * 0.17f);
                        anim.SmokeScale.Add(Range(0.7f, 1.05f));
                    }
            }
            // park people strolling / sitting around the path ring
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2f / 26f + Range(-0.05f, 0.05f);
                Vector3 dir = Dir(a);
                Vector3 p = new Vector3(dir.x * (BX + 24.8f), 0f, dir.z * (BZ + 24.8f));
                if (i % 4 == 0)
                    FigureSeated(sur, p + Vector3.up * 0.42f, dir, 0.95f, Pick(Shirts), Pick(Skins),
                        Pick(Pants), 3, R() < 0.35f, D.Seat0, false); // on a bench
                else
                    FigureStanding(sur, p, Tan(dir), Range(0.92f, 1.02f), Pick(Shirts), Pick(Skins),
                        Pick(Pants), i % 5 == 0 ? 2 : 0, R() < 0.3f); // strolling tangentially
                AmbientFigureCount++;
            }
            // park bandstand silhouette
            Vector3 bs = new Vector3(-(BX + 38f), 0f, -34f);
            sur.CylY(bs + Vector3.up * 0.35f, 5.2f, 0.7f, new Color(0.68f, 0.66f, 0.62f), 12);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 2f / 8f;
                sur.CylY(bs + new Vector3(Mathf.Cos(a) * 4.6f, 2.6f, Mathf.Sin(a) * 4.6f),
                    0.14f, 4.2f, new Color(0.20f, 0.32f, 0.24f), 6);
            }
            sur.ConeOpen(bs + Vector3.up * 7.6f, bs + Vector3.up * 4.9f, 6.0f,
                new Color(0.24f, 0.38f, 0.28f), 12);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.26f;
                FigureStanding(sur, bs + new Vector3(Mathf.Cos(a) * 2.2f, 0.7f, Mathf.Sin(a) * 2.2f),
                    Dir(a), 0.95f, new Color(0.18f, 0.18f, 0.24f), Pick(Skins),
                    new Color(0.15f, 0.15f, 0.20f), 4, false);
                AmbientFigureCount++;
            }
        }

        // ================= lighting layer =================

        static void BuildLighting()
        {
            // moving cloud-shadow discs over the outfield
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = new Vector3(Range(-BX * 0.8f, BX * 0.8f), 0.075f, Range(-BZ * 0.75f, BZ * 0.75f));
                var sh = MeshGO("U3_CloudShadow", unitDiscMesh, shadowMat, root, p,
                    new Vector3(Range(13f, 22f), 1f, Range(9f, 15f)));
                anim.CloudShadows.Add(sh.transform);
                anim.ShadowBase.Add(p);
                anim.ShadowSpeed.Add(Range(1.1f, 2.0f));
            }
            // sun-shaft cones slanting from the roof rim toward the outfield
            var shafts = new MB();
            float roofY = (D.Tiers >= 3 ? 13.6f : 10.6f) * SS + 1.2f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + 0.39f;
                Vector3 dir = Dir(a);
                Vector3 apex = new Vector3(dir.x * (BX + 17f), roofY + 7f, dir.z * (BZ + 17f));
                Vector3 baseC = new Vector3(dir.x * (BX - 14f), 0.4f, dir.z * (BZ - 14f));
                shafts.ConeOpen(apex, baseC, Range(4.5f, 7f), Color.white, 10);
            }
            MakeMesh("U3_SunShafts", shafts, shaftMat, root);
            // floodlight light pools on the outfield quadrants
            foreach (var s in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
                MeshGO("U3_FloodPool", unitDiscMesh, poolMat, root,
                    new Vector3(s.x * BX * 0.45f, 0.09f, s.y * BZ * 0.45f),
                    new Vector3(BX * 0.52f, 1f, BZ * 0.42f));
            // centre wicket glow pool (subtle, always faintly present)
            MeshGO("U3_CentrePool", unitDiscMesh, poolMat, root,
                new Vector3(0f, 0.085f, 0f), new Vector3(20f, 1f, 26f));
        }
    }

    /// Drives every Stadium Update 3 animation: crowd bounce/wave, ticker
    /// scroll, foam, smoke, clock hands, cloud shadows, billboard colour
    /// cycle, ad-LED pulse, tree/palm sway, mist drift, sparkle pulse and
    /// sun-shaft breathing. All registries are filled by StadiumUpgrade3.Build.
    public class StadiumUpgrade3Animator : MonoBehaviour
    {
        public float BoundX = 68f;
        public float CelebrateT;
        public Material ShaftMat;
        public float ShaftBaseAlpha = 0.07f;

        public readonly List<Transform> Sectors = new List<Transform>();
        public readonly List<Transform> TickerTexts = new List<Transform>();
        public readonly List<Vector3> TickerBase = new List<Vector3>();
        public readonly List<Vector3> TickerDir = new List<Vector3>();
        public readonly List<float> TickerPhase = new List<float>();
        public readonly List<Transform> Foam = new List<Transform>();
        public readonly List<Vector3> FoamBase = new List<Vector3>();
        public readonly List<float> FoamPhase = new List<float>();
        public readonly List<Transform> Smoke = new List<Transform>();
        public readonly List<Vector3> SmokeBase = new List<Vector3>();
        public readonly List<float> SmokePhase = new List<float>();
        public readonly List<float> SmokeScale = new List<float>();
        public readonly List<Transform> ClockMinutes = new List<Transform>();
        public readonly List<Transform> ClockHours = new List<Transform>();
        public readonly List<Transform> CloudShadows = new List<Transform>();
        public readonly List<Vector3> ShadowBase = new List<Vector3>();
        public readonly List<float> ShadowSpeed = new List<float>();
        public readonly List<Material> BillboardMats = new List<Material>();
        public readonly List<Color> BillboardCols = new List<Color>();
        public readonly List<Material> LedMats = new List<Material>();
        public readonly List<Color> LedCols = new List<Color>();
        public readonly List<Transform> Sway = new List<Transform>();
        public readonly List<float> SwayPhase = new List<float>();
        public readonly List<float> SwayAmp = new List<float>();
        public readonly List<Transform> Mist = new List<Transform>();
        public readonly List<Vector3> MistBase = new List<Vector3>();
        public readonly List<float> MistPhase = new List<float>();
        public readonly List<Transform> Pulse = new List<Transform>();
        public readonly List<Vector3> PulseBaseScale = new List<Vector3>();
        public readonly List<float> PulsePhase = new List<float>();

        static readonly Color[] CyclePalette = {
            new Color(0.80f,0.12f,0.16f), new Color(0.10f,0.25f,0.70f),
            new Color(0.08f,0.55f,0.35f), new Color(0.90f,0.55f,0.08f),
            new Color(0.45f,0.20f,0.70f), new Color(0.10f,0.60f,0.75f) };

        void Update()
        {
            float t = Time.time;
            float dt = Time.deltaTime;

            // crowd: gentle idle wave; big bounce + travelling wave celebrating
            if (CelebrateT > 0f) CelebrateT -= dt;
            float celeb = Mathf.Clamp01(CelebrateT / 3.4f);
            for (int i = 0; i < Sectors.Count; i++)
            {
                var s = Sectors[i];
                if (s == null) continue;
                float idle = Mathf.Max(0f, Mathf.Sin(t * 2.1f - i * 0.785f)) * 0.045f;
                float bounce = Mathf.Abs(Mathf.Sin(t * 8.5f + i * 0.9f)) * 0.30f * celeb
                    + Mathf.Max(0f, Mathf.Sin(t * 5.5f - i * 0.785f)) * 0.16f * celeb;
                s.localPosition = new Vector3(0f, idle + bounce, 0f);
            }

            // fascia ticker scroll (wraps by one text repeat)
            for (int i = 0; i < TickerTexts.Count; i++)
            {
                var tr = TickerTexts[i];
                if (tr == null) continue;
                float off = Mathf.Repeat(t * 1.35f + TickerPhase[i], 2.0f) - 1.0f;
                tr.localPosition = TickerBase[i] + TickerDir[i] * off;
            }

            // sea foam washing in and out
            for (int i = 0; i < Foam.Count; i++)
            {
                var f = Foam[i];
                if (f == null) continue;
                var p = FoamBase[i];
                p.z += Mathf.Sin(t * 0.85f + FoamPhase[i]) * 1.9f;
                f.localPosition = p;
                var sc = f.localScale;
                sc.z = 1.5f + Mathf.Sin(t * 0.85f + FoamPhase[i] + 0.6f) * 0.55f;
                f.localScale = sc;
            }

            // chimney smoke rising, drifting, expanding
            for (int i = 0; i < Smoke.Count; i++)
            {
                var sm = Smoke[i];
                if (sm == null) continue;
                float cycle = Mathf.Repeat(t * 0.16f + SmokePhase[i], 1f);
                sm.localPosition = SmokeBase[i] + Vector3.up * (cycle * 5.2f)
                    + Vector3.right * (cycle * 1.6f);
                float sc = SmokeScale[i] * (0.55f + cycle * 1.5f);
                sm.localScale = new Vector3(sc, sc * 0.82f, sc);
            }

            // clock hands (minute hand laps in ~12 s so motion is visible)
            for (int i = 0; i < ClockMinutes.Count; i++)
                if (ClockMinutes[i] != null)
                    ClockMinutes[i].localRotation = Quaternion.Euler(-t * 30f, 0f, 0f);
            for (int i = 0; i < ClockHours.Count; i++)
                if (ClockHours[i] != null)
                    ClockHours[i].localRotation = Quaternion.Euler(-t * 2.5f - 115f, 0f, 0f);

            // cloud shadows drifting across the outfield, wrapping around
            for (int i = 0; i < CloudShadows.Count; i++)
            {
                var sh = CloudShadows[i];
                if (sh == null) continue;
                var p = sh.localPosition;
                p.x += dt * ShadowSpeed[i];
                if (p.x > BoundX * 0.95f) p.x = -BoundX * 0.95f;
                p.z = ShadowBase[i].z + Mathf.Sin(t * 0.11f + i * 1.7f) * 4f;
                sh.localPosition = p;
            }

            // billboard colour cycle through the palette
            for (int i = 0; i < BillboardMats.Count; i++)
            {
                var m = BillboardMats[i];
                if (m == null) continue;
                float ft = t * 0.22f + i * 0.83f;
                int k = (int)Mathf.Floor(ft) % CyclePalette.Length;
                Color col = Color.Lerp(CyclePalette[k],
                    CyclePalette[(k + 1) % CyclePalette.Length], ft - Mathf.Floor(ft));
                m.color = col;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 0.85f);
            }

            // ad-board LED pulse
            for (int i = 0; i < LedMats.Count; i++)
            {
                var m = LedMats[i];
                if (m == null || !m.HasProperty("_EmissionColor")) continue;
                float pulse = 0.65f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 3.1f + i * 0.9f));
                m.SetColor("_EmissionColor", LedCols[i] * pulse);
            }

            // tree / palm sway
            for (int i = 0; i < Sway.Count; i++)
            {
                var tr = Sway[i];
                if (tr == null) continue;
                float amp = SwayAmp[i];
                tr.localRotation = Quaternion.Euler(
                    Mathf.Sin(t * 1.25f + SwayPhase[i]) * amp, 0f,
                    Mathf.Cos(t * 1.05f + SwayPhase[i] * 1.3f) * amp);
            }

            // mist drift
            for (int i = 0; i < Mist.Count; i++)
            {
                var m = Mist[i];
                if (m == null) continue;
                var p = MistBase[i];
                p.x += Mathf.Sin(t * 0.05f + MistPhase[i]) * 7f;
                m.localPosition = p;
            }

            // sparkle / reflection pulse
            for (int i = 0; i < Pulse.Count; i++)
            {
                var tr = Pulse[i];
                if (tr == null) continue;
                var bs = PulseBaseScale[i];
                float k = 1f + 0.20f * Mathf.Sin(t * 2.6f + PulsePhase[i]);
                tr.localScale = new Vector3(bs.x * k, bs.y, bs.z * (2f - k));
            }

            // sun-shaft breathing
            if (ShaftMat != null)
            {
                var c = ShaftMat.color;
                c.a = ShaftBaseAlpha * (0.85f + 0.15f * Mathf.Sin(t * 0.7f));
                ShaftMat.color = c;
            }
        }
    }
}
