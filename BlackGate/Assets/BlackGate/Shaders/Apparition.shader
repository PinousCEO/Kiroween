Shader "BlackGate/Apparition"
{
    Properties { _Pull("Infall",Float)=0 _Bend("Trailing offset",Vector)=(0,0,0,0)  _Accent("Lantern colour", Color)=(.4,.9,.8,1)  _CueClock("Clock", Float) = 0 _Stream("Ribbon", Float) = 0 _StreamOpacity("Stream opacity", Range(0,1)) = 1 _Cull("Cull", Float) = 2 _SpellAperture("Clip spell edges at bezel",Float)=0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PortalField.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Accent, _Bend; float _Pull; float _CueClock, _Stream, _Cull, _StreamOpacity, _SpellAperture;
            CBUFFER_END
            float4x4 _GateInverse;
            float4 _GateSize;
            float _GateSide;
            struct A { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 colour:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half4 colour:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A a)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=a.pos.xyz;
                if (_Stream < .5)
                {
                    float hem=pow(1-a.uv.y,2);
                    p.xz *= 1-.32*_Pull*hem;
                    p.y -= .52*_Pull*hem;
                    p.xz += _Bend.xz*hem;
                    float phase=dot(TransformObjectToWorld(float3(0,0,0)),float3(2,3,4));
                    p.x += .17*hem*sin(_CueClock*3.8 + 5*a.uv.y + phase);
                    p.y += .075*hem*sin(18.85*a.uv.x + _CueClock*3.2 + phase);
                }
                o.world=TransformObjectToWorld(p); o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(a.normal); o.uv=a.uv; o.colour=a.colour; return o;
            }
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 gate=mul(_GateInverse,float4(i.world,1)).xyz;
                clip(gate.z*_GateSide);
                if((_SpellAperture>.5 || _Pull>.5) && abs(gate.z)<.018)
                {
                    float2 edge=_GateSize.xy*.5-abs(gate.xy);
                    clip(min(edge.x,edge.y)+abs(gate.z));
                }
                if (_Stream > .5)
                {
                    float coverage=1;
                    if(i.uv.y<1.5)
                    {
                        float2 local=i.uv*2-1;
                        float d=dot(local,local);
                        coverage=exp2(-d*4.8)*saturate(1-d);
                    }
                    else if(i.uv.y<2.5) coverage=pow(saturate(1-abs(i.uv.x*2-1)),2);
                    else if(i.uv.y<5.5)
                    {
                        float across=i.uv.y-4;
                        float wisps=PortalNoise(float2(i.uv.x*9-_CueClock*.83,across*3));
                        float drift=.5+.13*sin(i.uv.x*11-_CueClock*1.5);
                        float core=exp2(-abs(across-drift)*14);
                        coverage=(.22+core*.78)*smoothstep(.15,.77,wisps);
                    }
                    else
                    {
                        // Barycentric edges keep the bevel bright, even on the room
                        // side where there are no virtual lamps in passthrough.
                        float2 b=float2(i.uv.x,i.uv.y-6);
                        float edge=min(1-b.x-b.y,min(b.x,b.y));
                        float bevel=1-smoothstep(.018,.095,edge);
                        coverage=.76+.24*bevel;
                        i.colour.rgb*=.75+.62*bevel;
                    }
                    float alpha=i.colour.a*coverage*_StreamOpacity;
                    return half4(i.colour.rgb*alpha*1.50,alpha);
                }
                float3 n=normalize(i.normal);
                float rim=pow(1-saturate(dot(n,normalize(GetWorldSpaceViewDir(i.world)))),2);
                float h=i.uv.y;
                float folds=.5+.5*cos(i.uv.x*31.416+1.7*sin(h*4+_CueClock*1.4));
                float3 skin=lerp(_Accent.rgb*.38+float3(.07,.04,.13),_Accent.rgb,saturate(h+.4*folds));
                skin=lerp(skin,float3(1.05,1.16,1.13),smoothstep(.27,.85,h)*(.63+.27*n.y));
                skin+=rim*(.25+.55*_Accent.rgb);
                float2 face=float2(abs(i.uv.x-.5),h);
                float eye=length((face-float2(.054,.622))/float2(.022,.073));
                float mouth=length(float2(face.x/.024,(h-.474-38*face.x*face.x)/.010));
                float sockets=(1-smoothstep(.81,1.20,min(eye,mouth)));
                skin=lerp(skin,float3(.018,.065,.102),sockets*.98);
                float cheek=length((face-float2(.092,.498))/float2(.033,.036));
                skin=lerp(skin,float3(1.0,.32,.46),(1-smoothstep(.22,1,cheek))*.62);
                float shine=length((float2(i.uv.x-.5+sign(i.uv.x-.5)*-.054+.004,h-.649))/float2(.006,.014));
                skin=lerp(skin,float3(.96,1.15,1.14),1-smoothstep(.4,1,shine));
                float seamLight=_Pull*.55*(1-smoothstep(.002,.018,abs(gate.z)));
                skin=lerp(skin,float3(.92,1.04,.90),seamLight);
                float alpha=lerp(.22,.98,smoothstep(0,.49,h))+.12*rim;
                return half4(skin*saturate(alpha), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
