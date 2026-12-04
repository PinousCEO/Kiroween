G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


# ---- panel damage: convincing at the blow, but it must leave the next three cells playable
patch(G + 'Shaders/Glass.shader', [
    ('                float R = 0.047 * grow;\n                float d = length((q - hit) * float2(1.0, 1.12)) - R;\n                for (int k = 0; k < 7; k++)\n                {',
     '                float R = 0.04 * grow;\n                float d = length((q - hit) * float2(1.0, 1.12)) - R;\n                // small damage is one bead of ink; only a real blow strings pools along the fracture\n                float chain = smoothstep(0.3, 0.6, level);\n                for (int k = 0; k < 6; k++)\n                {'),
    ('                    float r = R * (0.16 + 0.42 * h2) * saturate((age - k * 1.3) / 5.0 + 0.3);',
     '                    float r = R * (0.16 + 0.42 * h2) * saturate((age - k * 1.3) / 5.0 + 0.3) * chain - (1.0 - chain) * 0.01;'),
    ('                    float w = (0.0035 + 0.003 * h) * level;\n                    d = SMin(d, length(pq) - w, 0.006);',
     '                    float w = (0.0035 + 0.003 * h) * level * chain - (1.0 - chain) * 0.01;\n                    d = SMin(d, length(pq) - w, 0.006);'),
    ('                float wash = below * level * level * (1.0 - smoothstep(0.02, 0.26, -f.x)) * onLine * 0.55;',
     '                float wash = below * level * level * (1.0 - smoothstep(0.004, 0.07, -f.x)) * onLine * 0.3;'),
    ('                float inBand = 1.0 - smoothstep(0.05 * level, 0.16 * level, abs(uv.x - bandCentre));',
     '                float inBand = 1.0 - smoothstep(0.03 * level, 0.085 * level, abs(uv.x - bandCentre));'),
    ('                float stuck = step(1.0 - (0.06 + 0.62 * inBand) * level, Hash11(group * 7.13 + seed));',
     '                float stuck = step(1.0 - (0.022 + 0.6 * inBand) * level, Hash11(group * 7.13 + seed));'),
    ('                float rim = saturate(ink / (px * 9.0));', '                float rim = saturate(ink / (px * (3.0 + 6.0 * level)));'),
    ('half3 pearl = 0.55 + 0.45 * cos(6.2831853 * (ink / (px * 7.0) + half3(0.0, 0.33, 0.67)) + seed);',
     'half3 pearl = 0.55 + 0.45 * cos(6.2831853 * (ink / (px * (2.5 + 4.5 * level)) + half3(0.0, 0.33, 0.67)) + seed);'),
])
patch(G + 'World/GlassFx.cs', [
    ('public static readonly Vector2 Slam = new Vector2(-0.085f, 0.02f);', 'public static readonly Vector2 Slam = new Vector2(-0.19f, -0.005f);'),
])
patch(G + 'World/Figures.cs', [
    # the palm that strikes the glass lands on the impact point
    ('handL = new Vector3(wide * 0.56f, half * 0.35f, 0.012f), handR = new Vector3(-wide * 0.6f, half * 0.1f, 0.012f),',
     'handL = new Vector3(wide * 0.56f, half * 0.35f, 0.012f), handR = new Vector3(Impact.Slam.x, Impact.Slam.y, 0.012f),'),
    ('            kit.Box(ring, "Lock", new Vector3(0, -0.004f, RingRadius + 0.007f), new Vector3(0.026f, 0.034f, 0.012f), iron, layer, light);\n', ''),
    # the Imitator sits further back so the whole upper body is in the window
    ('        public static readonly Vector3 Stool = new Vector3(0, Realm.FloorY, 1.9f);', '        public static readonly Vector3 Stool = new Vector3(0, Realm.FloorY, 2.55f);'),
    ('var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 1.3f), Vector3.back, 0.05f); up.t = 1.1f;',
     'var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 2.1f), Vector3.back, 0.05f); up.t = 1.1f;'),
])
patch(G + 'World/GlassFx.cs', [
    ('            material.SetVector(Smear, new Vector4(-wide * 0.6f, half * 0.1f, -wide * 0.5f, -half * 0.55f));',
     '            material.SetVector(Smear, new Vector4(Impact.Slam.x, Impact.Slam.y, Impact.Slam.x + 0.03f, -half * 0.6f));'),
])
patch(G + 'World/Cells.cs', [
    ('            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0, C - 0.02f, 1.75f), Quaternion.identity, L, R, 1.36f, true);\n            Vector3 bulb = new Vector3(0, C - 1.33f, 1.75f);',
     '            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0.25f, C - 0.02f, 2.75f), Quaternion.identity, L, R, 1.36f, true);\n            Vector3 bulb = new Vector3(0.25f, C - 1.33f, 2.75f);'),
    ('Beam(room, 3, bulb, new Color(1f, 0.82f, 0.62f), 20f, 104f', 'Beam(room, 3, bulb, new Color(1f, 0.82f, 0.62f), 14f, 104f'),
])
patch(G + 'World/RoomFx.cs', [
    ('new Color(1f, 0.93f, 0.8f), 30f, 9f, Realm.RoomLight, true, 34, 16);', 'new Color(1f, 0.93f, 0.8f), 13f, 9f, Realm.RoomLight, true, 34, 16);'),
    ('new Color(1f, 0.93f, 0.8f), 70f, 12f, Realm.ScreenLight, true, 30, 14);', 'new Color(1f, 0.93f, 0.8f), 40f, 12f, Realm.ScreenLight, true, 30, 14);'),
    ('            Aim(roomTorch, roomBeam, roomBeamMaterial, w, lit, 30f * gutter, 5.5f);', '            Aim(roomTorch, roomBeam, roomBeamMaterial, w, lit, 13f * gutter, 5.5f);'),
    ('lit && w.view != (int)View.Site, 70f * gutter, 8f);', 'lit && w.view != (int)View.Site, 40f * gutter, 8f);'),
    ('* 0.05f * Mathf.Clamp01(intensity / 30f));', '* 0.05f * Mathf.Clamp01(intensity / 13f));'),
])
# the stool follows the figure
patch(G + 'World/Cells.cs', [
    ('new Vector3(i * 0.86f, F + 1.25f, D - 0.04f), new Vector3(0.74f, 2.2f, 0.03f), kit.Mat("black"), L, R, false);', 'new Vector3(i * 0.86f, F + 1.25f, D - 0.04f), new Vector3(0.74f, 2.2f, 0.03f), kit.Mat("bezel"), L, R, false);'),
])
print('polish ok')
