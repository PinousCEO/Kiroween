Shader "BlackGate/Boundary" {
Properties {
 _Color("Pigment",Color)=(1,1,1,1)
 _MainTex("Photographic albedo",2D)="white"{}
 _Relief("Surface detail",2D)="bump"{}
 _MapMode("Mesh UV or architectural projection",Float)=0
 _Glow("Emission",Float)=0
 _Cutout("Alpha threshold",Float)=0
 _Bump("Normal detail",Float)=0
 _Architecture("Architectural surface",Float)=0
}
SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_instancing
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
TEXTURE2D(_Relief);SAMPLER(sampler_Relief);
CBUFFER_START(UnityPerMaterial)
float4 _Color;float _MapMode,_Glow,_Cutout,_Bump,_Architecture;
CBUFFER_END
float4x4 _GateInverse;float _GateSide;float4 _GateSize;float _ArchiveView;
struct A {float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
V vert(A a){V v;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);v.pos=TransformObjectToHClip(a.pos.xyz);v.p=TransformObjectToWorld(a.pos.xyz);v.n=TransformObjectToWorldNormal(a.n);v.uv=a.uv;return v;}
half4 frag(V v, bool front:SV_IsFrontFace):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
 float3 q=mul(_GateInverse,float4(v.p,1)).xyz;
 if(abs(_GateSide)>.5 && _Architecture<.5){clip(q.z*_GateSide);clip(_GateSize.xy*.5-abs(q.xy));}
 float3 n=normalize(v.n);float2 uv=v.uv;
 if(_MapMode>.5){float3 an=abs(n);uv=(an.y>max(an.x,an.z)?q.xz:(an.x>an.z?q.zy:q.xy))*.63;}
 half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);clip(tex.a-_Cutout);
 float3 albedo=tex.rgb*_Color.rgb;
 if(_Bump>.001){
  float3 map=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,uv).xyz*2-1;
  float3 e1=ddx(v.p),e2=ddy(v.p);float2 t1=ddx(uv),t2=ddy(uv);
  float3 T=cross(e2,n)*t1.x+cross(n,e1)*t2.x;
  float3 B=cross(e2,n)*t1.y+cross(n,e1)*t2.y;
  float inv=rsqrt(max(max(dot(T,T),dot(B,B)),.00000001));
  n=normalize(n + _Bump*(T*map.x+B*map.y)*inv);
 }
 float3 view=normalize(_WorldSpaceCameraPos-v.p);
 float3 light=normalize(float3(-.61,.8,-.65)),rear=normalize(float3(.58,.55,.8));
 float pool=1, shade=1;
 if(_ArchiveView>.01){
  float3 delta=float3(-.85,2.93,2.65)-q;
  light=normalize(delta);pool=.09+1.7/(1+.30*dot(delta,delta));
  float2 pad=q.xz-float2(0,3.4);
  shade=1-.77*exp(-dot(pad*float2(1.9,1.35),pad*float2(1.9,1.35)))*saturate(1-q.y*3);
 }
 float lambert=saturate(dot(n,light)),edge=saturate(dot(n,rear));
 float fres=pow(1-saturate(abs(dot(view,n))),3);
 float occlusion=lerp(1,MainLightRealtimeShadow(TransformWorldToShadowCoord(v.p)),_ArchiveView);
 float3 lighting=float3(.031,.049,.061)+pool*lambert*lerp(.19,1,occlusion)*float3(1.38,1.19,.90)+edge*float3(.11,.22,.27);
 float gloss=pow(saturate(dot(n,normalize(view+light))),26);
 float3 col=albedo*lighting*shade+gloss*pool*.07+fres*edge*.075*float3(.66,.92,1);
 col+=albedo*_Glow;
 if(_ArchiveView>.5){
  if(_Architecture>.5){
   float poolShape=exp(-.29*(q.x+.45)*(q.x+.45)-.22*(q.z-3.1)*(q.z-3.1));
   col*=.28+.92*poolShape;
  }
  col=lerp(col,float3(.009,.018,.021),saturate(length(v.p-_WorldSpaceCameraPos)*.015));
 }
 return half4(col,1);
}
ENDHLSL
}
Pass {Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} ColorMask 0 ZWrite On Cull Off
HLSLPROGRAM
#pragma vertex vertShadow
#pragma fragment fragShadow
#pragma multi_compile_instancing
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
float4 vertShadow(A a):SV_POSITION{UNITY_SETUP_INSTANCE_ID(a);return TransformObjectToHClip(a.p.xyz);}
half4 fragShadow():SV_Target{return 0;}
ENDHLSL
}
} }
