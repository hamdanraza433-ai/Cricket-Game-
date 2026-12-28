using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;

namespace TestCricket.Presentation
{
    /// v3.0.0 Phase B: real skinned human (MakeHuman CC0 mesh + skeleton,
    /// generated headless in Blender/MPFB, see docs/ASSET_LICENCES.md)
    /// driven by PlayerRig's existing cricket pose system. PlayerRig keeps
    /// owning animation/gameplay; this layer retargets its joint world
    /// targets onto the skeleton with two-bone IK each LateUpdate, so every
    /// existing shot/bowling/fielding/keeper/umpire pose carries over.
    /// Honest scope: real anatomy and skin/hair textures, hand-authored
    /// procedural animation — not mocap, not photoreal scans.
    public class SkinnedPlayer : MonoBehaviour
    {
        public bool Ready { get; private set; }
        public int Variant { get; private set; }
        public int TriCount { get; private set; }
        public int RendererCount { get; private set; }
        public string BuildKey { get; private set; }

        // Measured Blender heights per variant; normalised to ~1.82m here,
        // identity height then applies via the PlayerRig root scale.
        static readonly float[] VariantHeights = { 1.58f, 1.861f, 1.659f, 1.678f };
        static readonly string[] VariantNames = { "PlayerA", "PlayerB", "PlayerC", "PlayerD" };
        public static int VariantFor(string playerName)
        {
            int h = 17;
            foreach (char c in playerName ?? "player") h = h * 31 + c;
            return Mathf.Abs(h) % VariantNames.Length;
        }
        public static string VariantName(int v) => VariantNames[Mathf.Clamp(v, 0, 3)];

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Transform, Quaternion> restRot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> restPos = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Quaternion> restWorldRot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> restWorldPos = new Dictionary<Transform, Vector3>();
        readonly List<GameObject> equipment = new List<GameObject>();
        readonly List<Renderer> renderers = new List<Renderer>();
        GameObject modelRoot, batGo;
        Quaternion baseRootRot = Quaternion.identity;
        PlayerKitRole role;
        bool visible = true;

        enum AlignKind { Head, PadL, PadR, GloveL, GloveR, Print, Crest }
        // v3.1.0: equipment is aligned in BONE space. Offset/RotOffset are
        // captured at rest pose (desired world transform expressed relative
        // to the bone), so helmet/gloves/print track the actual skinned
        // bone instead of the procedural rig's root rotation — the v3.0
        // cause of floating grilles and gloves off the hands.
        struct Aligned { public GameObject Go; public Transform Bone; public Vector3 Offset; public Quaternion RotOffset; public AlignKind Kind; }
        readonly List<Aligned> aligned = new List<Aligned>();

        Transform Bone(string n) { Transform t; bones.TryGetValue(n, out t); return t; }
        public bool HasBone(string n) => Bone(n) != null;

        public static SkinnedPlayer TryCreate(Transform parent, PlayerData data, Color accent,
            PlayerKitRole kitRole, string teamMark, bool sweater, string buildKey)
        {
            int variant = VariantFor(data != null ? data.name : parent.name);
            var prefab = Resources.Load<GameObject>("Players/" + VariantNames[variant]);
            if (prefab == null)
            {
                Debug.LogWarning("SkinnedPlayer: missing Players/" + VariantNames[variant] +
                                 " — procedural rig stays visible");
                return null;
            }
            var go = new GameObject("SkinnedPlayer");
            go.transform.SetParent(parent, false);
            var sp = go.AddComponent<SkinnedPlayer>();
            sp.Build(prefab, variant, data, accent, kitRole, teamMark, sweater, buildKey);
            return sp.Ready ? sp : null;
        }

        void Build(GameObject prefab, int variant, PlayerData data, Color accent,
            PlayerKitRole kitRole, string teamMark, bool sweater, string buildKey)
        {
            Variant = variant; role = kitRole; BuildKey = buildKey;
            baseRootRot = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
            modelRoot = Instantiate(prefab, transform);
            modelRoot.transform.localPosition = Vector3.zero;
            modelRoot.transform.localRotation = Quaternion.identity;
            float norm = 1.82f / VariantHeights[variant];
            // v3.1.0 build variation on the skinned mesh itself (height
            // already applies via the PlayerRig root scale): slim/athletic/
            // broad silhouettes differ across the 8x15 squads.
            float width = data == null ? 1f : data.build <= 0 ? 0.93f : data.build >= 2 ? 1.08f : 1f;
            modelRoot.transform.localScale = new Vector3(norm * width, norm, norm * (0.97f + (width - 1f) * 0.6f));

            foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int i = n.IndexOf(':');
                if (i >= 0) n = n.Substring(i + 1);
                if (!bones.ContainsKey(n)) bones[n] = t;
                restRot[t] = t.localRotation;
                restPos[t] = t.localPosition;
                restWorldRot[t] = t.rotation;
                restWorldPos[t] = t.position;
            }
            if (Bone("Hips") == null || Bone("Head") == null ||
                Bone("LeftHand") == null || Bone("RightFoot") == null)
            {
                Debug.LogWarning("SkinnedPlayer: skeleton incomplete, falling back");
                Destroy(gameObject);
                return;
            }

            // Materials: CC0 skin/kit/shoe textures, identity tints.
            int skinIdx = data != null ? Mathf.Abs(data.skin) % 10 : 1;
            float skinTint = Mathf.Lerp(1.10f, 0.68f, skinIdx / 9f); // v3.1 wider tone range
            var skinTex = Resources.Load<Texture2D>("Players/" + VariantNames[variant] + "_skin");
            var kitTex = Resources.Load<Texture2D>("Players/kit_diffuse");
            var shoeTex = Resources.Load<Texture2D>("Players/shoes_diffuse");
            var skinMat = skinTex != null
                ? MatLib.GetTexturedTinted("TCBody" + variant + "_" + skinIdx, skinTex,
                    new Color(skinTint, skinTint * 0.97f, skinTint * 0.94f), Vector2.one, 0.38f)
                : MatLib.Get("TCBodyFallback", new Color(0.85f, 0.62f, 0.46f), 0.38f);
            Color kitTint = kitRole == PlayerKitRole.Umpire
                ? new Color(0.22f, 0.25f, 0.34f)
                : sweater ? Color.Lerp(Color.white, accent, 0.28f) : Color.white;
            var kitMat = kitTex != null
                ? MatLib.GetTexturedTinted("TCUniform" + kitRole + (sweater ? "Sw" : "") +
                    accent.GetHashCode(), kitTex, kitTint, Vector2.one, 0.16f)
                : MatLib.Get("TCUniformFallback", kitTint, 0.16f);
            var shoeMat = shoeTex != null
                ? MatLib.GetTextured("TCFootwear", shoeTex, Vector2.one, 0.30f)
                : MatLib.Get("TCFootwearFallback", Color.white, 0.3f);
            int hairIdx = data != null ? Mathf.Abs(data.hairColour) % 8 : 0;
            Color[] hairTones =
            {
                new Color(0.07f,0.05f,0.04f), new Color(0.16f,0.09f,0.05f),
                new Color(0.30f,0.17f,0.09f), new Color(0.50f,0.32f,0.16f),
                new Color(0.72f,0.55f,0.30f), new Color(0.82f,0.68f,0.42f),
                new Color(0.58f,0.58f,0.60f), new Color(0.42f,0.16f,0.08f)
            };
            var hairMat = MatLib.Get("HairTone" + hairIdx, hairTones[hairIdx], 0.28f);
            var eyeMat = MatLib.Get("EyesDark", new Color(0.10f, 0.07f, 0.05f), 0.65f);

            TriCount = 0;
            foreach (var r in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = true;
                // Quality scaling: 2 bone weights on Low/Medium, 4 on High+.
                r.quality = GraphicsConfig.Tier >= 2
                    ? SkinQuality.Bone4 : SkinQuality.Bone2;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("casualsuit")) r.sharedMaterial = kitMat;
                else if (n.Contains("shoes")) r.sharedMaterial = shoeMat;
                else if (n.Contains("body")) r.sharedMaterial = skinMat;
                else if (n.Contains("eye") || n.Contains("low-poly")) r.sharedMaterial = eyeMat;
                else r.sharedMaterial = hairMat; // hair, brows, lashes
                if (r.sharedMesh != null) TriCount += r.sharedMesh.triangles.Length / 3;
                renderers.Add(r);
            }
            RendererCount = renderers.Count;
            BuildEquipment(data, accent, teamMark);
            Ready = true;
        }

        GameObject Equip(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            equipment.Add(go);
            return go;
        }

        /// Register equipment against a bone: desiredPos/ Rot are in
        /// character space at rest pose; stored as bone-space offsets.
        void AlignTo(GameObject go, Transform bone, Vector3 desiredLocalPos,
            Quaternion desiredLocalRot, AlignKind kind)
        {
            if (bone == null) return;
            Vector3 boneLocal = transform.InverseTransformPoint(restWorldPos[bone]);
            Quaternion boneCharRot = Quaternion.Inverse(baseRootRot) * restWorldRot[bone];
            aligned.Add(new Aligned
            {
                Go = go, Bone = bone, Kind = kind,
                Offset = Quaternion.Inverse(boneCharRot) * (desiredLocalPos - boneLocal),
                RotOffset = Quaternion.Inverse(boneCharRot) * desiredLocalRot
            });
        }
        Vector3 BoneLocal(string n)
        {
            var b = Bone(n);
            return b == null ? Vector3.zero
                : transform.InverseTransformPoint(restWorldPos[b]);
        }

        void BuildEquipment(PlayerData data, Color accent, string teamMark)
        {
            var white = MatLib.Get("TCGuardWhite", new Color(0.94f, 0.94f, 0.92f), 0.22f);
            var accentM = MatLib.Get("Accent" + accent.GetHashCode(), accent, 0.34f);
            var accentDark = MatLib.Get("AccentDark" + accent.GetHashCode(), accent * 0.55f, 0.4f);
            var steel = MatLib.Get("GrilleSteel", new Color(0.55f, 0.58f, 0.62f), 0.8f);
            var dark = MatLib.Get("TCDark", new Color(0.10f, 0.11f, 0.14f), 0.35f);
            bool batter = role == PlayerKitRole.Batter;
            bool keeper = role == PlayerKitRole.Keeper;

            if (batter || keeper)
            {
                // Helmet (accent shell, peak, steel grille) aligned to head.
                var helm = Equip("Helmet");
                // v3.1.0: shell sized to cover the skull (top of head is
                // ~0.22 above the Head bone), grille in front of the face.
                var shell = MatLib.Sph("Shell", new Vector3(0, 0.05f, -0.015f), 0.125f, accentDark, helm.transform);
                shell.transform.localScale = new Vector3(0.28f, 0.30f, 0.33f);
                MatLib.Box("Peak", new Vector3(0, 0.045f, 0.105f), new Vector3(0.155f, 0.012f, 0.09f), accentDark, helm.transform);
                MatLib.Box("HelmetStripe", new Vector3(0, 0.188f, -0.015f), new Vector3(0.035f, 0.012f, 0.21f), white, helm.transform);
                foreach (float sx in new[] { -1f, 1f })
                    MatLib.Box("EarGuard", new Vector3(sx * 0.125f, -0.02f, -0.02f),
                        new Vector3(0.016f, 0.075f, 0.10f), accentDark, helm.transform);
                for (int i = -2; i <= 2; i++)
                    MatLib.Cyl("GrilleV", new Vector3(i * 0.032f, -0.055f, 0.10f), 0.0035f, 0.16f, steel, helm.transform);
                for (int i = 0; i < 3; i++)
                {
                    var bar = MatLib.Cyl("GrilleH", new Vector3(0, -0.005f - i * 0.048f, 0.10f), 0.0035f, 0.155f, steel, helm.transform);
                    bar.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                }
                MatLib.Box("NeckGuard", new Vector3(0, -0.05f, -0.145f), new Vector3(0.14f, 0.10f, 0.018f), accentDark, helm.transform);
                MatLib.Box("ChinStrap", new Vector3(0, -0.115f, 0.06f), new Vector3(0.10f, 0.014f, 0.10f), dark, helm.transform);
                AlignTo(helm, Bone("Head"), BoneLocal("Head") + new Vector3(0, 0.0f, 0.05f),
                    Quaternion.identity, AlignKind.Head);

                // Pads on shins, gloves on hands.
                foreach (string side in new[] { "Left", "Right" })
                {
                    var pad = Equip("Pad" + side);
                    for (int i = 0; i < 6; i++)
                        MatLib.Box("PadRoll", new Vector3(0, 0.20f - i * 0.075f, 0),
                            new Vector3(0.165f, 0.070f, 0.055f), white, pad.transform);
                    foreach (float sx in new[] { -1f, 1f })
                        MatLib.Box("PadWing", new Vector3(sx * 0.088f, -0.02f, -0.02f),
                            new Vector3(0.03f, 0.42f, 0.09f), white, pad.transform);
                    MatLib.Box("PadKnee", new Vector3(0, 0.265f, 0.005f), new Vector3(0.17f, 0.07f, 0.06f), white, pad.transform);
                    MatLib.Box("PadTrim", new Vector3(0, 0.235f, 0.035f), new Vector3(0.168f, 0.028f, 0.012f), accentM, pad.transform);
                    MatLib.Box("PadLogo", new Vector3(0, -0.08f, 0.035f), new Vector3(0.06f, 0.09f, 0.012f), accentM, pad.transform);
                    aligned.Add(new Aligned { Go = pad, Bone = Bone(side + "Leg"), Kind = side == "Left" ? AlignKind.PadL : AlignKind.PadR });

                    // v3.1.0 glove covers the whole hand: back, four finger
                    // stalls, thumb stall, cuff; aligned in hand-bone space
                    // so curled fingers stay inside it.
                    var glove = Equip("Glove" + side);
                    float gs = keeper ? 1.30f : 1f;
                    MatLib.Box("GloveBack", new Vector3(0, -0.035f, 0.012f),
                        new Vector3(0.105f * gs, 0.12f * gs, 0.072f), white, glove.transform);
                    for (int i = 0; i < 4; i++)
                        MatLib.Box("GloveSeg", new Vector3((-0.042f + i * 0.028f) * gs, -0.125f * gs, 0.016f),
                            new Vector3(0.026f * gs, 0.08f * gs, 0.058f), white, glove.transform);
                    float thumbSide = side == "Left" ? -1f : 1f;
                    var thumb = MatLib.Box("GloveThumb", new Vector3(thumbSide * 0.062f * gs, -0.075f, 0.02f),
                        new Vector3(0.032f, 0.085f * gs, 0.045f), white, glove.transform);
                    thumb.transform.localRotation = Quaternion.Euler(0, 0, thumbSide * -28f);
                    MatLib.Box("GloveCuff", new Vector3(0, 0.045f, 0.01f),
                        new Vector3(0.12f * gs, 0.045f, 0.065f), accentM, glove.transform);
                    if (keeper)
                        MatLib.Box("GloveWeb", new Vector3(0, -0.13f, 0.035f),
                            new Vector3(0.15f, 0.10f, 0.015f), accentDark, glove.transform);
                    Vector3 fingerDir = (BoneLocal(side + "HandIndex1") - BoneLocal(side + "Hand")).normalized;
                    if (fingerDir.sqrMagnitude < 0.1f) fingerDir = side == "Left" ? Vector3.left : Vector3.right;
                    Quaternion gloveRot = Quaternion.LookRotation(-Vector3.up, -fingerDir); // palms up at rest
                    AlignTo(glove, Bone(side + "Hand"),
                        BoneLocal(side + "Hand") + fingerDir * 0.04f,
                        gloveRot, side == "Left" ? AlignKind.GloveL : AlignKind.GloveR);
                }
            }
            else
            {
                // Cap for fielders/bowler/umpires (accent, dark for umpire).
                var cap = Equip("Cap");
                var capMat = role == PlayerKitRole.Umpire ? dark : accentDark;
                var dome = MatLib.Sph("CapDome", new Vector3(0, 0.03f, -0.008f), 0.118f, capMat, cap.transform);
                dome.transform.localScale = new Vector3(0.235f, 0.19f, 0.245f);
                MatLib.Box("CapPeak", new Vector3(0, 0.008f, 0.145f), new Vector3(0.145f, 0.01f, 0.095f), capMat, cap.transform);
                MatLib.Box("CapMark", new Vector3(0, 0.05f, 0.112f), new Vector3(0.045f, 0.035f, 0.012f), white, cap.transform);
                AlignTo(cap, Bone("Head"), BoneLocal("Head") + new Vector3(0, 0.09f, 0.005f),
                    Quaternion.identity, AlignKind.Head);
            }

            if (batter)
            {
                // Bat: blade -Y from grip, face +Z (same convention as
                // procedural bat, so snapshot rotation applies directly).
                batGo = Equip("Bat");
                var willow = MatLib.Get("BatWillow", new Color(0.84f, 0.69f, 0.47f), 0.32f);
                MatLib.Box("Blade", new Vector3(0, -0.50f, 0), new Vector3(0.112f, 0.60f, 0.052f), willow, batGo.transform);
                MatLib.Box("BatSpine", new Vector3(0, -0.50f, -0.036f), new Vector3(0.035f, 0.52f, 0.02f), willow, batGo.transform);
                MatLib.Box("BatSticker", new Vector3(0, -0.42f, 0.028f), new Vector3(0.088f, 0.36f, 0.005f), accentM, batGo.transform);
                MatLib.Box("BatStickerBand", new Vector3(0, -0.68f, 0.028f), new Vector3(0.088f, 0.05f, 0.005f), accentDark, batGo.transform);
                MatLib.Box("BatToe", new Vector3(0, -0.81f, 0), new Vector3(0.104f, 0.04f, 0.048f), dark, batGo.transform);
                MatLib.Cyl("Handle", new Vector3(0, -0.035f, 0), 0.017f, 0.31f, dark, batGo.transform);
                var knob = MatLib.Cyl("Knob", new Vector3(0, 0.125f, 0), 0.026f, 0.02f, accentM, batGo.transform);
                knob.transform.localRotation = Quaternion.identity;
            }

            if (role != PlayerKitRole.Umpire && data != null)
            {
                // Surname + number print on the back, aligned to chest bone.
                var print = Equip("KitPrint");
                string surname = Surname(data.name);
                var col = accent * 0.38f;
                AddPrintText(print.transform, surname, new Vector3(0, 0.10f, 0),
                    surname.Length > 7 ? 0.034f : 0.042f, col);
                AddPrintText(print.transform, data.shirtNumber.ToString(),
                    new Vector3(0, -0.06f, 0), 0.13f, col);
                AlignTo(print, Bone("Spine2"), BoneLocal("Spine2") + new Vector3(0, 0.14f, -0.155f),
                    Quaternion.Euler(0, 180f, 0), AlignKind.Print);
                // Crest mark front-left chest.
                var crest = Equip("Crest");
                MatLib.Box("CrestPanel", Vector3.zero, new Vector3(0.075f, 0.095f, 0.012f), accentM, crest.transform);
                AlignTo(crest, Bone("Spine2"), BoneLocal("Spine2") + new Vector3(-0.10f, 0.16f, 0.15f),
                    Quaternion.identity, AlignKind.Crest);
            }
            foreach (var e in equipment)
                foreach (var r in e.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderers.Add(r);
                }
            RendererCount = renderers.Count;
        }

        static string Surname(string full)
        {
            if (string.IsNullOrEmpty(full)) return "PLAYER";
            var parts = full.Split(' ');
            return parts[parts.Length - 1].ToUpperInvariant();
        }

        static void AddPrintText(Transform parent, string text, Vector3 pos, float size, Color col)
        {
            var go = new GameObject("PrintText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 128;
            tm.characterSize = size / 7f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            var r = go.GetComponent<MeshRenderer>();
            var sh = Shader.Find("Sprites/Default");
            if (sh != null && tm.font != null)
            {
                var m = new Material(sh);
                m.mainTexture = tm.font.material.mainTexture;
                m.color = col;
                r.sharedMaterial = m;
            }
        }

        public void SetVisible(bool v)
        {
            visible = v;
            if (modelRoot != null) modelRoot.SetActive(v);
            foreach (var e in equipment) if (e != null) e.SetActive(v);
        }
        public bool IsVisible => visible;

        static void Aim(Transform bone, Transform child, Vector3 desiredDirWorld)
        {
            if (bone == null || child == null || desiredDirWorld.sqrMagnitude < 1e-6f) return;
            Vector3 cur = (child.position - bone.position).normalized;
            if (cur.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.FromToRotation(cur, desiredDirWorld.normalized) * bone.rotation;
        }

        static void TwoBone(Transform root, Transform mid, Transform end, Vector3 target, Vector3 pole)
        {
            if (root == null || mid == null || end == null) return;
            float a = Vector3.Distance(root.position, mid.position);
            float b = Vector3.Distance(mid.position, end.position);
            Vector3 to = target - root.position;
            float d = Mathf.Clamp(to.magnitude, 0.05f, (a + b) * 0.999f);
            Vector3 dir = to.normalized;
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float ang = Mathf.Acos(cosA) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(dir, (pole - root.position).normalized);
            if (axis.sqrMagnitude < 1e-6f) axis = Vector3.right;
            Vector3 rootDir = Quaternion.AngleAxis(ang, axis.normalized) * dir;
            Aim(root, mid, rootDir);
            Aim(mid, end, target - mid.position);
        }

        /// Retarget one PlayerRig pose snapshot onto the skeleton.
        public void Drive(PlayerRig.JointSnapshot s)
        {
            if (!Ready || !visible) return;
            foreach (var kv in restRot) kv.Key.localRotation = kv.Value;
            foreach (var kv in restPos) kv.Key.localPosition = kv.Value;

            Quaternion rootDelta = s.RootRot * Quaternion.Inverse(baseRootRot);
            var hips = Bone("Hips");
            if (hips != null)
            {
                hips.position = s.Hips;
                hips.rotation = rootDelta * s.BodyRot *
                                Quaternion.Inverse(baseRootRot) * restWorldRot[hips];
            }
            // Spine chain toward the neck target (chest pitch/yaw baked
            // into snapshot joint positions by the procedural pose).
            Vector3 chestDir = (s.Neck - s.Hips).normalized;
            Aim(Bone("Spine"), Bone("Spine1"), chestDir);
            Aim(Bone("Spine1"), Bone("Spine2"), chestDir);
            Aim(Bone("Spine2"), Bone("Neck"), chestDir);
            // Shoulder/hip separation: distribute torso yaw over spine.
            float yaw = Mathf.DeltaAngle(0f, s.TorsoYaw);
            var spine2 = Bone("Spine2"); var spine1 = Bone("Spine1");
            if (spine1 != null)
                spine1.rotation = Quaternion.AngleAxis(yaw * 0.35f, s.RootRot * Vector3.up) * spine1.rotation;
            if (spine2 != null)
                spine2.rotation = Quaternion.AngleAxis(yaw * 0.45f, s.RootRot * Vector3.up) * spine2.rotation;
            // Head orientation from snapshot head euler (look included).
            var head = Bone("Head");
            if (head != null)
                head.rotation = rootDelta * s.HeadRot *
                                Quaternion.Inverse(baseRootRot) * restWorldRot[head];

            TwoBone(Bone("LeftUpLeg"), Bone("LeftLeg"), Bone("LeftFoot"), s.AnkleL, s.KneeL);
            TwoBone(Bone("RightUpLeg"), Bone("RightLeg"), Bone("RightFoot"), s.AnkleR, s.KneeR);
            TwoBone(Bone("LeftArm"), Bone("LeftForeArm"), Bone("LeftHand"), s.WristL, s.ElbowL);
            TwoBone(Bone("RightArm"), Bone("RightForeArm"), Bone("RightHand"), s.WristR, s.ElbowR);

            // Feet/hands orientation follow snapshot joint rotations.
            OrientEnd("LeftFoot", s.AnkleRotL, rootDelta);
            OrientEnd("RightFoot", s.AnkleRotR, rootDelta);
            OrientEnd("LeftHand", s.WristRotL, rootDelta);
            OrientEnd("RightHand", s.WristRotR, rootDelta);

            CurlFingers();
            // v3.1.0 equipment follows the actual bone world transform
            // (bone-space offsets captured at rest); pads align to shin.
            float rootScale = Mathf.Max(0.5f, transform.lossyScale.y);
            foreach (var a in aligned)
            {
                if (a.Go == null || a.Bone == null) continue;
                var tr = a.Go.transform;
                switch (a.Kind)
                {
                    case AlignKind.PadL: AlignPad(tr, s.KneeL, s.AnkleL, s.RootRot); break;
                    case AlignKind.PadR: AlignPad(tr, s.KneeR, s.AnkleR, s.RootRot); break;
                    default:
                        tr.position = a.Bone.position + a.Bone.rotation * (a.Offset * rootScale);
                        tr.rotation = a.Bone.rotation * a.RotOffset;
                        break;
                }
            }
            if (batGo != null && s.HasBat)
            {
                // Handle passes through both wrists when two-handed.
                Vector3 grip = s.BatGrip;
                if (Vector3.Distance(s.WristL, s.WristR) < 0.38f)
                    grip = (s.WristL + s.WristR) * 0.5f;
                batGo.transform.rotation = s.BatRot;
                batGo.transform.position = grip - s.BatRot * new Vector3(0f, -0.02f, 0f);
            }
        }

        static void AlignPad(Transform tr, Vector3 knee, Vector3 ankle, Quaternion rootRot)
        {
            Vector3 shinUp = (knee - ankle).normalized;
            Vector3 fwd = rootRot * Vector3.forward;
            fwd = (fwd - shinUp * Vector3.Dot(fwd, shinUp)).normalized;
            if (fwd.sqrMagnitude < 0.1f) fwd = rootRot * Vector3.forward;
            tr.position = Vector3.Lerp(knee, ankle, 0.45f) + fwd * 0.068f;
            tr.rotation = Quaternion.LookRotation(fwd, shinUp);
            float shinLen = Vector3.Distance(knee, ankle);
            tr.localScale = new Vector3(1f, Mathf.Clamp(shinLen / 0.52f, 0.72f, 1f), 1f);
        }
        /// v3.1.0 finger curl: grip for batter/keeper (fingers wrap the
        /// handle / close on the ball), relaxed curl for fielders, so
        /// hands no longer read as open starfish in close-up.
        void CurlFingers()
        {
            bool grip = role == PlayerKitRole.Batter || role == PlayerKitRole.Keeper;
            float[] curl = grip ? new[] { 38f, 48f, 32f } : new[] { 16f, 22f, 14f };
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Index", "Middle", "Ring", "Pinky", "Thumb" })
                    for (int j = 1; j <= 3; j++)
                    {
                        var b = Bone(side + "Hand" + finger + j);
                        if (b == null) continue;
                        float a = finger == "Thumb" ? curl[j - 1] * 0.55f : curl[j - 1];
                        b.localRotation = restRot[b] * Quaternion.Euler(a, 0f, 0f);
                    }
        }
        void OrientEnd(string boneName, Quaternion snapshotLocalRot, Quaternion rootDelta)
        {
            var b = Bone(boneName);
            if (b == null) return;
            b.rotation = rootDelta * snapshotLocalRot *
                         Quaternion.Inverse(baseRootRot) * restWorldRot[b];
        }
    }
}
