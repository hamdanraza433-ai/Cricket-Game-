using UnityEngine;

namespace TestCricket.Presentation
{
    /// v2.0.0 GPU instancing: thousands of crowd figures, grass tufts and
    /// boundary flags in 3 draw calls (Graphics.RenderMeshInstanced),
    /// per-instance colour/jitter/scale, shader idle animation.
    /// Counts come from GraphicsConfig (QualityManager tiers).
    public class InstancedEnvironment : MonoBehaviour
    {
        static InstancedEnvironment instance;
        Matrix4x4[] crowdM, grassM, flagM;
        Vector4[] crowdC, grassC, flagC;
        Mesh crowdMesh, grassMesh, flagMesh;
        Material crowdMat, grassMat, flagMat;
        MaterialPropertyBlock crowdBlock, grassBlock, flagBlock;
        float cheerUntil;
        public static int LastInstanceCount { get; private set; }
        public static int LastDrawCalls { get; private set; }

        public static void Build(Transform parent)
        {
            var old = parent.Find("InstancedEnvironment");
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var go = new GameObject("InstancedEnvironment");
            go.transform.SetParent(parent, false);
            instance = go.AddComponent<InstancedEnvironment>();
            instance.Rebuild();
        }

        public static void ApplyConfig()
        {
            if (instance != null) instance.Rebuild();
        }

        public static void Cheer(float seconds = 3f)
        {
            if (instance != null) instance.cheerUntil = Time.time + seconds;
        }

        Material MakeMat(float waveAmp, float waveSpeed, float sway)
        {
            var sh = Resources.Load<Shader>("Shaders/TcInstanced");
            if (sh == null) sh = Shader.Find("TestCricket/Instanced");
            if (sh == null) return null;
            var m = new Material(sh) { enableInstancing = true };
            m.SetFloat("_WaveAmp", waveAmp);
            m.SetFloat("_WaveSpeed", waveSpeed);
            m.SetFloat("_SwayAmp", sway);
            return m;
        }

        void Rebuild()
        {
            var cfg = GraphicsConfig.Current;
            var rng = new System.Random(200);
            // ---- crowd ring in the stands (ellipse tiers) ----
            int n = Mathf.Max(0, cfg.InstancedCrowd);
            crowdM = new Matrix4x4[n]; crowdC = new Vector4[n];
            var palette = new[]
            {
                new Color(0.85f,0.30f,0.25f), new Color(0.20f,0.45f,0.80f),
                new Color(0.95f,0.85f,0.60f), new Color(0.25f,0.65f,0.35f),
                new Color(0.90f,0.90f,0.92f), new Color(0.95f,0.60f,0.15f),
                new Color(0.45f,0.30f,0.65f), new Color(0.15f,0.55f,0.60f),
                new Color(0.75f,0.20f,0.40f), new Color(0.35f,0.35f,0.38f)
            };
            for (int i = 0; i < n; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float tier = (float)rng.NextDouble();
                float rx = 74f + tier * 20f, rz = 64f + tier * 18f;
                float x = Mathf.Cos(ang) * rx, z = Mathf.Sin(ang) * rz;
                float y = 6.5f + tier * 13f;
                float s = 0.92f + (float)rng.NextDouble() * 0.18f;
                var rot = Quaternion.LookRotation(new Vector3(-x, 0f, -z).normalized);
                crowdM[i] = Matrix4x4.TRS(new Vector3(x, y, z), rot, new Vector3(s, s, s));
                var c = palette[rng.Next(palette.Length)];
                float shade = 0.75f + (float)rng.NextDouble() * 0.45f;
                crowdC[i] = new Vector4(c.r * shade, c.g * shade, c.b * shade,
                    (float)rng.NextDouble());
            }
            // ---- grass tufts on outfield fringe ----
            int g = Mathf.Max(0, cfg.InstancedGrass);
            grassM = new Matrix4x4[g]; grassC = new Vector4[g];
            for (int i = 0; i < g; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 0.55f + (float)rng.NextDouble() * 0.42f;
                float x = Mathf.Cos(ang) * 68f * r, z = Mathf.Sin(ang) * 58f * r;
                if (Mathf.Abs(x) < 4f && Mathf.Abs(z) < 14f) { x += 8f; } // keep pitch clear
                float s = 0.7f + (float)rng.NextDouble() * 0.9f;
                grassM[i] = Matrix4x4.TRS(new Vector3(x, 0f, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(s, s, s));
                float v = 0.8f + (float)rng.NextDouble() * 0.5f;
                grassC[i] = new Vector4(0.16f * v, 0.42f * v, 0.14f * v,
                    (float)rng.NextDouble());
            }
            // ---- boundary flags ----
            int f = Mathf.Max(0, cfg.InstancedFlags);
            flagM = new Matrix4x4[f]; flagC = new Vector4[f];
            var flagCols = new[]
            {
                new Color(0.85f,0.65f,0.15f), new Color(0.15f,0.45f,0.25f),
                new Color(0.80f,0.20f,0.20f), new Color(0.20f,0.35f,0.75f)
            };
            for (int i = 0; i < f; i++)
            {
                float ang = i / (float)Mathf.Max(1, f) * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * 70f, z = Mathf.Sin(ang) * 60f;
                flagM[i] = Matrix4x4.TRS(new Vector3(x, 0.55f, z),
                    Quaternion.LookRotation(new Vector3(-x, 0f, -z).normalized),
                    Vector3.one);
                var c = flagCols[i % flagCols.Length];
                flagC[i] = new Vector4(c.r, c.g, c.b, (float)rng.NextDouble());
            }
            if (crowdMesh == null) crowdMesh = PersonMesh();
            if (grassMesh == null) grassMesh = GrassMesh();
            if (flagMesh == null) flagMesh = FlagMesh();
            if (crowdMat == null) crowdMat = MakeMat(0.035f, 2.6f, 0f);
            if (grassMat == null) grassMat = MakeMat(0.0f, 1.7f, 0.06f);
            if (flagMat == null) flagMat = MakeMat(0.0f, 2.2f, 0.10f);
            crowdBlock = Block(crowdC); grassBlock = Block(grassC); flagBlock = Block(flagC);
            LastInstanceCount = n + g + f;
            LastDrawCalls = (n > 0 ? 1 : 0) + (g > 0 ? 1 : 0) + (f > 0 ? 1 : 0);
            Debug.Log("TC_INSTANCED crowd=" + n + " grass=" + g + " flags=" + f +
                      " drawCalls=" + LastDrawCalls);
        }

        static MaterialPropertyBlock Block(Vector4[] colors)
        {
            var b = new MaterialPropertyBlock();
            if (colors != null && colors.Length > 0) b.SetVectorArray("_InstanceColor", colors);
            return b;
        }

        void Update()
        {
            if (crowdMat != null)
                crowdMat.SetFloat("_CheerAmp", Time.time < cheerUntil ? 0.09f : 0f);
            var bounds = new Bounds(Vector3.zero, new Vector3(260f, 80f, 240f));
            Draw(crowdMesh, crowdMat, crowdM, crowdBlock, bounds);
            Draw(grassMesh, grassMat, grassM, grassBlock, bounds);
            Draw(flagMesh, flagMat, flagM, flagBlock, bounds);
        }

        static void Draw(Mesh mesh, Material mat, Matrix4x4[] mats,
            MaterialPropertyBlock block, Bounds bounds)
        {
            if (mesh == null || mat == null || mats == null || mats.Length == 0) return;
            var rp = new RenderParams(mat)
            {
                worldBounds = bounds,
                matProps = block,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMeshInstanced(rp, mesh, 0, mats);
        }

        // Low-poly seated spectator: torso box + head box, origin at seat,
        // height ~1 (shader topness uses y 0..1). 24 triangles.
        static Mesh PersonMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            AddBox(verts, norms, tris, new Vector3(0f, 0.32f, 0f), new Vector3(0.42f, 0.64f, 0.26f));
            AddBox(verts, norms, tris, new Vector3(0f, 0.82f, 0f), new Vector3(0.24f, 0.28f, 0.24f));
            var m = new Mesh { name = "InstancedSpectator" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
        static Mesh GrassMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.16f;
                int b = verts.Count;
                verts.Add(-d); verts.Add(d); verts.Add(new Vector3(0f, 0.34f, 0f));
                for (int k = 0; k < 3; k++) norms.Add(Vector3.up);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b); tris.Add(b + 2);
            }
            var m = new Mesh { name = "InstancedGrass" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
        static Mesh FlagMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            AddBox(verts, norms, tris, new Vector3(0f, -0.1f, 0f), new Vector3(0.04f, 1.1f, 0.04f));
            AddBox(verts, norms, tris, new Vector3(0.34f, 0.32f, 0f), new Vector3(0.64f, 0.40f, 0.02f));
            var m = new Mesh { name = "InstancedFlag" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
        static void AddBox(System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector3> norms,
            System.Collections.Generic.List<int> tris, Vector3 c, Vector3 s)
        {
            var h = s * 0.5f;
            var faces = new[]
            {
                new[] { new Vector3(-1,-1, 1), new Vector3( 1,-1, 1), new Vector3( 1, 1, 1), new Vector3(-1, 1, 1) },
                new[] { new Vector3( 1,-1,-1), new Vector3(-1,-1,-1), new Vector3(-1, 1,-1), new Vector3( 1, 1,-1) },
                new[] { new Vector3(-1,-1,-1), new Vector3(-1,-1, 1), new Vector3(-1, 1, 1), new Vector3(-1, 1,-1) },
                new[] { new Vector3( 1,-1, 1), new Vector3( 1,-1,-1), new Vector3( 1, 1,-1), new Vector3( 1, 1, 1) },
                new[] { new Vector3(-1, 1, 1), new Vector3( 1, 1, 1), new Vector3( 1, 1,-1), new Vector3(-1, 1,-1) },
                new[] { new Vector3(-1,-1,-1), new Vector3( 1,-1,-1), new Vector3( 1,-1, 1), new Vector3(-1,-1, 1) }
            };
            var faceN = new[] { Vector3.forward, Vector3.back, Vector3.left,
                Vector3.right, Vector3.up, Vector3.down };
            for (int f = 0; f < 6; f++)
            {
                int b = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    var v = faces[f][k];
                    verts.Add(c + new Vector3(v.x * h.x, v.y * h.y, v.z * h.z));
                    norms.Add(faceN[f]);
                }
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
        }
    }
}
