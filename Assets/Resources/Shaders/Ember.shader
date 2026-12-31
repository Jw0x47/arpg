Shader "Ashenfall/Ember"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        Cull Off Lighting Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct varyings { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            varyings vert(appdata_full v)
            {
                varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = 2*v.texcoord.xy - 1;
                return o;
            }
            half4 frag(varyings i) : SV_Target
            {
                half r = dot(i.uv,i.uv);
                half halo = saturate(1-r);
                half core = saturate(1-4*(abs(i.uv.x)+abs(i.uv.y)));
                return half4(i.color.rgb+core,i.color.a*(halo*halo*.56+core));
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
