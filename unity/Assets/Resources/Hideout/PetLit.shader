Shader "NoteBuddy/Pet Lit"
{
    Properties
    {
        [MainColor] _BaseColor ("Recipe color", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .20
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        fixed4 _BaseColor;
        half _Smoothness;
        struct Input { float3 worldNormal; };

        void surf(Input input, inout SurfaceOutputStandard surface)
        {
            surface.Albedo = _BaseColor.rgb;
            surface.Metallic = 0;
            surface.Smoothness = _Smoothness;
            surface.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
