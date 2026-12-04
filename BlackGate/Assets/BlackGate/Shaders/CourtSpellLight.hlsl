#ifndef BLACKGATE_COURT_SPELL_LIGHT_INCLUDED
#define BLACKGATE_COURT_SPELL_LIGHT_INCLUDED
float3 CourtSpellBounce(float3 surfacePoint, float3 normal, float3 albedo)
{
    float3 toLight = _CourtSpellPoint.xyz - surfacePoint;
    float distance2 = max(dot(toLight, toLight), 0.00001);
    float radius2 = max(_CourtSpellInk.w * _CourtSpellInk.w, 0.00001);
    float envelope = saturate(1.0 - distance2 / radius2);
    float incidence = saturate(dot(normal, toLight * rsqrt(distance2)));
    return (albedo * 1.12 + 0.022) * _CourtSpellInk.rgb *
        (_CourtSpellPoint.w * incidence * envelope * envelope / (1.0 + 7.0 * distance2));
}
#endif
