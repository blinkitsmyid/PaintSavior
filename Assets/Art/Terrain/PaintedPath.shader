Shader "Colourfur/Terrain/Painted Path Tile"
{
    Properties
    {
        _GrassTile ("Field grass pattern", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _GrassTile;

            half4 frag(v2f_img i) : SV_Target
            {
                half4 grass = tex2D(_GrassTile, i.uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                    grass.rgb = LinearToGammaSpace(grass.rgb);
                #endif
                // Keep the field tile's brush marks, shifting its base green to warm ochre.
                half3 ochre = saturate(grass.rgb + float3(35, -50, -4) / 255.0);
                #ifndef UNITY_COLORSPACE_GAMMA
                    ochre = GammaToLinearSpace(ochre);
                #endif
                return half4(ochre, grass.a);
            }
            ENDCG
        }
    }
}
