Shader "BlackGate/MoonFair"
{
    Properties
    {
        _CueClock("Clock", Float)=0
        _Royal("Boss sky", Range(0,1))=0
        _Sky("Cloud panorama",2D)="gray"{}
        _Lunar("Lunar surface",2D)="gray"{}
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _CueClock,_Royal;
            CBUFFER_END
            float4x4 _GateInverse;
            TEXTURE2D(_Sky); SAMPLER(sampler_Sky);
            TEXTURE2D(_Lunar); SAMPLER(sampler_Lunar);
            struct Attributes {float4 p:POSITION;};
            struct Varyings {float4 clip:SV_POSITION;float3 ray:TEXCOORD0;};
            Varyings Vert(Attributes a)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(a.p.xyz);
                o.clip=TransformWorldToHClip(world);
                o.ray=mul((float3x3)_GateInverse,world-_WorldSpaceCameraPos);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 dir=normalize(i.ray);
                float yaw=atan2(dir.x,dir.z), elevation=asin(clamp(dir.y,-1,1));
                float2 uv=float2(.53+yaw*.52+.0018*sin(_CueClock*.032),.574+elevation*.86);
                float3 sky=SAMPLE_TEXTURE2D(_Sky,sampler_Sky,uv).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                sky=SRGBToLinear(sky);
                #endif
                float2 orb=(float2(yaw,elevation)-float2(-.100,.050))/.035;
                float r2=dot(orb,orb);
                float3 moonN=float3(orb,sqrt(saturate(1-r2)));
                float2 moonUV=.5+float2(atan2(moonN.x,max(.0001,moonN.z))*.15915,asin(clamp(moonN.y,-1,1))*.31831);
                float3 detail=SAMPLE_TEXTURE2D(_Lunar,sampler_Lunar,moonUV).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                detail=SRGBToLinear(detail);
                #endif
                float lit=saturate(dot(moonN,normalize(float3(-.65,.39,.62))));
                float veil=smoothstep(.054,.19,sky.g);
                float3 moon=pow(max(detail,.001),.62)*float3(2.25,1.51,1.00)*(.10+1.13*pow(lit,.63));
                sky+=float3(.081,.049,.030)*exp(-sqrt(r2)*.78);
                sky=lerp(sky,moon+sky*.27,(1-smoothstep(.975,1.02,r2))*(1-.58*veil));
                float horizon=1-smoothstep(-.155,.11,elevation);
                sky=lerp(sky,float3(.092,.116,.16),horizon*.61);
                sky*=lerp(float3(1,1,1),float3(.37,.44,.54),_Royal);
                #ifdef UNITY_COLORSPACE_GAMMA
                sky=LinearToSRGB(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
