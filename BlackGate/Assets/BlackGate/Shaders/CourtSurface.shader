Shader "BlackGate/CourtSurface"
{
    Properties
    {
        _CueClock("Clock", Float) = 0
        _Royal("Boss sky", Range(0,1)) = 0
        _Floor("Floor colour", 2D) = "white" {}
        _FloorRelief("Floor normal XY, occlusion, roughness", 2D) = "white" {}
        _Wall("Masonry colour", 2D) = "white" {}
        _WallRelief("Masonry relief", 2D) = "white" {}
        _Carving("Dressed stone colour", 2D) = "white" {}
        _CarvingRelief("Dressed stone relief", 2D) = "white" {}
        _MoonDepth("Architectural shadows",2D)="white" {}
        _CourtScale("Court scale",Vector)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float3 MoonProjection(float3 local)
        {
            float2 ground=local.xz-local.y*float2(-.92,.22);
            return float3((ground+float2(2.6,.5))/float2(5.6,4.8),(.0-local.y+1.8)/2.7);
        }
        ENDHLSL
        Pass
        {
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _CueClock, _Royal;
            float4 _CourtScale;
            CBUFFER_END
            float4x4 _GateInverse;
            TEXTURE2D(_Floor); SAMPLER(sampler_Floor);
            TEXTURE2D(_FloorRelief); TEXTURE2D(_Wall); TEXTURE2D(_WallRelief);
            TEXTURE2D(_Carving); TEXTURE2D(_CarvingRelief);
            TEXTURE2D(_MoonDepth); SAMPLER(sampler_MoonDepth);
            float MoonVisibility(float3 local,float3 normal)
            {
                float3 coord=MoonProjection(local+normal*.0023);
                float visible=0;
                [unroll]for(int j=-1;j<=1;j++)[unroll]for(int k=-1;k<=1;k++)
                {
                    float depth=SAMPLE_TEXTURE2D(_MoonDepth,sampler_MoonDepth,coord.xy+float2(k,j)*.00078).r;
                    visible+=step(coord.z-.0017,depth);
                }
                return visible/9;
            }
            struct Attributes {float4 pos:POSITION; float3 normal:NORMAL; float4 tint:COLOR; float2 finish:TEXCOORD0;};
            struct Varyings {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 tint:COLOR; float finish:TEXCOORD2;};
            Varyings Vert(Attributes a)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(a.pos.xyz);
                o.clip=TransformWorldToHClip(world);
                o.p=mul(_GateInverse,float4(world,1)).xyz;
                o.n=mul((float3x3)_GateInverse,TransformObjectToWorldNormal(a.normal));
                o.tint=a.tint.rgb; o.finish=a.finish.x;
                return o;
            }
            float3 lampLight(float3 p,float3 n,float3 eye,float3 source,float3 radiance,
                             float3 albedo,float reflectivity,float roughness)
            {
                float3 delta=source-p;
                float d2=max(.00001,dot(delta,delta));
                float3 light=delta*rsqrt(d2);
                float diffuse=saturate(dot(n,light));
                float gloss=pow(saturate(dot(n,normalize(light+eye))),lerp(110,15,roughness));
                return radiance*(diffuse*albedo+reflectivity*gloss)/(1+81*d2);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), p=i.p;
                float3 view=normalize(mul(_GateInverse,float4(_WorldSpaceCameraPos,1)).xyz-p);
                bool paving=i.finish>3.5 && i.finish<4.5;
                bool masonry=i.finish>4.5 && i.finish<5.5;
                bool leaf=i.finish>5.5;
                bool brass=i.finish>.5 && i.finish<1.5;
                bool flame=i.finish>1.5 && i.finish<2.5;
                float3 axes=abs(n);
                float3 u,v;
                if(axes.y>=axes.x && axes.y>=axes.z){u=float3(1,0,0);v=float3(0,0,-sign(n.y));}
                else if(axes.x>axes.z){u=float3(0,0,-sign(n.x));v=float3(0,1,0);}
                else {u=float3(sign(n.z),0,0);v=float3(0,1,0);}
                float2 uv=float2(dot(p,u),dot(p,v))*(paving?2.1:(masonry?2.25:4.2));
                float3 photo; float4 relief;
                if(paving){
                    photo=SAMPLE_TEXTURE2D(_Floor,sampler_Floor,uv).rgb;
                    relief=SAMPLE_TEXTURE2D(_FloorRelief,sampler_Floor,uv);
                }else if(masonry){
                    photo=SAMPLE_TEXTURE2D(_Wall,sampler_Floor,uv).rgb;
                    relief=SAMPLE_TEXTURE2D(_WallRelief,sampler_Floor,uv);
                }else{
                    photo=SAMPLE_TEXTURE2D(_Carving,sampler_Floor,uv).rgb;
                    relief=SAMPLE_TEXTURE2D(_CarvingRelief,sampler_Floor,uv);
                }
                float3 dye=SRGBToLinear(i.tint);
                #ifdef UNITY_COLORSPACE_GAMMA
                photo=SRGBToLinear(photo);
                #endif
                float3 base=photo*(paving?1.65:1.10)*lerp(float3(.61,.63,.60),float3(1.42,1.38,1.27),i.tint);
                if(!paving && !masonry)base=lerp(dye*.68,base,.42);
                float rough=saturate(lerp(.24,.83,relief.a)-(paving?.16:0));
                float shine=paving?.17:.058;
                if(brass){base=dye*(.42+dot(photo,float3(.21,.71,.08))*.57);rough=.32;shine=.28;}
                if(leaf){base=dye;rough=.88;shine=.035;}
                float2 bump=(relief.rg*2-1)*(brass||leaf?.095:(paving?.73:.65));
                n=normalize(n+(u-n*dot(u,n))*bump.x+(v-n*dot(v,n))*bump.y);
                float3 key=normalize(float3(-.92,1,.22)), rim=normalize(float3(.6,.40,.40));
                float direct=MoonVisibility(p/_CourtScale.xyz,normalize(i.n));
                float sky=saturate(n.y*.5+.5);
                float shadow=lerp(.47,1,relief.b);
                float3 light=lerp(float3(.070,.076,.10),float3(.19,.25,.37),sky);
                light+=direct*saturate(dot(n,key))*float3(1.08,1.13,1.29)+saturate(dot(n,rim))*float3(.12,.105,.11);
                // Arcades shelter the outer edges; the central aisle catches a strip of direct moonlight.
                if(paving) light*=lerp(.98,.60,smoothstep(.24,.54,abs(p.x)));
                float3 colour=base*light*shadow;
                colour+=direct*shine*pow(saturate(dot(n,normalize(key+view))),lerp(95,17,rough))*float3(.42,.54,.70);
                float wick=.95+.033*sin(_CueClock*2.8+p.z*10)+.015*sin(_CueClock*5.1);
                float z=.165+clamp(round((p.z-.165)/.606),0,3)*.606;
                float3 lantern=float3(3.55,1.27,.31)*wick;
                colour+=lampLight(p,n,view,float3(-.38,-.054,z),lantern,base,shine,rough);
                colour+=lampLight(p,n,view,float3(.38,-.054,z),lantern,base,shine,rough);
                colour+=lampLight(p,n,view,float3(.40,.265,2.37),float3(.21,.72,.83),base,shine,rough);
                if(flame)colour=dye*(1.26*wick);
                float haze=saturate((p.z-.58)*.15);
                colour=lerp(colour,float3(.050,.064,.092),min(.31,haze));
                float luma=dot(colour,float3(.2126,.7152,.0722));
                colour=lerp(colour,lerp(luma.xxx,colour,.68)*float3(.41,.47,.58),_Royal);
                if(flame)colour+=dye.rgb*float3(.55,.28,.10)*wick;
                #ifdef UNITY_COLORSPACE_GAMMA
                colour=LinearToSRGB(colour);
                #endif
                return half4(colour,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "BakeMoon"
            Tags {"LightMode"="CourtMoonBake"}
            Cull Off ZTest Always ZWrite Off Blend One One BlendOp Min
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BakeVert
            #pragma fragment BakeFrag
            struct BakeInput {float4 p:POSITION;};
            struct BakeOutput {float4 clip:SV_POSITION; float depth:TEXCOORD0;};
            BakeOutput BakeVert(BakeInput a)
            {
                BakeOutput o;
                float3 uvz=MoonProjection(mul(unity_ObjectToWorld,a.p).xyz);
                float2 ndc=uvz.xy*2-1;
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y=-ndc.y;
                #endif
                o.clip=float4(ndc,.5,1);o.depth=saturate(uvz.z);
                return o;
            }
            half4 BakeFrag(BakeOutput i):SV_Target{return i.depth.xxxx;}
            ENDHLSL
        }
    }
}
