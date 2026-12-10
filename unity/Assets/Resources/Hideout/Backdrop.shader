Shader "NoteBuddy/Backdrop"
{
    Properties { _Room ("Interior", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            half _Room;
            struct interpolators { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; SHADOW_COORDS(1) };
            interpolators vert(appdata_base v)
            {
                interpolators o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }
            half4 frag(interpolators i) : SV_Target
            {
                float2 uv = i.screen.xy/i.screen.w;
                float t = saturate(length((uv-float2(.39,.69))*float2(1.1,.85)));
                half3 center = lerp(half3(.985,.954,.865),half3(1,.949,.847),_Room);
                half3 edge = lerp(half3(.825,.822,.733),half3(.842,.784,.704),_Room);
                half3 color = lerp(center,edge,t) * lerp(.83h,1.h,SHADOW_ATTENUATION(i));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return half4(color,1);
            }
            ENDCG
        }
    }
}
