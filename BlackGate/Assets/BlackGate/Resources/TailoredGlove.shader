Shader "BlackGate/TailoredGlove"
{
    Properties { _Cloth("Wool sleeve",Float)=0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _GateInverse;
            float _GateSide, _Cloth;
            struct A { float4 p:POSITION; float3 n:NORMAL; float3 cut:TEXCOORD1; float4 digit:TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;
                float3 cut:TEXCOORD2; float4 digit:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A a)
            {
                V v=(V)0;
                UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
                v.world=TransformObjectToWorld(a.p.xyz); v.p=TransformWorldToHClip(v.world);
                v.normal=TransformObjectToWorldNormal(a.n); v.cut=a.cut;v.digit=a.digit;
                return v;
            }
            float Hash(float3 p)
            {
                p=frac(p*.1031);p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Grain(float3 p)
            {
                float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                    lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+1),f.x),f.y),f.z);
            }
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(mul(_GateInverse,float4(i.world,1)).z*_GateSide);
                float3 p=i.cut;
                float4 f=i.digit;
                float grain=Grain(float3(p.x*480,p.y*900,p.z*540))-.5;
                float wear=Grain(p*65)-.5;
                float back=1-smoothstep(-.021,-.006,p.z);
                float finger=smoothstep(.04,.34,f.x);
                float gusset=finger*smoothstep(.48,.86,abs(f.z))*(1-smoothstep(.45,.95,f.w));
                float cord=finger*(1-smoothstep(.028,.12,abs(abs(f.z)-.70)))*smoothstep(-.12,.34,f.w);
                float knuckle=finger*smoothstep(.10,.68,f.w);
                float joint=min(abs(f.y-1),abs(f.y-2));
                float crease=knuckle*exp(-joint*joint*48)*cos(f.y*70+abs(f.z)*1.8);
                float cap=knuckle*exp(-joint*joint*12)+.65*smoothstep(2.35,3,f.y);
                // A curved yoke below the knuckles, with a short saddle seam.
                float yoke=p.y-.023+.006*cos((p.x+.008)*86)-.032*p.x;
                float seam=(1-smoothstep(.00028,.0011,abs(yoke)))*back*(1-finger);
                float edge=abs(abs(p.x+.001)-(.031+.004*sin(p.y*82)));
                float sideSeam=(1-smoothstep(.00022,.0010,edge))*back*smoothstep(-.046,-.033,p.y)*(1-smoothstep(.003,.024,p.y));
                float stitch=seam*smoothstep(-.25,.6,sin(p.x*1550))+sideSeam*smoothstep(-.25,.6,sin(p.y*1500));
                half3 pigment=lerp(half3(.041,.048,.056),half3(.103,.052,.049),saturate(.22+back*.64+knuckle*.30+.24*wear));
                pigment=lerp(pigment,half3(.032,.034,.037),gusset*.86);
                pigment*=1+.32*grain+.28*wear;
                pigment+=saturate(cap)*half3(.026,.017,.011)+stitch*half3(.040,.029,.019)+cord*half3(.014,.010,.007);
                float relief=.00021*grain+.00037*crease+.00027*cord-.00023*(seam+sideSeam);
                half gloss=lerp(.054,.11,saturate(cap+back*.25))*(1-.40*gusset);
                if(_Cloth>.5)
                {
                    float theta=atan2(p.z+.010,p.x+.003);
                    float weave=.5*sin(theta*86+p.y*1070)*sin(theta*84-p.y*920);
                    float strap=smoothstep(-.089,-.086,p.y)*(1-smoothstep(-.063,-.060,p.y));
                    float welt=1-smoothstep(.00025,.0016,min(abs(p.y+.085),abs(p.y+.062)));
                    float stitchRow=(1-smoothstep(.00016,.00074,abs(p.y+.082)))*smoothstep(-.6,.35,sin(theta*53));
                    pigment=lerp(half3(.051,.058,.070)*(1+.18*weave+.26*wear),half3(.078,.051,.048)*(1+.2*grain),strap);
                    pigment+=welt*half3(.029,.021,.014)+stitchRow*half3(.093,.063,.039);
                    gloss=lerp(.019,.068,strap);
                    relief=.00018*grain+.00011*weave*(1-strap)+.00023*welt;
                }
                float3 normal=normalize(i.normal);
                float3 bx=cross(ddy(i.world),normal),by=cross(normal,ddx(i.world));
                float det=dot(ddx(i.world),bx);
                normal=normalize(normal-(ddx(relief)*bx+ddy(relief)*by)*sign(det)/max(abs(det),1e-10));
                half3 n=normalize(mul((half3x3)_GateInverse,normal));
                half3 view=normalize(mul((half3x3)_GateInverse,GetWorldSpaceNormalizeViewDir(i.world)));
                half3 key=normalize(half3(-.66,.69,-.52));
                half diffuse=smoothstep(-.55,.95,dot(n,key));
                half3 illumination=lerp(half3(.28,.32,.43),half3(1.10,.94,.82),diffuse);
                half spec=pow(saturate(dot(n,normalize(view+key))),29);
                half rim=pow(1-saturate(dot(view,n)),2.5)*smoothstep(-.62,.70,dot(n,half3(.68,.18,.65)));
                return half4(pigment*illumination+spec*gloss*half3(.94,.84,.74)+rim*half3(.044,.057,.078),1);
            }
            ENDHLSL
        }
    }
}
