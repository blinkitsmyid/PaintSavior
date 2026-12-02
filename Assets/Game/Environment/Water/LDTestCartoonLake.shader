Shader "Colourfur/Stylized Lake Water"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.12, 0.51, 0.54, 1)
        _ShallowColor ("Shallow Water", Color) = (0.34, 0.72, 0.66, 1)
        _FoamColor ("Shore Foam", Color) = (0.9, 0.97, 0.95, 1)
        [NoScaleOffset] _SkyPanorama ("Reflected Sky", 2D) = "gray" {}
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.38
        _Opacity ("Opacity", Range(0.5, 1)) = 0.94
        _WaveAmplitude ("Wave Height", Range(0, 0.2)) = 0.023
        _WaveFrequency ("Wave Frequency", Range(0.02, 1)) = 0.24
        _WaveSpeed ("Wave Speed", Range(0, 2)) = 0.35
        _FoamWidth ("Foam Width", Range(0.01, 0.2)) = 0.017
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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_SkyPanorama);
            SAMPLER(sampler_SkyPanorama);

            CBUFFER_START(UnityPerMaterial)
                float4 _PondLightPosition;
                half4 _PondLightRadiance;
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float _ReflectionStrength;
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

            // Compare the reflected ray with the opaque scene in camera space.
            float DepthGap(float3 pointWS, out float2 uv)
            {
                float4 clip = TransformWorldToHClip(pointWS);
                float4 screen = ComputeScreenPos(clip);
                uv = screen.xy / max(screen.w, 0.0001);
                float raw = SampleSceneDepth(saturate(uv));
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                #endif
                float3 surface = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                return TransformWorldToView(surface).z - TransformWorldToView(pointWS).z;
            }

            half3 ReflectedScene(float3 origin, float3 direction)
            {
                float2 skyUV = float2(0.5 - atan2(direction.z, direction.x) / TWO_PI,
                                      0.5 + asin(clamp(direction.y, -1.0, 1.0)) / PI);
                half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyPanorama, sampler_SkyPanorama, skyUV, 1).rgb;
                float lastDistance = 0;
                float distanceAlongRay = 0.35;
                [loop] for (int i = 0; i < 24; ++i)
                {
                    float2 uv;
                    float gap = DepthGap(origin + direction * distanceAlongRay, uv);
                    if (any(uv <= 0) || any(uv >= 1)) break;
                    if (gap >= 0)
                    {
                        float hi = distanceAlongRay;
                        float lo = lastDistance;
                        [unroll] for (int j = 0; j < 4; ++j)
                        {
                            float mid = (hi + lo) * 0.5;
                            if (DepthGap(origin + direction * mid, uv) >= 0) hi = mid;
                            else lo = mid;
                        }
                        gap = DepthGap(origin + direction * hi, uv);
                        float2 edge = min(uv, 1 - uv);
                        float confidence = saturate(min(edge.x, edge.y) * 16)
                                         * (1 - smoothstep(0.25, 1.5, abs(gap)));
                        return lerp(sky, SampleSceneColor(uv), confidence);
                    }
                    lastDistance = distanceAlongRay;
                    distanceAlongRay = distanceAlongRay * 1.17 + 0.4;
                }
                return sky;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _WaveSpeed;
                float radius = input.uv.x;
                float angle = input.uv.y * 6.2831853;
                float radialNoise = sin(angle * 7.0 + time * 0.22) * 0.018
                                  + sin(angle * 13.0 - time * 0.15) * 0.012;
                float depthBlend = smoothstep(0.02, 0.82, radius);
                float2 p = input.positionWS.xz * _WaveFrequency;
                float broad = sin(dot(p, float2(1.9, 3.4)) + time);
                float fine = sin(dot(p, float2(-2.1, 6.7)) - time * 1.4 + broad * 0.6);
                float3 normal = normalize(float3(broad * 0.7 + fine * 0.4, 1 / max(_WaveAmplitude, 0.0001), fine));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 direction = reflect(-view, normal);
                float grazing = 1 - saturate(dot(normal, view));
                half3 reflection = ReflectedScene(input.positionWS + float3(0, 0.08, 0), direction);
                half3 waterColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, depthBlend);
                waterColor *= 1 + fine * 0.015;
                waterColor = lerp(waterColor, reflection, _ReflectionStrength * (0.35 + 0.65 * grazing * grazing));
                float3 toSource = _PondLightPosition.xyz - input.positionWS;
                float dist2 = max(dot(toSource, toSource), 0.001);
                float3 lightDir = toSource * rsqrt(dist2);
                float alignment = saturate(dot(direction, lightDir));
                float glow = exp2(-max(0, 1 - alignment) * 0.42 * min(dist2, 650));
                float pool = saturate(1 - sqrt(dist2) / max(_PondLightPosition.w, 0.01));
                waterColor += _PondLightRadiance.rgb * (0.075 * glow * (0.8 + 0.2 * fine) + 0.011 * pool * pool);

                float foamStart = 1.0 - _FoamWidth + radialNoise;
                float foam = smoothstep(foamStart, foamStart + 0.026, radius);
                waterColor = lerp(waterColor, _FoamColor.rgb, foam * 0.22);
                float alpha = lerp(_Opacity, 1.0, foam);
                return half4(waterColor, alpha);
            }
            ENDHLSL
        }
    }
}
