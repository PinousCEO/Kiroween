Shader "BlackGate/CourtStandby"
{
    Properties
    {
        [MainTexture] _MainTex("Lantern Court capture", 2D) = "black" {}
        _CourtFrame("Crop X, crop Y, opacity", Vector) = (1,1,1,0)
        _StartPlaque("Title button bounds", Vector) = (0,0,0,0)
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
                float4 _StartPlaque;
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
                float2 inset=min(i.uv-_StartPlaque.xy,_StartPlaque.zw-i.uv);
                half focus=smoothstep(0,.012,min(inset.x,inset.y))*_CourtFrame.w;
                court+=focus*(court*.25+half3(.055,.032,.011));
                if(any(i.uv<0) || any(i.uv>1)) court=half3(.012,.010,.017);
                return half4(court*_CourtFrame.z,_CourtFrame.z);
            }
            ENDHLSL
        }
    }
}
