// MonsterChef — progressive cross-section carve for the whole-chicken mesh.
//
// The whole chicken ("dinde_Low", Standard/lambert1) is NOT hidden all-at-once on the
// first chop anymore. Instead, each chop pushes one OBJECT-SPACE clip sphere (centered on
// the revealed ChickenPart) into _ClipCenters/_ClipRadii. Fragments inside any active
// sphere have their OUTER (front-facing) surface discarded, while the BACK-facing inner
// wall is painted with _InteriorColor so the hole reads like a real cut cross-section of
// raw meat instead of an empty void.
//
// Built-in RP only (Unity 6000.3.14f1) — hand-written Surface Shader, no Shader Graph.
// Driven by SlicedIngredient.cs (Chunks mode). See shader_clip_feasibility_report.md.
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
        // AlphaTest queue: we use clip()/discard, so treat this as a cutout for sorting.
        // Cull Off so the inner (back-facing) wall of the carved hole is visible.
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" }
        Cull Off
        LOD 200

        CGPROGRAM
        // Standard PBR lighting to match the original whole-mesh look.
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;

        struct Input
        {
            float2 uv_MainTex;
            float3 objPos;          // object-space position (matches Chicken-GO local space)
            float  facing : VFACE;  // >0 front-facing, <0 back-facing
        };

        half  _Glossiness;
        half  _Metallic;
        fixed4 _Color;
        fixed4 _InteriorColor;
        half  _InteriorSmoothness;

        // Carve data — one sphere per revealed ChickenPart (max 9). Set from C#.
        // _ClipCount is a float (not int) to avoid Unity's int/float property-sheet type
        // conflict; we cast to int in the loop.
        #define MAX_CLIPS 9
        float4 _ClipCenters[MAX_CLIPS];   // .xyz = object-space center
        float  _ClipRadii[MAX_CLIPS];
        float  _ClipCount;

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // BACK faces are always the raw-meat interior. They sit hidden behind the
            // outer skin normally (occluded by the z-buffer), so they only become visible
            // through a carved hole — and when they do, they read as solid red meat
            // instead of a see-through/transparent void.
            if (IN.facing <= 0)
            {
                o.Albedo = _InteriorColor.rgb;
                o.Metallic = 0.0;
                o.Smoothness = _InteriorSmoothness;
                o.Alpha = 1.0;
                return;
            }

            // FRONT faces: is this fragment inside any carved region?
            int clipCount = (int)_ClipCount;
            bool inside = false;
            [loop]
            for (int i = 0; i < clipCount; i++)
            {
                float3 d = IN.objPos - _ClipCenters[i].xyz;
                float r = _ClipRadii[i];
                if (dot(d, d) < r * r) { inside = true; break; }
            }

            // Carved-away outer skin is removed (revealing the red interior behind it).
            if (inside) clip(-1);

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
