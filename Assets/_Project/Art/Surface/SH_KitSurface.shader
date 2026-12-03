Shader "Showrunner/KitSurface"
{
    Properties
    {
        _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.1
        _Metallic("Metallic", Range(0, 1)) = 0
        [NoScaleOffset] _TopDetail("Top Detail", 2D) = "grey" {}
        [NoScaleOffset] _SideDetail("Side Detail", 2D) = "grey" {}
        _TopTile("Top Tile Size (m)", Float) = 6
        _SideTile("Side Tile Size (m)", Float) = 4
        _DetailStrength("Detail Strength", Range(0, 2)) = 1
        _BumpStrength("Bump Strength", Range(0, 2)) = 1
        _MacroStrength("Large-Scale Variation", Range(0, 1)) = 0.35
        _MacroTile("Large-Scale Tile Size (m)", Float) = 37
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
            half _Metallic;
            float _TopTile;
            float _SideTile;
            half _DetailStrength;
            half _BumpStrength;
            half _MacroStrength;
            float _MacroTile;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_TopDetail);
            SAMPLER(sampler_TopDetail);
            TEXTURE2D(_SideDetail);
            SAMPLER(sampler_SideDetail);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                float3 w = pow(abs(n), 4);
                w /= max(w.x + w.y + w.z, 1e-4);

                half4 tx = SAMPLE_TEXTURE2D(_SideDetail, sampler_SideDetail, p.zy / _SideTile);
                half4 tz = SAMPLE_TEXTURE2D(_SideDetail, sampler_SideDetail, p.xy / _SideTile);
                half4 top = SAMPLE_TEXTURE2D(_TopDetail, sampler_TopDetail, p.xz / _TopTile);
                half4 under = SAMPLE_TEXTURE2D(_SideDetail, sampler_SideDetail, p.xz / _SideTile);
                half4 ty = n.y > 0 ? top : under;
                half4 d = tx * w.x + ty * w.y + tz * w.z;

                half macro = SAMPLE_TEXTURE2D(_TopDetail, sampler_TopDetail, (p.xz + p.yy * 0.37) / _MacroTile).r;
                half detail = lerp(1.0, d.r * 2.0, _DetailStrength);
                half large = lerp(1.0, macro * 2.0, _MacroStrength);

                half2 bx = (tx.gb * 2 - 1) * _BumpStrength;
                half2 by = (ty.gb * 2 - 1) * _BumpStrength;
                half2 bz = (tz.gb * 2 - 1) * _BumpStrength;
                float3 normal = normalize(n + w.x * float3(0, bx.y, bx.x) + w.y * float3(by.x, 0, by.y) + w.z * float3(bz.x, bz.y, 0));

                SurfaceData data = (SurfaceData)0;
                data.albedo = saturate(_BaseColor.rgb * detail * large);
                data.metallic = _Metallic;
                data.smoothness = saturate(_Smoothness + (d.a - 0.5) * 0.5);
                data.occlusion = 1;
                data.alpha = 1;

                InputData lighting = (InputData)0;
                lighting.positionWS = p;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = normal;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                lighting.shadowCoord = TransformWorldToShadowCoord(p);
                lighting.fogCoord = InitializeInputDataFog(float4(p, 1), input.fogFactor);
                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    lighting.bakedGI = SampleProbeVolumePixel(half3(0, 0, 0), GetAbsolutePositionWS(p), normal, lighting.viewDirectionWS, input.positionCS.xy);
                #else
                    lighting.bakedGI = SampleSH(normal);
                #endif
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(lighting, data);
                color.rgb = MixFog(color.rgb, lighting.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 direction = normalize(_LightPosition - position);
                #else
                    float3 direction = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, direction)));
            }

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half Fragment(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                return UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
            }

            half4 Fragment() : SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = _BaseColor.rgb;
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }
}
