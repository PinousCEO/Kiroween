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
                    float weave=.73+.074*sin(5*atan2(dir.y,dir.x)+t*2.3);
                    float braid=exp2(-abs(v-weave)*46)*smoothstep(-.65,.76,arc);
                    float cool=exp2(-abs(v-.86-.034*grain)*62)*saturate(-arc);
                    alpha=saturate(alpha+braid*.67+cool*.39)*(1-smoothstep(.95,1,v));
                    colour=lerp(float3(.97,.38,.095),float3(1.16,.88,.55),saturate(hot+braid+.34*strand));
                    colour=lerp(colour,float3(.27,.83,.81),cool);
                    light=.84+.11*grain+.13*_Arrival;
                }
                return half4(colour*(alpha*light),alpha);
            }
            ENDHLSL
        }
    }
}
