Shader "BlackGate/LanternVisitor"
{
    Properties
    {
        _Accent("Hem tint", Color)=(.60,.88,.95,1)
        _VeilMotion("Lag XZ, clock, phase",Vector)=(0,0,0,0)
        _Eyes("Look XY and lid opening",Vector)=(0,0,1,0)
        _LampDirection("Direction towards the monitor",Vector)=(0,0,1,0)
        _GhostHalf("Side of physical monitor",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+30" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Back ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Accent, _VeilMotion, _Eyes, _LampDirection;
                float _GhostHalf;
            CBUFFER_END
            float4x4 _GateInverse;
            struct Attributes
            {
                float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float3 face:TEXCOORD2;
                half h:TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=v.positionOS.xyz;
                float h=v.uv.y;
                float hem=1-smoothstep(.13,.60,h);
                float time=_VeilMotion.z;
                float phase=_VeilMotion.w;
                // Lower fabric follows changes of course while the hood holds its shape.
                p.xz+=hem*(float2(_VeilMotion.x,_VeilMotion.y)
                          +float2(.040*sin(2.0*time+phase+h*5),.020*cos(1.8*time+phase)));
                // The UV seam has many samples at the underside's single pole.
                // A longitudinal wave must vanish at that pole to keep it closed.
                p.y+=.025*hem*smoothstep(0,.14,h)*sin(v.uv.x*25.13274+time*2.7+phase);
                o.world=TransformObjectToWorld(p);
                o.positionCS=TransformWorldToHClip(o.world);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.face=v.positionOS.xyz;
                o.h=h;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float panelZ=mul(_GateInverse,float4(i.world,1)).z;
                clip(panelZ*_GhostHalf);
                half3 n=normalize(i.normalWS);
                half3 view=normalize(GetWorldSpaceViewDir(i.world));
                half ndv=saturate(dot(n,view));
                half fresnel=(1-ndv)*(1-ndv);
                // Pearly sky on the dome, transmission through the tinted flutes,
                // and a warm grazing light always coming from the actual monitor.
                half ceiling=saturate(.55+.45*dot(n,half3(-.35,.86,.37)));
                half hood=smoothstep(.15,.75,i.h);
                half3 hem=lerp(half3(.26,.34,.49),_Accent.rgb,.64);
                half3 pearl=lerp(half3(.62,.73,.86),half3(.97,.98,.96),ceiling);
                half3 colour=lerp(hem,pearl,.23+.72*hood)*(.69+.33*ceiling);
                half wrap=saturate(dot(n,_LampDirection.xyz)*.50+.5);
                half warm=wrap*wrap*fresnel;
                colour+=fresnel*(half3(.08,.13,.18)+.11*_Accent.rgb);
                colour+=warm*half3(.22,.105,.026);
                half crownSheen=saturate(dot(reflect(-view,n),half3(-.35,.86,.37)));
                colour+=half3(.055,.067,.073)*pow(crownSheen,14)*hood;

                // Ink ovals are cut into the front of the hood. Blink and gaze
                // reshape only this pair, retaining a clear silhouette at a distance.
                float2 q=i.face.xy-float2(_Eyes.x,.225+_Eyes.y);
                q.x=abs(q.x)-.155;
                q.y/=max(.12,_Eyes.z);
                q.y=max(abs(q.y)-.054,0);
                float sdf=length(q)-.042;
                float pixel=max(.0015,fwidth(sdf));
                half eye=(1-smoothstep(-pixel,pixel,sdf))*step(.10,i.face.z);
                colour=lerp(colour,half3(.0065,.011,.023),eye);
                half opacity=lerp(.76,.985,smoothstep(.12,.55,i.h));
                opacity=saturate(opacity+.055*fresnel+.012*eye);
                return half4(colour*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
