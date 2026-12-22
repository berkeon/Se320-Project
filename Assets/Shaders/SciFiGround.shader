// Dark metal floor with a faint glowing panel grid. Everything is calculated from the world position,
// so it needs no texture and the lines have the same size on every object that uses it.
Shader "SciFi/GroundGrid"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.06, 0.08, 0.12, 1)
        _LineColor ("Line Color", Color) = (0.10, 0.55, 0.85, 1)
        _GridSize ("Panel Size", Float) = 2
        _LineWidth ("Line Width (pixels)", Float) = 1.2
        _LineGlow ("Line Glow", Float) = 0.9
        _MajorEvery ("Major Line Every", Float) = 4
        _Metallic ("Metallic", Range(0,1)) = 0.6
        _Glossiness ("Smoothness", Range(0,1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _BaseColor;
        fixed4 _LineColor;
        float _GridSize;
        float _LineWidth;
        float _LineGlow;
        float _MajorEvery;
        half _Metallic;
        half _Glossiness;

        struct Input
        {
            float3 worldPos;
        };

        float Hash(float2 p)
        {
            return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
        }

        float GridMask(float2 coord, float width)
        {
            float2 d = abs(frac(coord - 0.5) - 0.5) / max(fwidth(coord), 0.0001);
            float edgeDist = min(d.x, d.y);
            return 1.0 - saturate(edgeDist / width);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 g = IN.worldPos.xz / _GridSize;
            float2 cell = floor(g);

            // Every panel is a little lighter or darker, which breaks up the flat look.
            float shade = 0.75 + 0.5 * Hash(cell);
            float minor = GridMask(g, _LineWidth);
            float major = GridMask(g / _MajorEvery, _LineWidth * 1.6);

            o.Albedo = _BaseColor.rgb * shade;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = _LineColor.rgb * (minor * 0.35 + major * 0.9) * _LineGlow;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
