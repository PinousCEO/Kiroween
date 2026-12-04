// The light of the real room failing. A box around the viewer that darkens the passthrough picture (alpha is
// what the headset's compositor uses to hide the camera feed) everywhere except where the torch in the viewer's
// hand points and in the glow of the monitor. Drawn after opaque geometry, so the subjects stand in front of it.
Shader "BlackGate/Veil"
{
    Properties
    {
        _Dark("Darkness", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-200" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Veil"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Dark;
                float4 _Hand, _HandDir, _Monitor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 eye = GetCameraPositionWS();
                float3 dir = normalize(input.positionWS - eye);
                // the real surfaces are not known, so the torch is tested against a point a couple of metres out
                float3 p = eye + dir * 2.3;
                float cone = dot(normalize(p - _Hand.xyz), normalize(_HandDir.xyz));
                float torch = smoothstep(0.945, 0.985, cone) * _HandDir.w;
                float glow = smoothstep(0.86, 0.995, dot(dir, normalize(_Monitor.xyz - eye))) * 0.55;
                float a = saturate(_Dark * (1.0 - max(torch * 0.9, glow)));
                return half4(0, 0, 0, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
