Shader "NoteBuddy/Painted"
{
    Properties
    {
        [MainTexture] _MainTex ("Illustration", 2D) = "white" {}
        _Tint ("Paint", Color) = (1,1,1,1)
        _Cutoff ("Cutout", Float) = -1
        _SrcBlend ("Source blend", Float) = 1
        _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Cutoff;
            float4 _RoundPane, _WindowRay, _WindowLight, _ReadingLamp, _WritingLamp;
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 paint : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2; half4 paint : COLOR; };
        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv;
            output.paint = input.paint;
            #ifndef UNITY_COLORSPACE_GAMMA
                output.paint.rgb = SRGBToLinear(output.paint.rgb);
            #endif
            return output;
        }
        half4 Paint(Varyings input)
        {
            half4 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.paint * _Tint;
            clip(albedo.a - _Cutoff);
            return albedo;
        }
        ENDHLSL
        Pass
        {
            Name "Paint"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_local_fragment _ WORKSHOP_LIGHT
            #include "WorkshopLight.hlsl"
            half4 Fragment(Varyings input) : SV_Target
            {
                half4 albedo = Paint(input);
                half3 n = normalize(input.normalWS);
                half sky = saturate(n.y * .5h + .5h);
                half3 light = lerp(half3(.44h,.42h,.42h), half3(.69h,.69h,.65h), sky);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                light += saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.color * .55h;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint i = 0; i < count; ++i)
                    {
                        Light lamp = GetAdditionalLight(i, input.positionWS);
                        light += lamp.color * lamp.distanceAttenuation * saturate(dot(n,lamp.direction)) * .3h;
                    }
                #endif
                return half4(WorkshopLight(input.positionWS, n, albedo.rgb, light, half2(0, 0)), albedo.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "BuddyShadowPosition.hlsl"
            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = Vertex(input);
                output.positionCS = BuddyShadowPosition(input.positionOS, input.normalOS);
                return output;
            }
            half4 ShadowFragment(Varyings input) : SV_Target { Paint(input); return 0; }
            ENDHLSL
        }
    }
}
