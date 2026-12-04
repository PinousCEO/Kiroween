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
            // Sparks detach from the lantern's braided lip and drift into the portal.
            // Keep the centre clear so the same ghosts can be followed down the arcade.
            float HouseSparks(float angle,float radius,float t)
            {
                const float cells=31;
                float sector=(angle/6.2831853+.5)*cells;
                float light=0;
                [unroll] for(int j=-1;j<=1;j++)
                {
                    float id=floor(sector)+j;
                    float wrapped=id-cells*floor(id/cells);
                    float seed=PortalHash(float2(wrapped,19.7));
                    float life=frac(t*(.45+.19*seed)+seed*5.73);
                    float theta=id+.22+.56*seed+.56*life;
                    float radial=1.16-.38*life*life+.047*sin(seed*31+life*4);
                    float2 delta=float2((sector-theta)*.202, radius-radial);
                    delta.x+=.45*delta.y;
                    float feather=exp2(-dot(delta*float2(102,67),delta*float2(102,67)));
                    light+=feather*sin(3.14159*life)*(.38+.62*seed);
                }
                return light;
            }
            half4 HouseWell(float r,float2 dir)
            {
                float t=_CueClock;
                float lip=r-PortalRadius(dir,t);
                clip(r-.687);
                float a=atan2(dir.y,dir.x);
                float eddy=PortalNoise(PortalTurn(dir,t*.63+lip*.85)*12);
                float braid=PortalNoise(PortalTurn(dir,-t*.38+lip*.34)*27);
                float core=exp2(-abs(lip+.006*(eddy-.5))*132);
                float scatter=exp2(-abs(lip)*29)*(.32+.52*eddy);
                float outer=exp2(-abs(lip-.046-.035*(braid-.5))*90)*smoothstep(.31,.71,eddy);
                float smokeBand=exp2(-abs(lip+.14+.023*sin(4*a+t*2))*18);
                float shadow=.28*smokeBand*smoothstep(.69,.84,r);
                float ambient=shadow*lerp(.34,1.10,eddy);
                float sparks=HouseSparks(a,r,t);
                float alpha=saturate(.93*core+scatter+.63*outer+ambient+sparks);
                float3 lit=float3(1.23,.79,.38)*core*(.91+_Arrival*.24);
                lit+=float3(.80,.29,.077)*(scatter+outer*.78);
                lit+=float3(.022,.075,.105)*ambient;
                lit+=float3(1.10,.87,.54)*sparks;
                return half4(lit,alpha);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*2.8;
                float r=length(p);
                clip(1.40-r);
                float2 dir=p/max(.0001,r);
                if(_HouseIntake>.5) return HouseWell(r,dir);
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
