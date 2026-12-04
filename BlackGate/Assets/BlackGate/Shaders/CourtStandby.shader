Shader "BlackGate/CourtStandby"
{
    Properties
    {
        [MainTexture] _MainTex("Lantern Court capture", 2D) = "black" {}
        _CourtFrame("Crop X, crop Y, opacity", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _CourtFrame;
            CBUFFER_END
            struct Attributes { float4 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=(v.uv-.5)*_CourtFrame.xy+.5;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 court=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                return half4(court*_CourtFrame.z,_CourtFrame.z);
            }
            ENDHLSL
        }
    }
}
