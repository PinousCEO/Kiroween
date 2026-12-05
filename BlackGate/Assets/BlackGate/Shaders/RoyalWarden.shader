Shader "BlackGate/RoyalWarden"
{
    Properties
    {
        _Hit ("Counter spell", Range(0,1)) = 0
        _Firelight ("Coronation fire", Range(0,1)) = 0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent+30"}
        Pass
        {
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _GateInverse;
            float _GateSide,_Hit,_Firelight;
            float4 _GateSize;
            struct A {float3 p:POSITION; float3 n:NORMAL; float4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 h:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; half4 tint:TEXCOORD2; float3 local:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO};
            V Vert(A a)
            {
                V o=(V)0; UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(a.p);
                o.h=TransformWorldToHClip(o.world); o.n=TransformObjectToWorldNormal(a.n);
                o.tint=a.tint; o.local=a.p; return o;
            }
            float StoneHash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yxz+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float StoneNoise(float3 p)
            {
                float3 g=floor(p),t=frac(p);
                t=t*t*(3-2*t);
                float4 lower=float4(StoneHash(g),StoneHash(g+float3(1,0,0)),StoneHash(g+float3(0,1,0)),StoneHash(g+float3(1,1,0)));
                float4 upper=float4(StoneHash(g+float3(0,0,1)),StoneHash(g+float3(1,0,1)),StoneHash(g+float3(0,1,1)),StoneHash(g+1));
                float4 z=lerp(lower,upper,t.z);
                return lerp(lerp(z.x,z.y,t.x),lerp(z.z,z.w,t.x),t.y);
            }
            half4 Frag(V i, bool frontFace:SV_IsFrontFace):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 gate=mul(_GateInverse,float4(i.world,1)).xyz;
                clip(gate.z*_GateSide);
                if(_GateSide<0)clip(min(_GateSize.x*.5-abs(gate.x),_GateSize.y*.5-abs(gate.y))-gate.z*1.4);
                half3 n=normalize(mul((half3x3)_GateInverse,normalize(i.n)))*(frontFace?1:-1);
                half3 v=normalize(mul((half3x3)_GateInverse,GetWorldSpaceViewDir(i.world)));
                half3 lamp=normalize(half3(-.91,.56,-.43)), kicker=normalize(half3(.71,.29,.54));
                half key=pow(saturate((dot(n,lamp)+.035)/1.035),1.15), bounce=saturate(dot(n,kicker));
                half metal=smoothstep(.44,.62,i.tint.a);
                half bone=smoothstep(.22,.30,i.tint.a)*(1-metal);
                float coarse=StoneNoise(i.local*20+float3(8,19,3));
                float grain=StoneNoise(i.local*float3(134,87,118)+coarse*2.2);
                float pixelSize=max(length(ddx(i.local)),length(ddy(i.local)));
                grain=lerp(grain,.5,smoothstep(.004,.016,pixelSize));
                half pore=1-smoothstep(.09,.28,grain);
                // Cavity shadow is baked into the anatomical meshes. Dry mineral patches, pitted
                // iron and dulled highlights stay fixed on each joint as it moves through the pane.
                half3 base=pow(max(.001,i.tint.rgb),2.2);
                base*=lerp(.955,1.04,coarse)*(1-pore*(.14*bone+.21*metal));
                base*=lerp(half3(1,1,1),half3(1.06,.94,.83),bone*smoothstep(.50,.84,coarse)*.55);
                half rim=pow(1-saturate(dot(n,v)),3);
                half3 hv=normalize(lamp+v),hk=normalize(kicker+v);
                half3 lit=base*(half3(.083,.108,.131)+key*half3(1.10,1.00,.87)+bounce*half3(.105,.203,.270));
                half shine=pow(saturate(dot(n,hv)),lerp(39,75,metal))*(1-.65*pore);
                lit+=shine*lerp(.015*bone*base,half3(.108,.099,.083)+.17*base,metal);
                lit+=metal*pow(saturate(dot(n,hk)),46)*half3(.17,.21,.23);
                lit+=rim*(base*.11+half3(.001,.003,.005));
                half backlight=saturate(.72*abs(n.x)+.35*n.y+.48*n.z);
                lit+=_Firelight*backlight*(base*.47+rim*.23+metal*.075)*half3(1,.42,.09);
                return half4(lerp(lit,half3(1,.88,.64),_Hit*.76),1);
            }
            ENDHLSL
        }
    }
}
