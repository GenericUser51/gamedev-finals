Shader "Showrunner/SandevistanGhost"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.1, 0.85, 1.0, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0.3, 1.6, 2.2, 1)
        _RimPower ("Rim Power", Range(0.5, 6.0)) = 2.1
        _CoreAlpha ("Core Alpha", Range(0.0, 1.0)) = 0.26
        _RimAlpha ("Rim Alpha", Range(0.0, 1.0)) = 0.96
        _Opacity ("Opacity", Range(0.0, 1.0)) = 0.75
        _ScanlineDensity ("Scanline Density", Float) = 160.0
        _ScanlineStrength ("Scanline Strength", Range(0.0, 0.6)) = 0.18
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "DepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "GhostForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half _RimPower;
                half _CoreAlpha;
                half _RimAlpha;
                half _Opacity;
                float _ScanlineDensity;
                half _ScanlineStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, _RimPower);

                half scan = 0.5h + 0.5h * sin(IN.positionWS.y * _ScanlineDensity);
                half scanMod = lerp(1.0h, 0.72h + 0.28h * scan, _ScanlineStrength);

                half3 color = lerp(_CoreColor.rgb, _RimColor.rgb, fresnel) * scanMod;
                half alpha = lerp(_CoreAlpha, _RimAlpha, fresnel) * _Opacity;
                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
