Shader "Ashenfall/Harvest"
{
    Properties
    {
        _Color ("Palette color", Color) = (1,1,1,1)
        _Surface ("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            half4 _Color;
            float _Surface;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                SHADOW_COORDS(2)
            };

            Varyings Vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o)
                return o;
            }

            float grain(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.103,.141,.097));
                q += dot(q,q.yzx+33.3);
                return frac((q.x+q.y)*q.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normal);
                float3 p = input.world;
                float2 uv = abs(n.y)>.7 ? p.xz : float2(abs(n.x)>.6?p.z:p.x,p.y);
                half3 paint = _Color.rgb * (.958 + grain(floor(uv*28))*.075);
                if (_Surface==1 || _Surface==3 || _Surface==4)
                {
                    float2 tile = uv * (_Surface==1?float2(1.05,1.57):float2(1.46,2.67));
                    if (_Surface==3) tile = float2((abs(n.x)>abs(n.z)?p.z:p.x)*2.27,p.y*5.22);
                    tile.x += frac(floor(tile.y)*.5);
                    float2 margin = min(frac(tile), 1-frac(tile));
                    float seam = min(margin.x,margin.y);
                    half mortar = 1-smoothstep(.003,.027+fwidth(seam)*.75,seam);
                    paint *= .92 + grain(floor(tile))*.145 - mortar*(_Surface==4?.13:.27);
                }
                if (_Surface==2)
                {
                    float band = uv.x*39 + sin(uv.y*3.5+sin(uv.x*8));
                    paint *= .91 + .08*sin(band) + .04*sin(band*1.6);
                }
                if (_Surface==5)
                {
                    float ripple = sin(p.z*4+sin(p.x*3)+_Time.y) + sin(p.z*7-p.x*4-_Time.y);
                    paint += half3(.13,.2,.17)*smoothstep(1.25,2,ripple);
                }
                if (_Surface==7)
                    paint *= .89 + .16*grain(floor(uv*6)) + .07*sin(uv.x*.83)*cos(uv.y*1.63);
                half shade = SHADOW_ATTENUATION(input);
                half sun = saturate(dot(n,_WorldSpaceLightPos0.xyz));
                half3 fill = half3(.49,.52,.58) + .105*n.y;
                half3 color = paint*(fill + _LightColor0.rgb*sun*shade*.66);
                if (_Surface==6) color = paint*1.25+.075;
                float3 view = UnityWorldSpaceViewDir(p);
                float visibility = exp2(-unity_FogParams.x*unity_FogParams.x*dot(view,view));
                return half4(lerp(unity_FogColor.rgb,color,visibility),1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Standard"
}
