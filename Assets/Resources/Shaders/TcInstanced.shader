Shader "TestCricket/Instanced"
{
    // v2.0.0 GPU-instanced crowd/grass/flags: per-instance colour,
    // vertex idle animation (cheer bounce / wind sway) driven by
    // _WaveAmp/_WaveSpeed/_SwayAmp, simple lambert + fog. Self-contained.
    Properties
    {
        _WaveAmp ("Wave Amplitude", Float) = 0.05
        _WaveSpeed ("Wave Speed", Float) = 3.0
        _SwayAmp ("Sway Amplitude", Float) = 0.0
        _CheerAmp ("Cheer Amplitude", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _WaveAmp, _WaveSpeed, _SwayAmp, _CheerAmp;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 color : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float4 col = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor);
                float phase = col.a * 39.0;
                float3 posOS = IN.positionOS.xyz;
                // Idle bounce stronger near top of the figure (posOS.y 0..1)
                float topness = saturate(posOS.y);
                float bounce = sin(_Time.y * _WaveSpeed + phase) * _WaveAmp
                             + sin(_Time.y * 7.0 + phase * 2.0) * _CheerAmp;
                posOS.y += bounce * topness;
                // Wind sway for grass/flags
                posOS.x += sin(_Time.y * 1.7 + phase + posOS.y * 2.0) * _SwayAmp * topness;
                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = float4(col.rgb, 1.0);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                Light mainLight = GetMainLight();
                float ndl = saturate(dot(normalize(IN.normalWS), mainLight.direction));
                float3 ambient = SampleSH(normalize(IN.normalWS));
                float3 col = IN.color.rgb * (ambient + mainLight.color * (0.25 + 0.75 * ndl));
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
