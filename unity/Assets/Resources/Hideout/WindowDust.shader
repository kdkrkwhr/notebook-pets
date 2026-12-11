Shader "NoteBuddy/Window Dust"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ColorMask RGB
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex DustVertex
            #pragma fragment DustFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings DustVertex(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS);
                o.uv = a.uv - .5;
                o.color = a.color;
                return o;
            }
            half4 DustFragment(Varyings i) : SV_Target
            {
                half alpha = 1.h - smoothstep(.05h, .49h, length(i.uv));
                return half4(i.color.rgb * 1.22h, i.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
