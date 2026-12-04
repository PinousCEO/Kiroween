// Physically based surface for everything in BLACK GATE: scanned props, architecture mapped in metres,
// the three subjects. Same lighting as URP Lit, plus the cut along the physical monitor's plane that lets
// the PC draw the half of a body that is still inside the screen while the headset draws the half outside.
Shader "BlackGate/Surface"
{
    Properties
    {
        _BaseMap("Base colour", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _NormalMap("Normal", 2D) = "bump" {}
        _NormalScale("Normal strength", Range(0,2)) = 1
        _MaskMap("AO (R) Roughness (G) Metal (B)", 2D) = "white" {}
        _AOStrength("AO strength", Range(0,1)) = 1
        _RoughnessScale("Roughness scale", Range(0,2)) = 1
        _Smoothness("Smoothness (no mask)", Range(0,1)) = 0.3
        _Metallic("Metallic", Range(0,1)) = 0
        _EmissionMap("Emission", 2D) = "white" {}
        [HDR] _EmissionColor("Emission colour", Color) = (0,0,0,1)
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.5
        _Tiling("World mapping: metres per tile", Float) = 2
        _DetailMap("Stone detail", 2D) = "gray" {}
        _DetailTiling("Stone detail: metres per tile", Float) = 0.7
        _Stone("Turned to stone", Range(0,1)) = 0
        _StoneTint("Stone tint", Color) = (0.7,0.72,0.7,1)
        _Pallor("Skin pallor", Range(0,1)) = 0
        _Blood("Blood", Range(0,1)) = 0
        _Wet("Standing water", Range(0,1)) = 0
        _Grime("Grime", Range(0,1)) = 0
        _GrimeColor("Grime colour", Color) = (0.32,0.27,0.2,1)
        _GateClip("Cut at the monitor plane", Float) = 0
        [HideInInspector] _HeadRow0("Head frame row 0", Vector) = (1,0,0,0)
        [HideInInspector] _HeadRow1("Head frame row 1", Vector) = (0,1,0,0)
        [HideInInspector] _HeadRow2("Head frame row 2", Vector) = (0,0,1,0)
        [HideInInspector] _EyeBallR("Right eyeball", Vector) = (0.034,0.15,0.08,0.0125)
        [HideInInspector] _EyeBallL("Left eyeball", Vector) = (-0.034,0.15,0.08,0.0125)
        [HideInInspector] _EyeShape("Lid opening", Vector) = (0.0132,0.0054,0.003,0.093)
        [HideInInspector] _EyeLook("Tilt, blink, pupil", Vector) = (0,-0.1,0,0.3)
        [HideInInspector] _GazeR("Right gaze", Vector) = (0,0,1,0)
        [HideInInspector] _GazeL("Left gaze", Vector) = (0,0,1,0)
        [HideInInspector] _LidColor("Eyelid", Color) = (0.5,0.4,0.36,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _MASKMAP
            #pragma shader_feature_local _WORLD_UV
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _STONE
            #pragma shader_feature_local_fragment _SKIN
            #pragma shader_feature_local_fragment _EYES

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
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "SurfaceCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half4 fogAndVertexLight : TEXCOORD4;
                half3 vertexSH : TEXCOORD5;
                half4 color : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                half fog = 0;
                #if !defined(_FOG_FRAGMENT)
                    fog = ComputeFogFactor(p.positionCS.z);
                #endif
                o.fogAndVertexLight = half4(fog, VertexLighting(p.positionWS, n.normalWS));
                o.vertexSH = SampleSHVertex(n.normalWS);
                o.color = input.color;
                return o;
            }

            void Frag(Varyings input, bool frontFace : SV_IsFrontFace, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                GateCut(input.positionWS);

                half3 geometric = normalize(input.normalWS) * (frontFace ? 1.0 : -1.0);
                SurfaceSample s = SampleSurface(input.uv, input.positionWS, geometric, input.color);
                #if defined(_ALPHATEST_ON)
                    clip(s.alpha - _Cutoff);
                #endif

                // The inside of a body sliced by the glass reads as a wet, unlit section instead of a hollow shell.
                if (!frontFace && _GateClip > 0.5 && _GateClip < 1.5 && abs(_GateSide) > 0.5)
                {
                    float2 cell = floor(input.positionCS.xy * 0.5);
                    half grain = Hash21(cell + floor(_Time.y * 24.0) * 7.31);
                    half band = step(0.86, Hash21(float2(cell.y, floor(_Time.y * 11.0))));
                    half3 fill = half3(0.075, 0.1, 0.115) * (0.35 + 1.3 * grain) + half3(0.1, 0.14, 0.16) * band * grain;
                    outColor = half4(_GateSide > 0.0 ? fill : half3(0.010, 0.001, 0.001), 1);
                    #ifdef _WRITE_RENDERING_LAYERS
                        outRenderingLayers = EncodeMeshRenderingLayer();
                    #endif
                    return;
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                #if defined(_WORLD_UV)
                    half3x3 tbn = s.worldBasis;
                    tbn[2] = geometric;
                #else
                    half3 bitangent = input.tangentWS.w * cross(geometric, input.tangentWS.xyz);
                    half3x3 tbn = half3x3(input.tangentWS.xyz, bitangent, geometric);
                #endif
                inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(s.normalTS, tbn));
                #if defined(_EYES)
                    inputData.normalWS = normalize(lerp(inputData.normalWS, s.eyeNormalWS, s.eye));
                #endif
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogAndVertexLight.x);
                inputData.vertexLighting = input.fogAndVertexLight.yzw;
                inputData.bakedGI = SampleSHPixel(input.vertexSH, inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = s.albedo;
                surface.metallic = s.metallic;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = s.smoothness;
                surface.normalTS = s.normalTS;
                surface.occlusion = s.occlusion;
                surface.emission = s.emission;
                #if defined(_EYES)
                    surface.emission += s.eyeGlint * half3(0.85, 0.93, 1.0);
                    surface.normalTS = lerp(surface.normalTS, half3(0, 0, 1), s.eye);
                #endif
                surface.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surface);
                // Indirect light from the display on a subject passing out of the overhead lamp.
                // The material stays photographic as the two views meet at the glass.
                if (_GateClip > 1.5)
                {
                    float glassDistance = abs(mul(_GateInverse, float4(input.positionWS, 1.0)).z);
                    half spill = 1.0 - smoothstep(0.08, 0.95, glassDistance);
                    color.rgb += s.albedo * half3(0.30, 0.32, 0.34) * spill * (frontFace ? 1.0 : 0.55);
                }
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                outColor = half4(color.rgb, 1);
                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "SurfaceCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                o.positionCS = ApplyShadowClamping(positionCS);
                o.positionWS = positionWS;
                o.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                GateCut(input.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "SurfaceCore.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            half Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                GateCut(input.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "SurfaceCore.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            void Frag(Varyings input, bool frontFace : SV_IsFrontFace, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                GateCut(input.positionWS);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS) * (frontFace ? 1.0 : -1.0), 0.0);
                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
