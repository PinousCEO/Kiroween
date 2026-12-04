G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


patch(G + 'Shaders/SurfaceCore.hlsl', [
    ('    float4x4 _HeadInverse;      // world to the head frame: x right, y up, z out of the face, metres of the scan\n',
     '    float4 _HeadRow0, _HeadRow1, _HeadRow2;   // world to the head frame: x right, y up, z out of the face, metres of the scan\n'),
    ('    s.eyeNormalWS = normalize(mul(n, (float3x3)_HeadInverse));', '    s.eyeNormalWS = normalize(n.x * _HeadRow0.xyz + n.y * _HeadRow1.xyz + n.z * _HeadRow2.xyz);'),
    ('    float3 p = mul(_HeadInverse, float4(positionWS, 1.0)).xyz;', '    float3 p = HeadPoint(positionWS);'),
    ('    float3 cam = mul(_HeadInverse, float4(GetCameraPositionWS(), 1.0)).xyz;', '    float3 cam = HeadPoint(GetCameraPositionWS());'),
    ('void Eyes(float3 positionWS, inout SurfaceSample s)\n{',
     'void Eyes(float3 positionWS, inout SurfaceSample s)\n{'),
    ('#if defined(_EYES)\n// A scanned head has its eyes painted on',
     '#if defined(_EYES)\nfloat3 HeadPoint(float3 ws) { float4 w = float4(ws, 1.0); return float3(dot(_HeadRow0, w), dot(_HeadRow1, w), dot(_HeadRow2, w)); }\n\n// A scanned head has its eyes painted on'),
    # the opening stays where it was measured; the ball sits a little higher so the upper lid cuts the iris
    ('    float2 e = p.xy - ball.xy;\n    float u = e.x / _EyeShape.x;', '    float2 e = p.xy - ball.xy + float2(0.0, 0.0011);\n    float u = e.x / _EyeShape.x;'),
    ('    half3 irisCol = lerp(half3(0.46, 0.42, 0.33), half3(0.27, 0.37, 0.44), smoothstep(0.25, 0.7, rho)) * (0.5 + 0.95 * fibre);\n    irisCol *= 1.0 - 0.82 * smoothstep(0.78, 1.0, rho);',
     '    half3 irisCol = lerp(half3(0.30, 0.27, 0.15), half3(0.15, 0.21, 0.2), smoothstep(0.2, 0.7, rho)) * (0.55 + 0.75 * fibre);\n    irisCol *= 1.0 - 0.85 * smoothstep(0.6, 1.0, rho);'),
    ('    half3 sclera = half3(0.70, 0.68, 0.65);', '    half3 sclera = half3(0.40, 0.385, 0.365);'),
    ('    half shade = lerp(0.3, 1.0, smoothstep(0.0, 0.0038, upNow - y)) * lerp(0.6, 1.0, smoothstep(0.0, 0.002, y + low)) * lerp(0.5, 1.0, arc);',
     '    half shade = lerp(0.22, 1.0, smoothstep(0.0, 0.0042, upNow - y)) * lerp(0.55, 1.0, smoothstep(0.0, 0.002, y + low)) * lerp(0.4, 1.0, arc) * 0.8;'),
    ('    s.eyeGlint = glint * wet * shade * 0.75;', '    s.eyeGlint = glint * wet * shade * 0.4;'),
])
patch(G + 'Shaders/Surface.shader', [
    ('        _GateClip("Cut at the monitor plane", Float) = 0\n',
     '        _GateClip("Cut at the monitor plane", Float) = 0\n'
     '        [HideInInspector] _HeadRow0("Head frame row 0", Vector) = (1,0,0,0)\n'
     '        [HideInInspector] _HeadRow1("Head frame row 1", Vector) = (0,1,0,0)\n'
     '        [HideInInspector] _HeadRow2("Head frame row 2", Vector) = (0,0,1,0)\n'
     '        [HideInInspector] _EyeBallR("Right eyeball", Vector) = (0.034,0.15,0.08,0.0125)\n'
     '        [HideInInspector] _EyeBallL("Left eyeball", Vector) = (-0.034,0.15,0.08,0.0125)\n'
     '        [HideInInspector] _EyeShape("Lid opening", Vector) = (0.0132,0.0054,0.003,0.093)\n'
     '        [HideInInspector] _EyeLook("Tilt, blink, pupil", Vector) = (0,-0.1,0,0.3)\n'
     '        [HideInInspector] _GazeR("Right gaze", Vector) = (0,0,1,0)\n'
     '        [HideInInspector] _GazeL("Left gaze", Vector) = (0,0,1,0)\n'
     '        [HideInInspector] _LidColor("Eyelid", Color) = (0.5,0.4,0.36,1)\n'),
])
patch(G + 'World/EyeRig.cs', [
    ('            man.SetProperty("_HeadInverse", inverse);',
     '            man.SetProperty("_HeadRow0", inverse.GetRow(0)); man.SetProperty("_HeadRow1", inverse.GetRow(1)); man.SetProperty("_HeadRow2", inverse.GetRow(2));'),
    ('            ballR = (CoefR.x * F + CoefR.y * E + CoefR.z * S) / unit;\n            ballL = (CoefL.x * F + CoefL.y * E + CoefL.z * S) / unit;',
     '            ballR = (CoefR.x * F + CoefR.y * E + CoefR.z * S) / unit + new Vector3(0, 0.0011f, 0);\n            ballL = (CoefL.x * F + CoefL.y * E + CoefL.z * S) / unit + new Vector3(0, 0.0011f, 0);'),
    ('man.SetProperty("_EyeLook", new Vector4(0f, -0.1f, blink, pupil));', 'man.SetProperty("_EyeLook", new Vector4(0f, -0.1f, blink, pupil));'),
])
patch(G + 'World/Figures.cs', [
    ('EyeRig.Blink(w.time, stare), stare ? 0.5f : 0.3f);', 'EyeRig.Blink(w.time, stare), stare ? 0.56f : 0.4f);'),
])
print('eyes3 ok')
