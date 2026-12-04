Shader "BlackGate/CourtStandby"
{
    Properties
    {
        [MainTexture] _MainTex("Court", 2D) = "black" {}
        _LanternTex("Suspended lantern", 2D) = "black" {}
        _LetteringTex("Gilded lettering", 2D) = "black" {}
        _MascotTex("Perched spirit", 2D) = "black" {}
        _PlaqueTex("Start plaque", 2D) = "black" {}
        _CourtFrame("Framing and opacity", Vector) = (1,1,1,0)
        _TitleMotion("Clock, focus, release age, welcome age", Vector) = (0,0,-1,-1)
        _TitleView("View offset and layered art switch", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_LanternTex); TEXTURE2D(_LetteringTex);
            TEXTURE2D(_MascotTex); TEXTURE2D(_PlaqueTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _CourtFrame, _TitleMotion, _TitleView;
            CBUFFER_END
            #include "LanternTitle.hlsl"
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
                float3 col=float3(.012,.010,.017);
                if(all(i.uv>=0) && all(i.uv<=1))
                {
                    if(_TitleView.z>.5) col=RenderLanternTitle(i.uv,_TitleMotion,_TitleView.xy);
                    else col=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                }
                return half4(col*_CourtFrame.z,_CourtFrame.z);
            }
            ENDHLSL
        }
    }
}
