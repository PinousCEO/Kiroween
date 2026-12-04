G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


# ---- panel damage: on real panels the leak is drawn out along the fracture into lenses, its edge is
# ---- ragged at pixel scale, and there is no outline around it, only backlight bleeding out of the wound
patch(G + 'Shaders/Glass.shader', [
    ('                float R = 0.04 * grow;\n                float d = length((q - hit) * float2(1.0, 1.12)) - R;',
     '                float R = 0.04 * grow;\n                float2 lq = float2(dot(q - hit, dir), dot(q - hit, perp));        // along and across the fracture\n                float d = length(lq * float2(0.5, 1.0)) - R * 0.72;'),
    ('                    float2 c = hit + dir * side * reach + perp * (h2 - 0.5) * 0.012 + perp * sin(side * reach * 9.0 + seed) * 0.006;\n'
     '                    float r = R * (0.16 + 0.42 * h2) * saturate((age - k * 1.3) / 5.0 + 0.3) * chain - (1.0 - chain) * 0.01;\n'
     '                    d = SMin(d, length(q - c) - r, 0.016 * level + 0.002);',
     '                    float2 c = float2(side * reach * 1.25, (h2 - 0.5) * 0.008 + sin(side * reach * 9.0 + seed) * 0.004);\n'
     '                    float r = R * (0.1 + 0.3 * h2) * saturate((age - k * 1.3) / 5.0 + 0.3) * chain - (1.0 - chain) * 0.01;\n'
     '                    d = SMin(d, length((lq - c) * float2(1.0 / (2.2 + 2.6 * h), 1.0)) - r, 0.007 * level + 0.001);'),
    ('                    d = SMin(d, length(pq) - w, 0.006);\n                }\n                return d;',
     '                    d = SMin(d, length(pq) - w, 0.006);\n                }\n'
     '                // the boundary follows the cell structure: ragged at the scale of a few pixels, never a clean curve\n'
     '                d += (Noise(m * 420.0 + seed) - 0.5) * 0.0026 + (Noise(m * 1300.0 + seed * 3.0) - 0.5) * 0.0012;\n'
     '                return d;'),
    ('                float rim = saturate(ink / (px * (3.0 + 6.0 * level)));\n'
     '                float film = (1.0 - rim) * step(0.0, ink);\n'
     '                half3 pearl = 0.55 + 0.45 * cos(6.2831853 * (ink / (px * (2.5 + 4.5 * level)) + half3(0.0, 0.33, 0.67)) + seed);\n'
     '                pearl = lerp(pearl, half3(0.92, 0.96, 1.0), 0.45) * (0.75 + 0.25 * Noise(m * 500.0));\n'
     '                rgb = lerp(rgb, pearl, film * film * 0.9); alpha = alpha + (1 - alpha) * film * film * 0.9;',
     '                float outside = step(0.0, ink);\n'
     '                // backlight leaks out of the wound: a soft pale bleed, stronger on the dead side, in uneven patches\n'
     '                float patch = smoothstep(0.25, 0.75, Fbm(m * 23.0 + seed * 2.0));\n'
     '                float bleed = exp(-ink / (0.004 + 0.012 * level)) * outside * (0.16 + 0.5 * patch) * saturate(level * 1.6) * (0.55 + 0.45 * below);\n'
     '                half3 bleedHue = lerp(half3(0.55, 0.62, 0.95), half3(0.9, 0.95, 1.0), exp(-ink / 0.004));\n'
     '                rgb = lerp(rgb, bleedHue, bleed); alpha = alpha + (1 - alpha) * bleed;\n'
     '                // thin-film colours where the leak is still spreading, only in places and only a pixel or two wide\n'
     '                float film = (1.0 - saturate(ink / (px * 2.2))) * outside * (0.35 + 0.65 * patch);\n'
     '                half3 pearl = 0.55 + 0.45 * cos(6.2831853 * (ink / (px * 3.0) + Noise(m * 60.0) * 2.0 + half3(0.0, 0.33, 0.67)) + seed);\n'
     '                pearl = lerp(pearl, half3(0.92, 0.96, 1.0), 0.5);\n'
     '                rgb = lerp(rgb, pearl, film * 0.7); alpha = alpha + (1 - alpha) * film * 0.7;'),
])

# ---- the Watcher at the glass: the face comes down into the window, and the glow of the glass no longer
# ---- burns out whatever is pressed against it
patch(G + 'World/Figures.cs', [
    ('t = Slam, hips = new Vector3(0, floor + 0.93f, 0.7f), up = new Vector3(0, 0.74f, -0.67f), fwd = new Vector3(0, -0.67f, -0.74f), curl = 12,',
     't = Slam, hips = new Vector3(0, floor + 0.76f, 0.76f), up = new Vector3(0, 0.7f, -0.71f), fwd = new Vector3(0, -0.71f, -0.7f), curl = 12,'),
    # the Imitator: stands, comes to the glass and brings its blank face down to yours before it is beside you
    ('        public const float MirrorLength = 3.2f, Arrive = 1.5f;', '        public const float MirrorLength = 4.0f, Arrive = 2.3f;'),
    ('''                    var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 2.6f), Vector3.back, 0.05f); up.t = 1.1f;
                    k = Figure.Blend(new List<Figure.Key> { k, up }, w.cueTime);''',
     '''                    var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 2.5f), Vector3.back, 0.05f); up.t = 0.8f;
                    var near = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 1.3f), Vector3.back, 0.2f); near.t = 1.35f;
                    var bent = near; bent.t = 1.85f;
                    bent.hips = new Vector3(0, Realm.FloorY + 0.78f, 1.02f); bent.up = new Vector3(0, 0.66f, -0.75f); bent.fwd = new Vector3(0, -0.75f, -0.66f); bent.curl = 14;
                    bent.handL = new Vector3(0.3f, Realm.FloorY + 0.62f, 0.62f); bent.handR = new Vector3(-0.3f, Realm.FloorY + 0.62f, 0.62f);
                    bent.footL = new Vector3(0.13f, Realm.FloorY + 0.09f, 1.08f); bent.footR = new Vector3(-0.13f, Realm.FloorY + 0.09f, 1.22f);
                    k.t = 0;
                    k = Figure.Blend(new List<Figure.Key> { k, up, near, bent }, w.cueTime);'''),
])
patch(G + 'World/Cells.cs', [
    ('var glassGlow = kit.Lamp(room, "Glass glow", new Vector3(0, 0.12f, -0.03f), LightType.Spot, new Color(0.56f, 0.72f, 0.78f), 3.4f * fill, 3.4f, R, false, 125, 50);',
     'var glassGlow = kit.Lamp(room, "Glass glow", new Vector3(0, 0.12f, -0.55f), LightType.Spot, new Color(0.56f, 0.72f, 0.78f), 5.0f * fill, 4.2f, R, false, 110, 50);'),
])
patch(G + 'Game/Rehearsal.cs', [
    ('yield return Until(() => s.cueTime > 0.9f, "it stands"); yield return Capture("25c-imitator-stands");',
     'yield return Until(() => s.cueTime > 0.75f, "it stands"); yield return Capture("25c-imitator-stands");\n'
     '            yield return Until(() => s.cueTime > 2.0f, "it comes to the glass"); yield return Capture("25c2-imitator-at-glass");'),
])
# ---- the Unlit: raw and wet, not a classroom model
patch(G + 'Editor/GateAssets.cs', [
    ('m.SetFloat("_RoughnessScale", 0.55f); m.SetFloat("_NormalScale", 1.2f); m.SetColor("_BaseColor", new Color(0.8f, 0.7f, 0.68f)); }));',
     'm.SetFloat("_RoughnessScale", 0.4f); m.SetFloat("_NormalScale", 1.35f); m.SetColor("_BaseColor", new Color(0.44f, 0.3f, 0.28f)); }));'),
])
print('final ok')
