G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


# ---- the Watcher: keep the face in the viewer's sight as it comes through, and turn along the desk sooner
patch(G + 'World/Figures.cs', [
    ('k.t = 4.55f; k.hips = new Vector3(0, -0.15f, 0.33f); k.up = new Vector3(0, 0.36f, -0.93f); k.fwd = new Vector3(0, -0.93f, -0.36f); k.curl = -16;',
     'k.t = 4.55f; k.hips = new Vector3(0, -0.11f, 0.33f); k.up = new Vector3(0, 0.16f, -0.99f); k.fwd = new Vector3(0, -0.99f, -0.16f); k.curl = -7;'),
    ('k.t = 5.4f; k.hips = new Vector3(dir * 0.02f, -0.1f, 0.06f); k.up = new Vector3(dir * 0.62f, -0.12f, -0.77f); k.fwd = new Vector3(dir * 0.1f, -0.98f, -0.18f); k.curl = -18; k.twist = dir * -8;',
     'k.t = 5.4f; k.hips = new Vector3(dir * 0.03f, -0.1f, 0.08f); k.up = new Vector3(dir * 0.86f, -0.2f, -0.47f); k.fwd = new Vector3(dir * 0.1f, -0.97f, -0.22f); k.curl = -14; k.twist = dir * -8;'),
    ('Vector3 near = new Vector3(dir * (wide * 0.5f + 0.3f), desk + 0.025f, -0.36f);', 'Vector3 near = new Vector3(dir * (wide * 0.5f + 0.36f), desk + 0.025f, -0.3f);'),
    ('k.t = 6.3f; k.hips = new Vector3(dir * 0.2f, desk + 0.17f, -0.2f); k.up = new Vector3(dir * 0.9f, 0.1f, -0.42f); k.fwd = new Vector3(dir * 0.08f, -0.97f, -0.22f); k.curl = -12; k.twist = 0;',
     'k.t = 6.3f; k.hips = new Vector3(dir * 0.22f, desk + 0.17f, -0.16f); k.up = new Vector3(dir * 0.97f, 0.08f, -0.22f); k.fwd = new Vector3(dir * 0.05f, -0.98f, -0.18f); k.curl = -12; k.twist = 0;'),
    ('Vector3 far = new Vector3(dir * (wide * 0.5f + 0.02f), desk + 0.025f, -0.42f);\n            near = new Vector3(dir * (wide + 0.36f), desk + 0.025f, -0.46f);',
     'Vector3 far = new Vector3(dir * (wide * 0.5f + 0.08f), desk + 0.025f, -0.36f);\n            near = new Vector3(dir * (wide + 0.4f), desk + 0.025f, -0.34f);'),
])

# ---- the Crawler: it was never gone. It comes out of the picture with a claw on each side of the monitor
# ---- and climbs onto the top of it.
p = G + 'World/Actors.cs'
s = open(p, encoding='utf-8').read()
a = '        public const float DropLength = 3.0f, PeekLength = 4.2f, ReturnLength = 5.2f;'
assert a in s
s = s.replace(a, '        public const float DropLength = 3.0f, PeekLength = 4.2f, ReturnLength = 5.2f, EmergeLength = 4.4f;', 1)
a = '        /// <summary>Stateless crawl: every limb\'s footing'
assert a in s
s = s.replace(a, r'''        /// <summary>Squatting on the top edge of the monitor, a claw clamped on each upper corner.</summary>
        public static Vector3 Perch(GateWire w) => new Vector3(0, w.size.y * 0.5f + 0.36f, 0.0f);

        /// <summary>
        /// Out of the picture: one claw through the glass to the right edge of the monitor, one to the left, then
        /// the head between them, then it draws the rest of itself up and out and settles on top of the frame.
        /// </summary>
        static List<Figure.Key> EmergeKeys(GateWire w)
        {
            float half = w.size.y * 0.5f, wide = w.size.x * 0.5f, floor = Realm.FloorY;
            var keys = new List<Figure.Key>();
            var k = new Figure.Key
            {
                t = 0, hips = new Vector3(0, -0.55f, 0.78f), up = new Vector3(0, 0.74f, -0.67f), fwd = new Vector3(0, -0.67f, -0.74f), curl = 22,
                handL = new Vector3(0.21f, 0.07f, 0.02f), handR = new Vector3(-0.2f, 0.0f, 0.02f),
                footL = new Vector3(0.24f, floor + 0.1f, 1.0f), footR = new Vector3(-0.24f, floor + 0.1f, 1.15f),
                palmL = Vector3.back, palmR = Vector3.back, fingersL = Vector3.up, fingersR = Vector3.up,
            };
            keys.Add(k);
            // the first claw goes through and closes on the edge of the monitor
            k.t = 0.55f; k.twist = -8;
            k.handR = new Vector3(-wide - 0.035f, 0.02f, 0.0f); k.palmR = new Vector3(1, 0, 0.1f); k.fingersR = new Vector3(-0.15f, 0, 1);
            k.elbowR = new Vector3(-wide * 0.9f, 0.35f, -0.65f); k.elbowL = new Vector3(wide * 0.9f, 0.3f, 0.3f);
            keys.Add(k);
            // the second
            k.t = 1.15f; k.twist = 0; k.hips = new Vector3(0, -0.5f, 0.66f);
            k.handL = new Vector3(wide + 0.035f, 0.05f, 0.0f); k.palmL = new Vector3(-1, 0, 0.1f); k.fingersL = new Vector3(0.15f, 0, 1);
            k.elbowL = new Vector3(wide * 0.9f, 0.38f, -0.65f);
            keys.Add(k);
            // it pulls; the head comes out between its own elbows
            k.t = 2.0f; k.hips = new Vector3(0, -0.24f, 0.5f); k.up = new Vector3(0, 0.3f, -0.95f); k.fwd = new Vector3(0, -0.95f, -0.3f); k.curl = -10;
            k.elbowL = new Vector3(wide + 0.45f, 0.35f, -0.3f); k.elbowR = new Vector3(-wide - 0.45f, 0.3f, -0.3f);
            k.footL = new Vector3(0.22f, -1.0f, 0.62f); k.footR = new Vector3(-0.22f, -0.95f, 0.7f);
            keys.Add(k);
            // and holds there, looking
            k.t = 2.55f; k.hips = new Vector3(0.02f, -0.22f, 0.46f); k.twist = 6; k.curl = -14; keys.Add(k);
            // up: the claws walk to the top corners and the body follows them out and over
            k.t = 3.25f; k.twist = 0; k.hips = new Vector3(0, 0.02f, 0.16f); k.up = new Vector3(0, 0.78f, -0.62f); k.fwd = new Vector3(0, -0.62f, -0.78f); k.curl = 26;
            k.handR = new Vector3(-wide - 0.03f, half - 0.03f, 0.0f); k.handL = new Vector3(wide + 0.03f, half - 0.02f, 0.0f);
            k.elbowL = new Vector3(wide + 0.4f, half + 0.3f, -0.25f); k.elbowR = new Vector3(-wide - 0.4f, half + 0.3f, -0.25f);
            k.footL = new Vector3(0.2f, -0.12f, 0.3f); k.footR = new Vector3(-0.2f, -0.3f, 0.45f);
            keys.Add(k);
            // perched on the frame, folded over you
            Vector3 perch = Perch(w);
            k.t = EmergeLength - 0.4f; k.hips = perch; k.up = new Vector3(0, 0.86f, -0.5f); k.fwd = new Vector3(0, -0.5f, -0.86f); k.curl = 44;
            k.footL = new Vector3(0.17f, half + 0.03f, 0.0f); k.footR = new Vector3(-0.17f, half + 0.03f, 0.0f);
            k.elbowL = new Vector3(wide + 0.3f, half + 0.45f, -0.1f); k.elbowR = new Vector3(-wide - 0.3f, half + 0.45f, -0.1f);
            keys.Add(k);
            k.t = EmergeLength; k.curl = 40; keys.Add(k);
            return keys;
        }

        /// <summary>Stateless crawl: every limb's footing''', 1)
a = "            bool visible = room ? (place == Place.Room && e.pose >= 1) || returning : returning && w.cell == 2;"
assert a in s
s = s.replace(a, "            bool emerging = place == Place.Room && e.pose == 1 && e.poseTime < EmergeLength;\n            bool visible = room ? (place == Place.Room && e.pose >= 1) || returning : (returning || (emerging && w.view == (int)View.Window)) && w.cell == 2;", 1)
a = '            body.SetProperty("_GateClip", returning ? 1 : 0);\n            Vector3 eye = f.Eye;\n            float half = w.size.y * 0.5f;'
assert a in s
s = s.replace(a, '            body.SetProperty("_GateClip", returning || emerging ? 1 : 0);\n            Vector3 eye = f.Eye;\n            float half = w.size.y * 0.5f;', 1)
start = s.index('            if (e.pose == 1)\n            {\n                // fingers over the top of the monitor, then the head')
end = s.index('            if (e.pose == 2)')
s = s[:start] + '''            if (e.pose == 1)
            {
                // out of the glass with a claw on each side of the monitor, then up onto the frame
                float t = Mathf.Min(e.poseTime, EmergeLength);
                float held = t < 0.3f ? t : Ease.Stutter(t, 13f, 5.3f);
                var key = Figure.Blend(EmergeKeys(w), held);
                Figure.Pose(body, f, key, Mathf.Sin(w.time * 2.1f));
                Stare(f, eye, 75, 65);
                return;
            }
''' + s[end:]
a = "                Vector3 from = Lair(w) + new Vector3(0.2f, 0.1f, 0.08f), to = WallPoint(w);"
assert a in s
s = s.replace(a, "                Vector3 from = new Vector3(w.size.x * 0.2f, half + 0.2f, 0.42f), to = WallPoint(w);", 1)
if 'using System.Collections.Generic;' not in s:
    s = s.replace('using UnityEngine;', 'using System.Collections.Generic;\nusing UnityEngine;', 1)
open(p, 'w', encoding='utf-8').write(s)

patch(G + 'World/Actors.cs', [
    ('                case 1: return new Vector3(0.02f, w.size.y * 0.5f + 0.1f, 0.02f);', '                case 1: return e.poseTime < 2.8f ? new Vector3(0, 0, -0.1f) : Perch(w) + new Vector3(0, 0.1f, -0.1f);'),
])
patch(G + 'BlackGateGame.cs', [
    ('                return s.active == Subject.Watcher || s.active == Subject.Imitator || s.active == Subject.Unlit ? View.Window : View.Explore;',
     '                // when the thing in HASH_FRAGMENT comes for the glass the feed cuts back to the fixed camera\n'
     '                var c = s.cells[s.active];\n'
     '                if (s.active == Subject.Crawler && c.entityLocation == Place.Room && c.pose == 1 && c.poseTime < CrawlerActor.EmergeLength) return View.Window;\n'
     '                return s.active == Subject.Watcher || s.active == Subject.Imitator || s.active == Subject.Unlit ? View.Window : View.Explore;'),
])
patch(G + 'Game/Flow.cs', [
    ('            float arrive = c.pose == 1 ? 2.6f : c.pose == 2 ? 2.7f : 4.5f;', '            float arrive = c.pose == 1 ? CrawlerActor.EmergeLength : c.pose == 2 ? 2.7f : 4.5f;'),
    ('                s.Arrive(2); c.threat = Threat.Active; s.SetPose(2, 1);\n                sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);',
     '                s.Arrive(2); c.threat = Threat.Active; s.SetPose(2, 1);\n                sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);\n                sound.Play(Sound.Clip.Glass, new Vector3(0, 0, -0.05f), true, 0.9f);\n                sound.Play(Sound.Clip.Scrape, new Vector3(0, 0, -0.05f), true, 1f);'),
])
print('crawler ok')
