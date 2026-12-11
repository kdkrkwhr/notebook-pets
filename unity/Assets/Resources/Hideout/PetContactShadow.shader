Shader "NoteBuddy/Pet Contact Shadow"
{
    Properties { [MainColor] _Color ("Shadow color", Color) = (.22,.16,.12,.36) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vertex(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target
            {
                half fade = 1 - smoothstep(0, 1, length(i.uv));
                return half4(_Color.rgb, _Color.a * fade);
            }
            ENDHLSL
        }
    }
}
