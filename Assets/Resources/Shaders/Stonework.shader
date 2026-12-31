Shader "Ashenfall/Stonework"
{
    Properties
    {
        _MainTex ("World atlas", 2D) = "white" {}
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
            #pragma multi_compile __ VERTEXLIGHT_ON
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 view : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 lighting : TEXCOORD3;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.view = UnityWorldSpaceViewDir(world);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                half sun = saturate(dot(o.normal, _WorldSpaceLightPos0.xyz));
                o.lighting = max(0, ShadeSH9(half4(o.normal, 1))) + _LightColor0.rgb * sun;
                #ifdef VERTEXLIGHT_ON
                half3 fire = Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                    unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb,
                    unity_LightColor[3].rgb, unity_4LightAtten0, world, o.normal);
                o.lighting += fire / (1 + fire);
                #endif
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tile = tex2D(_MainTex, i.uv);
                // Opaque atlas alpha encodes stone (0), metal (.5) or luminous inlay (1).
                half metal = 1 - abs(2 * tile.a - 1);
                half glow = saturate(2 * tile.a - 1);
                half rim = 1 - saturate(dot(normalize(i.view), i.normal));
                half3 lit = tile.rgb * (i.lighting + .16 + metal * .16);
                lit += rim * rim * (.035 + metal * .21) * half3(.8, .9, 1);
                half3 color = lerp(lit, tile.rgb * (1.13 + i.lighting * .29) + .04, glow);
                // The world sets exponential-squared fog at runtime, after scene loading.
                float density = unity_FogParams.x;
                float visibility = exp2(-density * density * dot(i.view, i.view));
                return half4(lerp(unity_FogColor.rgb, color, visibility), 1);
            }
            ENDCG
        }
    }
    Fallback "Standard"
}
