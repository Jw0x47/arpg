Shader "Ashenfall/Halo"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Blend One One
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                half3 color : COLOR;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                // Expand around each light in view space. Depth-test against walls and
                // fade at close range so walking through a pad never blinds the player.
                float3 eye = UnityObjectToViewPos(v.vertex);
                float depth = -eye.z;
                eye.xy += v.texcoord.xy * v.texcoord.z;
                o.pos = mul(UNITY_MATRIX_P, float4(eye, 1));
                o.uv = v.texcoord.xy;
                o.color = v.color.rgb * saturate(depth - .5) * saturate(1 - depth / 46);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half r = dot(i.uv, i.uv);
                half falloff = saturate(1-r);
                return half4(i.color * falloff * falloff / (1 + 6*r), 0);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
