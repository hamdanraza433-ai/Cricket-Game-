using UnityEngine;

namespace TestCricket.Presentation
{
    /// v2.0.0 volumetric atmosphere: additive light-shaft cones from the
    /// four floodlight pylons + a soft sun shaft, plus a no-shadow rim
    /// directional light. Existing sun (soft PCF shadows), trilight
    /// hemisphere ambient and linear fog stay in GameController.
    public class VolumetricLighting : MonoBehaviour
    {
        static VolumetricLighting instance;
        Material shaftMat;
        GameObject shaftsRoot;
        Light rim;
        float sessionIntensity = 0.18f; // daytime subtle; evening raises it

        public static void Build(Transform parent)
        {
            var old = parent.Find("VolumetricLighting");
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var go = new GameObject("VolumetricLighting");
            go.transform.SetParent(parent, false);
            instance = go.AddComponent<VolumetricLighting>();
            instance.BuildShafts();
            instance.Apply();
        }

        public static void ApplyConfig()
        {
            if (instance != null) instance.Apply();
        }

        /// 0 = bright day, 1 = evening under floodlights.
        public static void SetSession(float evening01)
        {
            if (instance == null) return;
            instance.sessionIntensity = Mathf.Lerp(0.18f, 1.1f, Mathf.Clamp01(evening01));
            instance.Apply();
        }

        void BuildShafts()
        {
            var sh = Resources.Load<Shader>("Shaders/TcVolumetricCone");
            if (sh == null) sh = Shader.Find("TestCricket/VolumetricCone");
            if (sh == null) return;
            shaftMat = new Material(sh);
            shaftMat.SetColor("_Color", new Color(1f, 0.92f, 0.72f, 0.15f));
            shaftsRoot = new GameObject("LightShafts");
            shaftsRoot.transform.SetParent(transform, false);
            // Four floodlight pylons aimed at the pitch.
            var pylons = new[]
            {
                new Vector3(-72f, 34f, -58f), new Vector3(72f, 34f, -58f),
                new Vector3(-72f, 34f, 58f), new Vector3(72f, 34f, 58f)
            };
            foreach (var p in pylons)
                AddShaft(p, new Vector3(p.x * 0.18f, 0f, p.z * 0.18f), 9f);
            // Sun shaft slanting across the outfield.
            AddShaft(new Vector3(-55f, 60f, -40f), new Vector3(18f, 0f, 14f), 13f);
            // Rim light opposite the sun: separates players from background.
            var rimGo = new GameObject("RimLight");
            rimGo.transform.SetParent(transform, false);
            rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.75f, 0.85f, 1f);
            rim.intensity = 0.55f;
            rim.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(28f, 142f, 0f);
        }

        void AddShaft(Vector3 from, Vector3 to, float radius)
        {
            var dir = to - from;
            float len = dir.magnitude;
            var go = new GameObject("Shaft");
            go.transform.SetParent(shaftsRoot.transform, false);
            go.transform.position = (from + to) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
            go.transform.localScale = new Vector3(radius * 2f, len, radius * 2f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = ConeMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shaftMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static Mesh coneMesh;
        static Mesh ConeMesh()
        {
            if (coneMesh != null) return coneMesh;
            int seg = 24;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            // Apex at +0.5 (light source), wide base at -0.5. uv.y 1 at apex.
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(d * 0.06f + Vector3.up * 0.5f);
                norms.Add(d); uvs.Add(new Vector2(i / (float)seg, 1f));
                verts.Add(d * 0.5f - Vector3.up * 0.5f);
                norms.Add(d); uvs.Add(new Vector2(i / (float)seg, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
            coneMesh = new Mesh { name = "VolumetricCone" };
            coneMesh.SetVertices(verts); coneMesh.SetNormals(norms);
            coneMesh.SetUVs(0, uvs); coneMesh.SetTriangles(tris, 0);
            coneMesh.RecalculateBounds();
            return coneMesh;
        }

        void Apply()
        {
            var cfg = GraphicsConfig.Current;
            if (shaftsRoot != null) shaftsRoot.SetActive(cfg.VolumetricShafts);
            if (shaftMat != null)
                shaftMat.SetFloat("_Intensity", cfg.VolumetricIntensity * sessionIntensity);
            if (rim != null) rim.intensity = 0.35f + 0.45f * sessionIntensity;
        }
    }
}
