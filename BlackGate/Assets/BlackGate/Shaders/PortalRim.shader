Shader "BlackGate/PortalRim"
{
    Properties
    {
        _CueClock ("Clock", Float) = 0
        _Arrival ("Crossing", Float) = 0
        _Intensity ("Energy", Float) = 1
        _Flash ("Light response", Float) = .5
        _HouseIntake ("Lantern house", Float) = 0
        _HouseSide ("Half of house threshold", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+16" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PortalField.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _CueClock,_Arrival,_Intensity,_Flash,_HouseIntake,_HouseSide;
            CBUFFER_END
            float4x4 _GateInverse;
            float _GateSide;
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 h:SV_POSITION; float3 world:TEXCOORD0; float3 field:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A v)
            {
                V o=(V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 dir=normalize(v.p.xy);
                float3 p=v.p.xyz;
                p.xy*=PortalRadius(dir,_CueClock);
                o.world=TransformObjectToWorld(p);
                o.h=TransformWorldToHClip(o.world);
                o.field=float3(dir,v.uv.y);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float side=_HouseIntake>.5 ? _HouseSide : _GateSide;
                clip(mul(_GateInverse,float4(i.world,1)).z*side);
                float2 dir=normalize(i.field.xy);
                float v=i.field.z, t=_CueClock;
                if(_HouseSide>1.5)
                {
                    // The two small bands are at separate depths on real geometry.
                    // A light packet runs from the near brass edge into the blue lip.
                    float theta=atan2(dir.y,dir.x);
                    float grain=PortalNoise(PortalTurn(dir,-.41*t+.42*v)*17+v*3);
                    float mantle=PortalNoise(PortalTurn(dir,.53*t+.62*v)*7-v*2);
                    float pocket=.5+.5*dot(dir,float2(.76,.65));
                    float innerLip=exp2(-abs(v-.88)*30);
                    float groove=exp2(-abs(v-.73)*31);
                    float sweep=exp2(-abs(v-.35-.14*sin(3*theta-t*2.1)) * 15);
                    float satin=smoothstep(.31,.93,mantle)*(.28+.69*pocket)*smoothstep(.02,.30,v);
                    float alpha=(.91-.23*v+.13*innerLip)*smoothstep(0,.045,v)*(1-smoothstep(.93,1,v));
                    float3 metal=lerp(float3(.029,.037,.066),float3(.15,.080,.086),(1-v)*(.50+.50*grain));
                    metal+=float3(.064,.17,.20)*satin;
                    metal+=float3(.18,.78,.68)*innerLip*(.29+.49*grain+.21*_Arrival);
                    metal+=float3(.22,.12,.064)*sweep*mantle*(1+.64*_Arrival);
                    metal*=1-.39*groove;
                    return half4(metal*alpha,alpha);
                }
                float2 wind=PortalTurn(dir,t*.64+v*.31);
                float clouds=PortalFbm(wind*11+float2(v*5-t*.16,v*3));
                float grain=PortalNoise(PortalTurn(dir,-t*.47+v*.83)*37);
                float distance=v-.55-.09*(clouds-.5)-.018*(grain-.5);
                float hot=exp2(-abs(distance)*51);
                float wisps=pow(saturate(clouds*1.72-.37),2.4)*exp2(-abs(distance)*6);
                float strand=exp2(-abs(distance-.08-.095*(clouds-.5))*48)*(.35+.65*grain);
                float fade=smoothstep(0,.12,v)*(1-smoothstep(.81,1,v));
                float light=.78+.30*saturate(_Intensity)+.22*_Flash*_Arrival;
                float alpha=saturate(hot*.97+wisps*.76+strand*.52)*fade;
                float3 colour=lerp(float3(1,.25,.026),float3(1.45,1.05,.54),saturate(hot+.55*strand));
                if(_HouseIntake>.5)
                {
                    // Two counterflowing strands curl on the flared surface,
                    // carrying warm lamplight out into the passthrough room.
                    float arc=dot(PortalTurn(dir,-.67*t),float2(.80,.60));
                    float theta=atan2(dir.y,dir.x);
                    float weave=.73+.074*sin(5*theta+t*2.3);
                    float braid=exp2(-abs(v-weave)*46)*smoothstep(-.65,.76,arc);
                    float cool=exp2(-abs(v-.86-.034*grain)*62)*saturate(-arc);
                    float bevel=exp2(-abs(v-.41-.024*cos(3*theta-.82*t))*25);
                    float amber=saturate(dot(dir,float2(-.56,.83))*.52+.55);
                    float base=smoothstep(.25,.38,v)*(1-smoothstep(.72,.88,v));
                    float brass=base*(.32+.25*amber);
                    alpha=saturate(alpha+brass+bevel*.56+braid*.65+cool*.39)*(1-smoothstep(.95,1,v));
                    colour=lerp(float3(.18,.061,.032),float3(1.00,.43,.11),saturate(.10+1.12*wisps+.60*bevel+amber*.18));
                    colour=lerp(colour,float3(1.30,.96,.57),saturate(hot+braid+.34*strand+.42*bevel));
                    colour=lerp(colour,float3(.27,.83,.81),cool);
                    light=.84+.11*grain+.13*_Arrival;
                }
                return half4(colour*(alpha*light),alpha);
            }
            ENDHLSL
        }
    }
}
