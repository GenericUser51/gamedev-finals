// Every textured building shares this, so they draw together. The textures are in two arrays:
//   Albedo: colour; alpha is how much the building's own colour (the vertex colour) tints it.
//   Surface: red and green are bumps (a normal map's x and y); blue is smoothness.
// The second UV set's x says which texture in the arrays to use. The vertex colour's alpha is a soft shadow (1 is lit).
// All of it is made by ArtSource/Buildings/make_textures.py and build_buildings.py.
Shader "Showrunner/Building"
{
    Properties
    {
        [NoScaleOffset] _Albedo("Albedo", 2DArray) = "white" {}
        [NoScaleOffset] _Surface("Surface", 2DArray) = "grey" {}
        _BumpStrength("Bump Strength", Range(0, 2)) = 1
        _Saturation("Colour Strength", Range(0, 2)) = 1
        _ShadowTint("Soft Shadow Tint", Color) = (0.34, 0.40, 0.52, 1)
        [NoScaleOffset] _RoofDetail("Roof Detail", 2D) = "grey" {}
        _RoofTile("Roof Detail Tile Size (m)", Float) = 6
        _RoofDetailStrength("Roof Detail Strength", Range(0, 2)) = 1
        _RoofBumpStrength("Roof Bump Strength", Range(0, 2)) = 0.4
        _RoofMacroTile("Roof Large-Scale Tile Size (m)", Float) = 37
        _RoofMacroStrength("Roof Large-Scale Variation", Range(0, 1)) = 0.4
        _WindowGlow("Lit Window Glow", Range(0, 4)) = 1.6
        _WindowGlowInSun("Lit Window Glow In Sunlight", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShadowTint;
            half _BumpStrength;
            half _Saturation;
            float _RoofTile;
            half _RoofDetailStrength;
            half _RoofBumpStrength;
            float _RoofMacroTile;
            half _RoofMacroStrength;
            half _WindowGlow;
            half _WindowGlowInSun;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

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

            TEXTURE2D_ARRAY(_Albedo);
            SAMPLER(sampler_Albedo);
            TEXTURE2D_ARRAY(_Surface);
            SAMPLER(sampler_Surface);
            TEXTURE2D(_RoofDetail);
            SAMPLER(sampler_RoofDetail);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 which : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
                nointerpolation float slice : TEXCOORD3;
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
                output.color = input.color;
                output.uvFog = float3(input.uv, ComputeFogFactor(output.positionCS.z));
                output.slice = round(input.which.x);
                return output;
            }

            // Turns a bump into a world direction without needing tangents in the mesh: it works out which way the
            // texture runs from how it changes across the screen.
            half3 Bump(float3 position, float3 normal, float2 uv, half2 bump)
            {
                float3 px = ddx(position), py = ddy(position);
                float2 ux = ddx(uv), uy = ddy(uv);
                float3 a = cross(py, normal), b = cross(normal, px);
                float flip = dot(px, a) < 0 ? -1 : 1;
                float3 t = a * ux.x + b * uy.x, s = a * ux.y + b * uy.y;
                float size = flip * rsqrt(max(max(dot(t, t), dot(s, s)), 1e-20));
                return normalize(t * size * bump.x + s * size * bump.y + normal * sqrt(saturate(1 - dot(bump, bump))));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uvFog.xy;
                half4 albedo = SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, uv, input.slice);
                half3 surface = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_Surface, uv, input.slice).rgb;
                half3 tint = SRGBToLinear(input.color.rgb);

                SurfaceData data = (SurfaceData)0;
                half3 paint = albedo.rgb * lerp(half3(1, 1, 1), tint, albedo.a);
                paint = saturate(lerp(Luminance(paint).xxx, paint, _Saturation));
                float3 geometric = normalize(input.normalWS);
                half roof = smoothstep(0.7, 0.9, geometric.y);
                half4 roofDetail = SAMPLE_TEXTURE2D(_RoofDetail, sampler_RoofDetail, input.positionWS.xz / _RoofTile);
                half roofMacro = SAMPLE_TEXTURE2D(_RoofDetail, sampler_RoofDetail, input.positionWS.xz / _RoofMacroTile).r;
                half roofShade = lerp(1.0, roofDetail.r * 2.0, _RoofDetailStrength) * lerp(1.0, roofMacro * 2.0, _RoofMacroStrength);
                paint *= lerp(1.0, roofShade, roof);

                data.albedo = paint * lerp(_ShadowTint.rgb, half3(1, 1, 1), input.color.a);
                data.smoothness = saturate(surface.b + (roofDetail.a - 0.5) * 0.5 * roof);
                data.occlusion = lerp(0.6, 1.0, input.color.a);
                data.alpha = 1;

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                float3 bumped = Bump(input.positionWS, geometric, uv, (surface.rg * 2 - 1) * _BumpStrength);
                half2 roofBump = (roofDetail.gb * 2 - 1) * _RoofBumpStrength * roof;
                lighting.normalWS = normalize(bumped + float3(roofBump.x, 0, roofBump.y));
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1), input.uvFog.z);
                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    lighting.bakedGI = SampleProbeVolumePixel(half3(0, 0, 0), GetAbsolutePositionWS(input.positionWS), lighting.normalWS, lighting.viewDirectionWS, input.positionCS.xy);
                #else
                    lighting.bakedGI = SampleSH(lighting.normalWS);
                #endif
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);

                Light sun = GetMainLight(lighting.shadowCoord);
                half sunlit = saturate(dot(lighting.normalWS, sun.direction)) * sun.shadowAttenuation;
                half glass = smoothstep(0.4, 0.55, surface.b);
                half warm = saturate((input.color.r - input.color.b - 0.35) * 4.0);
                data.emission = paint * glass * warm * _WindowGlow * lerp(1.0, _WindowGlowInSun, sunlit);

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
            Tags { "LightMode" = "DepthNormalsOnly" }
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
                half4 color : COLOR;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 tint : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.tint = SRGBToLinear(input.color.rgb);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = input.tint * 0.7;
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }
}
