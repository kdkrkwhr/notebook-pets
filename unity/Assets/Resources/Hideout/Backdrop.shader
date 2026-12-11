Shader "NoteBuddy/Backdrop"
{
    Properties
    {
        _Paper ("Paper center (sRGB)", Vector) = (.98,.95,.86,1)
        _Page ("Paper edge (sRGB)", Vector) = (.83,.82,.73,1)
        _Grid ("Paper ruling (sRGB)", Vector) = (.79,.76,.66,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Paper, _Page, _Grid;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vertex(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                #endif
                half t = saturate(length((uv-float2(.39,.69))*float2(1.1,.85)));
                float2 cell = i.positionWS.xz;
                float2 rule = abs(frac(cell + .5) - .5) / max(fwidth(cell), .0001);
                half ruling = 1.h - saturate(min(rule.x,rule.y));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 color = lerp(_Paper.rgb,_Page.rgb,t);
                color = lerp(color,_Grid.rgb,ruling * .40h) * lerp(.83h,1.h,sun.shadowAttenuation);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = SRGBToLinear(color);
                #endif
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
