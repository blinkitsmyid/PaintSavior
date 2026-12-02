Shader "Colourfur/Pond Morning Haze"
{
    Properties { _Tint ("Honey glow", Color) = (1, 0.80, 0.46, 1) }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                float3 centerVS = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                float diameter = length(TransformObjectToWorldDir(float3(1,0,0), false));
                o.positionCS = TransformWViewToHClip(centerVS + float3(vertex.xy * diameter, 0));
                o.uv = 2 * vertex.xy;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                return half4(_Tint.rgb * (0.26 * exp(-32 * r2)), 0);
            }
            ENDHLSL
        }
    }
}
