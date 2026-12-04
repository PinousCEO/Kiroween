import re
G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


p = G + 'World/Figures.cs'
s = open(p, encoding='utf-8').read()
start = s.index('        /// <summary>\n        /// The crossing. <paramref name="start"/>')
end = s.index('        public static Key Blend(List<Key> keys, float t)')
NEW = r'''        /// <summary>How much of the cell's light is left at each moment of the escape: three blackouts on the way to the glass.</summary>
        public static float ExitLight(float t)
        {
            if (t < 1.2f) return 1;
            if (t < Slam - 0.03f) return (t > 1.2f && t < 1.44f) || (t > 1.68f && t < 1.9f) || t > 2.1f ? 0.015f : 1f;
            if (t < Slam + 0.1f) return 1.5f;                                   // the blow lands in a flash
            return Mathf.PerlinNoise(t * 13f, 2.3f) > 0.4f ? 1f : 0.22f;
        }

        static void Hold(List<Key> keys, Key k, float from, float to) { k.t = from; keys.Add(k); k.t = to; keys.Add(k); }

        /// <summary>
        /// The crossing. <paramref name="start"/> is the pose it begins from inside the screen, <paramref name="stand"/>
        /// the floor point in the room where it ends. Heights of the desk and the glass come from the survey.
        /// It does not walk to the glass: the light fails three times and each time it is nearer. Then it puts its
        /// hands through the picture, closes them on the two sides of the real monitor and hauls itself out.
        /// </summary>
        public static List<Key> ExitKeys(GateWire w, float hipHeight, Key start, Key leaning, Vector3 stand)
        {
            float half = w.size.y * 0.5f, wide = w.size.x * 0.5f, desk = w.desk.y, floor = Realm.FloorY;
            Vector3 toSeat = new Vector3(w.seat.x - stand.x, 0, w.seat.z - stand.z).normalized;
            float dir = stand.x >= w.seat.x ? 1 : -1;                       // which side of the desk it leaves by
            var keys = new List<Key>();
            Key k = start; k.t = 0; keys.Add(k);
            Hold(keys, leaning, 0.75f, 1.21f);
            // first blackout: on its feet in front of the chair
            k = Standing(hipHeight, new Vector3(0.07f, floor, 1.5f), Vector3.back, 0.08f); k.twist = 7;
            Hold(keys, k, 1.23f, 1.69f);
            // second: half the distance gone, one arm already coming up
            k = Standing(hipHeight, new Vector3(-0.06f, floor, 1.0f), Vector3.back, 0.24f); k.twist = -9;
            k.handR = new Vector3(-0.2f, -0.3f, 0.52f); k.palmR = Vector3.back; k.fingersR = Vector3.up;
            k.footL = new Vector3(0.12f, floor + 0.09f, 0.86f);
            Hold(keys, k, 1.71f, 2.11f);
            // third: at the glass, both arms drawn back
            k = new Key
            {
                t = 2.13f, hips = new Vector3(0, floor + 0.8f, 0.84f), up = new Vector3(0, 0.78f, -0.62f), fwd = new Vector3(0, -0.62f, -0.78f), curl = 2,
                handL = new Vector3(0.34f, 0.2f, 0.44f), handR = new Vector3(-0.33f, 0.16f, 0.48f),
                footL = new Vector3(0.14f, floor + 0.09f, 0.86f), footR = new Vector3(-0.15f, floor + 0.09f, 1.08f),
                palmL = Vector3.back, palmR = Vector3.back, fingersL = Vector3.up, fingersR = new Vector3(-0.3f, 1, 0),
            };
            keys.Add(k);
            // the blow: both palms flat on the glass, the face behind them
            k.t = Slam; k.hips = new Vector3(0, floor + 0.76f, 0.76f); k.up = new Vector3(0, 0.7f, -0.71f); k.fwd = new Vector3(0, -0.71f, -0.7f); k.curl = 12;
            k.handL = new Vector3(wide * 0.56f, half * 0.35f, 0.012f); k.handR = new Vector3(Impact.Slam.x, Impact.Slam.y, 0.012f);
            keys.Add(k);
            // leaning its weight into it; the struck hand drags down
            k.t = 2.9f; k.hips = new Vector3(0.02f, floor + 0.78f, 0.7f); k.curl = 17; k.twist = 5;
            k.handR = new Vector3(Impact.Slam.x - 0.02f, -half * 0.5f, 0.012f); k.fingersR = new Vector3(-0.5f, 0.8f, 0); keys.Add(k);
            // both hands slide out to the edges of the picture
            k.t = 3.3f; k.twist = -4; k.hips = new Vector3(-0.01f, floor + 0.82f, 0.6f);
            k.handL = new Vector3(wide * 0.9f, 0.05f, 0.012f); k.fingersL = new Vector3(0.6f, 0.8f, 0);
            k.handR = new Vector3(-wide * 0.9f, 0.0f, 0.012f); k.fingersR = new Vector3(-0.6f, 0.8f, 0); keys.Add(k);
            // through, and closed on the two sides of the monitor: palms on its flanks, fingers round the back
            k.t = 3.8f; k.twist = 0; k.hips = new Vector3(0, floor + 0.9f, 0.5f); k.up = new Vector3(0, 0.62f, -0.78f); k.fwd = new Vector3(0, -0.78f, -0.62f); k.curl = 10;
            k.handL = new Vector3(wide + 0.03f, 0.05f, 0.0f); k.palmL = new Vector3(-1, 0, 0.1f); k.fingersL = new Vector3(0.12f, 0, 1);
            k.handR = new Vector3(-wide - 0.03f, 0.0f, 0.0f); k.palmR = new Vector3(1, 0, 0.1f); k.fingersR = new Vector3(-0.12f, 0, 1);
            k.elbowL = new Vector3(wide * 0.75f, -0.12f, -0.6f); k.elbowR = new Vector3(-wide * 0.75f, -0.16f, -0.6f);
            k.footL = new Vector3(0.14f, floor + 0.09f, 0.7f); k.footR = new Vector3(-0.15f, floor + 0.09f, 0.9f);
            keys.Add(k);
            // it pulls: the head comes through between its own arms, turned up at you
            k.t = 4.55f; k.hips = new Vector3(0, -0.15f, 0.33f); k.up = new Vector3(0, 0.36f, -0.93f); k.fwd = new Vector3(0, -0.93f, -0.36f); k.curl = -16;
            k.elbowL = new Vector3(wide + 0.3f, 0.1f, -0.3f); k.elbowR = new Vector3(-wide - 0.3f, 0.05f, -0.3f);
            k.footL = new Vector3(0.13f, -1.0f, 0.5f); k.footR = new Vector3(-0.14f, -0.92f, 0.56f);
            keys.Add(k);
            // shoulders out, the body turning for the side of the desk it will leave by; the near hand lets go and finds the desk
            k.t = 5.4f; k.hips = new Vector3(dir * 0.02f, -0.1f, 0.06f); k.up = new Vector3(dir * 0.62f, -0.12f, -0.77f); k.fwd = new Vector3(dir * 0.1f, -0.98f, -0.18f); k.curl = -18; k.twist = dir * -8;
            Vector3 near = new Vector3(dir * (wide * 0.5f + 0.3f), desk + 0.025f, -0.36f);
            Vector3 flat = new Vector3(dir * 0.5f, 0, -0.85f);
            if (dir > 0) { k.handL = near; k.palmL = Vector3.down; k.fingersL = flat; k.elbowL = near + new Vector3(dir * 0.2f, 0.3f, 0.1f); k.elbowR = new Vector3(-wide - 0.25f, 0.12f, -0.25f); }
            else { k.handR = near; k.palmR = Vector3.down; k.fingersR = flat; k.elbowR = near + new Vector3(dir * 0.2f, 0.3f, 0.1f); k.elbowL = new Vector3(wide + 0.25f, 0.12f, -0.25f); }
            k.footL = new Vector3(0.12f, -0.6f, 0.62f); k.footR = new Vector3(-0.12f, -0.5f, 0.7f);
            keys.Add(k);
            // the hips are through; it lies along the desk, dragging its legs out of the picture behind it
            k.t = 6.3f; k.hips = new Vector3(dir * 0.2f, desk + 0.17f, -0.2f); k.up = new Vector3(dir * 0.9f, 0.1f, -0.42f); k.fwd = new Vector3(dir * 0.08f, -0.97f, -0.22f); k.curl = -12; k.twist = 0;
            Vector3 far = new Vector3(dir * (wide * 0.5f + 0.02f), desk + 0.025f, -0.42f);
            near = new Vector3(dir * (wide + 0.36f), desk + 0.025f, -0.46f);
            if (dir > 0) { k.handL = near; k.handR = far; k.palmR = Vector3.down; k.fingersR = flat; } else { k.handR = near; k.handL = far; k.palmL = Vector3.down; k.fingersL = flat; }
            k.elbowL = k.handL + new Vector3(-0.12f, 0.3f, 0.12f); k.elbowR = k.handR + new Vector3(0.12f, 0.3f, 0.12f);
            k.footL = new Vector3(0.1f, -0.06f, 0.42f); k.footR = new Vector3(-0.1f, -0.1f, 0.6f);
            keys.Add(k);
            // on hands and knees at the end of the desk
            Vector3 edge = new Vector3(dir * (wide + 0.42f), desk, -0.3f);
            k.t = 7.2f; k.hips = edge + new Vector3(-dir * 0.12f, 0.3f, 0.02f); k.up = new Vector3(dir * 0.82f, 0.38f, -0.2f); k.fwd = new Vector3(dir * 0.4f, -0.9f, -0.1f); k.curl = 18;
            k.handL = edge + new Vector3(dir * 0.28f, 0.02f, -0.13f); k.handR = edge + new Vector3(dir * 0.24f, 0.02f, 0.13f);
            k.palmL = k.palmR = Vector3.down; k.fingersL = k.fingersR = new Vector3(dir, 0, 0);
            k.elbowL = k.handL + new Vector3(0, 0.3f, -0.2f); k.elbowR = k.handR + new Vector3(0, 0.3f, 0.2f);
            k.footL = edge + new Vector3(-dir * 0.42f, 0.08f, 0.1f); k.footR = edge + new Vector3(-dir * 0.48f, 0.08f, -0.14f); keys.Add(k);
            // down off it, crouched, one hand still on the desk
            Vector3 feet = Vector3.Lerp(new Vector3(edge.x + dir * 0.45f, w.FloorY, edge.z), stand, 0.6f);
            k = Standing(hipHeight, feet, toSeat, 0.9f); k.t = 8.0f; k.hips.y -= 0.22f;
            if (dir > 0) { k.handR = edge + new Vector3(dir * 0.3f, 0.02f, 0); k.palmR = Vector3.down; k.fingersR = new Vector3(-dir, 0, 0); }
            else { k.handL = edge + new Vector3(dir * 0.3f, 0.02f, 0); k.palmL = Vector3.down; k.fingersL = new Vector3(-dir, 0, 0); }
            keys.Add(k);
            // standing where it will stay
            k = Standing(hipHeight, stand, toSeat, 0.22f); k.t = 8.75f; keys.Add(k);
            k = Standing(hipHeight, stand, toSeat, 0.1f); k.t = ExitLength; keys.Add(k);
            return keys;
        }

'''
s = s[:start] + NEW + s[end:]

# keys carry an optional elbow direction
a = '            public Vector3 palmL, palmR, fingersL, fingersR;\n        }'
assert a in s
s = s.replace(a, '            public Vector3 palmL, palmR, fingersL, fingersR;\n            public Vector3 elbowL, elbowR;          // where the elbows point, in the monitor frame; zero leaves them natural\n        }', 1)
a = "                    palmL = Vector3.Slerp(a.palmL, b.palmL, u), palmR = Vector3.Slerp(a.palmR, b.palmR, u), fingersL = Vector3.Slerp(a.fingersL, b.fingersL, u), fingersR = Vector3.Slerp(a.fingersR, b.fingersR, u),\n                };"
assert a in s
s = s.replace(a, "                    palmL = Vector3.Slerp(a.palmL, b.palmL, u), palmR = Vector3.Slerp(a.palmR, b.palmR, u), fingersL = Vector3.Slerp(a.fingersL, b.fingersL, u), fingersR = Vector3.Slerp(a.fingersR, b.fingersR, u),\n                    elbowL = Elbow(a.elbowL, b.elbowL, u), elbowR = Elbow(a.elbowR, b.elbowR, u), elbowWeight = Mathf.Lerp(a.elbowL == Vector3.zero ? 0 : 1, b.elbowL == Vector3.zero ? 0 : 1, u),\n                };", 1)
s = s.replace('            public Vector3 elbowL, elbowR;          // where the elbows point, in the monitor frame; zero leaves them natural\n',
              '            public Vector3 elbowL, elbowR;          // where the elbows point, in the monitor frame; zero leaves them natural\n            public float elbowWeight;\n', 1)
a = '        public static Key Blend(List<Key> keys, float t)\n        {'
assert a in s
s = s.replace(a, '        static Vector3 Elbow(Vector3 a, Vector3 b, float u) => a == Vector3.zero ? b : b == Vector3.zero ? a : Vector3.Lerp(a, b, u);\n\n' + a, 1)
a = '''            man.Reach(Limb.LeftArm, f.P(k.handL), man.Start(Limb.LeftArm).position - right * 0.35f + back * 0.3f + down * 0.25f);
            man.Reach(Limb.RightArm, f.P(k.handR), man.Start(Limb.RightArm).position + right * 0.35f + back * 0.3f + down * 0.25f);'''
assert a in s
s = s.replace(a, '''            Vector3 hintL = man.Start(Limb.LeftArm).position - right * 0.35f + back * 0.3f + down * 0.25f, hintR = man.Start(Limb.RightArm).position + right * 0.35f + back * 0.3f + down * 0.25f;
            float ew = k.elbowL != Vector3.zero && k.elbowWeight <= 0 ? 1 : k.elbowWeight;
            if (k.elbowL != Vector3.zero) hintL = Vector3.Lerp(hintL, f.P(k.elbowL), ew);
            if (k.elbowR != Vector3.zero) hintR = Vector3.Lerp(hintR, f.P(k.elbowR), ew);
            man.Reach(Limb.LeftArm, f.P(k.handL), hintL);
            man.Reach(Limb.RightArm, f.P(k.handR), hintR);''', 1)
# the clock: smooth until the last blackout, held frames after it
a = '            return Mathf.Clamp(t < 1.45f ? t : Ease.Stutter(t, 11f, 3.1f), 0, ExitLength);'
assert a in s
s = s.replace(a, '            return Mathf.Clamp(t < Slam + 0.08f ? t : Mathf.Max(Slam + 0.08f, Ease.Stutter(t, 12f, 3.1f)), 0, ExitLength);', 1)
open(p, 'w', encoding='utf-8').write(s)

patch(G + 'World/StageView.cs', [
    ('''                    dim = t < 1.45f ? 1 : (Mathf.PerlinNoise(t * 17f, 2.3f) > 0.52f ? 1f : 0.04f);
                    if (t > WatcherActor.Slam - 0.12f && t < WatcherActor.Slam + 0.5f) dim = 0.02f;''',
     '''                    dim = Figure.ExitLight(t);'''),
])
# the headset draws everything that is not inside the picture: a hand closed round the side of the monitor is
# behind the plane of the glass, but it is in the room
patch(G + 'Shaders/SurfaceCore.hlsl', [
    ('''    if (_GateClip > 0.5 && abs(_GateSide) > 0.5)
        clip(GateDepth(positionWS) * _GateSide);''',
     '''    if (_GateClip > 0.5 && abs(_GateSide) > 0.5)
    {
        float3 g = mul(_GateInverse, float4(positionWS, 1.0)).xyz;
        if (_GateSide < 0.0 && (abs(g.x) > _GateSize.x * 0.5 || abs(g.y) > _GateSize.y * 0.5)) return;
        clip(g.z * _GateSide);
    }'''),
])
print('exit ok')
