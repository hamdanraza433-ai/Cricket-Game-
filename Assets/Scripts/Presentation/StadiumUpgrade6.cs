using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// v3.0.0 Phase D stadium polish layer, built by StadiumBuilder after
    /// StadiumUpgrade5. Broadcast-realism details the earlier layers lacked:
    ///  - bowler foothole wear + crease scuffing at both ends (day-4 pitch
    ///    storytelling, matches the pitch-deterioration gameplay);
    ///  - boundary rope on posts with natural sag between posts;
    ///  - sightscreen wheels + tow bar;
    ///  - overhead wirecam cables + gondola (TV broadcast feel);
    ///  - speed-gun / broadcast camera tripod behind the bowler's arm;
    ///  - spare stumps + kit bags by the boundary, drinks trolley;
    ///  - worn patches inside the 30-yard circle where fielders stand.
    /// All fictional branding, no colliders, modest object count.
    public static class StadiumUpgrade6
    {
        public static int ObjectCount { get; private set; }

        public static void Build(Transform parent, StadiumDef def)
        {
            if (parent == null || def == null) return;
            var root = new GameObject("StadiumUpgrade6").transform;
            root.SetParent(parent, false);
            ObjectCount = 0;
            float bx = def.BoundaryX, bz = def.BoundaryZ;
            var rng = new System.Random(3000 + def.Id.GetHashCode());

            var dust = MatLib.Get("TCDustWear", new Color(0.76f, 0.66f, 0.48f), 0.05f);
            var dustDark = MatLib.Get("TCDustWearDark", new Color(0.62f, 0.52f, 0.37f), 0.05f);
            var wornGrass = MatLib.Get("TCWornGrass", new Color(0.45f, 0.52f, 0.26f), 0.05f);
            var ropeRed = MatLib.Get("TCRopeRed", new Color(0.72f, 0.10f, 0.12f), 0.3f);
            var ropeWhite = MatLib.Get("TCRopeWhite", new Color(0.93f, 0.92f, 0.89f), 0.3f);
            var darkMetal = MatLib.Get("TCDarkMetal", new Color(0.16f, 0.17f, 0.20f), 0.5f);
            var steel = MatLib.Get("TCSteelFrame", new Color(0.45f, 0.48f, 0.52f), 0.6f);

            // --- Foothole wear at both bowling ends ---
            foreach (float endZ in new[] { -10.06f, 10.06f })
            {
                float dir = endZ < 0 ? 1f : -1f;
                for (int i = 0; i < 7; i++)
                {
                    float x = (i % 2 == 0 ? -0.55f : 0.55f) + (float)(rng.NextDouble() - 0.5) * 0.3f;
                    float z = endZ + dir * (0.4f + i * 0.42f);
                    var patch = MatLib.Ellipsoid("Foothole", new Vector3(x, 0.012f, z),
                        new Vector3(0.55f, 0.025f, 0.85f), i % 2 == 0 ? dust : dustDark, root);
                    patch.transform.localRotation = Quaternion.Euler(0, (float)(rng.NextDouble() * 40 - 20), 0);
                    ObjectCount++;
                }
                // Return-crease scuff lines.
                foreach (float sx in new[] { -1.32f, 1.32f })
                {
                    MatLib.Box("CreaseScuff", new Vector3(sx, 0.014f, endZ + dir * 1.2f),
                        new Vector3(0.10f, 0.02f, 2.4f), dust, root);
                    ObjectCount++;
                }
            }

            // --- Worn fielder patches inside the circle ---
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + 0.2f;
                float r = 24f + (float)rng.NextDouble() * 5f;
                var p = MatLib.Ellipsoid("WornPatch",
                    new Vector3(Mathf.Sin(a) * r, 0.010f, Mathf.Cos(a) * r * 1.05f),
                    new Vector3(2.6f, 0.02f, 2.0f), wornGrass, root);
                p.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                ObjectCount++;
            }

            // --- Boundary rope on posts with sag ---
            const int posts = 36;
            Vector3 prevTop = Vector3.zero; bool first = true; Vector3 firstTop = Vector3.zero;
            for (int i = 0; i <= posts; i++)
            {
                float a = i % posts / (float)posts * Mathf.PI * 2f;
                var pos = new Vector3(Mathf.Sin(a) * bx, 0f, Mathf.Cos(a) * bz);
                if (i < posts)
                {
                    MatLib.Cyl("RopePost", pos + Vector3.up * 0.16f, 0.025f, 0.32f, darkMetal, root);
                    ObjectCount++;
                }
                var top = pos + Vector3.up * 0.30f;
                if (first) { firstTop = top; first = false; }
                else
                {
                    var mid = (prevTop + top) * 0.5f + Vector3.down * 0.07f; // sag
                    var mat = i % 2 == 0 ? ropeRed : ropeWhite;
                    MatLib.Segment("BoundaryRope", prevTop, mid, 0.035f, mat, root);
                    MatLib.Segment("BoundaryRope", mid, top, 0.035f, mat, root);
                    ObjectCount += 2;
                }
                prevTop = top;
            }

            // --- Sightscreen wheels + tow bars (screens at z=±(bz+5)) ---
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * (bz + 5.0f);
                foreach (float sx in new[] { -7.5f, 7.5f })
                {
                    var wheel = MatLib.Cyl("SightWheel", new Vector3(sx, 0.35f, z), 0.35f, 0.18f, darkMetal, root);
                    wheel.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    MatLib.Segment("SightLeg", new Vector3(sx, 0.35f, z),
                        new Vector3(sx, 1.6f, z - sz * 0.4f), 0.05f, steel, root);
                    ObjectCount += 2;
                }
                MatLib.Segment("SightTowBar", new Vector3(0, 0.5f, z),
                    new Vector3(0, 0.25f, z + sz * 2.6f), 0.045f, steel, root);
                ObjectCount++;
            }

            // --- Overhead wirecam: cables + gondola ---
            var cableMat = MatLib.Get("TCWireCable", new Color(0.08f, 0.08f, 0.10f), 0.4f);
            foreach (float sx in new[] { -1f, 1f })
            {
                MatLib.Segment("WirecamCable",
                    new Vector3(sx * bx * 0.92f, 30f, -bz * 0.92f),
                    new Vector3(-sx * bx * 0.92f, 30f, bz * 0.92f), 0.02f, cableMat, root);
                ObjectCount++;
            }
            var gondola = new GameObject("Wirecam").transform;
            gondola.SetParent(root, false);
            gondola.localPosition = new Vector3(6f, 27.5f, -8f);
            MatLib.Box("WirecamBody", Vector3.zero, new Vector3(0.55f, 0.35f, 0.8f), darkMetal, gondola);
            MatLib.Cyl("WirecamLens", new Vector3(0, -0.28f, 0.1f), 0.11f, 0.22f, steel, gondola);
            MatLib.Segment("WirecamArm", new Vector3(0, 0.15f, 0), new Vector3(0, 1.6f, 0), 0.03f, cableMat, gondola);
            ObjectCount += 3;

            // --- Broadcast camera + speed gun tripod behind bowler's arm ---
            var tripod = new GameObject("BroadcastTripod").transform;
            tripod.SetParent(root, false);
            tripod.localPosition = new Vector3(3.2f, 0f, -17.5f);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                MatLib.Segment("TripodLeg", new Vector3(0, 1.45f, 0),
                    new Vector3(Mathf.Sin(a) * 0.55f, 0f, Mathf.Cos(a) * 0.55f), 0.03f, darkMetal, tripod);
            }
            MatLib.Box("BroadcastCam", new Vector3(0, 1.62f, 0), new Vector3(0.34f, 0.30f, 0.85f), darkMetal, tripod);
            var lens = MatLib.Cyl("BroadcastLens", new Vector3(0, 1.62f, 0.55f), 0.09f, 0.30f, steel, tripod);
            lens.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            MatLib.Box("SpeedGun", new Vector3(0.45f, 1.30f, 0.1f), new Vector3(0.16f, 0.20f, 0.30f), steel, tripod);
            ObjectCount += 6;

            // --- Spare stumps, kit bags, drinks trolley near boundary ---
            var bench = new GameObject("BoundaryKit").transform;
            bench.SetParent(root, false);
            bench.localPosition = new Vector3(-bx * 0.78f, 0f, bz * 0.42f);
            bench.localRotation = Quaternion.Euler(0, 55f, 0);
            var wood = MatLib.Get("TCStumpWood", new Color(0.82f, 0.68f, 0.45f), 0.3f);
            for (int i = 0; i < 3; i++)
                MatLib.Cyl("SpareStump", new Vector3(i * 0.12f, 0.36f, 0), 0.018f, 0.71f, wood, bench);
            var bagCols = new[]
            {
                new Color(0.10f, 0.30f, 0.55f), new Color(0.65f, 0.12f, 0.14f),
                new Color(0.08f, 0.42f, 0.30f)
            };
            for (int i = 0; i < 3; i++)
            {
                var bag = MatLib.Ellipsoid("KitBag", new Vector3(0.8f + i * 0.85f, 0.22f, 0.15f * i),
                    new Vector3(0.75f, 0.42f, 0.40f),
                    MatLib.Get("TCKitBag" + i, bagCols[i], 0.25f), bench);
                bag.transform.localRotation = Quaternion.Euler(0, i * 24f, 0);
            }
            MatLib.Box("DrinksTrolley", new Vector3(-0.9f, 0.45f, 0.2f),
                new Vector3(0.9f, 0.08f, 0.55f), steel, bench);
            for (int i = 0; i < 6; i++)
                MatLib.Cyl("Bottle", new Vector3(-1.25f + i * 0.14f, 0.62f, 0.2f),
                    0.035f, 0.24f, MatLib.Get("TCBottle", new Color(0.25f, 0.55f, 0.85f), 0.5f), bench);
            ObjectCount += 13;

            // Polish props must not cast long cable/rope shadows.
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
