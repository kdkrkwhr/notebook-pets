Shader "NoteBuddy/Pet Contact Shadow"
{
    Properties
    {
        _Color ("Shadow color", Color) = (.22,.16,.12,.36)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            struct Interpolators
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Interpolators vert(appdata_base v)
            {
                Interpolators o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }
            fixed4 frag(Interpolators i) : SV_Target
            {
                half fade = 1 - smoothstep(0, 1, length(i.uv));
                return fixed4(_Color.rgb, _Color.a * fade);
            }
            ENDCG
        }
    }
}
