// The enemy road: dark metal with energy stripes that run along it. The stripes are diagonal in
// world space, so they look right on every straight piece of the road, whichever way it points.
Shader "SciFi/PathFlow"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.08, 0.09, 0.13, 1)
        _FlowColor ("Flow Color", Color) = (0.15, 0.7, 1, 1)
        _Frequency ("Stripe Frequency", Float) = 0.55
        _Speed ("Flow Speed", Float) = 0.6
        _Glow ("Glow", Float) = 0.7
        _Metallic ("Metallic", Range(0,1)) = 0.7
        _Glossiness ("Smoothness", Range(0,1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _BaseColor;
        fixed4 _FlowColor;
        float _Frequency;
        float _Speed;
        float _Glow;
        half _Metallic;
        half _Glossiness;

        struct Input
        {
            float3 worldPos;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float wave = frac((IN.worldPos.x + IN.worldPos.z) * _Frequency - _Time.y * _Speed);
            float stripe = smoothstep(0.0, 0.12, wave) * (1.0 - smoothstep(0.12, 0.38, wave));

            o.Albedo = _BaseColor.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = _FlowColor.rgb * (0.12 + stripe) * _Glow;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
