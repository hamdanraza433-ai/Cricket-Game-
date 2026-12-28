Shader "TestCricket/VolumetricCone"
{
    // v2.0.0 fake volumetric light shaft: additive cone, fresnel edge
    // fade + vertical gradient + animated dust shimmer. No textures.
    Properties
    {
        _Color ("Color", Color) = (1.0, 0.92, 0.72, 0.16)
        _Intensity ("Intensity", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
        Pass
        {
            Name "Volumetric"
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;
            float _Intensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 posWS : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.posWS = posWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float fres = abs(dot(n, v));
                float edge = pow(fres, 1.6);                 // soft silhouette
                float grad = smoothstep(0.0, 0.35, IN.uv.y) * (1.0 - IN.uv.y * 0.55);
                float dust = 0.85 + 0.15 * sin(IN.posWS.x * 2.1 + _Time.y * 0.7)
                                   * sin(IN.posWS.y * 1.7 - _Time.y * 0.5);
                float a = _Color.a * _Intensity * edge * grad * dust;
                return half4(_Color.rgb * a, 0.0); // alpha 0: additive colour only, post-safe
            }
            ENDHLSL
        }
    }
    FallBack Off
}
