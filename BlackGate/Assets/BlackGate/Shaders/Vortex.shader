Shader "BlackGate/Vortex"
{
    Properties
    {
        _CueClock ("Clock", Float) = 0
        _Intensity ("Energy", Float) = 1
        _Flash ("Light response", Float) = .5
        _Arrival ("Crossing", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PortalField.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _CueClock, _Intensity, _Flash, _Arrival;
            CBUFFER_END
            float4x4 _GateInverse;
            struct A { float4 pos:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                o.world=TransformObjectToWorld(i.pos.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=i.uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*2.8;
                float r=length(p);
                clip(1.40-r);
                float2 dir=p/max(.0001,r);
                float t=_CueClock;
                float eddy=PortalNoise(PortalTurn(dir,t*.37)*10.0);
                float lip=r-PortalRadius(dir,t);
                float corona=exp2(-abs(lip)*21);
                float filament=exp2(-abs(lip)*129);
                float second=exp2(-abs(lip+.038+.016*eddy)*115);
                // Look past the fixed lip into a recessed volume. The interior drifts
                // with the tracked eye while the hot edge stays on the measured glass.
                float3 ray=mul((float3x3)_GateInverse,normalize(i.world-_WorldSpaceCameraPos));
                float2 well=p+.29*ray.xy*(1-smoothstep(.25,.99,r));
                float depth=length(well);
                float2 flow=PortalTurn(well,-2.3*depth+t*.39);
                float vapour=PortalFbm(flow*4.5+float2(-.20*t,.14*t));
                float smoke=pow(saturate(vapour*1.45-.36),2.6);
                float shroud=smoothstep(.20,.92,depth)*(1-smoothstep(.91,1.15,depth));
                float3 interior=float3(.0008,.0018,.0035)+shroud*smoke*float3(.09,.16,.22);
                float3 flame=float3(1.0,.20,.018)*corona*(.27+.96*eddy)
                           +float3(1.75,.99,.42)*filament
                           +float3(.86,.41,.11)*second*(.15+.70*eddy);
                float plume=PortalFbm(PortalTurn(p,t*.32+1.8*r)*12+float2(.19*t,.07*t));
                flame+=float3(.83,.18,.019)*pow(saturate(plume*1.8-.36),3)
                    *exp2(-abs(lip-.052)*15);
                float strength=.75+.22*saturate(_Intensity)+.22*_Arrival*_Flash;
                float alpha=saturate(1-smoothstep(.99,1.36,r));
                return half4((interior+flame*strength)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
