// Race beacon: a glowing beam (and the ring at its foot). With _Fade at 1 it fades out as it rises and pulses upwards.
Shader "Showrunner/RaceBeacon"
{
    Properties
    {
        _Color ("Colour", Color) = (0.25, 0.85, 1, 0.9)
        _Fade ("Fade with height", Range(0, 1)) = 1
        _PulseSpeed ("Pulse speed", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Beacon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float height : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.height = saturate(i.positionOS.y * 0.5 + 0.5);          // the cylinder runs from -1 to 1
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceNormalizeViewDir(world);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half rise = pow(saturate(1.0 - i.height), 1.6);
                half pulse = 0.75 + 0.25 * sin((i.height * 18.0 - _Time.y * _PulseSpeed) * 6.2831);
                // Brighter in the middle of the beam than at its sides.
                half core = saturate(abs(dot(normalize(i.normalWS), i.viewWS)));
                half beam = lerp(1.0, rise * pulse * (0.35 + 0.65 * core), _Fade);
                return half4(_Color.rgb, _Color.a * beam);
            }
            ENDHLSL
        }
    }
}
