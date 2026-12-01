Shader "Colourfur/Stylized Lake Water"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.035, 0.22, 0.38, 1)
        _ShallowColor ("Shallow Water", Color) = (0.16, 0.62, 0.74, 1)
        _FoamColor ("Shore Foam", Color) = (0.9, 0.97, 0.95, 1)
        _Opacity ("Opacity", Range(0.5, 1)) = 0.94
        _WaveAmplitude ("Wave Height", Range(0, 0.2)) = 0.055
        _WaveFrequency ("Wave Frequency", Range(0.02, 1)) = 0.24
        _WaveSpeed ("Wave Speed", Range(0, 2)) = 0.35
        _FoamWidth ("Foam Width", Range(0.01, 0.2)) = 0.085
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "StylizedWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float _Opacity;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                float _FoamWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float time = _Time.y * _WaveSpeed;
                float waveA = sin(positionWS.x * _WaveFrequency + time);
                float waveB = cos(positionWS.z * (_WaveFrequency * 0.78) - time * 0.72);
                float ripple = sin((positionWS.x + positionWS.z * 0.62) * (_WaveFrequency * 2.1) + time * 0.55);
                positionWS.y += (waveA + waveB) * (_WaveAmplitude * 0.32) + ripple * (_WaveAmplitude * 0.18);

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _WaveSpeed;
                float radius = input.uv.x;
                float angle = input.uv.y * 6.2831853;
                float radialNoise = sin(angle * 7.0 + time * 0.22) * 0.018
                                  + sin(angle * 13.0 - time * 0.15) * 0.012;
                float depthBlend = smoothstep(0.02, 0.82, radius);
                float ripple = sin((input.positionWS.x + input.positionWS.z * 0.55) * (_WaveFrequency * 2.4) + time * 0.7);
                float3 waterColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, depthBlend);
                waterColor *= 0.97 + ripple * 0.035;

                float foamStart = 1.0 - _FoamWidth + radialNoise;
                float foam = smoothstep(foamStart, foamStart + 0.026, radius);
                waterColor = lerp(waterColor, _FoamColor.rgb, foam);
                float alpha = lerp(_Opacity, 1.0, foam);
                return half4(waterColor, alpha);
            }
            ENDHLSL
        }
    }
}
