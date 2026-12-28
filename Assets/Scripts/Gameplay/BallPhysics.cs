using UnityEngine;

namespace TestCricket.Gameplay
{
    public enum DeliveryType { Fast, Swing, OffSpin, LegSpin, Yorker, Bouncer, Slower, ArmBall, Googly }

    public class DeliverySpec
    {
        public DeliveryType Type; public float SpeedKph; public float Swing; // lateral accel m/s^2 (+ = towards leg side for RH bat, world +x)
        public float Spin; // post-bounce lateral deviation strength
        public Vector3 BouncePoint; public float LengthQuality = 1f;
        public static DeliverySpec Default(DeliveryType t)
        {
            switch (t)
            {
                case DeliveryType.Fast: return new DeliverySpec { Type = t, SpeedKph = 138f, Swing = 0.4f, Spin = 0.2f };
                case DeliveryType.Swing: return new DeliverySpec { Type = t, SpeedKph = 128f, Swing = 3.2f, Spin = 0.4f };
                case DeliveryType.OffSpin: return new DeliverySpec { Type = t, SpeedKph = 86f, Swing = 0.6f, Spin = 2.6f };
                case DeliveryType.Yorker: return new DeliverySpec { Type = t, SpeedKph = 141f, Swing = 1.2f, Spin = 0.1f };
                case DeliveryType.Bouncer: return new DeliverySpec { Type = t, SpeedKph = 140f, Swing = 0.2f, Spin = 0.1f };
                case DeliveryType.Slower: return new DeliverySpec { Type = t, SpeedKph = 104f, Swing = 0.8f, Spin = 0.3f };
                case DeliveryType.ArmBall: return new DeliverySpec { Type = t, SpeedKph = 92f, Swing = 0.9f, Spin = -0.5f };
                case DeliveryType.Googly: return new DeliverySpec { Type = t, SpeedKph = 82f, Swing = -0.4f, Spin = 2.7f };
                default: return new DeliverySpec { Type = t, SpeedKph = 84f, Swing = -0.6f, Spin = -2.8f };
            }
        }
        public string Name { get { switch (Type) {
                case DeliveryType.Fast: return "Fast"; case DeliveryType.Swing: return "Swing";
                case DeliveryType.OffSpin: return "Off-spin"; case DeliveryType.LegSpin: return "Leg-spin";
                case DeliveryType.Yorker: return "Yorker"; case DeliveryType.Bouncer: return "Bouncer";
                case DeliveryType.Slower: return "Slower ball"; case DeliveryType.ArmBall: return "Arm ball";
                default: return "Googly"; } } }
        public bool IsSpin { get { return Type == DeliveryType.OffSpin || Type == DeliveryType.LegSpin
            || Type == DeliveryType.ArmBall || Type == DeliveryType.Googly; } }
    }

    /// Custom believable ball simulation v2.0.0: gravity, quadratic drag,
    /// true Magnus force F = k*(omega x v) from ball spin (swing/drift/dip),
    /// bounce with restitution + tangential spin friction + spin
    /// restitution, ground roll friction. Launch() signature unchanged and
    /// omega is solved so initial lateral accel equals the old SwingAccel,
    /// preserving gameplay balance.
    public class BallPhysics
    {
        public Vector3 Pos, Vel;
        /// Ball spin (rad/s). Set at Launch from swing/spin; decays in
        /// flight, partially reverses tangentially on bounce.
        public Vector3 AngularVel;
        public const float MagnusK = 0.012f; // F = k*(omega x v) accel scale
        public bool Active, HasBounced, Rolling;
        public float SwingAccel, SpinStrength, SeamStrength;
        // Pitch character of the selected stadium (1 = neutral).
        public float BounceMul = 1f, SpinMul = 1f, SeamMul = 1f, SwingMul = 1f, OutfieldMul = 1f;
        public void ConfigurePitch(float bounce, float spin, float seam, float swing, float outfield)
        { BounceMul = bounce; SpinMul = spin; SeamMul = seam; SwingMul = swing; OutfieldMul = outfield; }
        // v3.1.0 ball/pitch state: age 0=new ball .. 1=80 overs, wear
        // 0=day1 .. 1=day5. New ball seams more; worn pitch bounces unevenly.
        public float BallAge01, PitchWear01;
        public void SetBallState(float age01, float wear01)
        { BallAge01 = Mathf.Clamp01(age01); PitchWear01 = Mathf.Clamp01(wear01); }
        /// Seam deviation scale by ball age (pure, tested): proud seam on
        /// the new ball, flattened by 80 overs. Mean-preserving around
        /// mid-age so balance is unchanged.
        public static float SeamAgeScale(float age01)
        { return Mathf.Lerp(1.18f, 0.72f, Mathf.Clamp01(age01)); }
        /// Uneven-bounce factor from pitch wear (pure, tested): bounded
        /// +/-7% at full wear, deterministic in bounce position so DRS
        /// replays of the same ball agree.
        public static float UnevenBounce(float wear01, float x, float z)
        {
            float h = Mathf.Sin(x * 127.1f + z * 311.7f) * 43758.5453f;
            float frac = h - Mathf.Floor(h); // 0..1
            return 1f + (frac - 0.5f) * 0.14f * Mathf.Clamp01(wear01);
        }
        /// Surface at a point: pitch strip vs outfield (pure, tested).
        public static bool OnPitch(Vector3 p)
        { return Mathf.Abs(p.x) < 1.7f && Mathf.Abs(p.z) < 10.6f; }
        public int Bounces;
        public const float Radius = 0.036f;
        const float Gravity = -9.81f, DragK = 0.006f, Restitution = 0.72f, PitchFriction = 0.82f;

        public void Launch(Vector3 pos, Vector3 vel, float swing, float spin, float seam = 0f)
        {
            // Garbage in must not leave a permanently-live ball.
            if (float.IsNaN(pos.x + pos.y + pos.z) || float.IsNaN(vel.x + vel.y + vel.z)
                || float.IsNaN(swing + spin + seam))
            { Active = false; Vel = Vector3.zero; return; }
            Pos = pos; Vel = vel; SwingAccel = swing; SpinStrength = spin; SeamStrength = seam;
            Active = true; HasBounced = false; Rolling = false; Bounces = 0;
            // Solve omega so Magnus accel at release == old lateral swing
            // accel (a = k*omega x v, a perpendicular to v):
            // omega = (v x a) / (k*|v|^2). Spin deliveries also get a
            // vertical-axis component (drift) + top-spin dip component.
            AngularVel = Vector3.zero;
            float v2 = vel.sqrMagnitude;
            if (v2 > 1f)
            {
                var a = new Vector3(swing * SwingMul, 0f, 0f);
                AngularVel = Vector3.Cross(vel, a) / (MagnusK * v2);
                if (Mathf.Abs(spin) > 0.8f) // spin bowler: drift + dip
                {
                    float dirZ = Mathf.Sign(vel.z == 0f ? 1f : vel.z);
                    AngularVel += new Vector3(dirZ * spin * 6f, spin * 9f, 0f);
                }
            }
        }
        /// Magnus acceleration for current spin/velocity (exposed for tests).
        public Vector3 MagnusAccel()
        {
            if (HasBounced || Rolling) return Vector3.zero;
            return MagnusK * Vector3.Cross(AngularVel, Vel);
        }

        /// Advance fixed step. Returns true on the step where a bounce occurs.
        public bool Step(float dt)
        {
            if (!Active) return false;
            if (float.IsNaN(dt) || dt <= 0f) dt = 0.0001f; else if (dt > 0.1f) dt = 0.1f;
            if (float.IsNaN(Pos.x + Pos.y + Pos.z + Vel.x + Vel.y + Vel.z))
            { Active = false; Vel = Vector3.zero; return false; }
            bool bounced = false;
            Vector3 acc = new Vector3(0f, Gravity, 0f);
            acc += MagnusAccel();                                              // swing/drift/dip
            acc -= Vel * Vel.magnitude * DragK;                                // quadratic air drag
            AngularVel *= Mathf.Exp(-0.12f * dt);                              // spin decay
            Vel += acc * dt;
            Pos += Vel * dt;
            if (Pos.y < Radius && Vel.y < 0f)
            {
                Pos.y = Radius;
                if (Mathf.Abs(Vel.y) > 1.2f)
                {
                    // v3.1.0 surface-aware bounce: outfield is softer and
                    // grippier than the pitch strip; worn pitch adds
                    // bounded uneven bounce on the delivery bounce.
                    bool onPitch = OnPitch(Pos);
                    float rest = Restitution * BounceMul * (onPitch ? 1f : 0.78f);
                    if (!HasBounced && onPitch)
                        rest *= UnevenBounce(PitchWear01, Pos.x, Pos.z);
                    Vel.y = -Vel.y * Mathf.Clamp(rest, 0.38f, 0.88f);
                    float fric = Mathf.Clamp(PitchFriction + (BounceMul - 1f) * 0.25f
                        - (onPitch ? 0f : 0.10f), 0.58f, 0.90f);
                    Vel.x *= fric; Vel.z *= fric;
                    // Tangential spin friction: surface spin grips the pitch
                    // and kicks the ball sideways/forward; spin restitution
                    // partially reverses the tangential spin component.
                    Vel.x += Mathf.Clamp(AngularVel.y * Radius * 0.8f, -1.6f, 1.6f) * SpinMul;
                    Vel.z += Mathf.Clamp(-AngularVel.x * Radius * 1.4f, -1.0f, 1.0f);
                    AngularVel = new Vector3(AngularVel.x * -0.35f,
                        AngularVel.y * 0.45f, AngularVel.z * -0.35f);
                    if (!HasBounced) Vel.x += SpinStrength * SpinMul + SeamStrength * SeamMul * SeamAgeScale(BallAge01); // turn / seam (age-scaled)
                    HasBounced = true; Bounces++; bounced = true;
                }
                else { Vel.y = 0f; Rolling = true; }
            }
            if (Rolling)
            {
                Pos.y = Radius;
                float sp = new Vector2(Vel.x, Vel.z).magnitude;
                float dec = 6.5f / Mathf.Max(0.5f, OutfieldMul) * dt; // outfield friction (fast outfield = less decel)
                if (sp <= dec) { Vel = Vector3.zero; Active = false; }
                else { float s = (sp - dec) / sp; Vel.x *= s; Vel.z *= s; }
            }
            return bounced;
        }
        public float SpeedKph { get { return Vel.magnitude * 3.6f; } }

        /// Solve launch velocity from release point to bounce at target with given speed (flat-ish trajectory).
        public static Vector3 SolveToBounce(Vector3 from, Vector3 bounce, float speedMs)
        {
            if (!(speedMs > 1f)) speedMs = 30f;
            Vector3 d = bounce - from; float dist = new Vector2(d.x, d.z).magnitude;
            float t = Mathf.Max(0.15f, dist / speedMs);
            Vector3 v = new Vector3(d.x / t, 0f, d.z / t);
            v.y = (d.y - 0.5f * Gravity * t * t) / t;
            return v;
        }
    }
}
