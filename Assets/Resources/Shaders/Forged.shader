Shader "Ashenfall/Forged"
{
    Properties
    {
        _MainTex ("Grain", 2D) = "white" {}
        _BumpMap ("Normals", 2D) = "bump" {}
        _Edge ("Bevel", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile __ VERTEXLIGHT_ON
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D _MainTex, _BumpMap;
            half _Edge;
            struct v2f {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tangent : TEXCOORD2;
                half3 binormal : TEXCOORD3;
                half3 view : TEXCOORD4;
                half3 ambient : TEXCOORD5;
                half4 tint : COLOR;
                UNITY_FOG_COORDS(6)
            };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.view = UnityWorldSpaceViewDir(world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = UnityObjectToWorldDir(v.tangent.xyz);
                o.binormal = cross(o.normal,o.tangent) * v.tangent.w * unity_WorldTransformParams.w;
                o.ambient = max(0,ShadeSH9(half4(o.normal,1)));
                #ifdef VERTEXLIGHT_ON
                o.ambient += Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,
                    unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,
                    unity_LightColor[3].rgb,unity_4LightAtten0,world,o.normal);
                #endif
                o.uv = v.texcoord.xy * 2.4;
                o.tint = v.color;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half2 slope = tex2D(_BumpMap,i.uv).xy*2-1;
                half3 n = normalize(i.normal + i.tangent*slope.x + i.binormal*slope.y);
                half3 v = normalize(i.view);
                half rim = 1-saturate(dot(n,v));
                half key = saturate(dot(n,half3(.42,.78,.46)));
                half3 lit = half3(.46,.48,.56) + key * half3(.45,.39,.33)
                    + min(.48,i.ambient) + .58*_LightColor0.rgb*saturate(dot(n,_WorldSpaceLightPos0.xyz));
                half3 baseColor = i.tint.rgb * tex2D(_MainTex,i.uv).rgb;
                half3 c = baseColor*(lit + _Edge*.32) + rim*rim*half3(.13,.19,.23);
                c = lerp(c,i.tint.rgb*1.55+.09,i.tint.a);
                half4 result = half4(c,1);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Standard"
}
