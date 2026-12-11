Shader "NoteBuddy/Illustrated wild figure"
{
    Properties
    {
        [MainTexture] _MainTex("Notebook illustration", 2D) = "white" {}
        [MainColor] _BaseColor("Paint", Color) = (1,1,1,1)
        _HitFlash("Impact flash", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Notebook paint"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _HitFlash;
            CBUFFER_END
            struct Input { float3 position : POSITION; half3 normal : NORMAL; float2 uv : TEXCOORD0; half4 coat : COLOR; };
            struct Output { float4 position : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; float2 uv : TEXCOORD2; half4 coat : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.coat = v.coat;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.coat.rgb = SRGBToLinear(o.coat.rgb);
                #endif
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half3 pigment = lerp(i.coat.rgb, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb, i.coat.a);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate(.5h + .5h * dot(normalize(i.normal), sun.direction));
                // The front already contains painted shading. The unobserved back takes more scene light.
                half value = lerp(.65h, 1.02h, diffuse) * lerp(.80h, 1.h, sun.shadowAttenuation);
                half3 lit = pigment * _BaseColor.rgb * lerp(value, 1.h, .76h * i.coat.a);
                return half4(lerp(lit, half3(1,1,1), saturate(_HitFlash)), 1);
            }
            ENDHLSL
        }
        UsePass "NoteBuddy/Buddy Toon/ShadowCaster"
    }
}
