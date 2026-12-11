Shader "NoteBuddy/Evolution Glow"
{
    Properties { _Strength ("Glow strength", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; };
            Varyings Vertex(float3 positionOS : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.color = color;
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target { return half4(i.color.rgb * _Strength, i.color.a); }
            ENDHLSL
        }
    }
}
