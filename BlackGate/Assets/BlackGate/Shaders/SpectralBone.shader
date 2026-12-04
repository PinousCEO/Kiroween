Shader "BlackGate/SpectralBone"
{
    Properties { _Hit ("Hit flash", Range(0,1)) = 0 _Enamel ("Lantern illumination",Range(0,1))=0 _Pull("Infall",Float)=0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Transparent+31" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _GateInverse; float4 _GateSize; float _GateSide, _Hit,_Enamel,_Pull;
            struct A { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half3 colour:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A a)
            {
                V o=(V)0; UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(a.n); o.colour=a.c.rgb; return o;
            }
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 gate=mul(_GateInverse,float4(i.world,1)).xyz;
                clip(gate.z*_GateSide);
                if(_Pull>.5 && abs(gate.z)<.018)
                {
                    float2 edge=_GateSize.xy*.5-abs(gate.xy);
                    clip(min(edge.x,edge.y)+abs(gate.z));
                }
                half3 n=mul((half3x3)_GateInverse,normalize(i.n));
                half key=saturate(dot(n,half3(-.38,.62,-.63))*.65+.36);
                half rim=pow(1-saturate(dot(normalize(i.n),normalize(GetWorldSpaceViewDir(i.world)))),3);
                half3 c=i.colour*(half3(.26,.24,.38)+key*half3(1.05,.91,.80))+rim*i.colour*half3(.17,.53,.62);
                if(_Enamel>.5)
                {
                    half3 lamp=normalize(half3(-.68,.68,-.28));
                    half shade=smoothstep(-.37,.86,dot(n,lamp));
                    half3 side=lerp(half3(.095,.083,.155),half3(1.01,.91,.72),shade);
                    half3 view=normalize(mul((half3x3)_GateInverse,normalize(GetWorldSpaceViewDir(i.world))));
                    half gloss=pow(saturate(dot(n,normalize(lamp+view))),23);
                    half3 pigment=i.colour*lerp(half3(.48,.41,.47)+i.colour*.48,half3(1,1,1),shade);
                    c=pigment*side+rim*(half3(.066,.064,.105)+pigment*.12)+gloss*.11*(.10+i.colour);
                }
                c=lerp(c,half3(.92,1.04,.90),_Pull*.55*(1-smoothstep(.002,.018,abs(gate.z))));
                return half4(lerp(c,half3(1,.92,.68),_Hit),1);
            }
            ENDHLSL
        }
    }
}
