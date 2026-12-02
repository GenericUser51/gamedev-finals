// Race barrier: almost invisible. A faint shimmer up close, and a soft grid that shows round the player when they
// come within a few metres, so they can tell why they can't go further. Drawn from both sides, no depth, no shadows.
Shader "Showrunner/RaceBarrier"
{
    Properties
    {
        _Color ("Colour", Color) = (0.55, 0.85, 1, 1)
        _BaseAlpha ("Always there (alpha)", Range(0, 0.2)) = 0.018
        _NearAlpha ("Close up (alpha)", Range(0, 1)) = 0.16
        _RevealRadius ("Shows within (m)", Float) = 2.5
        _FadeDistance ("Gone beyond (m)", Float) = 30
        _GridSize ("Grid size (m)", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Barrier"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _BaseAlpha, _NearAlpha;
                float _RevealRadius, _FadeDistance, _GridSize;
            CBUFFER_END

            // Set every frame by the race manager: where the local player is (w = 1 when there is one).
            float4 _RacePlayerPosition;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float fromCamera = distance(p, GetCameraPositionWS());
                half shimmer = 0.6 + 0.4 * sin(p.y * 1.7 + (p.x + p.z) * 0.9 + _Time.y * 1.3);
                half alpha = _BaseAlpha * shimmer * (1.0 - saturate(fromCamera / _FadeDistance));

                // Close to the player: a soft grid, strongest where they're touching it.
                float near = _RacePlayerPosition.w * (1.0 - saturate(distance(p, _RacePlayerPosition.xyz + float3(0, 1, 0)) / _RevealRadius));
                near *= near;
                float2 cell = abs(frac(float2(p.x + p.z, p.y) / _GridSize) - 0.5);
                half gridLine = smoothstep(0.42, 0.48, max(cell.x, cell.y));    // 1 on the grid lines
                alpha += _NearAlpha * near * (0.25 + 0.75 * gridLine);

                return half4(_Color.rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
