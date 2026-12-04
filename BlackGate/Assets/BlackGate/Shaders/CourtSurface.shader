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
        [HideInInspector] _CourtSpellPoint("Spell position and energy",Vector)=(0,0,0,0)
        [HideInInspector] _CourtSpellInk("Spell colour and radius",Vector)=(0,0,0,0)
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
            float4 _CourtSpellPoint, _CourtSpellInk;
            CBUFFER_END
            float4x4 _GateInverse;
            TEXTURE2D(_Floor); SAMPLER(sampler_Floor);
            TEXTURE2D(_FloorRelief); TEXTURE2D(_Wall); TEXTURE2D(_WallRelief);
            TEXTURE2D(_Carving); TEXTURE2D(_CarvingRelief);
            TEXTURE2D(_MoonDepth); SAMPLER(sampler_MoonDepth);
            #include "CourtSpellLight.hlsl"
            float MoonVisibility(float3 local,float3 normal)
            {
                float3 coord=MoonProjection(local+normal*.0023);
                float visible=0;
                // Spread a fixed disc across a penumbra near the paving. Orthographic
                // depth keeps the grain on a pier crisp while softening long cast shadows.
                const float2 disc[12]={
                    float2(.13,.06),float2(-.23,.21),float2(.37,-.24),float2(-.39,-.36),
                    float2(.26,.53),float2(-.04,-.65),float2(-.59,.36),float2(.71,.18),
                    float2(-.73,-.36),float2(.46,-.74),float2(.03,.91),float2(-.39,.81)};
                float radius=lerp(.0028,.012,saturate((.39-local.y)*1.65));
                [unroll] for(int k=0;k<12;k++)
                {
                    float depth=SAMPLE_TEXTURE2D(_MoonDepth,sampler_MoonDepth,coord.xy+disc[k]*radius).r;
                    visible+=step(coord.z-.0017,depth);
                }
                return visible/12;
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
                             float3 albedo,float reflectivity,float roughness,float housing)
            {
                float3 delta=source-p;
                float d2=max(.00001,dot(delta,delta));
                float3 light=delta*rsqrt(d2);
                float diffuse=saturate(dot(n,light));
                float gloss=pow(saturate(dot(n,normalize(light+eye))),lerp(110,15,roughness));
                float reach=1-smoothstep(.15,.67,d2);
                // The lamp's metal shoe blocks the direct wick below it. The
                // surrounding capstones still catch a graduated pool of honey light.
                float foot=smoothstep(.022,.079,delta.y)*(1-smoothstep(.013,.072,length(delta.xz)));
                return radiance*(diffuse*albedo+reflectivity*gloss)*(1-housing*foot)*reach/(1+82*d2);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), p=i.p;
                float3 view=normalize(mul(_GateInverse,float4(_WorldSpaceCameraPos,1)).xyz-p);
                bool paving=i.finish>3.5 && i.finish<4.5;
                bool masonry=i.finish>4.5 && i.finish<5.5;
                bool leaf=i.finish>5.5 && i.finish<6.5;
                bool glass=i.finish>6.5 && i.finish<7.5;
                bool window=i.finish>7.5;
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
                if(!paving && !masonry)base=lerp(dye*.78,base,.42);
                // Retain mortar, pores and bevels while pulling soot-coloured
                // patches into the cooler palette of the ghost cloth.
                if(paving || masonry){
                    float value=dot(base,float3(.2126,.7152,.0722));
                    float3 stoneInk=paving?float3(.94,.99,1.02):float3(1.02,.99,.97);
                    base=lerp(base,value*stoneInk,.36)*.95+float3(.008,.009,.010);
                }
                float rough=saturate(lerp(.24,.83,relief.a)-(paving?.16:0));
                float shine=paving?.17:.058;
                if(brass){base=dye*(.42+dot(photo,float3(.21,.71,.08))*.57);rough=.32;shine=.28;}
                if(leaf){base=dye;rough=.88;shine=.035;}
                float2 bump=(relief.rg*2-1)*(brass||leaf?.095:(paving?.59:.53));
                n=normalize(n+(u-n*dot(u,n))*bump.x+(v-n*dot(v,n))*bump.y);
                float3 key=normalize(float3(-.92,1,.22)), rim=normalize(float3(.6,.40,.40));
                float direct=MoonVisibility(p/_CourtScale.xyz,normalize(i.n));
                float sky=saturate(n.y*.5+.5);
                float shadow=lerp(.57,1,relief.b);
                float3 light=lerp(float3(.103,.122,.16),float3(.245,.32,.445),sky);
                light+=direct*saturate(dot(n,key))*float3(1.26,1.16,1.07)+saturate(dot(n,rim))*float3(.19,.17,.16);
                // Arcades shelter the outer edges; the central aisle catches a strip of direct moonlight.
                if(paving) light*=lerp(1,.77,smoothstep(.24,.54,abs(p.x)));
                float3 colour=base*light*shadow;
                colour+=direct*shine*pow(saturate(dot(n,normalize(key+view))),lerp(95,17,rough))*float3(.42,.54,.70);
                float wick=.95+.033*sin(_CueClock*2.8+p.z*10)+.015*sin(_CueClock*5.1);
                float z=.165+clamp(round((p.z-.165)/.606),0,2)*.606;
                float3 lantern=float3(6.48,2.71,.81)*wick;
                colour+=lampLight(p,n,view,float3(-.38,-.065,z)*_CourtScale.xyz,lantern,base,shine,rough,.76);
                colour+=lampLight(p,n,view,float3(.38,-.065,z)*_CourtScale.xyz,lantern,base,shine,rough,.76);
                colour+=lampLight(p,n,view,float3(.40,.265,2.37)*_CourtScale.xyz,float3(.46,.40,.83),base,shine,rough,0);
                if(brass)colour+=dye*(.065+pow(1-saturate(dot(n,view)),3)*.24);
                if(flame)colour=dye*(1.47*wick);
                if(window){
                    float3 gp=p/_CourtScale.xyz;
                    float lightPocket=.5+.5*cos(gp.y*13.6+.52*sin(gp.z*8)+gp.x*.5);
                    float oldGlass=.5+.5*sin(gp.y*85+1.8*sin(gp.x*63+gp.z*69));
                    colour=dye*(.35+.66*lightPocket+.16*oldGlass);
                    colour+=float3(.13,.08,.035)*lightPocket*lightPocket;
                }
                if(glass){
                    float2 pane=(p.xy/_CourtScale.xy-float2(.40,.26457))/.11858;
                    float ripple=.5+.5*sin(pane.x*19+pane.y*9+1.3*sin(pane.y*12)+photo.g*3);
                    float backlight=saturate(1-length(pane-float2(-.17,.21))*.83);
                    float reflection=pow(saturate(1-abs(pane.x*.80+pane.y*.43+.26+view.x*.20)*7),2);
                    colour=dye*(.51+.73*backlight+.43*ripple)+reflection*float3(.14,.17,.19);
                }
                float haze=saturate((p.z-.82)*.092);
                colour+=CourtSpellBounce(p,n,base);
                colour=lerp(colour,float3(.072,.105,.158),min(.20,haze));
                float luma=dot(colour,float3(.2126,.7152,.0722));
                colour=lerp(colour,lerp(luma.xxx,colour,.80)*float3(.52,.54,.71),_Royal);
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
