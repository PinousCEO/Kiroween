Shader "BlackGate/Vortex"
{
    Properties
    {
        _CueClock ("Clock", Float) = 0
        _Intensity ("Energy", Float) = 1
        _Flash ("Light response", Float) = .5
        _Arrival ("Crossing", Float) = 0
        _HouseIntake ("Lantern house", Float) = 0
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
            float _CueClock, _Intensity, _Flash, _Arrival, _HouseIntake;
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
            // Indigo glass with a warm, moving edge. Pull the distant spark
            // against the eye ray for parallax while the mouth stays on glass.
            half4 HouseWell(float2 p,float r,float2 dir,float3 world)
            {
                float t=_CueClock;
                float3 ray=mul((float3x3)_GateInverse,normalize(world-_WorldSpaceCameraPos));
                float recess=1-smoothstep(.20,1,r);
                float2 q=p+clamp(ray.xy/max(.35,ray.z),-.78,.78)*(.67*recess);
                float depth=length(q);
                float2 flow=PortalTurn(q,t*.71+3.5*depth);
                float silk=PortalFbm(flow*4.8+float2(.17*t,-.09*t));
                float eddy=PortalNoise(PortalTurn(dir,t*.32)*8.7);
                float lip=r-PortalRadius(dir,t);
                // Fine pale arcs sit on a broader translucent stream. Vary
                // their angular visibility; preserve dark space between them.
                float angle=atan2(q.y,q.x+1e-6);
                float coil=angle*3+depth*12.4+.59*t+1.35*silk;
                float crest=.5+.5*cos(coil);
                float shade=.5+.5*cos(coil+2.14);
                float current=smoothstep(.13,.39,depth)*(1-smoothstep(.86,1,depth));
                float3 colour=lerp(float3(.010,.016,.046),float3(.047,.027,.100),
                    smoothstep(.12,.93,depth));
                colour+=float3(.071,.105,.225)*silk*silk*2.1*current;
                colour+=float3(.17,.45,.43)*pow(crest,9)*(.16+.78*silk)*current;
                colour+=float3(.25,.13,.39)*pow(shade,24)*(.11+.85*silk)*current;
                float farSpark=exp2(-depth*17)*(.67+.08*cos(t*4)+.34*_Arrival);
                colour+=farSpark*float3(.63,.80,.68);
                colour+=exp2(-abs(depth-.17)*46)*(.035+.09*silk)*float3(.40,.67,.94);
                float trim=exp2(-abs(lip)*122);
                float corona=exp2(-abs(lip)*22);
                float under=exp2(-abs(lip+.048+.012*eddy)*82);
                colour+=float3(.85,.26,.044)*corona*(.49+.64*eddy);
                colour+=float3(1.26,.86,.43)*trim*(.78+.27*eddy+.17*_Arrival);
                colour+=float3(.95,.65,.26)*under*(.16+.55*eddy);
                float veil=1-smoothstep(-.008,.029,lip);
                float alpha=max(veil,corona*.70)*(1-smoothstep(1.22,1.4,r));
                // Premultiplied output. Outside the rim retain only scattered light.
                return half4(colour*max(veil,1-smoothstep(.04,.22,lip)),saturate(alpha));
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*2.8;
                float r=length(p);
                clip(1.40-r);
                float2 dir=p/max(.0001,r);
                if(_HouseIntake>.5) return HouseWell(p,r,dir,i.world);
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
