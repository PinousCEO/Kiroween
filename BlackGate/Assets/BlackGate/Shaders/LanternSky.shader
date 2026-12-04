Shader "BlackGate/LanternSky"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float4 p:POSITION;float2 uv:TEXCOORD0;};
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(A a){V o;o.p=TransformObjectToHClip(a.p.xyz);o.uv=a.uv;return o;}
            half4 Frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*float2(1.78,1);
                float3 c=lerp(float3(.024,.028,.080),float3(.064,.046,.13),saturate(.5-p.y));
                c+=float3(.040,.090,.094)*exp(-3.7*length(p-float2(-.57,.20)));
                float2 loc=p-float2(-.63,.28);
                float moon=(1-smoothstep(.056,.058,length(loc)))*smoothstep(.050,.052,length(loc-float2(.024,.015)));
                c=lerp(c,float3(1.04,.77,.43),moon);
                float2 stars=p*15.0, tile=floor(stars);
                float n=frac(sin(dot(tile,float2(17.13,37.19)))*43758.25);
                float2 q=abs(frac(stars)-float2(.23+.49*n,.73-.37*n));
                float glint=1-smoothstep(.10,.14,pow(sqrt(q.x)+sqrt(q.y),2));
                c+=step(.69,n)*glint*lerp(float3(.30,.81,.73),float3(1.1,.78,.49),n);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
