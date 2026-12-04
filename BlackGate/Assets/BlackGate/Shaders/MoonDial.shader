Shader "BlackGate/MoonDial"
{
    Properties
    {
        [MainTexture] _MainTex("Moon court", 2D) = "white" {}
        _HasArt("Illustration mix", Range(0,1)) = 0
        _Dial("Clock, aperture, dissolve, aspect", Vector) = (0,0,0,1.777)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Dial;
                float _HasArt;
            CBUFFER_END
            struct Attributes { float4 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=v.uv;
                return o;
            }
            float Ring(float distanceFromHub,float radius,float width)
            {
                return 1-smoothstep(width,width+fwidth(distanceFromHub),abs(distanceFromHub-radius));
            }
            half4 Frag(Varyings i):SV_Target
            {
                const float sourceAspect=1672.0/941.0;
                float ratio=max(.1,_Dial.w)/sourceAspect;
                float2 uv=(i.uv-.5)*float2(min(1,ratio),min(1,1/ratio))+.5;
                float2 p=(uv-float2(.5,.575))*float2(sourceAspect,1);
                float radius=length(p);
                float angle=atan2(p.y,p.x);
                float time=_Dial.x, iris=_Dial.y;
                float3 brass=float3(.65,.36,.13), mint=float3(.24,.68,.60);
                float ticks=pow(saturate(cos(60*angle-.27*time)),12);
                float signet=Ring(radius,.184,.0023)+Ring(radius,.173,.0009)
                            +Ring(radius,.142,.0016)+Ring(radius,.161,.008)*ticks;
                float crescent=(1-smoothstep(.073,.075,radius))
                              *smoothstep(.073,.078,length(p-float2(.027,.016)));
                float3 fallback=float3(.009,.016,.033)+.055*exp(-6*radius)*mint;
                fallback+=brass*(signet*.86+crescent*.85);
                float3 art=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                float3 col=lerp(fallback,art,saturate(_HasArt));
                // Glints travel along the actual illustrated dial, leaving the
                // architecture legible until the physical aperture opens.
                float sweep=pow(saturate(cos(angle-time*.74)),20);
                col+=brass*(.025+.15*sweep)*Ring(radius,.181,.004);
                float feather=.018;
                float openingRadius=lerp(-.055,1.28,iris);
                float rim=abs(radius-openingRadius);
                float veil=smoothstep(openingRadius-feather,openingRadius+feather,radius);
                float edge=(1-smoothstep(.002,.021,rim))*smoothstep(0,.06,iris)*(1-iris);
                float opacity=saturate(veil*(1-_Dial.z));
                return half4((col+edge*lerp(mint,brass,.5+.5*cos(3*angle-time)))*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
