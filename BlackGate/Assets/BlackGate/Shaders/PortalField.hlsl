#ifndef BLACK_GATE_PORTAL_FIELD
#define BLACK_GATE_PORTAL_FIELD
float2 PortalTurn(float2 p,float angle)
{
    float s,c; sincos(angle,s,c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float PortalHash(float2 p)
{
    float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float PortalNoise(float2 p)
{
    float2 cell=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(PortalHash(cell),PortalHash(cell+float2(1,0)),f.x),
                lerp(PortalHash(cell+float2(0,1)),PortalHash(cell+1),f.x),f.y);
}
float PortalFbm(float2 p)
{
    return .54*PortalNoise(p)+.30*PortalNoise(p*2.05+11.8)+.16*PortalNoise(p*4.17-7.3);
}
float PortalRadius(float2 dir,float t)
{
    return 1+.036*(PortalNoise(PortalTurn(dir,.53*t)*6)-.5)
            +.015*(PortalNoise(PortalTurn(dir,-.31*t)*18)-.5);
}
#endif
