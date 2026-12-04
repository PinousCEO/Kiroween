// Additive light: lamp shafts, dust in the beam, glints. Fades where it meets geometry so cones never show a hard edge.
Shader "BlackGate/Glow"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _Color("Colour", Color) = (1,1,1,1)
        _Soft("Depth fade distance", Float) = 0.4
        _Shaft("Shaft mode (0 sprite, 1 cone)", Float) = 0
        _Noise("Drifting haze", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Soft, _Shaft, _Noise;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; float3 positionWS : TEXCOORD2; half3 normalWS : TEXCOORD3; float4 screen : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                o.color = input.color;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color * input.color;
                float2 suv = input.screen.xy / input.screen.w;
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fade = saturate((scene - input.screen.w) / max(_Soft, 0.001));
                fade *= saturate((input.screen.w - 0.05) * 4.0);
                if (_Shaft > 0.5)
                {
                    // uv.y runs from the lamp (0) to the floor (1); edges of the cone dissolve by view angle
                    half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                    half rim = abs(dot(normalize(input.normalWS), view));
                    float haze = lerp(1.0, Noise(input.positionWS.xz * 2.3 + _Time.y * 0.07) * 0.8 + Noise(input.positionWS.xy * 5.0 - _Time.y * 0.05) * 0.5, _Noise);
                    c.rgb = _Color.rgb * pow(rim, 2.2) * (1.0 - input.uv.y) * (1.0 - input.uv.y) * haze;
                    c.a = 1;
                }
                return half4(c.rgb * c.a * fade, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
