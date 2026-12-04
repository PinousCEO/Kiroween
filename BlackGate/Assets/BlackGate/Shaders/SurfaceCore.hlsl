#ifndef BLACKGATE_SURFACE_CORE
#define BLACKGATE_SURFACE_CORE

// Shared by every pass of BlackGate/Surface: material inputs, the monitor-plane cut and surface evaluation.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
TEXTURE2D(_NormalMap);    SAMPLER(sampler_NormalMap);
TEXTURE2D(_MaskMap);      SAMPLER(sampler_MaskMap);
TEXTURE2D(_EmissionMap);  SAMPLER(sampler_EmissionMap);
TEXTURE2D(_DetailMap);    SAMPLER(sampler_DetailMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half4 _StoneTint;
    half4 _GrimeColor;
    half _NormalScale;
    half _Smoothness;
    half _Metallic;
    half _AOStrength;
    half _RoughnessScale;
    half _Cutoff;
    half _Tiling;
    half _DetailTiling;
    half _Stone;
    half _Pallor;
    half _Wet;
    half _Grime;
    half _GateClip;
    half _Blood;
    float4 _HeadRow0, _HeadRow1, _HeadRow2;   // world to the head frame: x right, y up, z out of the face, metres of the scan
    float4 _EyeBallR, _EyeBallL;  // xyz centre of each eyeball in the head frame, w radius
    float4 _EyeShape;            // lid opening: half width, upper, lower; depth of the face surface
    float4 _EyeLook;             // tilt of the right and left openings, blink, pupil
    float4 _GazeR, _GazeL;
    half4 _LidColor;
CBUFFER_END

// The physical monitor: _GateInverse takes world space into the display frame (origin at the centre of the
// picture, +z into the screen). _GateSide: +1 keeps what is inside the screen (PC), -1 keeps what is in the
// room (headset), 0 draws everything.
float4x4 _GateInverse;
float4 _GateSize;
float _GateSide;
float _GateTime;
float _EyeDebug;

float GateDepth(float3 positionWS)
{
    return mul(_GateInverse, float4(positionWS, 1.0)).z;
}

void GateCut(float3 positionWS)
{
    if (_GateClip > 0.5 && abs(_GateSide) > 0.5)
    {
        float3 g = mul(_GateInverse, float4(positionWS, 1.0)).xyz;
        // beside the monitor and no deeper than the monitor is thick: that is the room, not the cell
        bool besideBezel = _GateClip < 1.5 && any(abs(g.xy) > _GateSize.xy * 0.5) && g.z < 0.09;
        bool room = g.z < 0.0 || besideBezel;
        clip(room ? -_GateSide : _GateSide);
    }
}

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
}

float Fbm(float2 p)
{
    float a = 0.5, s = 0.0;
    for (int i = 0; i < 4; i++) { s += a * ValueNoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
    return s;
}

struct SurfaceSample
{
    half3 albedo;
    half alpha;
    half3 normalTS;
    half metallic;
    half smoothness;
    half occlusion;
    half3 emission;
    float2 uv;
    half3x3 worldBasis;   // only meaningful with _WORLD_UV
    half eye;             // _EYES: how much of this fragment is eyeball
    half3 eyeNormalWS;
    half eyeGlint;
};

// Box projection in metres: one sample on the dominant axis, which is all flat architecture needs.
void WorldProjection(float3 positionWS, half3 normalWS, out float2 uv, out half3x3 basis)
{
    half3 a = abs(normalWS);
    if (a.y >= a.x && a.y >= a.z) { uv = positionWS.xz; basis = half3x3(half3(1, 0, 0), half3(0, 0, 1), normalWS); }
    else if (a.x >= a.z)          { uv = positionWS.zy; basis = half3x3(half3(0, 0, 1), half3(0, 1, 0), normalWS); }
    else                          { uv = positionWS.xy; basis = half3x3(half3(1, 0, 0), half3(0, 1, 0), normalWS); }
}

half3 Triplanar(TEXTURE2D_PARAM(tex, smp), float3 p, half3 n)
{
    half3 w = pow(abs(n), 4.0);
    w /= (w.x + w.y + w.z);
    return SAMPLE_TEXTURE2D(tex, smp, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(tex, smp, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(tex, smp, p.xy).rgb * w.z;
}


#if defined(_EYES)
float3 HeadPoint(float3 ws) { float4 w = float4(ws, 1.0); return float3(dot(_HeadRow0, w), dot(_HeadRow1, w), dot(_HeadRow2, w)); }

// A scanned head has its eyes painted on, so they stare at nothing. Inside each lid opening the painted eye is
// replaced by a ray-traced eyeball that turns: the iris is where a real one would be seen from this camera,
// which is the whole difference between a face and a face that is looking at you.
void EyeBall(float3 p, float3 cam, float4 ball, float tilt, float3 gaze, float3 positionWS, inout SurfaceSample s)
{
    float2 e = p.xy - ball.xy + float2(0.0, 0.0011);
    float u = e.x / _EyeShape.x;
    if (abs(u) >= 1.0 || abs(p.z - _EyeShape.w) > 0.014) return;
    float arc = pow(saturate(1.0 - u * u), 0.62);
    float y = e.y - tilt * e.x;
    float upRest = _EyeShape.y * arc, low = _EyeShape.z * arc;
    float upNow = lerp(upRest, -low + 0.0002, _EyeLook.z);
    const float feather = 0.0007;
    half rest = smoothstep(0.0, feather, min(upRest - y, y + low));
    if (rest <= 0.001) return;
    float open = min(upNow - y, y + low);
    half now = smoothstep(0.0, feather, open);

    float3 d = normalize(p - cam);
    float3 oc = cam - ball.xyz;
    float b = dot(oc, d);
    float disc = b * b - (dot(oc, oc) - ball.w * ball.w);
    float3 n = normalize(oc + d * (-b - sqrt(max(disc, 0.0))));

    float ca = dot(n, gaze);
    const float cosIris = 0.868;
    float rho = sqrt(saturate((1.0 - ca) / (1.0 - cosIris)));
    half iris = (1.0 - smoothstep(0.93, 1.03, rho)) * step(0.0, ca);
    float3 ax = normalize(cross(float3(0, 1, 0), gaze)), ay = cross(gaze, ax);
    float ang = atan2(dot(n, ax), -dot(n, ay));
    float fibre = ValueNoise(float2(ang * 9.0, rho * 2.5)) * 0.6 + ValueNoise(float2(ang * 31.0, rho * 6.0 + 3.0)) * 0.4;
    half3 irisCol = lerp(half3(0.30, 0.27, 0.15), half3(0.15, 0.21, 0.2), smoothstep(0.2, 0.7, rho)) * (0.55 + 0.75 * fibre);
    irisCol *= 1.0 - 0.85 * smoothstep(0.6, 1.0, rho);
    irisCol = lerp(half3(0.004, 0.004, 0.005), irisCol, smoothstep(_EyeLook.w, _EyeLook.w + 0.07, rho));

    half side = saturate(1.0 - ca);
    half veins = smoothstep(0.52, 0.72, Fbm(float2(n.x * 48.0, n.y * 190.0) + ball.x * 300.0));
    half3 sclera = half3(0.31, 0.3, 0.285);
    sclera = lerp(sclera, half3(0.55, 0.24, 0.2), saturate(veins * 0.4 * smoothstep(0.1, 0.5, side) + smoothstep(0.3, 0.8, side) * 0.28));
    half3 ballCol = lerp(sclera, irisCol, iris);
    // the lids keep the ball in shade: darkest under the upper lid and into the corners
    half shade = lerp(0.22, 1.0, smoothstep(0.0, 0.0042, upNow - y)) * lerp(0.55, 1.0, smoothstep(0.0, 0.002, y + low)) * lerp(0.4, 1.0, arc) * 0.8;
    ballCol *= shade;

    // the lid on its way down, with the lash line along its edge
    half3 lid = _LidColor.rgb * (0.82 + 0.18 * smoothstep(0.0, 0.004, y - upNow));
    lid *= lerp(0.3, 1.0, smoothstep(0.0, 0.0011, -open));

    half3 col = lerp(lid, ballCol, now);
    half wet = rest * now;
    s.albedo = lerp(s.albedo, col, rest);
    s.smoothness = lerp(s.smoothness, 0.9, wet);
    s.metallic = lerp(s.metallic, 0.0, rest);
    s.occlusion = lerp(s.occlusion, 1.0, wet);
    s.eye = max(s.eye, wet);
    s.eyeNormalWS = normalize(n.x * _HeadRow0.xyz + n.y * _HeadRow1.xyz + n.z * _HeadRow2.xyz);
    // one small window of light in each eye, wherever it is looking from
    float3 v = normalize(GetCameraPositionWS() - positionWS);
    float3 key = normalize(v + float3(0.0, 0.55, 0.0) + cross(float3(0, 1, 0), v) * 0.3);
    float glint = pow(saturate(dot(reflect(-v, s.eyeNormalWS), key)), 420.0);
    s.eyeGlint = glint * wet * shade * 0.4;
}

void Eyes(float3 positionWS, inout SurfaceSample s)
{
    float3 p = HeadPoint(positionWS);
    if (_EyeDebug > 0.5)
    {
        // 10 mm grid of the head frame, and the two eyeballs in red and green
        s.albedo = frac(p * 100.0) * 0.5;
        if (length(p - _EyeBallR.xyz) < 0.014) s.albedo = half3(1, 0, 0);
        if (length(p - _EyeBallL.xyz) < 0.014) s.albedo = half3(0, 1, 0);
        if (abs(p.y - _EyeBallR.y) < 0.0006 || abs(p.x) < 0.0006) s.albedo = half3(1, 1, 1);
        return;
    }
    if (abs(p.x) > 0.06 || abs(p.y - _EyeBallR.y) > 0.02) return;
    float3 cam = HeadPoint(GetCameraPositionWS());
    EyeBall(p, cam, _EyeBallR, _EyeLook.x, _GazeR.xyz, positionWS, s);
    EyeBall(p, cam, _EyeBallL, _EyeLook.y, _GazeL.xyz, positionWS, s);
}
#endif

SurfaceSample SampleSurface(float2 meshUV, float3 positionWS, half3 geometricNormalWS, half4 vertexColor)
{
    SurfaceSample s;
    s.eye = 0; s.eyeNormalWS = half3(0, 0, 1); s.eyeGlint = 0;
    s.worldBasis = half3x3(half3(1, 0, 0), half3(0, 1, 0), half3(0, 0, 1));
#if defined(_WORLD_UV)
    WorldProjection(positionWS, geometricNormalWS, s.uv, s.worldBasis);
    s.uv /= max(_Tiling, 0.01);
#else
    s.uv = meshUV * _BaseMap_ST.xy + _BaseMap_ST.zw;
#endif

    half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, s.uv);
    s.alpha = base.a * _BaseColor.a;
    s.albedo = base.rgb * _BaseColor.rgb;

#if defined(_NORMALMAP)
    s.normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, s.uv), _NormalScale);
#else
    s.normalTS = half3(0, 0, 1);
#endif

#if defined(_MASKMAP)
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, s.uv);
    s.occlusion = lerp(1.0, mask.r, _AOStrength);
    s.smoothness = saturate(1.0 - mask.g * _RoughnessScale);
    s.metallic = mask.b * _Metallic;
#else
    s.occlusion = 1.0;
    s.smoothness = _Smoothness;
    s.metallic = _Metallic;
#endif

#if defined(_EMISSION)
    s.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, s.uv).rgb * _EmissionColor.rgb;
#else
    s.emission = _EmissionColor.rgb;
#endif

#if defined(_STONE)
    // A creature carved in weathered stone: the sculpted relief stays, the paint job becomes mineral.
    half lum = dot(s.albedo, half3(0.3, 0.59, 0.11));
    half3 rock = Triplanar(TEXTURE2D_ARGS(_DetailMap, sampler_DetailMap), positionWS / max(_DetailTiling, 0.01), geometricNormalWS);
    half3 stone = rock * _StoneTint.rgb * (0.55 + 0.9 * lum);
    half streak = Fbm(float2(positionWS.x * 9.0 + positionWS.z * 7.0, positionWS.y * 1.3));
    stone *= lerp(0.72, 1.08, smoothstep(0.25, 0.75, streak));          // rain streaks
    stone = lerp(stone, stone * half3(0.62, 0.72, 0.55), saturate(geometricNormalWS.y) * 0.35 * Fbm(positionWS.xz * 14.0)); // lichen on upward faces
    s.albedo = lerp(s.albedo, stone, _Stone);
    s.metallic = lerp(s.metallic, 0.0, _Stone);
    s.smoothness = lerp(s.smoothness, 0.14 + 0.12 * lum, _Stone);
    s.occlusion = lerp(s.occlusion, saturate(0.45 + lum * 1.4), _Stone * 0.6);
#endif

#if defined(_SKIN)
    // Drain the living colour out of skin tones only; cloth and hair keep theirs.
    half3 c = s.albedo;
    half mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
    half sat = (mx - mn) / max(mx, 1e-3);
    half warm = saturate((c.r - c.b) * 4.0) * saturate((c.r - c.g) * 9.0 + 0.4);
    half skin = saturate(warm * smoothstep(0.12, 0.3, sat) * smoothstep(0.25, 0.45, mx));
    half g = dot(c, half3(0.3, 0.59, 0.11));
    half3 dead = lerp(half3(g, g, g), c, 0.32) * half3(0.86, 0.9, 0.93);
    float mottle = Fbm(s.uv * 190.0);
    dead *= lerp(0.84, 1.03, mottle);
    dead = lerp(dead, dead * half3(0.72, 0.66, 0.78), smoothstep(0.62, 0.8, Fbm(s.uv * 70.0 + 3.7)) * 0.5); // bruised patches
    s.albedo = lerp(c, dead, skin * _Pallor);
    s.smoothness = lerp(s.smoothness, 0.36 + 0.16 * Fbm(s.uv * 420.0), skin * 0.75);
    // pores: the scan is soft up close, so break the highlight with fine relief
    float2 pore = float2(ValueNoise(s.uv * 2600.0), ValueNoise(s.uv * 2600.0 + 31.7)) - 0.5;
    s.normalTS = normalize(s.normalTS + half3(pore * 0.22 * skin, 0));
    // cloth: the same scan gives it a clean studio look; age it
    half cloth = (1.0 - skin) * (1.0 - vertexColor.g) * smoothstep(0.35, 0.6, mx) * (1.0 - smoothstep(0.1, 0.25, sat));
    s.albedo = lerp(s.albedo, s.albedo * half3(0.56, 0.54, 0.48) * lerp(0.75, 1.05, Fbm(s.uv * 60.0 + 1.3)), cloth);
    // Blood: vertex colour red marks hands and forearms, green the face and scalp.
    half region = saturate(vertexColor.r * 1.5 + vertexColor.g * 0.22);
    half splat = smoothstep(0.47, 0.6, Fbm(s.uv * 46.0 + 9.1) * 0.85 + region * 0.2) * saturate(region * 3.0 + 0.05) * _Blood;
    s.albedo = lerp(s.albedo, half3(0.075, 0.004, 0.004), splat * 0.94);
    s.smoothness = lerp(s.smoothness, 0.6, splat);
#endif

#if defined(_EYES)
    Eyes(positionWS, s);
#endif

    if (_Grime > 0.001)
    {
        // Damp rising from the floor and dirt in the corners.
        float n = Fbm(positionWS.xz * 1.7 + positionWS.y * 0.9) * 0.6 + Fbm(float2(positionWS.x + positionWS.z, positionWS.y) * 6.0) * 0.4;
        half low = saturate(1.0 - (positionWS.y + 1.0) * 0.55);
        half g2 = saturate((n - 0.42 + low * 0.3) * 2.6) * _Grime;
        s.albedo = lerp(s.albedo, s.albedo * _GrimeColor.rgb, g2);
        s.smoothness = lerp(s.smoothness, s.smoothness * 0.6 + 0.25 * low, g2);
    }
    if (_Wet > 0.001)
    {
        float puddle = smoothstep(0.48, 0.62, Fbm(positionWS.xz * 0.9 + 4.2)) * saturate(geometricNormalWS.y) * _Wet;
        s.albedo *= lerp(1.0, 0.45, puddle);
        s.smoothness = lerp(s.smoothness, 0.93, puddle);
        s.normalTS = lerp(s.normalTS, half3(0, 0, 1), puddle * 0.9);
        s.occlusion = lerp(s.occlusion, 1.0, puddle);
    }
    return s;
}

#endif
