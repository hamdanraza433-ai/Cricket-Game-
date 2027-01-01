using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Presentation
{
    /// <summary>
    /// Builds the whole environment (Stage 2: open field, nets cage optional) procedurally at runtime (no binary assets,
    /// so the GitHub repo builds from a clean text checkout). Stylised low-poly, original.
    /// </summary>
    public static class SceneBuilder
    {
        public static Material Mat(Color c, float smoothness = 0.1f)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Cyl(Transform parent, string name, Vector3 pos, float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Sph(Transform parent, string name, Vector3 pos, float radius, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * radius * 2f;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static Transform BuildGround(bool netsCage = true)
        {
            var root = new GameObject("Ground").transform;
            var grassA = Mat(new Color(0.13f, 0.38f, 0.15f));
            var grassB = Mat(new Color(0.16f, 0.44f, 0.17f));
            var pitchMat = Mat(new Color(0.72f, 0.60f, 0.42f));
            var white = Mat(Color.white);
            var ropeMat = Mat(new Color(0.85f, 0.15f, 0.15f));

            // Outfield: alternating mowing rings out to beyond the boundary.
            for (int i = 0; i < 9; i++)
            {
                float r = 12f + i * 8f;
                var ring = Cyl(root, "Outfield" + i, new Vector3(0f, -0.06f - i * 0.004f, CricketScale.PitchLength / 2f),
                               r, 0.1f, i % 2 == 0 ? grassA : grassB);
                ring.transform.localScale = new Vector3(r * 2f, 0.05f, r * 2f);
            }

            // Square + pitch strip (exact 20.12 m between stumps, creases 1.22 m).
            float midZ = CricketScale.PitchLength / 2f;
            Box(root, "Square", new Vector3(0f, 0.005f, midZ), new Vector3(11f, 0.02f, 25f),
                Mat(new Color(0.55f, 0.52f, 0.34f)));
            Box(root, "Pitch", new Vector3(0f, 0.02f, midZ),
                new Vector3(CricketScale.PitchWidth, 0.03f, CricketScale.PitchLength + 2.44f), pitchMat);

            // Crease lines at both ends.
            foreach (float stumpZ in new[] { 0f, CricketScale.PitchLength })
            {
                float dir = stumpZ == 0f ? 1f : -1f;
                Box(root, "BowlingCrease", new Vector3(0f, 0.045f, stumpZ),
                    new Vector3(2.64f, 0.012f, 0.06f), white);
                Box(root, "PoppingCrease", new Vector3(0f, 0.045f, stumpZ + dir * CricketScale.CreaseFromStumps),
                    new Vector3(3.66f, 0.012f, 0.06f), white);
                Box(root, "ReturnL", new Vector3(-1.32f, 0.045f, stumpZ + dir * 0.61f),
                    new Vector3(0.06f, 0.012f, 1.22f), white);
                Box(root, "ReturnR", new Vector3(1.32f, 0.045f, stumpZ + dir * 0.61f),
                    new Vector3(0.06f, 0.012f, 1.22f), white);
            }

            // Boundary rope at exactly 68 m from pitch centre.
            int seg = 72;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Sin(a) * CricketScale.BoundaryRadius, 0.09f,
                                    midZ + Mathf.Cos(a) * CricketScale.BoundaryRadius);
                var s = Box(root, "Rope" + i, p, new Vector3(5.95f, 0.16f, 0.16f), ropeMat);
                s.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            }

            if (netsCage)
            {
            // Practice nets cage around the pitch (Stage 1 is batting nets).
            var netMat = new Material(Shader.Find("Sprites/Default"));
            netMat.color = new Color(0.08f, 0.32f, 0.14f, 0.20f);
            var poleMat = Mat(new Color(0.25f, 0.27f, 0.3f));
            // Cage wraps the batter only; the outfield stays open so shots can carry.
            float cageHalfW = 3.2f, cageH = 3.4f, cageBack = -4.5f, cageFront = 6f;
            foreach (float x in new[] { -cageHalfW, cageHalfW })
            {
                var side = Box(root, "NetSide", new Vector3(x, cageH / 2f, (cageBack + cageFront) / 2f),
                               new Vector3(0.03f, cageH, cageFront - cageBack), netMat);
                side.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var back = Box(root, "NetBack", new Vector3(0f, cageH / 2f, cageBack),
                           new Vector3(cageHalfW * 2f, cageH, 0.03f), netMat);
            back.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var roof = Box(root, "NetRoof", new Vector3(0f, cageH, (cageBack + cageFront) / 2f),
                           new Vector3(cageHalfW * 2f, 0.03f, cageFront - cageBack), netMat);
            roof.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float z = cageBack; z <= cageFront; z += 4.75f)
                foreach (float x in new[] { -cageHalfW, cageHalfW })
                    Cyl(root, "NetPole", new Vector3(x, cageH / 2f, z), 0.035f, cageH, poleMat);

            }

            // Simple original low-poly stands + trees beyond the boundary.
            var standMat = Mat(new Color(0.45f, 0.52f, 0.66f));
            var roofMat = Mat(new Color(0.75f, 0.78f, 0.82f));
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.31f;
                var p = new Vector3(Mathf.Sin(a) * 82f, 0f, midZ + Mathf.Cos(a) * 82f);
                var stand = Box(root, "Stand" + i, p + Vector3.up * 4f, new Vector3(34f, 8f, 10f), standMat);
                stand.transform.LookAt(new Vector3(0f, 4f, midZ));
                var rf = Box(root, "StandRoof" + i, p + Vector3.up * 9f, new Vector3(36f, 0.6f, 12f), roofMat);
                rf.transform.LookAt(new Vector3(0f, 9f, midZ));
            }
            var trunk = Mat(new Color(0.35f, 0.22f, 0.12f));
            var leaf = Mat(new Color(0.10f, 0.38f, 0.14f));
            var rng = new System.Random(42);
            for (int i = 0; i < 40; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 74f + (float)rng.NextDouble() * 6f;
                var p = new Vector3(Mathf.Sin(a) * r, 0f, midZ + Mathf.Cos(a) * r);
                Cyl(root, "Trunk", p + Vector3.up * 1.2f, 0.18f, 2.4f, trunk);
                Sph(root, "TreeTop", p + Vector3.up * (3.4f + (float)rng.NextDouble()), 1.8f, leaf);
            }
            return root;
        }

        /// <summary>Three stumps (0.71 m high, 0.23 m overall) + bails. Returns bail transforms.</summary>
        public static Transform[] BuildStumps(Transform parent, float z, bool facingPositiveZ)
        {
            var stumpMat = Mat(new Color(0.95f, 0.80f, 0.25f), 0.35f);
            var root = new GameObject("Stumps").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0f, 0f, z);
            float spacing = CricketScale.StumpWidth / 2f - 0.018f;
            foreach (float x in new[] { -spacing, 0f, spacing })
                Cyl(root, "Stump", new Vector3(x, CricketScale.StumpHeight / 2f, 0f), 0.018f,
                    CricketScale.StumpHeight, stumpMat);
            var bails = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var bail = Cyl(root, "Bail" + i,
                               new Vector3(i == 0 ? -spacing / 2f : spacing / 2f,
                                           CricketScale.StumpHeight + 0.012f, 0f),
                               0.011f, spacing, stumpMat);
                bail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                bails[i] = bail.transform;
            }
            if (!facingPositiveZ) root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return bails;
        }
    }
}
