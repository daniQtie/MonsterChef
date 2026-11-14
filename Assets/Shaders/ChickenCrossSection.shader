// MonsterChef — progressive PLANAR cut for a whole ingredient (chicken, garlic).
//
// Each chop moves ONE object-space cut plane further into the mesh (SlicedIngredient):
// everything on the far side of the plane (dot(n, p) > d) is discarded — front AND back
// faces — so the cut-off part is really gone (no leftover shell). Back faces that remain
// (the inside of the remaining part, seen through the cut) are painted _InteriorColor, and
// SlicedIngredient adds a flat CAP mesh exactly on the plane (cross-section hull) so the
// cut face reads as solid meat with no holes — even though the model's bottom is open.
//
// Up to 4 planes (_ClipPlanes[i] = (n.xyz, d)); usually only one is active.
// Built-in RP only (Unity 6000.3.14f1) — hand-written Surface Shader.
Shader "MonsterChef/ChickenCrossSection"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.3
        _Metallic ("Metallic", Range(0,1)) = 0.0
        _InteriorColor ("Cut Interior Color", Color) = (0.55, 0.12, 0.10, 1)
        _InteriorSmoothness ("Interior Smoothness", Range(0,1)) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" }
        Cull Off
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.0

        sampler2D _MainTex;

        struct Input
        {
            float2 uv_MainTex;
            float3 objPos;
            float  facing : VFACE;
        };

        half  _Glossiness;
        half  _Metallic;
        fixed4 _Color;
        fixed4 _InteriorColor;
        half  _InteriorSmoothness;

        #define MAX_PLANES 4
        float4 _ClipPlanes[MAX_PLANES];   // xyz = object-space normal (points to the REMOVED side), w = d
        float  _ClipCount;

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int n = (int)_ClipCount;
            [loop]
            for (int i = 0; i < n; i++)
            {
                if (dot(_ClipPlanes[i].xyz, IN.objPos) > _ClipPlanes[i].w) clip(-1);   // cut-off part: gone
            }

            if (IN.facing <= 0)   // inside of the remaining part (seen through the cut)
            {
                o.Albedo = _InteriorColor.rgb * 0.8;
                o.Metallic = 0.0;
                o.Smoothness = _InteriorSmoothness;
                o.Alpha = 1.0;
                return;
            }

            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Standard"
}
