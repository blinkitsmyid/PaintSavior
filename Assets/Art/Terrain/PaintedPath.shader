Shader "Colourfur/Terrain/Painted Path Tile"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            // Wrap cell IDs so all motifs continue across the tile boundary.
            float seed(float x, float y, float period, float salt)
            {
                x -= period * floor(x / period);
                y -= period * floor(y / period);
                float h = fmod(x * 127 + y * 311 + salt * 59, 997);
                return frac(h * h / 997.0);
            }

            float wash(float u, float v, float period)
            {
                float x = floor(u * period);
                float y = floor(v * period);
                float a = smoothstep(0, 1, frac(u * period));
                float b = smoothstep(0, 1, frac(v * period));
                return lerp(lerp(seed(x,y,period,2), seed(x+1,y,period,2), a),
                            lerp(seed(x,y+1,period,2), seed(x+1,y+1,period,2), a), b);
            }

            float3 pathColor(float u, float v)
            {
                float tone = wash(u,v,4) * 0.72 + wash(u,v,11) * 0.28;
                float3 soil = lerp(float3(0.88,0.60,0.35), float3(1.0,0.79,0.51), tone);

                float cx = floor(u*15), cy = floor(v*15);
                float x = frac(u*15) - 0.5, y = frac(v*15) - 0.5;
                y += (seed(cx,cy,15,7)-0.5)*x*0.65;
                float dab = abs(x)*2.8 + abs(y)*8;
                soil = lerp(soil, float3(0.79,0.52,0.32),
                    (1-smoothstep(0.64,1,dab))*seed(cx,cy,15,3)*0.44);

                cx = floor(u*6); cy = floor(v*6);
                float size = lerp(0.11,0.25,seed(cx,cy,6,5));
                x = (frac(u*6)-0.5-(seed(cx,cy,6,8)-0.5)*0.32)/size;
                y = (frac(v*6)-0.5-(seed(cx,cy,6,9)-0.5)*0.32)/(size*0.68);
                x += y*(seed(cx,cy,6,10)-0.5)*0.46;
                float visible = step(0.60,seed(cx,cy,6,1));
                float shadow = (x+0.12)*(x+0.12) + (y+0.45)*(y+0.45);
                soil = lerp(soil, float3(0.65,0.43,0.30),
                    visible*(1-smoothstep(0.65,1.48,shadow))*0.53);
                float edge = max(max(abs(x)*0.92,abs(y)), abs(x)*0.72+abs(y)*0.68);
                float3 stone = lerp(float3(0.65,0.51,0.46), float3(0.82,0.67,0.58),
                    smoothstep(-0.02,0.05,y-0.28*x));
                stone = lerp(stone,float3(0.59,0.46,0.43),0.65*step(0.59,x+0.27*y));
                return lerp(soil,stone,visible*(1-smoothstep(0.93,1.02,edge)));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 color = pathColor(i.uv.x, i.uv.y);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return fixed4(color,1);
            }
            ENDCG
        }
    }
}
