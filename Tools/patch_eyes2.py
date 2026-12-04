G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


patch(G + 'World/Figures.cs', [
    ('        readonly Puppet man;\n        readonly bool room;\n        readonly Transform[] collar = new Transform[2];',
     '        readonly Puppet man;\n        readonly EyeRig eyes;\n        readonly bool room;\n        readonly Transform[] collar = new Transform[2];'),
    ('            // the restraint collar: it carries the two marks, and it is where the scanned head meets the body',
     '            eyes = new EyeRig(man);\n            // the restraint collar: it carries the two marks, and it is where the scanned head meets the body'),
    ('''            Vector3 eye = f.Eye;
            gaze = hasGaze ? Vector3.Lerp(gaze, eye, 1 - Mathf.Exp(-f.dt * 7f)) : eye; hasGaze = true;
            float tilt = crossing ? Mathf.Sin(w.cueTime * 2.7f) * 9f : Mathf.Sin(w.time * 0.31f) * 2.5f;
            man.Look(gaze, 1, 80, 82, tilt);
''',
     '''            // The eyes are on you at once and stay there; the head comes round after them and never quite
            // squares up, so the last of every look is done by the eyes alone.
            Vector3 eye = f.Eye;
            gaze = hasGaze ? Vector3.Lerp(gaze, eye, 1 - Mathf.Exp(-f.dt * (crossing ? 9f : 2.4f))) : eye; hasGaze = true;
            float tilt = crossing ? Mathf.Sin(w.cueTime * 2.7f) * 9f : Mathf.Sin(w.time * 0.31f) * 2.5f + (Mathf.PerlinNoise(w.time * 0.21f, 3.1f) - 0.5f) * 5f;
            man.Look(gaze, crossing ? 1f : 0.8f, 80, 82, tilt);
            bool stare = crossing || place == Place.Room;
            eyes.Aim(eye + f.V(EyeRig.Fixation(w.time)), EyeRig.Blink(w.time, stare), stare ? 0.5f : 0.3f);
'''),
])
patch(G + 'Editor/GateLookdev.cs', [
    ('            if (Want("c3"))\n            {\n                var w = Wire(2, View.Explore);',
     '''            if (Want("eyes"))
            {
                // the camera is the viewer: wherever it stands, he must be looking into it
                foreach (var at in new[] { new Vector3(0, 0, -0.6f), new Vector3(-0.35f, 0.05f, -0.5f), new Vector3(0.4f, -0.15f, -0.45f), new Vector3(0, 0.3f, -0.4f) })
                {
                    var w = Wire(1, View.Window); w.eye = at; w.time = 1.0f;
                    for (int i = 0; i < 90; i++) stage.Apply(w, 0.033f);
                    Vector3 face = WatcherActor.Focus(w) + new Vector3(0, 0.02f, 0);
                    Vector3 from = face + (at - face).normalized * 0.42f;
                    Screen("eyes-" + at.x.ToString("0.00") + "_" + at.y.ToString("0.00"), w, from, face, 22);
                }
                {
                    // the viewer is off to one side while this camera stays in front: the gaze must leave the lens
                    var w = Wire(1, View.Window); w.eye = new Vector3(-0.5f, 0.1f, -0.5f); w.time = 1.0f;
                    for (int i = 0; i < 90; i++) stage.Apply(w, 0.033f);
                    Vector3 face = WatcherActor.Focus(w) + new Vector3(0, 0.02f, 0);
                    Screen("eyes-away", w, face + new Vector3(0, 0, -0.42f), face, 22);
                    Screen("eyes-wide", w, new Vector3(0, 0, -0.6f), face, 30);
                }
            }
            if (Want("c3"))
            {
                var w = Wire(2, View.Explore);'''),
    ('                foreach (float t in new[] { 0.75f, 1.45f, 2.35f, 3.25f, 3.95f, 4.75f, 5.65f, 6.6f, 7.5f, 8.6f })\n                {',
     '''                var times = new System.Collections.Generic.List<float>();
                string span = Environment.GetEnvironmentVariable("GATE_TIMES") ?? "";
                if (span.Length > 0) foreach (string part in span.Split(',')) times.Add(float.Parse(part, System.Globalization.CultureInfo.InvariantCulture));
                else times.AddRange(new[] { 0.75f, 1.45f, 2.35f, 3.25f, 3.95f, 4.75f, 5.65f, 6.6f, 7.5f, 8.6f });
                foreach (float t in times)
                {'''),
])
print('eyes2 ok')
