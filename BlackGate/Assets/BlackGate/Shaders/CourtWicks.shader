Shader "BlackGate/CourtWicks"
{
    Properties
    {
        _CueClock("Clock",Float)=0
        _Royal("Boss sky",Range(0,1))=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _CueClock,_Royal;
            CBUFFER_END
            struct A { float4 position:POSITION; float2 uv:TEXCOORD0; float4 seed:COLOR; };
            struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float2 ink:TEXCOORD1; };
            V Vert(A a)
            {
                V o;
                o.position=TransformObjectToHClip(a.position.xyz);
                o.uv=a.uv;
                o.ink=a.seed.rg;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                // Only six small patches drawn at the panes of the actual lanterns.
                float2 uv=i.uv;
                float2 wick=(uv-float2(.5,.235))*float2(1,1.29);
                float3 glow=float3(.19,.080,.017)*exp2(-dot(wick,wick)*119);
                float seed=i.ink.r*11.3;
                float time=_CueClock;
                // Two mid-distance chimneys put a wisp of the title's spirit flame
                // into the real architecture. Each plume winds at its own slow pace.
                if(i.ink.g>.5){
                    float h=saturate((uv.y-.47)/.43);
                    float turn=seed+time*.84-h*7.2;
                    float centre=.50+h*.060*sin(time*.47+seed)+(.025+.101*h)*sin(turn);
                    float width=.009+h*.012+.009*abs(cos(turn));
                    float edgeDistance=(uv.x-centre)/width;
                    float vapour=exp2(-edgeDistance*edgeDistance);
                    float rim=exp2(-abs(edgeDistance-.69)*3.8)*.29;
                    float taper=smoothstep(0,.13,h)*(1-smoothstep(.47,1,h));
                    float breath=.44+.52*smoothstep(-.65,.74,sin(time*.66+seed*1.3));
                    glow+=lerp(float3(.17,.079,.025),float3(.096,.17,.28),h)
                        *(vapour+rim)*breath*taper;
                }
                [unroll] for(int j=0;j<5;j++)
                {
                    float a=seed+j*2.39996;
                    float phase=frac(time*(.118+.009*j)+j*.197+i.ink.r);
                    float envelope=smoothstep(0,.18,phase)*(1-smoothstep(.70,1,phase));
                    float2 orbit=float2(.5+.047*sin(a)+(.075+.20*phase)*sin(a+phase*5.8),
                                        .30+.62*phase+.032*sin(a-phase*8));
                    float2 offset=(uv-orbit)*float2(1,1.29);
                    float d2=dot(offset,offset);
                    float radius=.007+.003*(.5+.5*sin(a*2));
                    float aa=max(.0016,length(fwidth(uv))*.35);
                    float core=1-smoothstep(max(0,radius-aa),radius+aa,sqrt(d2));
                    float scatter=exp2(-d2/(radius*radius*4))*.23;
                    float twinkle=.72+.28*cos(a+time*2.2);
                    float3 ink=j==2?float3(.73,.65,1):float3(1,.57,.19);
                    glow+=ink*(core+scatter)*envelope*twinkle;
                }
                float2 edge=min(uv,1-uv);
                glow*=smoothstep(0,.055,min(edge.x,edge.y))*lerp(1,.20,_Royal);
                #ifdef UNITY_COLORSPACE_GAMMA
                glow=LinearToSRGB(glow);
                #endif
                return half4(glow,0);
            }
            ENDHLSL
        }
    }
}
