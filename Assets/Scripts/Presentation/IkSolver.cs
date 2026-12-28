using UnityEngine;

namespace TestCricket.Presentation
{
    /// v2.0.0 lightweight procedural IK: analytic 2-bone solver + FABRIK
    /// chain solver, applied on top of the existing PoseDef animation so
    /// gameplay/animation state machines are untouched. Limbs in PlayerRig
    /// point down local -Y (elbow/knee at -len), which AimJoint respects by
    /// rotating the joint's world -Y axis onto the desired direction.
    public static class IkSolver
    {
        /// Analytic 2-bone IK. Returns mid-joint position for root->target
        /// with segment lengths l1/l2 and pole direction (elbow/knee side).
        public static Vector3 SolveTwoBone(Vector3 root, Vector3 target,
            float l1, float l2, Vector3 poleDir)
        {
            Vector3 toT = target - root;
            float dist = Mathf.Clamp(toT.magnitude, 0.001f, (l1 + l2) * 0.999f);
            Vector3 dir = toT / Mathf.Max(0.0001f, toT.magnitude);
            float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 pole = poleDir - dir * Vector3.Dot(poleDir, dir);
            if (pole.sqrMagnitude < 0.0001f) pole = Vector3.Cross(dir, Vector3.up);
            if (pole.sqrMagnitude < 0.0001f) pole = Vector3.Cross(dir, Vector3.right);
            pole.Normalize();
            return root + dir * (l1 * cosA) + pole * (l1 * sinA);
        }

        /// FABRIK: iterate a joint chain (positions, segment lengths) so the
        /// end reaches target while the root stays fixed. Returns end error.
        public static float SolveFabrik(Vector3[] joints, float[] lengths,
            Vector3 target, int iterations = 8)
        {
            int n = joints.Length;
            if (n < 2 || lengths.Length < n - 1) return float.MaxValue;
            Vector3 rootPos = joints[0];
            float total = 0f; foreach (var l in lengths) total += l;
            if (Vector3.Distance(rootPos, target) > total)
            {
                Vector3 dir = (target - rootPos).normalized;
                for (int i = 1; i < n; i++) joints[i] = joints[i - 1] + dir * lengths[i - 1];
                return Vector3.Distance(joints[n - 1], target);
            }
            for (int it = 0; it < iterations; it++)
            {
                joints[n - 1] = target;
                for (int i = n - 2; i >= 0; i--)
                {
                    Vector3 d = (joints[i] - joints[i + 1]).normalized;
                    joints[i] = joints[i + 1] + d * lengths[i];
                }
                joints[0] = rootPos;
                for (int i = 1; i < n; i++)
                {
                    Vector3 d = (joints[i] - joints[i - 1]).normalized;
                    joints[i] = joints[i - 1] + d * lengths[i - 1];
                }
                if (Vector3.Distance(joints[n - 1], target) < 0.001f) break;
            }
            return Vector3.Distance(joints[n - 1], target);
        }

        /// Rotate a joint so its local -Y (limb direction) points from its
        /// world position toward worldPoint, blended by weight 0..1.
        public static void AimJoint(Transform joint, Vector3 worldPoint, float weight)
        {
            if (joint == null || weight <= 0f) return;
            Vector3 cur = joint.TransformDirection(Vector3.down);
            Vector3 want = worldPoint - joint.position;
            if (want.sqrMagnitude < 0.000001f) return;
            want.Normalize();
            Quaternion delta = Quaternion.FromToRotation(cur, want);
            Quaternion full = delta * joint.rotation;
            joint.rotation = Quaternion.Slerp(joint.rotation, full, Mathf.Clamp01(weight));
        }

        /// Full 2-bone IK on Transforms: root->mid->end reaches target.
        /// Lengths measured live from joint positions. Pole = bend side.
        public static void ApplyTwoBone(Transform root, Transform mid, Transform end,
            Vector3 target, Vector3 poleDir, float weight)
        {
            if (root == null || mid == null || end == null || weight <= 0f) return;
            float l1 = Vector3.Distance(root.position, mid.position);
            float l2 = Vector3.Distance(mid.position, end.position);
            if (l1 < 0.001f || l2 < 0.001f) return;
            Vector3 midPos = SolveTwoBone(root.position, target, l1, l2, poleDir);
            AimJoint(root, midPos, weight);
            AimJoint(mid, target, weight);
        }
    }
}
