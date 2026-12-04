Shader "BlackGate/MoonFair"
{
    Properties
    {
        _CueClock("Clock", Float)=0
        _Royal("Boss dusk", Range(0,1))=0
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
            float CloudEllipse(float2 p,float2 centre,float2 radius)
            {
                return (length((p-centre)/radius)-1)*min(radius.x,radius.y);
            }
            float3 Cloud(float3 sky,float2 p,float depth)
            {
                // Sculpt the cap from overlapping lobes and taper it into a single quiet wisp.
                float d=CloudEllipse(p,float2(-.038,0),float2(.086,.011));
                d=min(d,CloudEllipse(p,float2(-.043,.008),float2(.040,.021)));
                d=min(d,CloudEllipse(p,float2(-.010,.012),float2(.044,.031)));
                d=min(d,CloudEllipse(p,float2(.024,.005),float2(.038,.018)));
                d=min(d,CloudEllipse(p,float2(.056,-.002),float2(.073,.008)));
                float body=1-smoothstep(-.0006,.0018,d);
                float3 pigment=lerp(float3(.054,.059,.151),float3(.171,.134,.243),smoothstep(-.013,.023,p.y));
                return lerp(sky,pigment,body*depth);
            }
            float Stars(float2 angle)
            {
                float2 grid=angle*38;
                float2 cell=floor(grid);
                float n=frac(sin(dot(cell,float2(42.19,11.73)))*18607.4);
                float2 centre=.25+.5*frac(sin(float2(n*129.11,n*76.42))*927.45);
                float2 delta=abs(frac(grid)-centre);
                float radius=length(delta);
                float aa=clamp(fwidth(grid.y),.009,.10);
                float pearl=1-smoothstep(.032-aa,.032+aa,radius);
                float glint=1-smoothstep(.11-aa,.11+aa,delta.x*2.8+delta.y);
                float pulse=.89+.11*sin(_CueClock*1.15+n*20);
                return step(.77,n)*pulse*max(pearl,glint*step(.93,n));
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 dir=normalize(i.ray);
                float2 angle=float2(atan2(dir.x,dir.z),asin(clamp(dir.y,-1,1)));
                float height=smoothstep(-.029,.149,angle.y);
                float3 sky=lerp(float3(.155,.117,.216),float3(.019,.031,.091),height);
                float2 orb=(angle-float2(-.092,.103))/.023;
                float r=length(orb);
                sky+=float3(.12,.083,.047)*exp2(-1.27*r);
                sky+=float3(.56,.65,.78)*Stars(angle)*smoothstep(.019,.102,angle.y);
                // A gently modelled apricot moon repeats the title lantern's ivory highlight.
                float3 moonN=float3(orb,sqrt(saturate(1-dot(orb,orb))));
                float light=saturate(dot(moonN,normalize(float3(-.52,.46,.73)))*.59+.48);
                float d=length((orb-float2(.35,-.17))*float2(.86,1.14));
                float marks=(1-smoothstep(.18,.23,d))
                           +.78*(1-smoothstep(.096,.14,length(orb-float2(-.13,-.45))))
                           +.58*(1-smoothstep(.07,.11,length(orb-float2(.18,.37))));
                float3 moon=lerp(float3(.59,.315,.18),float3(.965,.807,.557),light);
                moon*=1-.070*marks;
                float aa=max(fwidth(r),.003);
                sky=lerp(sky,moon,1-smoothstep(1-aa,1+aa,r));
                float drift=.010*sin(.055*_CueClock);
                sky=Cloud(sky,(angle-float2(-.268+drift,.067))/.82,.67);
                sky=Cloud(sky,(angle-float2(.114+.6*drift,.121))/.58,.55);
                sky=Cloud(sky,(angle-float2(.364+drift,.081))*1.04,.70);
                float farCrest=.029+.012*sin(16*angle.x+.5)+.008*cos(27*angle.x);
                float fairAir=smoothstep(farCrest-.065,farCrest,angle.y);
                float3 hillside=lerp(float3(.111,.093,.170),float3(.078,.079,.156),fairAir);
                sky=lerp(sky,hillside,1-smoothstep(farCrest-.001,farCrest+.001,angle.y));
                float crowns=frac(angle.x*27+.22*sin(37*angle.x)) * 2-1;
                float orchard=.002+.009*sin(19*angle.x-.86)+.007*cos(39*angle.x)+.006*sqrt(saturate(1-crowns*crowns));
                float dusk=smoothstep(orchard-.048,orchard,angle.y);
                sky=lerp(sky,lerp(float3(.066,.080,.133),float3(.042,.058,.113),dusk),
                         1-smoothstep(orchard-.0008,orchard+.0008,angle.y));
                sky*=lerp(float3(1,1,1),float3(.63,.54,.81),_Royal);
                #ifdef UNITY_COLORSPACE_GAMMA
                sky=LinearToSRGB(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
