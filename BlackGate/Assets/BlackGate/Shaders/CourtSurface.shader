Shader "BlackGate/CourtSurface"
{
    Properties
    {
        _CueClock("Clock", Float) = 0
        _Royal("Boss dusk", Range(0,1)) = 0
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
            TEXTURE2D(_MoonDepth); SAMPLER(sampler_MoonDepth);
            float MoonVisibility(float3 local,float3 normal)
            {
                float3 coord=MoonProjection(local+normal*.0030);
                float3 dx=ddx(coord),dy=ddy(coord);
                float determinant=dx.x*dy.y-dx.y*dy.x;
                float2 slope=0;
                if(abs(determinant)>1e-13)
                    slope=clamp(float2(dx.z*dy.y-dx.y*dy.z,dx.x*dy.z-dx.z*dy.x)/determinant,-6,6);
                float bias=.00085+min(.005,dot(abs(slope),float2(.00049,.00049)));
                // The bake stores nearest depth. Compare each tap at the receiver's
                // projected depth there so steeply sloped curved roofs don't stipple.
                const float2 disk[12]={
                    float2(.12,.00),float2(-.18,.20),float2(.05,-.40),float2(.29,.35),
                    float2(-.54,-.11),float2(.51,-.32),float2(-.17,.64),float2(-.34,-.65),
                    float2(.73,.27),float2(-.77,.34),float2(.35,-.84),float2(.24,.93)};
                float visible=0;
                [unroll]for(int k=0;k<12;k++)
                {
                    float2 offset=disk[k]*.0022;
                    float depth=SAMPLE_TEXTURE2D(_MoonDepth,sampler_MoonDepth,coord.xy+offset).r;
                    visible+=smoothstep(-.0031,0,depth-coord.z-dot(offset,slope)+bias);
                }
                return any(coord.xy<=0)||any(coord.xy>=1)?1:visible/12;
            }
            struct Attributes {float4 pos:POSITION; float3 normal:NORMAL; float4 tint:COLOR; float2 finish:TEXCOORD0;};
            struct Varyings {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 tint:COLOR; float2 finish:TEXCOORD2;};
            Varyings Vert(Attributes a)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(a.pos.xyz);
                o.clip=TransformWorldToHClip(world);
                o.p=mul(_GateInverse,float4(world,1)).xyz;
                o.n=mul((float3x3)_GateInverse,TransformObjectToWorldNormal(a.normal));
                o.tint=a.tint.rgb; o.finish=a.finish;
                return o;
            }
            float3 LanternBounce(float3 p,float3 n,float3 view,float3 source,
                                 float3 albedo,float sheen,float spread)
            {
                float3 delta=(source-p)*_CourtScale.xyz;
                float distance2=max(.00005,dot(delta,delta));
                float3 light=delta*rsqrt(distance2);
                float diffuse=saturate(.15+.85*dot(n,light));
                float reflection=pow(saturate(dot(n,normalize(light+view))),16);
                float falloff=rcp(1+distance2*spread);
                return falloff*falloff*float3(2.80,1.27,.49)*(albedo*diffuse+sheen*reflection);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), p=i.p/max(_CourtScale.xyz,.001);
                float3 view=normalize(mul(_GateInverse,float4(_WorldSpaceCameraPos,1)).xyz-i.p);
                float material=i.finish.x, height=saturate(i.finish.y);
                bool brass=material>.5 && material<1.5;
                bool litGlass=material>1.5 && material<2.5;
                bool roof=material>2.5 && material<3.5;
                bool paving=material>3.5 && material<4.5;
                bool foliage=material>5.5;
                float3 base=SRGBToLinear(i.tint);
                if(foliage)
                    base*=lerp(float3(.46,.54,.72),float3(1.01,1.17,1.18),height);
                if(roof)
                    base*=lerp(float3(.64,.73,.97),float3(1.04,1.22,1.12),smoothstep(.04,.90,height));
                float3 key=normalize(float3(-.92,1,.22));
                float moon=MoonVisibility(p,n);
                float hemisphere=saturate(.50+.50*n.y);
                float facing=dot(n,key);
                float diffuse=smoothstep(-.12,.92,facing);
                float3 fill=lerp(float3(.12,.095,.28),float3(.33,.39,.68),hemisphere);
                float3 bounce=float3(.125,.073,.105)*saturate(-n.z*.74+.26);
                float rim=saturate(dot(n,normalize(float3(.74,.32,-.36))));
                float3 colour=base*(fill+bounce+float3(.72,.83,1.02)*diffuse*lerp(.12,1,moon)+float3(.055,.19,.20)*rim*rim);
                // Broad satin reflections follow the sculpted curves of shingles, pots and trim.
                float sheen=brass?.26:(roof?.080:(foliage?.031:.042));
                float gloss=pow(saturate(dot(n,normalize(view+key))),brass?30:17);
                colour+=sheen*gloss*moon*(brass?float3(1,.73,.45):float3(.64,.76,.92));
                float edge=1-saturate(dot(n,view));
                colour+=float3(.012,.028,.044)*(edge*edge)*(.26+.74*hemisphere);
                // Keep the apron subdued so small projectiles and white ghost hems read at the glass.
                if(paving)colour*=.67+.14*smoothstep(.10,1.5,p.z);
                float wick=.98+.021*sin(_CueClock*2.7+p.z*3)+.011*sin(_CueClock*4.1);
                float postZ=.165+clamp(round((p.z-.165)/.606),0,2)*.606;
                float3 warm=LanternBounce(p,n,view,float3(-.38,-.077,postZ),base,sheen,33)
                           +LanternBounce(p,n,view,float3(.38,-.077,postZ),base,sheen,33)
                           +LanternBounce(p,n,view,float3(.42,.158,2.433),base,sheen,24);
                // A diffuse honey-coloured pool under each glass lantern. The floor
                // receives it in court metres, including the bevels between pavers.
                float2 foot=p.xz-float2(p.x<0?-.38:.38,postZ);
                float pool=exp2(-dot(foot,foot)*80)*smoothstep(.18,.90,n.y)
                          *(1-smoothstep(-.203,-.11,p.y));
                warm+=pool*float3(.32,.105,.022)*(.4+base);
                // Light spills sideways from the two round panes onto the stucco
                // and its inset frames. Keep this falloff local to the front wall.
                float2 paneDistance=float2(abs(p.x-.42)-.204,p.y+.0465);
                float glassSpill=exp2(-115*dot(paneDistance,paneDistance)-22*abs(p.z-2.465));
                warm+=base*float3(.80,.32,.09)*glassSpill;
                colour+=warm*wick;
                float distanceFade=smoothstep(1.2,4.30,p.z);
                colour=lerp(colour,float3(.060,.067,.148),.30*distanceFade);
                colour*=lerp(float3(1,1,1),float3(.65,.56,.82),_Royal);
                if(litGlass)
                {
                    // A hot low wick shines up through amber glass. Height is local to
                    // each individual pane even on a tilted house or scaled dormer.
                    float flame=exp2(-12*(height-.34)*(height-.34));
                    float centre=saturate(dot(n,view));
                    float3 glaze=lerp(float3(.53,.31,.21),float3(1.03,1.13,1.35),flame);
                    colour=base*glaze*(.61+.39*centre)*wick;
                    colour+=float3(.12,.145,.09)*flame*centre*centre;
                    colour=lerp(colour,colour*float3(.85,.69,.91),_Royal);
                }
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
