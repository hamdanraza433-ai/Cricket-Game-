using UnityEngine;

namespace TestCricket.Presentation
{
    /// v2.0.0 central graphics config for the 6-system upgrade.
    /// One source of truth, driven by QualityManager tiers (Low/Medium/
    /// High/Ultra). Default Medium = mobile-safe 60 FPS target.
    public static class GraphicsConfig
    {
        public struct Values
        {
            public int InstancedCrowd;      // GPU-instanced spectators
            public int InstancedGrass;      // GPU-instanced grass tufts
            public int InstancedFlags;      // GPU-instanced boundary flags
            public bool VolumetricShafts;   // floodlight/sun light cones
            public float VolumetricIntensity;
            public bool DepthOfField;       // cinematic bokeh focus
            public bool MotionBlur;
            public float BloomIntensity;
            public float PlayerDetailDistance; // v2.1.0 anatomy/kit detail LOD
        }

        public static int Tier { get; private set; } = 1; // Medium default
        public static Values Current { get; private set; } = ForTier(1);

        public static Values ForTier(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 3))
            {
                case 0: return new Values { InstancedCrowd = 700, InstancedGrass = 0,
                    InstancedFlags = 24, VolumetricShafts = false, VolumetricIntensity = 0f,
                    DepthOfField = false, MotionBlur = false, BloomIntensity = 0f, PlayerDetailDistance = 17f };
                case 2: return new Values { InstancedCrowd = 5200, InstancedGrass = 6000,
                    InstancedFlags = 96, VolumetricShafts = true, VolumetricIntensity = 1f,
                    DepthOfField = true, MotionBlur = true, BloomIntensity = 0.38f, PlayerDetailDistance = 38f };
                case 3: return new Values { InstancedCrowd = 8000, InstancedGrass = 10000,
                    InstancedFlags = 128, VolumetricShafts = true, VolumetricIntensity = 1.15f,
                    DepthOfField = true, MotionBlur = true, BloomIntensity = 0.42f, PlayerDetailDistance = 50f };
                default: return new Values { InstancedCrowd = 2600, InstancedGrass = 2500,
                    InstancedFlags = 64, VolumetricShafts = true, VolumetricIntensity = 0.7f,
                    DepthOfField = true, MotionBlur = false, BloomIntensity = 0.32f, PlayerDetailDistance = 26f };
            }
        }

        public static void ApplyTier(int tier)
        {
            Tier = Mathf.Clamp(tier, 0, 3);
            Current = ForTier(Tier);
            InstancedEnvironment.ApplyConfig();
            VolumetricLighting.ApplyConfig();
        }
    }
}
