Shader "NoteBuddy/Painted"
{
    Properties
    {
        _MainTex ("Illustration", 2D) = "white" {}
        _Tint ("Paint", Color) = (1,1,1,1)
        _Cutoff ("Cutout", Float) = -1
        _SrcBlend ("Source blend", Float) = 1
        _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            sampler2D _MainTex;
            half4 _Tint;
            half _Cutoff;
            struct interpolators
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 paint : COLOR;
                SHADOW_COORDS(2)
            };
            interpolators vert(appdata_full v)
            {
                interpolators o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.paint = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.paint.rgb = GammaToLinearSpace(o.paint.rgb);
                #endif
                TRANSFER_SHADOW(o);
                return o;
            }
            half4 frag(interpolators i) : SV_Target
            {
                half4 albedo = tex2D(_MainTex, i.uv) * i.paint * _Tint;
                clip(albedo.a - _Cutoff);
                half3 n = normalize(i.normal);
                half sky = saturate(n.y * .5h + .5h);
                half3 ambient = lerp(half3(.44h,.42h,.42h),half3(.69h,.69h,.65h),sky);
                half sun = saturate(dot(n, _WorldSpaceLightPos0.xyz)) * SHADOW_ATTENUATION(i);
                return half4(albedo.rgb * (ambient + sun * _LightColor0.rgb * .55h),albedo.a);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct interpolators { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };
            sampler2D _MainTex;
            float _Cutoff;
            interpolators vert(appdata_base v)
            {
                interpolators o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.uv = v.texcoord.xy;
                return o;
            }
            float4 frag(interpolators i) : SV_Target
            {
                clip(tex2D(_MainTex,i.uv).a - _Cutoff);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
