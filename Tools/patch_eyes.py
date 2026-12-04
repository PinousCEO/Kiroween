G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


EYE = r'''
#if defined(_EYES)
// A scanned head has its eyes painted on, so they stare at nothing. Inside each lid opening the painted eye is
// replaced by a ray-traced eyeball that turns: the iris is where a real one would be seen from this camera,
// which is the whole difference between a face and a face that is looking at you.
void EyeBall(float3 p, float3 cam, float4 ball, float tilt, float3 gaze, float3 positionWS, inout SurfaceSample s)
{
    float2 e = p.xy - ball.xy;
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
    half3 irisCol = lerp(half3(0.46, 0.42, 0.33), half3(0.27, 0.37, 0.44), smoothstep(0.25, 0.7, rho)) * (0.5 + 0.95 * fibre);
    irisCol *= 1.0 - 0.82 * smoothstep(0.78, 1.0, rho);
    irisCol = lerp(half3(0.004, 0.004, 0.005), irisCol, smoothstep(_EyeLook.w, _EyeLook.w + 0.07, rho));

    half side = saturate(1.0 - ca);
    half veins = smoothstep(0.52, 0.72, Fbm(float2(n.x * 48.0, n.y * 190.0) + ball.x * 300.0));
    half3 sclera = half3(0.70, 0.68, 0.65);
    sclera = lerp(sclera, half3(0.55, 0.24, 0.2), saturate(veins * 0.4 * smoothstep(0.1, 0.5, side) + smoothstep(0.3, 0.8, side) * 0.28));
    half3 ballCol = lerp(sclera, irisCol, iris);
    // the lids keep the ball in shade: darkest under the upper lid and into the corners
    half shade = lerp(0.3, 1.0, smoothstep(0.0, 0.0038, upNow - y)) * lerp(0.6, 1.0, smoothstep(0.0, 0.002, y + low)) * lerp(0.5, 1.0, arc);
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
    s.eyeNormalWS = normalize(mul(n, (float3x3)_HeadInverse));
    // one small window of light in each eye, wherever it is looking from
    float3 v = normalize(GetCameraPositionWS() - positionWS);
    float3 key = normalize(v + float3(0.0, 0.55, 0.0) + cross(float3(0, 1, 0), v) * 0.3);
    float glint = pow(saturate(dot(reflect(-v, s.eyeNormalWS), key)), 420.0);
    s.eyeGlint = glint * wet * shade * 0.75;
}

void Eyes(float3 positionWS, inout SurfaceSample s)
{
    float3 p = mul(_HeadInverse, float4(positionWS, 1.0)).xyz;
    if (abs(p.x) > 0.06 || abs(p.y - _EyeBallR.y) > 0.02) return;
    float3 cam = mul(_HeadInverse, float4(GetCameraPositionWS(), 1.0)).xyz;
    EyeBall(p, cam, _EyeBallR, _EyeLook.x, _GazeR.xyz, positionWS, s);
    EyeBall(p, cam, _EyeBallL, _EyeLook.y, _GazeL.xyz, positionWS, s);
}
#endif
'''

patch(G + 'Shaders/SurfaceCore.hlsl', [
    ('    half _Blood;\nCBUFFER_END',
     '    half _Blood;\n    float4x4 _HeadInverse;      // world to the head frame: x right, y up, z out of the face, metres of the scan\n'
     '    float4 _EyeBallR, _EyeBallL;  // xyz centre of each eyeball in the head frame, w radius\n'
     '    float4 _EyeShape;            // lid opening: half width, upper, lower; depth of the face surface\n'
     '    float4 _EyeLook;             // tilt of the right and left openings, blink, pupil\n'
     '    float4 _GazeR, _GazeL;\n    half4 _LidColor;\nCBUFFER_END'),
    ('    half3x3 worldBasis;   // only meaningful with _WORLD_UV\n};',
     '    half3x3 worldBasis;   // only meaningful with _WORLD_UV\n    half eye;             // _EYES: how much of this fragment is eyeball\n    half3 eyeNormalWS;\n    half eyeGlint;\n};'),
    ('SurfaceSample SampleSurface(float2 meshUV, float3 positionWS, half3 geometricNormalWS, half4 vertexColor)\n{\n    SurfaceSample s;',
     EYE + '\nSurfaceSample SampleSurface(float2 meshUV, float3 positionWS, half3 geometricNormalWS, half4 vertexColor)\n{\n    SurfaceSample s;\n    s.eye = 0; s.eyeNormalWS = half3(0, 0, 1); s.eyeGlint = 0;'),
    ('    if (_Grime > 0.001)\n    {\n        // Damp rising from the floor',
     '#if defined(_EYES)\n    Eyes(positionWS, s);\n#endif\n\n    if (_Grime > 0.001)\n    {\n        // Damp rising from the floor'),
])
patch(G + 'Shaders/Surface.shader', [
    ('            #pragma shader_feature_local_fragment _SKIN\n\n            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS',
     '            #pragma shader_feature_local_fragment _SKIN\n            #pragma shader_feature_local_fragment _EYES\n\n            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS'),
    ('                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);',
     '                #if defined(_EYES)\n                    inputData.normalWS = normalize(lerp(inputData.normalWS, s.eyeNormalWS, s.eye));\n                #endif\n'
     '                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);'),
    ('                surface.emission = s.emission;\n                surface.alpha = 1;',
     '                surface.emission = s.emission;\n                #if defined(_EYES)\n                    surface.emission += s.eyeGlint * half3(0.85, 0.93, 1.0);\n                    surface.normalTS = lerp(surface.normalTS, half3(0, 0, 1), s.eye);\n                #endif\n                surface.alpha = 1;'),
])
patch(G + 'Editor/GateAssets.cs', [
    ('Subject("WatcherHead", m => { m.EnableKeyword("_SKIN");', 'Subject("WatcherHead", m => { m.EnableKeyword("_SKIN"); m.EnableKeyword("_EYES"); m.SetColor("_LidColor", new Color(0.5f, 0.4f, 0.36f));'),
])
patch(G + 'World/Puppet.cs', [
    ('        public void SetProperty(string name, float value) { foreach (var m in materials) m.SetFloat(name, value); }',
     '        public void SetProperty(string name, float value) { foreach (var m in materials) m.SetFloat(name, value); }\n'
     '        public void SetProperty(string name, Vector4 value) { foreach (var m in materials) m.SetVector(name, value); }\n'
     '        public void SetProperty(string name, Matrix4x4 value) { foreach (var m in materials) m.SetMatrix(name, value); }\n'
     '        public Vector3 RestPoint(Transform bone) => restPoint.TryGetValue(bone, out var p) ? p : Vector3.zero;'),
    ('        readonly Dictionary<Transform, Quaternion> restInRoot = new Dictionary<Transform, Quaternion>();',
     '        readonly Dictionary<Transform, Quaternion> restInRoot = new Dictionary<Transform, Quaternion>();\n        readonly Dictionary<Transform, Vector3> restPoint = new Dictionary<Transform, Vector3>();   // joints at rest, in the root'),
    ('                restInRoot[t] = Quaternion.Inverse(root.rotation) * t.rotation;',
     '                restInRoot[t] = Quaternion.Inverse(root.rotation) * t.rotation;\n                restPoint[t] = root.InverseTransformPoint(t.position);'),
])
print('eyes ok')
