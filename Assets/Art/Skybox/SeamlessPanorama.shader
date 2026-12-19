Shader "Colourfur/Skybox/Seamless Panorama"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama", 2D) = "grey" {}
        _Tint ("Tint", Color) = (0.5, 0.5, 0.5, 1)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 _MainTex_HDR, _Tint;
            half _Exposure;
            float _Rotation;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.direction = vertex.xyz;
                float s, c;
                sincos(radians(_Rotation), s, c);
                vertex.xz = mul(float2x2(c, -s, s, c), vertex.xz);
                o.position = UnityObjectToClipPos(vertex);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                // Longitude is undefined exactly at the poles.
                float longitude = atan2(d.z, dot(d.xz, d.xz) > 1e-10 ? d.x : 1.0);
                float2 uv = float2(0.5 - longitude / (2.0 * UNITY_PI),
                                   0.5 + asin(clamp(d.y, -1.0, 1.0)) / UNITY_PI);
                // Longitude wraps once. Use the shortest distance for mip selection.
                float2 dx = ddx(uv);
                float2 dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half4 sky = tex2Dgrad(_MainTex, uv, dx, dy);

                // Match the two borders over the last few texels of the panorama.
                float edge = min(uv.x, 1.0 - uv.x);
                float width = 6.0 * _MainTex_TexelSize.x;
                if (edge < width)
                {
                    half4 opposite = tex2Dgrad(_MainTex, float2(1.0 - uv.x, uv.y), dx, dy);
                    sky = lerp(sky, opposite, 0.5 * (1.0 - smoothstep(0.0, width, edge)));
                }
                // Project a clear patch of the same sky onto the zenith without
                // squeezing all longitudes into one pixel. Keep the 2:1 aspect.
                float2 topUV = float2(0.49, 0.90) + d.xz * float2(0.09, 0.18);
                float2 topDx = ddx(topUV);
                float2 topDy = ddy(topUV);
                if (d.y > 0.86)
                {
                    half4 top = tex2Dgrad(_MainTex, topUV, topDx, topDy);
                    sky = lerp(sky, top, smoothstep(0.86, 0.97, d.y));
                }
                half3 color = DecodeHDR(sky, _MainTex_HDR);
                return half4(color * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
}
