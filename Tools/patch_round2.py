G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


patch(G + 'World/Figures.cs', [
    # each time the light comes back the face is in the window, lower and nearer
    ('''            k = Standing(hipHeight, new Vector3(0.07f, floor, 1.5f), Vector3.back, 0.08f); k.twist = 7;
            Hold(keys, k, 1.23f, 1.69f);''',
     '''            k = Standing(hipHeight, new Vector3(0.07f, floor, 1.62f), Vector3.back, 0.3f); k.twist = 7;
            k.hips = new Vector3(0.07f, floor + 0.86f, 1.58f); k.up = new Vector3(0, 0.84f, -0.54f); k.curl = 20;
            Hold(keys, k, 1.23f, 1.69f);'''),
    ('''            k = Standing(hipHeight, new Vector3(-0.06f, floor, 1.0f), Vector3.back, 0.24f); k.twist = -9;
            k.handR = new Vector3(-0.2f, -0.3f, 0.52f); k.palmR = Vector3.back; k.fingersR = Vector3.up;
            k.footL = new Vector3(0.12f, floor + 0.09f, 0.86f);''',
     '''            k = Standing(hipHeight, new Vector3(-0.06f, floor, 1.12f), Vector3.back, 0.4f); k.twist = -9;
            k.hips = new Vector3(-0.06f, floor + 0.8f, 1.1f); k.up = new Vector3(0, 0.7f, -0.71f); k.curl = 22;
            k.handR = new Vector3(-0.2f, -0.2f, 0.42f); k.palmR = Vector3.back; k.fingersR = Vector3.up;
            k.footL = new Vector3(0.12f, floor + 0.09f, 0.98f);'''),
    # hauling itself through: the elbows come up over the shoulders, they do not stick out sideways
    ('''            k.elbowL = new Vector3(wide + 0.3f, 0.1f, -0.3f); k.elbowR = new Vector3(-wide - 0.3f, 0.05f, -0.3f);
            k.footL = new Vector3(0.13f, -1.0f, 0.5f); k.footR = new Vector3(-0.14f, -0.92f, 0.56f);''',
     '''            k.elbowL = new Vector3(wide + 0.1f, 0.55f, -0.08f); k.elbowR = new Vector3(-wide - 0.1f, 0.5f, -0.08f);
            k.footL = new Vector3(0.13f, -1.0f, 0.5f); k.footR = new Vector3(-0.14f, -0.92f, 0.56f);'''),
    ('k.elbowR = new Vector3(-wide - 0.25f, 0.12f, -0.25f); }', 'k.elbowR = new Vector3(-wide - 0.1f, 0.5f, -0.05f); }'),
    ('k.elbowL = new Vector3(wide + 0.25f, 0.12f, -0.25f); }', 'k.elbowL = new Vector3(wide + 0.1f, 0.5f, -0.05f); }'),
])
patch(G + 'World/Actors.cs', [
    ('''                handL = new Vector3(0.21f, 0.07f, 0.02f), handR = new Vector3(-0.2f, 0.0f, 0.02f),''',
     '''                handL = new Vector3(0.27f, -0.3f, 0.34f), handR = new Vector3(-0.27f, -0.34f, 0.36f),'''),
    ('k.elbowR = new Vector3(-wide * 0.9f, 0.35f, -0.65f); k.elbowL = new Vector3(wide * 0.9f, 0.3f, 0.3f);',
     'k.elbowR = new Vector3(-wide - 0.4f, 0.6f, 0.08f); k.elbowL = new Vector3(wide + 0.5f, 0.2f, 0.5f);'),
    ('            k.elbowL = new Vector3(wide * 0.9f, 0.38f, -0.65f);\n', '            k.elbowL = new Vector3(wide + 0.4f, 0.62f, 0.08f);\n'),
    ('        public static Vector3 Perch(GateWire w) => new Vector3(0, w.size.y * 0.5f + 0.36f, 0.0f);', '        public static Vector3 Perch(GateWire w) => new Vector3(0, w.size.y * 0.5f + 0.3f, 0.03f);'),
    ('k.t = EmergeLength - 0.4f; k.hips = perch; k.up = new Vector3(0, 0.86f, -0.5f); k.fwd = new Vector3(0, -0.5f, -0.86f); k.curl = 44;',
     'k.t = EmergeLength - 0.4f; k.hips = perch; k.up = new Vector3(0, 0.8f, -0.6f); k.fwd = new Vector3(0, -0.6f, -0.8f); k.curl = 52;'),
])
# the section through a body in the glass is not a hollow shell: it is where the picture ends, a skin of static
patch(G + 'Shaders/Surface.shader', [
    ('''                    outColor = half4(0.010, 0.001, 0.001, 1);''',
     '''                    float2 cell = floor(input.positionCS.xy * 0.5);
                    half grain = Hash21(cell + floor(_GateTime * 24.0) * 7.31);
                    half band = step(0.86, Hash21(float2(cell.y, floor(_GateTime * 11.0))));
                    half3 fill = half3(0.035, 0.05, 0.06) * (0.35 + 1.3 * grain) + half3(0.1, 0.14, 0.16) * band * grain;
                    outColor = half4(_GateSide > 0.0 ? fill : half3(0.010, 0.001, 0.001), 1);'''),
])
patch(G + 'Game/MotionStrip.cs', [
    ('WatcherActor.Focus(Snapshot()) + Vector3.down * 0.35f, (s.cueTime - 6.4f) / 1.6f), 3.2f);',
     'new Vector3(Snapshot().watch.x, Snapshot().FloorY + 1.1f, Snapshot().watch.z), (s.cueTime - 6.4f) / 1.6f), 3.2f);'),
])
print('round2 ok')
