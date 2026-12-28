using System.Collections.Generic;
using UnityEngine;

namespace TestCricket.Presentation
{
    /// Shared URP Lit materials, created once (draw-call friendly).
    public static class MatLib
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        /// Cache-key prefix so rebuilding a different stadium never reuses
        /// another ground's colours/textures.
        public static string Prefix = "";
        public static Material Get(string name, Color color, float smoothness = 0.25f)
        {
            Material m;
            if (Cache.TryGetValue(Prefix + name, out m)) return m;
            // NOTE: Shader.Find alone fails in player builds if no scene asset
            // references the shader (it gets stripped) — that caused the v0.1.0
            // blue screen. The base material lives in Resources so the URP Lit
            // shader is always included in the build; clone it per colour.
            var baseMat = Resources.Load<Material>("Materials/URPLitBase");
            if (baseMat != null) m = new Material(baseMat) { name = name };
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) throw new System.InvalidOperationException(
                    "No usable shader found (URP Lit missing from build). Check Resources/Materials/URPLitBase.");
                m = new Material(sh) { name = name };
            }
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            ApplyPbrDefaults(m, name);
            Cache[Prefix + name] = m; return m;
        }
        /// Textured variant: procedural texture generated in code (grass, crowd, concrete...).
        public static Material GetTextured(string name, Texture2D tex, Vector2 tiling, float smoothness = 0.15f)
        {
            Material m;
            if (Cache.TryGetValue(Prefix + name, out m)) return m;
            m = new Material(Get(name + "_base", Color.white, smoothness)) { name = name };
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            m.mainTexture = tex; m.mainTextureScale = tiling;
            ApplyPbrDefaults(m, name);
            if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", tiling);
            Cache[Prefix + name] = m; return m;
        }
        /// Textured + tinted variant (skin tones over a shared detail map).
        public static Material GetTexturedTinted(string name, Texture2D tex, Color tint, Vector2 tiling, float smoothness = 0.15f)
        {
            Material m;
            if (Cache.TryGetValue(Prefix + name, out m)) return m;
            m = new Material(Get(name + "_base", tint, smoothness)) { name = name };
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            m.color = tint;
            m.mainTexture = tex; m.mainTextureScale = tiling;
            ApplyPbrDefaults(m, name); // v2.1.0: skin/fabric normals on tinted mats
            if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", tiling);
            Cache[Prefix + name] = m; return m;
        }
        public static Material GetEmissive(string name, Color color, Color emission, float intensity = 1.2f)
        {
            Material m;
            if (Cache.TryGetValue(Prefix + name, out m)) return m;
            m = new Material(Get(name + "_base", color, 0.4f)) { name = name };
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission * intensity);
            Cache[Prefix + name] = m; return m;
        }
        // ---- v2.0.0 PBR: metallic/smoothness, procedural normal maps,
        // environment-reflection response on every URP Lit material. ----
        static readonly Dictionary<string, Texture2D> normalCache =
            new Dictionary<string, Texture2D>();

        static void ApplyPbrDefaults(Material m, string name)
        {
            string n = name.ToLowerInvariant();
            float metallic = 0f;
            if (n.Contains("metal") || n.Contains("steel") || n.Contains("chrome")
                || n.Contains("buckle") || n.Contains("grille") || n.Contains("rail")
                || n.Contains("floodlight") || n.Contains("ledboard")) metallic = 0.85f;
            else if (n.Contains("gold") || n.Contains("trophy")) metallic = 0.95f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_EnvironmentReflections"))
                m.SetFloat("_EnvironmentReflections", 1f);
            if (m.HasProperty("_SpecularHighlights"))
                m.SetFloat("_SpecularHighlights", 1f);
            string kind = null;
            // Grass/pitch keep their painted textures only: procedural
            // normals there produced herringbone/grey artefacts at
            // broadcast distance (verified in v200 screenshots).
            if (n.Contains("concrete") || n.Contains("stand") || n.Contains("wall")
                     || n.Contains("roof") || n.Contains("pavilion")) kind = "concrete";
            else if (n.Contains("shirt") || n.Contains("kit") || n.Contains("trouser")
                     || n.Contains("fabric") || n.Contains("sweater") || n.Contains("cap")
                     || n.Contains("knit") || n.Contains("whites") || n.Contains("sock")) kind = "fabric";
            else if (n.Contains("ball") || n.Contains("leather") || n.Contains("glove")
                     || n.Contains("pad") || n.Contains("shoe")) kind = "leather";
            else if (n.Contains("skin")) kind = "skin";
            if (kind != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", ProceduralNormal(kind));
                m.SetFloat("_BumpScale", kind == "fabric" ? 0.07f : kind == "grass" ? 0.03f : kind == "pitch" ? 0.05f : kind == "skin" ? 0.14f : 0.20f);
                m.EnableKeyword("_NORMALMAP");
            }
        }

        /// Explicit PBR material (albedo + metallic + smoothness + normal).
        public static Material GetPbr(string name, Color albedo, float metallic,
            float smoothness, string normalKind = null)
        {
            Material m;
            if (Cache.TryGetValue(Prefix + name, out m)) return m;
            m = new Material(Get(name + "_base", albedo, smoothness)) { name = name };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            if (normalKind != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", ProceduralNormal(normalKind));
                m.EnableKeyword("_NORMALMAP");
            }
            Cache[Prefix + name] = m; return m;
        }

        /// Procedural tangent-space normal map from a height function.
        /// Kinds: fabric weave, grass blades, concrete grain, pitch scuff,
        /// leather pebble, skin pores. Generated once, tileable-ish.
        public static Texture2D ProceduralNormal(string kind)
        {
            Texture2D cached;
            if (normalCache.TryGetValue(kind, out cached)) return cached;
            const int S = 256;
            var height = new float[S, S];
            var rng = new System.Random(kind.GetHashCode());
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float h = 0f;
                    switch (kind)
                    {
                        case "fabric":
                            h = Mathf.Sin(x * 1.57f) * 0.5f + Mathf.Sin(y * 1.57f) * 0.5f;
                            break;
                        case "grass":
                            h = Mathf.Sin(x * 0.9f + Mathf.Sin(y * 0.23f) * 6f) * 0.6f
                              + (float)rng.NextDouble() * 0.5f;
                            break;
                        case "concrete":
                            h = Mathf.Sin(x * 0.11f + y * 0.07f) * 0.3f
                              + (float)rng.NextDouble() * 0.35f;
                            break;
                        case "pitch":
                            h = Mathf.Sin(y * 0.35f) * 0.18f
                              + ((x * 7 + y * 13) % 29 == 0 ? 0.55f : 0f)
                              + (float)rng.NextDouble() * 0.22f;
                            break;
                        case "leather":
                            float cx = (x % 16) - 8f, cy = (y % 16) - 8f;
                            h = Mathf.Max(0f, 1f - Mathf.Sqrt(cx * cx + cy * cy) / 8f);
                            break;
                        default: // skin
                            h = (x % 5 == 0 && y % 5 == 0 ? -0.5f : 0f)
                              + Mathf.Sin(x * 0.2f + y * 0.13f) * 0.12f;
                            break;
                    }
                    height[x, y] = h;
                }
            var tex = new Texture2D(S, S, TextureFormat.RGB24, true);
            float strength = 0.9f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (height[(x + 1) % S, y] - height[(x + S - 1) % S, y]) * strength;
                    float dy = (height[x, (y + 1) % S] - height[x, (y + S - 1) % S]) * strength;
                    var nrm = new Vector3(-dx, -dy, 1f).normalized;
                    tex.SetPixel(x, y, new Color(nrm.x * 0.5f + 0.5f,
                        nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f));
                }
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            normalCache[kind] = tex;
            return tex;
        }

        // ---- v2.1.0 shared low-poly primitive meshes ----
        // Unity's Sphere/Capsule primitives are ~768 tris each; with
        // ~4,800 player part renderers that dominated the triangle
        // census. These shared meshes (smooth normals, sphere UVs)
        // roughly halve it with no visible silhouette change at
        // broadcast/close-up distance, and share one mesh asset.
        static Mesh sphereMesh, capsuleMesh, cylinderMesh;
        public static Mesh SphereMesh()
        {
            if (sphereMesh != null) return sphereMesh;
            const int lon = 16, lat = 11;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float v = j / (float)lat;
                float phi = v * Mathf.PI;
                for (int i = 0; i <= lon; i++)
                {
                    float u = i / (float)lon;
                    float th = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th),
                        Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    verts.Add(n * 0.5f); norms.Add(n); uvs.Add(new Vector2(u, 1f - v));
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + lon + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            sphereMesh = new Mesh { name = "LowSphere" };
            sphereMesh.SetVertices(verts); sphereMesh.SetNormals(norms);
            sphereMesh.SetUVs(0, uvs); sphereMesh.SetTriangles(tris, 0);
            sphereMesh.RecalculateBounds();
            return sphereMesh;
        }
        public static Mesh CapsuleMesh()
        {
            if (capsuleMesh != null) return capsuleMesh;
            const int lon = 14, hemi = 5;
            // Profile (radius, y, normalY): bottom hemisphere, shaft, top.
            var prof = new System.Collections.Generic.List<Vector3>();
            for (int j = 0; j <= hemi; j++)
            {
                float phi = -Mathf.PI / 2f + (j / (float)hemi) * Mathf.PI / 2f;
                prof.Add(new Vector3(Mathf.Cos(phi) * 0.5f, -0.5f + Mathf.Sin(phi) * 0.5f, Mathf.Sin(phi)));
            }
            for (int j = 1; j <= hemi; j++)
            {
                float phi = (j / (float)hemi) * Mathf.PI / 2f;
                prof.Add(new Vector3(Mathf.Cos(phi) * 0.5f, 0.5f + Mathf.Sin(phi) * 0.5f, Mathf.Sin(phi)));
            }
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < prof.Count; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float u = i / (float)lon, th = u * Mathf.PI * 2f;
                    float r = prof[j].x;
                    verts.Add(new Vector3(Mathf.Cos(th) * r, prof[j].y, Mathf.Sin(th) * r));
                    var n = new Vector3(Mathf.Cos(th) * Mathf.Sqrt(Mathf.Max(0f, 1f - prof[j].z * prof[j].z)),
                        prof[j].z, Mathf.Sin(th) * Mathf.Sqrt(Mathf.Max(0f, 1f - prof[j].z * prof[j].z)));
                    norms.Add(n.normalized);
                    uvs.Add(new Vector2(u, (prof[j].y + 1f) * 0.5f));
                }
            for (int j = 0; j < prof.Count - 1; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + lon + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            capsuleMesh = new Mesh { name = "LowCapsule" };
            capsuleMesh.SetVertices(verts); capsuleMesh.SetNormals(norms);
            capsuleMesh.SetUVs(0, uvs); capsuleMesh.SetTriangles(tris, 0);
            capsuleMesh.RecalculateBounds();
            return capsuleMesh;
        }
        public static Mesh CylinderMesh()
        {
            if (cylinderMesh != null) return cylinderMesh;
            const int lon = 14;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float u = i / (float)lon, th = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(th) * 0.5f, j - 0.5f, Mathf.Sin(th) * 0.5f));
                    norms.Add(new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th)));
                    uvs.Add(new Vector2(u, j));
                }
            for (int i = 0; i < lon; i++)
            {
                int a = i, b = i + lon + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
            // Caps (fans around centre verts).
            foreach (int top in new[] { 0, 1 })
            {
                int centre = verts.Count;
                verts.Add(new Vector3(0f, top - 0.5f, 0f));
                norms.Add(new Vector3(0f, top == 1 ? 1f : -1f, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < lon; i++)
                {
                    float th = i / (float)lon * Mathf.PI * 2f;
                    float th2 = (i + 1) / (float)lon * Mathf.PI * 2f;
                    int i0 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(th) * 0.5f, top - 0.5f, Mathf.Sin(th) * 0.5f));
                    verts.Add(new Vector3(Mathf.Cos(th2) * 0.5f, top - 0.5f, Mathf.Sin(th2) * 0.5f));
                    norms.Add(new Vector3(0f, top == 1 ? 1f : -1f, 0f));
                    norms.Add(new Vector3(0f, top == 1 ? 1f : -1f, 0f));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(th) * 0.5f, 0.5f + Mathf.Sin(th) * 0.5f));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(th2) * 0.5f, 0.5f + Mathf.Sin(th2) * 0.5f));
                    if (top == 1) { tris.Add(centre); tris.Add(i0 + 1); tris.Add(i0); }
                    else { tris.Add(centre); tris.Add(i0); tris.Add(i0 + 1); }
                }
            }
            cylinderMesh = new Mesh { name = "LowCylinder" };
            cylinderMesh.SetVertices(verts); cylinderMesh.SetNormals(norms);
            cylinderMesh.SetUVs(0, uvs); cylinderMesh.SetTriangles(tris, 0);
            cylinderMesh.RecalculateBounds();
            return cylinderMesh;
        }
        static GameObject SharedMeshGo(string name, Mesh mesh, Vector3 pos, Vector3 scale,
            Material mat, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        public static GameObject BoxRot(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent, Quaternion rot)
        {
            var g = Box(name, pos, scale, mat, parent);
            g.transform.rotation = rot; return g;
        }
        public static void NoShadow(GameObject g)
        {
            var r = g.GetComponent<MeshRenderer>();
            if (r != null) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
        public static GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent = null, float rotY = 0f)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            Object.Destroy(g.GetComponent<Collider>());
            g.GetComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }
        public static GameObject Cyl(string name, Vector3 pos, float radius, float height, Material mat, Transform parent = null)
        {
            // Unit cylinder height 1 (primitive was height 2, scaled /2).
            return SharedMeshGo(name, CylinderMesh(), pos,
                new Vector3(radius * 2f, height, radius * 2f), mat, parent);
        }
        public static GameObject Sph(string name, Vector3 pos, float radius, Material mat, Transform parent = null)
        {
            return SharedMeshGo(name, SphereMesh(), pos, Vector3.one * radius * 2f, mat, parent);
        }
        static Mesh coneMesh;
        public static GameObject Cone(string name, Vector3 pos, float radius, float height, Material mat, Transform parent = null)
        {
            if (coneMesh == null)
            {
                int seg = 18; var verts = new System.Collections.Generic.List<Vector3>();
                var tris = new System.Collections.Generic.List<int>(); var uvs = new System.Collections.Generic.List<Vector2>();
                verts.Add(new Vector3(0f, 0.5f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                    uvs.Add(new Vector2(i / (float)seg, 0f));
                }
                for (int i = 0; i < seg; i++) { tris.Add(0); tris.Add(i + 2); tris.Add(i + 1); }
                coneMesh = new Mesh { name = "ConeMesh" };
                coneMesh.SetVertices(verts); coneMesh.SetUVs(0, uvs); coneMesh.SetTriangles(tris, 0);
                coneMesh.RecalculateNormals(); coneMesh.RecalculateBounds();
            }
            var g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            g.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
            g.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }
        public static GameObject Capsule(string name, Vector3 pos, float radius, float height, Material mat, Transform parent = null)
        {
            // Unit capsule total height 2, radius 0.5 (as the primitive).
            return SharedMeshGo(name, CapsuleMesh(), pos,
                new Vector3(radius * 2f, height / 2f, radius * 2f), mat, parent);
        }
        /// Non-uniform ellipsoid: the workhorse for believable body volumes
        /// (chest, pelvis, skull, muscle bellies) instead of plain capsules.
        public static GameObject Ellipsoid(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent = null)
        {
            return SharedMeshGo(name, SphereMesh(), pos, scale, mat, parent);
        }
        public static GameObject Plane(string name, Vector3 pos, Vector2 scale, Material mat, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            g.transform.localScale = new Vector3(scale.x / 10f, 1f, scale.y / 10f);
            Object.Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        static Mesh torusMesh;
        /// Unit torus in the XY plane (hole along Z), scaled by the caller.
        public static GameObject Torus(string name, Vector3 pos, float ringRadius, float tubeRadius, Material mat, Transform parent = null)
        {
            if (torusMesh == null)
            {
                int ring = 28, tube = 10;
                var verts = new System.Collections.Generic.List<Vector3>();
                var tris = new System.Collections.Generic.List<int>();
                var uvs = new System.Collections.Generic.List<Vector2>();
                for (int i = 0; i <= ring; i++)
                {
                    float a = i * Mathf.PI * 2f / ring;
                    var centre = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int j = 0; j <= tube; j++)
                    {
                        float b = j * Mathf.PI * 2f / tube;
                        var n = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b));
                        verts.Add(centre + n * 0.12f);
                        uvs.Add(new Vector2(i / (float)ring, j / (float)tube));
                    }
                }
                for (int i = 0; i < ring; i++)
                    for (int j = 0; j < tube; j++)
                    {
                        int a0 = i * (tube + 1) + j, a1 = a0 + tube + 1;
                        tris.Add(a0); tris.Add(a1); tris.Add(a0 + 1);
                        tris.Add(a0 + 1); tris.Add(a1); tris.Add(a1 + 1);
                    }
                torusMesh = new Mesh { name = "TorusMesh" };
                torusMesh.SetVertices(verts); torusMesh.SetUVs(0, uvs); torusMesh.SetTriangles(tris, 0);
                torusMesh.RecalculateNormals(); torusMesh.RecalculateBounds();
            }
            var g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            float s = ringRadius;
            g.transform.localScale = new Vector3(s, s, tubeRadius / 0.12f);
            g.AddComponent<MeshFilter>().sharedMesh = torusMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }
        /// Capsule stretched between two local points (straps, grille bars,
        /// fingers, spikes, seams) with correct local orientation.
        public static GameObject Segment(string name, Vector3 from, Vector3 to, float radius, Material mat, Transform parent = null)
        {
            var d = to - from;
            float len = Mathf.Max(0.001f, d.magnitude);
            var g = Capsule(name, (from + to) * 0.5f, radius, len, mat, parent);
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            return g;
        }
    }
}
