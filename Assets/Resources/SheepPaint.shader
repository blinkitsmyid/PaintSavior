Shader "Game/Paint/SheepPaint"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.8, 0.8, 0.8, 1)
        _PaintBlobMask ("Paint Blob Mask", 2D) = "white" {}
        _PaintCoverageTexture ("Paint Coverage Texture", 2D) = "black" {}
        _PaintSpreadTexture ("Paint Spread Texture", 2D) = "black" {}
        _PaintSpreadProgress ("Paint Spread Progress", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.25

        _LeftColor ("Left Color", Color) = (1, 1, 1, 1)
        _RightColor ("Right Color", Color) = (1, 1, 1, 1)
        _BackColor ("Back Color", Color) = (1, 1, 1, 1)
        _TailColor ("Tail Color", Color) = (1, 1, 1, 1)

        _LeftProgress ("Left Progress", Range(0,1)) = 0
        _RightProgress ("Right Progress", Range(0,1)) = 0
        _BackProgress ("Back Progress", Range(0,1)) = 0
        _TailProgress ("Tail Progress", Range(0,1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "RenderPipeline"="UniversalPipeline"
            "UniversalMaterialType"="SimpleLit"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 paintUV : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 paintUV : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)

                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _PaintSpreadProgress;
                float _Smoothness;

                float4 _LeftColor;
                float4 _RightColor;
                float4 _BackColor;
                float4 _TailColor;

                float _LeftProgress;
                float _RightProgress;
                float _BackProgress;
                float _TailProgress;

            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_PaintBlobMask);
            SAMPLER(sampler_PaintBlobMask);

            TEXTURE2D(_PaintCoverageTexture);
            SAMPLER(sampler_PaintCoverageTexture);

            TEXTURE2D(_PaintSpreadTexture);
            SAMPLER(sampler_PaintSpreadTexture);

            Varyings vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(input.normalOS);

                output.positionCS =
                    positionInputs.positionCS;

                output.positionWS =
                    positionInputs.positionWS;

                output.normalWS =
                    NormalizeNormalPerVertex(
                        normalInputs.normalWS
                    );

                output.uv =
                    input.uv;

                output.paintUV =
                    input.paintUV;

                return output;
            }

            half4 frag(Varyings input)
                : SV_Target
            {
                float2 baseUV =
                    input.uv * _BaseMap_ST.xy +
                    _BaseMap_ST.zw;

                half3 albedo =
                    SAMPLE_TEXTURE2D(
                        _BaseMap,
                        sampler_BaseMap,
                        baseUV
                    ).rgb * _BaseColor.rgb;

                float4 paintCoverage =
                    SAMPLE_TEXTURE2D(
                        _PaintCoverageTexture,
                        sampler_PaintCoverageTexture,
                        input.paintUV
                    );

                albedo =
                    lerp(
                        albedo,
                        paintCoverage.rgb,
                        saturate(paintCoverage.a)
                    );

                float4 paintSpread =
                    SAMPLE_TEXTURE2D(
                        _PaintSpreadTexture,
                        sampler_PaintSpreadTexture,
                        input.paintUV
                    );

                albedo =
                    lerp(
                        albedo,
                        paintSpread.rgb,
                        saturate(_PaintSpreadProgress) *
                        saturate(paintSpread.a)
                    );

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS =
                    NormalizeNormalPerPixel(
                        input.normalWS
                    );
                inputData.viewDirectionWS =
                    SafeNormalize(
                        GetWorldSpaceViewDir(
                            input.positionWS
                        )
                    );
                inputData.shadowCoord =
                    TransformWorldToShadowCoord(
                        input.positionWS
                    );
                inputData.fogCoord =
                    ComputeFogFactor(
                        input.positionCS.z
                    );
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI =
                    SampleSH(
                        inputData.normalWS
                    );
                inputData.normalizedScreenSpaceUV =
                    GetNormalizedScreenSpaceUV(
                        input.positionCS
                    );
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.specular = half3(0.04, 0.04, 0.04);
                surfaceData.metallic = 0;
                surfaceData.smoothness = saturate(_Smoothness);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;
                surfaceData.clearCoatMask = 0;
                surfaceData.clearCoatSmoothness = 1;

                half4 color =
                    UniversalFragmentBlinnPhong(
                        inputData,
                        surfaceData
                    );

                color.rgb = MixFog(
                    color.rgb,
                    inputData.fogCoord
                );

                return color;
            }

            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
