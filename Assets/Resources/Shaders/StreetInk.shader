Shader "Ashenfall/StreetInk"
{
    Properties { _MainTex("Typeface",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR0; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                o.color.a *= saturate((44-o.pos.w)*.1);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                return half4(i.color.rgb,i.color.a*tex2D(_MainTex,i.uv).a);
            }
            ENDCG
        }
    }
}
