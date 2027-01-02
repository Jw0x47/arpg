Shader "Ashenfall/HarvestSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "DisableBatching"="True" }
        Cull Front ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityWorldToClipPos(_WorldSpaceCameraPos + v.vertex.xyz*32);
                o.dir = v.vertex.xyz;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float sky = saturate(d.y * 1.4);
                float3 col = lerp(float3(.89,.89,.79), float3(.25,.62,.93), sqrt(sky));
                float sun = saturate(dot(d, normalize(float3(.51,.69,-.53))));
                col += float3(1,.79,.41) * (.23*pow(sun,12) + .72*pow(sun,270));
                float2 p = d.xz/max(.16,d.y);
                float wisp = sin(p.x*4 + sin(p.y*2)) + sin(p.y*5-p.x*.8) + .3*sin(p.x*11+p.y*13);
                col = lerp(col, float3(.98,.95,.87),smoothstep(1.25,1.96,wisp)*.53*saturate((d.y-.08)*5));
                float ridge = .046 + .036*sin(d.x*31+d.z*17) + .022*sin(d.z*47-d.x*15);
                col = lerp(float3(.53,.69,.78),col,smoothstep(ridge-.004,ridge+.004,d.y));
                return half4(col,1);
            }
            ENDCG
        }
    }
}
