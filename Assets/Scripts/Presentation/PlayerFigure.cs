using FreshCricket.Batting;
using UnityEngine;

namespace FreshCricket.Presentation
{
    /// <summary>
    /// Original stylised low-poly cricketer built from primitives with named pivots,
    /// animated procedurally in code (idle sway, run-up, delivery stride, shot swing,
    /// keeper crouch/take). Not mocap, not photoreal — readable silhouettes by design.
    /// </summary>
    public class PlayerFigure : MonoBehaviour
    {
        public Transform Hips, Torso, Head;
        public Transform ShoulderL, ShoulderR, ElbowL, ElbowR;
        public Transform HipL, HipR, KneeL, KneeR;
        public Transform BatPivot;
        public GameObject Bat;

        public static PlayerFigure Create(string name, Color kit, Color trousers, Color skin,
                                          bool withBat, bool withPads, bool withHelmet)
        {
            var root = new GameObject(name);
            var f = root.AddComponent<PlayerFigure>();
            var kitMat = SceneBuilder.Mat(kit);
            var trouserMat = SceneBuilder.Mat(trousers);
            var skinMat = SceneBuilder.Mat(skin);
            var whiteMat = SceneBuilder.Mat(new Color(0.93f, 0.93f, 0.90f));
            var darkMat = SceneBuilder.Mat(new Color(0.12f, 0.12f, 0.14f));

            f.Hips = Pivot(root.transform, "Hips", new Vector3(0f, 0.98f, 0f));
            SceneBuilder.Box(f.Hips, "Pelvis", new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.20f, 0.20f), trouserMat);

            f.Torso = Pivot(f.Hips, "Torso", new Vector3(0f, 0.10f, 0f));
            SceneBuilder.Box(f.Torso, "Chest", new Vector3(0f, 0.28f, 0f), new Vector3(0.40f, 0.52f, 0.23f), kitMat);
            // Fictional chest stripe (original design, no real kit).
            SceneBuilder.Box(f.Torso, "Stripe", new Vector3(0f, 0.36f, 0.125f), new Vector3(0.40f, 0.09f, 0.02f), whiteMat);

            f.Head = Pivot(f.Torso, "Head", new Vector3(0f, 0.60f, 0f));
            SceneBuilder.Sph(f.Head, "Skull", new Vector3(0f, 0.13f, 0f), 0.115f, skinMat);
            if (withHelmet)
            {
                var shell = SceneBuilder.Sph(f.Head, "Helmet", new Vector3(0f, 0.17f, -0.015f), 0.135f,
                                             SceneBuilder.Mat(new Color(0.10f, 0.28f, 0.55f), 0.4f));
                shell.transform.localScale = new Vector3(0.27f, 0.24f, 0.29f);
                SceneBuilder.Box(f.Head, "Grille", new Vector3(0f, 0.06f, 0.13f),
                                 new Vector3(0.20f, 0.14f, 0.015f), darkMat);
            }
            else
            {
                SceneBuilder.Sph(f.Head, "Hair", new Vector3(0f, 0.19f, -0.02f), 0.12f, darkMat)
                    .transform.localScale = new Vector3(0.24f, 0.16f, 0.25f);
            }

            f.ShoulderL = Arm(f.Torso, "L", -0.24f, kitMat, skinMat, out f.ElbowL);
            f.ShoulderR = Arm(f.Torso, "R", 0.24f, kitMat, skinMat, out f.ElbowR);
            f.HipL = Leg(f.Hips, "L", -0.11f, trouserMat, whiteMat, withPads, out f.KneeL);
            f.HipR = Leg(f.Hips, "R", 0.11f, trouserMat, whiteMat, withPads, out f.KneeR);

            if (withBat)
            {
                f.BatPivot = Pivot(f.ElbowR, "BatPivot", new Vector3(0f, -0.30f, 0f));
                f.Bat = new GameObject("Bat");
                f.Bat.transform.SetParent(f.BatPivot, false);
                var willow = SceneBuilder.Mat(new Color(0.82f, 0.68f, 0.45f));
                SceneBuilder.Box(f.Bat.transform, "Blade", new Vector3(0f, -0.42f, 0f),
                                 new Vector3(0.108f, 0.56f, 0.045f), willow);
                SceneBuilder.Cyl(f.Bat.transform, "Handle", new Vector3(0f, -0.10f, 0f), 0.016f, 0.30f, darkMat);
                // Gloves.
                SceneBuilder.Sph(f.ElbowR, "GloveR", new Vector3(0f, -0.30f, 0f), 0.055f, whiteMat);
                SceneBuilder.Sph(f.ElbowL, "GloveL", new Vector3(0f, -0.30f, 0f), 0.055f, whiteMat);
            }
            // Blob shadow (cheap, phone-friendly).
            var shadow = SceneBuilder.Cyl(root.transform, "BlobShadow", new Vector3(0f, 0.012f, 0f),
                                          0.42f, 0.012f, SceneBuilder.Mat(new Color(0.05f, 0.12f, 0.05f)));
            shadow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return f;
        }

        private static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        private static Transform Arm(Transform torso, string side, float x, Material sleeve,
                                     Material skin, out Transform elbow)
        {
            var shoulder = Pivot(torso, "Shoulder" + side, new Vector3(x, 0.48f, 0f));
            SceneBuilder.Cyl(shoulder, "UpperArm", new Vector3(0f, -0.14f, 0f), 0.055f, 0.28f, sleeve);
            elbow = Pivot(shoulder, "Elbow" + side, new Vector3(0f, -0.28f, 0f));
            SceneBuilder.Cyl(elbow, "Forearm", new Vector3(0f, -0.13f, 0f), 0.045f, 0.26f, skin);
            SceneBuilder.Sph(elbow, "Hand", new Vector3(0f, -0.28f, 0f), 0.045f, skin);
            return shoulder;
        }

        private static Transform Leg(Transform hips, string side, float x, Material trousers,
                                     Material white, bool pads, out Transform knee)
        {
            var hip = Pivot(hips, "Hip" + side, new Vector3(x, -0.06f, 0f));
            SceneBuilder.Cyl(hip, "Thigh", new Vector3(0f, -0.21f, 0f), 0.075f, 0.42f, trousers);
            knee = Pivot(hip, "Knee" + side, new Vector3(0f, -0.44f, 0f));
            SceneBuilder.Cyl(knee, "Shin", new Vector3(0f, -0.20f, 0f), 0.058f, 0.40f, trousers);
            if (pads)
                SceneBuilder.Box(knee, "Pad", new Vector3(0f, -0.20f, 0.055f),
                                 new Vector3(0.15f, 0.42f, 0.05f), white);
            SceneBuilder.Box(knee, "Shoe", new Vector3(0f, -0.435f, 0.05f),
                             new Vector3(0.10f, 0.06f, 0.26f), white);
            return hip;
        }

        // ---- Procedural poses (t = phase 0..1 or seconds, caller drives) ----

        public void PoseIdle(float time)
        {
            float sway = Mathf.Sin(time * 1.6f) * 2.5f;
            Hips.localPosition = new Vector3(0f, 0.98f + Mathf.Sin(time * 3.2f) * 0.008f, 0f);
            Torso.localRotation = Quaternion.Euler(4f, sway, 0f);
            ShoulderL.localRotation = Quaternion.Euler(sway, 0f, 8f);
            ShoulderR.localRotation = Quaternion.Euler(-sway, 0f, -8f);
            ElbowL.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(2f, 0f, 2f);
            HipR.localRotation = Quaternion.Euler(-2f, 0f, -2f);
            KneeL.localRotation = Quaternion.Euler(4f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(4f, 0f, 0f);
        }

        public void PoseBatterStance(float time)
        {
            // Side-on stance, bat tapping, head still.
            Hips.localPosition = new Vector3(0f, 0.92f + Mathf.Abs(Mathf.Sin(time * 2.4f)) * 0.012f, 0f);
            Torso.localRotation = Quaternion.Euler(14f, -38f, 0f);
            Head.localRotation = Quaternion.Euler(-6f, 34f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(-38f, 0f, 18f);
            ShoulderR.localRotation = Quaternion.Euler(-30f, 0f, -10f);
            ElbowL.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(-8f, 0f, 5f);
            HipR.localRotation = Quaternion.Euler(6f, 0f, -5f);
            KneeL.localRotation = Quaternion.Euler(16f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(12f, 0f, 0f);
            if (BatPivot != null)
                BatPivot.localRotation = Quaternion.Euler(-8f + Mathf.Sin(time * 2.4f) * 7f, 0f, 6f);
        }

        /// <summary>Shot swing: phase 0 = backlift, 0.5 = contact, 1 = follow-through.</summary>
        public void PoseShot(float phase, float directionYawDeg, bool loft, bool defend, bool frontFoot)
        {
            float swing = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI); // 0..1..0 envelope
            float stride = frontFoot ? 0.48f : -0.32f;
            Hips.localPosition = new Vector3(0f, 0.92f - swing * 0.09f, stride * swing);
            Torso.localRotation = Quaternion.Euler(defend ? 20f : 12f,
                Mathf.Lerp(-38f, directionYawDeg * 0.85f, Mathf.Clamp01(phase * 1.4f)), 0f);
            ShoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(-38f, -125f, phase), 0f, 18f);
            ShoulderR.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, loft ? -175f : -140f, phase), 0f, -16f);
            ElbowL.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -8f, phase), 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -4f, phase), 0f, 0f);
            HipL.localRotation = Quaternion.Euler(frontFoot ? -34f * swing : 10f * swing, 0f, 5f);
            HipR.localRotation = Quaternion.Euler(frontFoot ? 14f * swing : -26f * swing, 0f, -5f);
            KneeL.localRotation = Quaternion.Euler(frontFoot ? 28f * swing : 14f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(frontFoot ? 10f : 30f * swing, 0f, 0f);
            if (BatPivot != null)
                BatPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(75f, defend ? -25f : -130f, Mathf.Clamp01(phase * 1.25f)), 0f, 4f);
        }

        private static float Seg(float phase, float from, float to)
        {
            float t = Mathf.Clamp01((phase - from) / Mathf.Max(0.0001f, to - from));
            return t * t * (3f - 2f * t); // smoothstep blend between keyframes
        }

        /// <summary>
        /// Per-stroke procedural animation (v0.3.0): stance -> footwork stride ->
        /// backlift -> contact (phase 0.55) -> follow-through -> recovery, all
        /// driven by the stroke's own StrokeDefinition so all 24 strokes move
        /// differently. Keyframed poses on the low-poly figure — not mocap.
        /// </summary>
        public void PoseStroke(StrokeDefinition def, float phase)
        {
            float p = Mathf.Clamp01(phase);
            float strideIn = Seg(p, 0f, 0.35f) * (1f - Seg(p, 0.82f, 1f));
            float contact = Seg(p, 0.38f, 0.55f);          // downswing into contact
            float follow = Seg(p, 0.55f, 0.80f);           // contact -> follow-through
            float recover = Seg(p, 0.82f, 1f);
            float inShot = Mathf.Max(contact, 1f - recover);

            Hips.localPosition = new Vector3(
                def.StrideSideM * strideIn,
                Mathf.Lerp(0.92f, def.HipHeightM, inShot),
                def.StrideForwardM * strideIn);
            Torso.localRotation = Quaternion.Euler(
                Mathf.Lerp(14f, def.TorsoPitchDeg, inShot),
                Mathf.Lerp(-38f, def.TorsoYawDeg, Mathf.Max(Seg(p, 0.15f, 0.55f), 1f - recover)),
                def.BatPlaneDeg * 0.06f * contact * (1f - recover));
            Head.localRotation = Quaternion.Euler(
                Mathf.Lerp(-6f, def.HeadPitchDeg, inShot),
                Mathf.Lerp(34f, def.HeadYawDeg, inShot), 0f);

            float shL = Mathf.Lerp(-38f, def.ShoulderLContactDeg, contact);
            float shR = Mathf.Lerp(-30f, def.ShoulderRContactDeg, contact);
            shL = Mathf.Lerp(shL, def.ShoulderLContactDeg - 28f, follow);
            shR = Mathf.Lerp(shR, def.ShoulderRContactDeg - 34f, follow);
            ShoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(shL, -38f, recover), 0f,
                                                       18f - def.BatPlaneDeg * 0.12f * contact);
            ShoulderR.localRotation = Quaternion.Euler(Mathf.Lerp(shR, -30f, recover), 0f,
                                                       -16f + def.BatPlaneDeg * 0.10f * contact);
            ElbowL.localRotation = Quaternion.Euler(
                Mathf.Lerp(Mathf.Lerp(-22f, def.ElbowLContactDeg, contact), -22f, recover), 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(
                Mathf.Lerp(Mathf.Lerp(-30f, def.ElbowRContactDeg, contact), -30f, recover), 0f, 0f);

            bool front = def.StrideForwardM >= 0f;
            float legSwing = strideIn;
            HipL.localRotation = Quaternion.Euler(front ? -36f * legSwing : 12f * legSwing, 0f, 5f);
            HipR.localRotation = Quaternion.Euler(front ? 16f * legSwing : -30f * legSwing, 0f, -5f);
            KneeL.localRotation = Quaternion.Euler(
                Mathf.Lerp(16f, front ? 30f : 18f, legSwing), 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(
                Mathf.Lerp(12f, front ? 12f : 34f, legSwing), 0f, 0f);

            if (BatPivot != null)
            {
                // stance -> backlift (0.38) -> contact (0.55) -> follow (0.80) -> stance
                float bat = -8f;
                bat = Mathf.Lerp(bat, def.BackliftBatDeg, Seg(p, 0.08f, 0.38f));
                bat = Mathf.Lerp(bat, def.ContactBatDeg, contact);
                bat = Mathf.Lerp(bat, def.FollowThroughBatDeg, follow);
                bat = Mathf.Lerp(bat, -8f, recover);
                float batRoll = 6f + def.BatPlaneDeg * 0.55f * contact * (1f - recover);
                BatPivot.localRotation = Quaternion.Euler(bat, def.DirectionYawDeg * 0.35f * contact,
                                                          batRoll);
            }
        }

        /// <summary>Bowler run-up cycle; stridePhase advances with distance.</summary>
        public void PoseRunUp(float stridePhase)
        {
            float s = Mathf.Sin(stridePhase * Mathf.PI * 2f);
            Hips.localPosition = new Vector3(0f, 1.0f + Mathf.Abs(Mathf.Cos(stridePhase * Mathf.PI * 2f)) * 0.05f, 0f);
            Torso.localRotation = Quaternion.Euler(10f, s * 9f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(s * 55f, 0f, 10f);
            ShoulderR.localRotation = Quaternion.Euler(-s * 55f, 0f, -10f);
            ElbowL.localRotation = Quaternion.Euler(-55f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(-55f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(s * 48f, 0f, 0f);
            HipR.localRotation = Quaternion.Euler(-s * 48f, 0f, 0f);
            KneeL.localRotation = Quaternion.Euler(Mathf.Max(0f, -s) * 70f + 8f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(Mathf.Max(0f, s) * 70f + 8f, 0f, 0f);
        }

        /// <summary>Delivery stride: phase 0 = gather, 0.55 = release, 1 = follow-through.</summary>
        public void PoseDelivery(float phase)
        {
            float p = Mathf.Clamp01(phase);
            Hips.localPosition = new Vector3(0f, 1.02f - p * 0.10f, 0f);
            Torso.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, 26f, p), Mathf.Lerp(-24f, 14f, p), 0f);
            // Bowling arm (right) circles over the top.
            float armAngle = Mathf.Lerp(150f, -120f, Mathf.Clamp01(p * 1.15f));
            ShoulderR.localRotation = Quaternion.Euler(armAngle, 0f, -14f);
            ElbowR.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(-120f, 30f, p), 0f, 16f);
            ElbowL.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(Mathf.Lerp(-38f, -12f, p), 0f, 3f);
            HipR.localRotation = Quaternion.Euler(Mathf.Lerp(24f, -30f, p), 0f, -3f);
            KneeL.localRotation = Quaternion.Euler(18f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 42f, p), 0f, 0f);
        }

        /// <summary>Fielder chase / batter running between wickets: sprint cycle, bat carried low.</summary>
        public void PoseFieldRun(float stridePhase)
        {
            PoseRunUp(stridePhase);
            Torso.localRotation = Quaternion.Euler(16f, Torso.localRotation.eulerAngles.y, 0f);
            if (BatPivot != null) BatPivot.localRotation = Quaternion.Euler(24f, 0f, 10f);
        }

        /// <summary>Bend to pick up the ball: phase 0 = upright, 0.5 = hand at ground, 1 = upright.</summary>
        public void PosePickup(float phase)
        {
            float bend = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            Hips.localPosition = new Vector3(0f, 0.98f - bend * 0.34f, 0f);
            Torso.localRotation = Quaternion.Euler(8f + bend * 52f, 0f, 0f);
            ShoulderR.localRotation = Quaternion.Euler(-bend * 78f, 0f, -10f);
            ElbowR.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(bend * 30f, 0f, 12f);
            ElbowL.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(-bend * 36f, 0f, 4f);
            HipR.localRotation = Quaternion.Euler(bend * 18f, 0f, -4f);
            KneeL.localRotation = Quaternion.Euler(10f + bend * 44f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(10f + bend * 20f, 0f, 0f);
        }

        /// <summary>Overarm throw: phase 0 = wind-up, 0.55 = release, 1 = follow-through.</summary>
        public void PoseThrow(float phase)
        {
            float p = Mathf.Clamp01(phase);
            Hips.localPosition = new Vector3(0f, 1.0f - p * 0.06f, 0f);
            Torso.localRotation = Quaternion.Euler(Mathf.Lerp(-4f, 24f, p), Mathf.Lerp(-34f, 22f, p), 0f);
            float arm = p < 0.55f ? Mathf.Lerp(40f, 165f, p / 0.55f)
                                  : Mathf.Lerp(165f, -95f, (p - 0.55f) / 0.45f);
            ShoulderR.localRotation = Quaternion.Euler(arm, 0f, -16f);
            ElbowR.localRotation = Quaternion.Euler(p < 0.55f ? -70f : -8f, 0f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(Mathf.Lerp(-95f, 25f, p), 0f, 18f);
            ElbowL.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -14f, p), 0f, 3f);
            HipR.localRotation = Quaternion.Euler(Mathf.Lerp(22f, -28f, p), 0f, -3f);
            KneeL.localRotation = Quaternion.Euler(16f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 38f, p), 0f, 0f);
        }

        /// <summary>Two-handed catch: phase 0 = hands ready, 1 = ball pouched to chest.</summary>
        public void PoseCatch(float phase)
        {
            float p = Mathf.Clamp01(phase);
            Hips.localPosition = new Vector3(0f, 0.98f - p * 0.10f, 0f);
            Torso.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 16f, p), 0f, 0f);
            float reach = Mathf.Lerp(-88f, -34f, p);
            ShoulderL.localRotation = Quaternion.Euler(reach, 0f, Mathf.Lerp(4f, 16f, p));
            ShoulderR.localRotation = Quaternion.Euler(reach, 0f, Mathf.Lerp(-4f, -16f, p));
            ElbowL.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, -58f, p), 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, -58f, p), 0f, 0f);
            HipL.localRotation = Quaternion.Euler(-10f, 0f, 5f);
            HipR.localRotation = Quaternion.Euler(8f, 0f, -5f);
            KneeL.localRotation = Quaternion.Euler(14f + p * 18f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(14f + p * 18f, 0f, 0f);
        }

        /// <summary>Wicket celebration: arms up, small jumps.</summary>
        public void PoseCelebrate(float time)
        {
            float jump = Mathf.Abs(Mathf.Sin(time * 5.2f)) * 0.16f;
            Hips.localPosition = new Vector3(0f, 0.98f + jump, 0f);
            Torso.localRotation = Quaternion.Euler(-6f, Mathf.Sin(time * 2.6f) * 14f, 0f);
            ShoulderL.localRotation = Quaternion.Euler(-168f, 0f, 24f);
            ShoulderR.localRotation = Quaternion.Euler(-168f, 0f, -24f);
            ElbowL.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(-14f, 0f, 8f);
            HipR.localRotation = Quaternion.Euler(10f, 0f, -8f);
            KneeL.localRotation = Quaternion.Euler(22f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(22f, 0f, 0f);
        }

        public void PoseKeeper(float time, float takePhase)
        {
            float crouch = 1f - Mathf.Clamp01(takePhase);
            Hips.localPosition = new Vector3(0f, 0.98f - crouch * 0.30f, 0f);
            Torso.localRotation = Quaternion.Euler(24f * crouch + 6f, 0f, 0f);
            float reach = Mathf.Lerp(-24f, -72f, Mathf.Clamp01(takePhase));
            ShoulderL.localRotation = Quaternion.Euler(reach, 0f, 12f);
            ShoulderR.localRotation = Quaternion.Euler(reach, 0f, -12f);
            ElbowL.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            HipL.localRotation = Quaternion.Euler(-42f * crouch, 0f, 14f);
            HipR.localRotation = Quaternion.Euler(-42f * crouch, 0f, -14f);
            KneeL.localRotation = Quaternion.Euler(58f * crouch, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(58f * crouch, 0f, 0f);
        }
    }
}
