Shader "Colourfur/Meadow Scale Grass"
{
    Properties
    {
        _Green ("Meadow green", Color) = (0.36, 0.53, 0.12, 1)
        _Sunlit ("Yellow-green tips", Color) = (0.76, 0.79, 0.25, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Green;
                half4 _Sunlit;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 tintAndFog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float2 center = TransformObjectToWorld(float3(0,0,0)).xz;
                float patch = 0.5 + 0.25*sin(dot(center,float2(0.61,0.27))) + 0.25*sin(dot(center,float2(-0.2,0.73)));
                half warmth = saturate(0.72*patch + 0.21*v.color.r + 0.22*v.color.g - 0.13);
                half3 tint = lerp(_Green.rgb, _Sunlit.rgb, warmth);
                tint *= (0.82 + 0.20*v.color.r) * (0.88 + 0.18*v.color.b);
                o.tintAndFog = half4(tint, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 shadow = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light sun = GetMainLight(shadow);
                half3 light = SampleSH(half3(0,1,0)) + sun.color * saturate(sun.direction.y) * sun.shadowAttenuation;
                return half4(MixFog(i.tintAndFog.rgb * light, i.tintAndFog.a), 1);
            }
            ENDHLSL
        }
    }
}
