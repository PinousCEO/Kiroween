G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


p = G + 'Game/SiteUI.cs'
s = open(p, encoding='utf-8').read()


def rep(a, b):
    global s
    assert a in s, a[:90]
    s = s.replace(a, b, 1)


# ---------------------------------------------------------------- fields
rep('        Dial dial; Label cipherStatus, hex; VisualElement linkButton;',
    '        Dial dial; Label cipherStatus, hex, cipherKicker; VisualElement linkButton, cipherCoarse, cipherSharp, cipherShade;')
rep('        int shownCount, seenCount, lastChoices = -1;',
    '        int shownCount, seenCount, lastChoices = -1;\n        Label relayState, launcherPreview, badgeLabel; bool chatDismissed, lastChatOpen; string lastIncoming = "";')

# ---------------------------------------------------------------- layout: the relay is a window, not a column
rep('            BuildRelay(middle);\n', '')
rep('            BuildPause(); BuildDev();\n        }',
    '            BuildRelay();\n            BuildPause(); BuildDev();\n        }')

# ---------------------------------------------------------------- the first screen
start = s.index('        void BuildCipher()')
end = s.index('        void BuildGraph()')
s = s[:start] + '''        void BuildCipher()
        {
            // The entry page is the site's own camera, encrypted: a block mosaic that resolves into the real
            // picture of the first cell as each ring of the key locks.
            pageCipher = El(stage, "page solid");
            cipherCoarse = El(pageCipher, "page cipher-feed"); cipherCoarse.pickingMode = PickingMode.Ignore;
            cipherSharp = El(pageCipher, "page cipher-feed"); cipherSharp.pickingMode = PickingMode.Ignore;
            cipherShade = El(pageCipher, "page"); cipherShade.pickingMode = PickingMode.Ignore;
            hex = Text(pageCipher, "", "hex"); hex.pickingMode = PickingMode.Ignore;
            dial = new Dial(this); dial.AddToClassList("cipher-dial"); pageCipher.Add(dial);
            var pad = El(pageCipher, "page pad"); pad.pickingMode = PickingMode.Ignore;
            cipherKicker = Text(pad, "", "kicker");
            Text(pad, story.title, "gate-mark");
            Text(pad, story.T("cipher.title"), "cipher-line");
            Text(pad, story.T("cipher.help"), "cipher-help");
            cipherStatus = Text(pad, "", "cipher-status");
            var foot = El(pageCipher, "graph-action");
            linkButton = Button(foot, story.T("cipher.link"), () => game.EstablishLink(), "primary", () => !game.Busy);
            linkButton.style.marginLeft = 0;
        }

''' + s[end:]

start = s.index('        void RefreshCipher(float dt)')
end = s.index('        // ---- graph page')
s = s[:start] + '''        void RefreshCipher(float dt)
        {
            var s = S;
            int aligned = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < 3; i++)
            {
                bool ok = game.RingAligned(i); if (ok) aligned++;
                sb.Append("RING ").Append(i + 1).Append(ok ? "   ■■■■■■   LOCKED\\n" : "   ■□□□□□   OPEN\\n");
            }
            cipherStatus.text = sb.ToString();
            cipherStatus.EnableInClassList("teal", aligned == 3); cipherStatus.EnableInClassList("amber", aligned != 3);
            bool handshake = s.cue == Cue.Fracture;
            cipherKicker.text = handshake ? "HANDSHAKE  //  DO NOT CLOSE THIS WINDOW" : aligned == 3 ? "KEY ACCEPTED  //  3 OF 3" : "UNLISTED HOST  //  ACCESS DENIED  //  " + aligned + " OF 3";
            cipherKicker.EnableInClassList("teal", aligned == 3); cipherKicker.EnableInClassList("red", aligned != 3);
            infoMain.text = story.T("cipher.title");
            infoSub.text = story.T("cipher.help");

            // the camera behind the lock: coarse blocks, then the true picture
            Texture coarse = game.Preview(0, false), fine = game.Preview(0, true);
            float clear = aligned / 3f * 0.72f + (handshake ? Mathf.Clamp01(s.cueTime / 1.4f) * 0.28f : 0);
            if (coarse != null && fine != null)
            {
                cipherCoarse.style.backgroundImage = Background.FromRenderTexture((RenderTexture)coarse);
                cipherSharp.style.backgroundImage = Background.FromRenderTexture((RenderTexture)fine);
                float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.3f);
                cipherCoarse.style.unityBackgroundImageTintColor = new Color(0.55f, 0.7f, 0.68f) * (0.5f * flicker);
                cipherSharp.style.unityBackgroundImageTintColor = new Color(1, 1, 1, clear);
            }
            cipherShade.style.backgroundColor = new Color(0.016f, 0.022f, 0.024f, Mathf.Lerp(0.5f, 0.2f, clear));

            dial.MarkDirtyRepaint();
            float size = Mathf.Min(stage.worldBound.height * 0.72f, stage.worldBound.width * 0.4f);
            dial.style.width = size; dial.style.height = size;
            dial.style.left = stage.worldBound.width * 0.5f - size * 0.5f;
            dial.style.top = stage.worldBound.height * 0.55f - size * 0.5f;

            // a column of the cipher stream down the left edge; words surface in it as the key takes
            hexClock -= dt;
            if (hexClock > 0) return;
            hexClock = 0.09f;
            string[] words = { "ARCHIVE", "CONTAINMENT", "OBSERVATION", "RECORD", "BLACK GATE", "SUBJECT", "INTERVAL", "RELAY", "CELL", "ROUTE" };
            var text = new StringBuilder();
            for (int row = 0; row < 16; row++)
            {
                int col = 0;
                while (col < 40)
                {
                    if (rng.NextDouble() < clear * 0.16) { string w = words[rng.Next(words.Length)]; text.Append(w).Append(' '); col += w.Length + 1; }
                    else { text.Append("0123456789ABCDEF"[rng.Next(16)]).Append("0123456789ABCDEF"[rng.Next(16)]).Append(' '); col += 3; }
                }
                text.Append('\\n');
            }
            hex.text = text.ToString();
        }

''' + s[end:]

# ---------------------------------------------------------------- the dial: a lock, not a diagram
start = s.index('            void Draw(MeshGenerationContext ctx)\n            {\n                var p = ctx.painter2D; Vector2 c = contentRect.center;\n                var s = ui.S; float time = Time.unscaledTime;\n                Color teal')
end = s.index('        // ------------------------------------------------------------------ the node graph')
s = s[:start] + '''            void Draw(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D; Vector2 c = contentRect.center;
                var s = ui.S; float time = Time.unscaledTime, w = contentRect.width;
                Color teal = new Color(0.49f, 0.8f, 0.73f), amber = new Color(0.93f, 0.64f, 0.3f), grey = new Color(0.36f, 0.43f, 0.42f);
                bool all = ui.game.RingAligned(0) && ui.game.RingAligned(1) && ui.game.RingAligned(2);
                // a dark disc so the rings read over the camera picture
                p.fillColor = new Color(0.012f, 0.018f, 0.02f, 0.5f);
                p.BeginPath(); p.Arc(c, Radius(0) + w * 0.035f, 0, 360); p.Fill();
                for (int i = 0; i < 3; i++)
                {
                    float r = Radius(i), band = w * 0.05f; bool ok = ui.game.RingAligned(i);
                    // the body of the ring
                    p.lineWidth = band; p.strokeColor = ok ? new Color(0.06f, 0.16f, 0.15f, 0.9f) : new Color(0.03f, 0.045f, 0.048f, 0.88f);
                    p.BeginPath(); p.Arc(c, r - band * 0.5f, 0, 360); p.Stroke();
                    p.lineWidth = ok ? 2.4f : 1.4f; p.strokeColor = ok ? teal : grey;
                    p.BeginPath(); p.Arc(c, r, 0, 360); p.Stroke();
                    p.lineWidth = 1f; p.strokeColor = new Color(grey.r, grey.g, grey.b, 0.7f);
                    p.BeginPath(); p.Arc(c, r - band, 0, 360); p.Stroke();
                    // a broken outer trace that drifts while the ring is free and stops when it locks
                    float drift = ok ? 0 : time * (10f + i * 7f) * (i % 2 == 0 ? 1 : -1);
                    p.lineWidth = 1.2f; p.strokeColor = new Color(teal.r, teal.g, teal.b, ok ? 0.75f : 0.28f);
                    for (int k = 0; k < 4; k++) { p.BeginPath(); p.Arc(c, r + w * 0.012f, drift + k * 90f + 8f, drift + k * 90f + 52f); p.Stroke(); }
                    // ticks; the marked one has to reach the notch at the top
                    float turn = (s.rings[i] - ui.story.cipherKey[i] % 6) * 60f;
                    for (int k = 0; k < 36; k++)
                    {
                        float a = (k * 10f + turn - 90f) * Mathf.Deg2Rad; bool major = k % 6 == 0, marked = k == 0;
                        if (marked) continue;
                        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        p.strokeColor = major ? new Color(0.7f, 0.76f, 0.74f) : grey;
                        p.lineWidth = major ? 2f : 1f;
                        p.BeginPath(); p.MoveTo(c + d * (r - band * (major ? 0.62f : 0.32f))); p.LineTo(c + d * (r - 2f)); p.Stroke();
                    }
                    // the mark: a solid wedge across the whole band
                    float m = (turn - 90f) * Mathf.Deg2Rad, half = 4.2f * Mathf.Deg2Rad;
                    Vector2 d0 = new Vector2(Mathf.Cos(m - half), Mathf.Sin(m - half)), d1 = new Vector2(Mathf.Cos(m + half), Mathf.Sin(m + half)), dm = new Vector2(Mathf.Cos(m), Mathf.Sin(m));
                    p.fillColor = ok ? teal : amber;
                    p.BeginPath(); p.MoveTo(c + d0 * r); p.LineTo(c + d1 * r); p.LineTo(c + dm * (r - band)); p.ClosePath(); p.Fill();
                }
                // the notch: a bracket over the top of all three rings
                float top = Radius(0) + w * 0.03f, bottom = Radius(2) - w * 0.05f;
                p.strokeColor = all ? teal : amber; p.lineWidth = 2f;
                float gap = w * 0.022f;
                for (int e = -1; e <= 1; e += 2) { p.BeginPath(); p.MoveTo(c + new Vector2(e * gap, -top - 10)); p.LineTo(c + new Vector2(e * gap, -bottom)); p.Stroke(); }
                p.fillColor = all ? teal : amber;
                p.BeginPath(); p.MoveTo(c + new Vector2(-gap, -top - 22)); p.LineTo(c + new Vector2(gap, -top - 22)); p.LineTo(c + new Vector2(0, -top - 6)); p.ClosePath(); p.Fill();
                // the core: the picture shows through it
                float pulse = 0.5f + 0.5f * Mathf.Sin(time * (all ? 6f : 2f));
                p.lineWidth = 2f; p.strokeColor = all ? new Color(teal.r, teal.g, teal.b, 0.5f + 0.5f * pulse) : new Color(amber.r, amber.g, amber.b, 0.3f + 0.3f * pulse);
                p.BeginPath(); p.Arc(c, bottom * 0.72f, 0, 360); p.Stroke();
            }
        }

''' + s[end:]
rep('            float Radius(int ring) => Mathf.Min(contentRect.width, contentRect.height) * (0.47f - ring * 0.125f);',
    '            float Radius(int ring) => Mathf.Min(contentRect.width, contentRect.height) * (0.46f - ring * 0.105f);')
rep("                float r = Vector2.Distance(local, contentRect.center), unit = Mathf.Min(contentRect.width, contentRect.height) * 0.0625f;\n                for (int i = 0; i < 3; i++) if (Mathf.Abs(r - Radius(i)) < unit) { ui.game.TurnRing(i, step); return; }",
    "                float r = Vector2.Distance(local, contentRect.center), band = Mathf.Min(contentRect.width, contentRect.height) * 0.05f;\n                for (int i = 0; i < 3; i++) if (r <= Radius(i) + band * 0.5f && r >= Radius(i) - band * 1.5f) { ui.game.TurnRing(i, step); return; }")

# ---------------------------------------------------------------- the messenger
start = s.index('        void BuildRelay(VisualElement middle)')
end = s.index('        void BuildPause()')
s = s[:start] + '''        /// <summary>
        /// The relay is a messenger: a window that sits at the lower right over whatever page is open. It opens by
        /// itself when a message comes in, can be put away, and then shows the newest line and a count on its bar.
        /// </summary>
        void BuildRelay()
        {
            relay = El(root, "relay");
            var head = El(relay, "relay-head");
            El(head, "relay-dot");
            relayTitle = Text(head, story.operatorName, "relay-title");
            relayState = Text(head, "", "relay-state");
            Button(head, "—", () => { game.ChatOpen = false; chatDismissed = true; lastChatOpen = false; }, "mini");
            feed = new ScrollView(ScrollViewMode.Vertical);
            feed.AddToClassList("feed");
            feed.verticalScrollerVisibility = ScrollerVisibility.Auto; feed.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            relay.Add(feed);
            ask = El(relay, "ask");
            askQuestion = Text(ask, "", "ask-question");
            askRow = El(ask, "ask-row");
            var row = El(relay, "entry-row");
            entry = El(row, "entry");
            entryText = Text(entry, story.T("relay.placeholder"), "entry-text dim");
            actions[entry] = () => { focused = true; };
            Button(row, story.T("relay.send"), SendTyped, "mini");
            // put away: one bar with who it is, the newest line and how many are unread
            relayTab = El(root, "launcher");
            El(relayTab, "relay-dot");
            Text(relayTab, story.operatorName, "relay-title");
            launcherPreview = Text(relayTab, "", "launcher-preview");
            badge = El(relayTab, "badge");
            badgeLabel = Text(badge, "", "badge-label");
            actions[relayTab] = () => { game.ChatOpen = true; chatDismissed = false; lastChatOpen = true; };
        }

''' + s[end:]

rep('''            var s = S;
            relayTitle.text = story.T("relay.title") + "  //  " + s.history.Count.ToString("00");
            bool added = false;''',
    '''            var s = S;
            // Tab (handled by the game) counts as the player's own choice, like the button
            if (game.ChatOpen != lastChatOpen) { chatDismissed = !game.ChatOpen; lastChatOpen = game.ChatOpen; }
            bool added = false, writing = false, needsAnswer = false, arrived = false;''')
rep('''                    rows[d] = row; feed.Add(row); added = true;
                }''',
    '''                    rows[d] = row; feed.Add(row); added = true;
                    if (d.from != "player") arrived = true;
                }
                if (d.typing > 0 && d.from == "operator") writing = true;
                if (d.from != "player" && d.from != "system") lastIncoming = d.typing > 0 ? d.sender + " " + story.T("relay.typing") : d.body.Substring(0, Mathf.Min(d.body.Length, (int)d.shown));
                if (d.Complete && d.replies != null && d.replies.Count > 0 && d.chosen < 0) needsAnswer = true;''')
rep('''                metas[d].text = mark + d.sender + "   " + d.stamp + (d.from == "player" ? "" : "   " + story.T(d.Complete ? "relay.read" : "relay.recv"));''',
    '''                metas[d].text = d.from == "system" ? "" : mark + d.sender + "   " + d.stamp;
                Show(metas[d], d.from != "system");''')
rep('''            if (game.ChatOpen) seenCount = shownCount;
            Show(badge, shownCount > seenCount);
''',
    '''            // the window opens for a new message unless it was put away by hand; a question always brings it back
            var pending = game.AnswerChoices();
            if (pending.Count > 0) needsAnswer = true;
            if (!game.ChatOpen && ((arrived && !chatDismissed) || (needsAnswer && arrived) || (pending.Count > 0 && lastChoices != pending.Count))) { game.ChatOpen = true; lastChatOpen = true; chatDismissed = false; }
            if (game.ChatOpen) seenCount = shownCount;
            int unread = shownCount - seenCount;
            Show(badge, unread > 0);
            badgeLabel.text = unread > 9 ? "9+" : unread.ToString();
            relayTab.EnableInClassList("new", unread > 0);
            launcherPreview.text = lastIncoming.Length > 44 ? lastIncoming.Substring(0, 43) + "…" : lastIncoming;
            relayState.text = writing ? story.T("relay.typing") : "one-way  //  " + s.history.Count.ToString("00");
            relayState.EnableInClassList("amber", writing);
''')
open(p, 'w', encoding='utf-8').write(s)

# ---------------------------------------------------------------- styles
p = G + 'Art/UI/site.uss'
s = open(p, encoding='utf-8').read()
start = s.index('/* ---- relay */')
end = s.index('/* ---- bottom bar */')
s = s[:start] + '''/* ---- relay: a messenger window at the lower right */
.relay { position: absolute; right: 18px; bottom: 92px; width: 388px; height: 492px; flex-direction: column; background-color: rgba(7, 10, 11, 0.97); border-width: 1px; border-color: rgb(58, 92, 86); border-top-width: 2px; border-top-color: rgb(126, 204, 186); }
.relay-head { height: 46px; flex-direction: row; align-items: center; padding-left: 14px; padding-right: 6px; background-color: rgb(13, 22, 22); border-bottom-width: 1px; border-bottom-color: rgb(34, 48, 48); flex-shrink: 0; }
.relay-dot { width: 9px; height: 9px; background-color: rgb(126, 204, 186); margin-right: 10px; flex-shrink: 0; }
.relay-title { font-size: 16px; letter-spacing: 3px; -unity-font-definition: url("PlexMono-SemiBold.ttf"); color: rgb(222, 232, 226); flex-shrink: 0; }
.relay-state { flex-grow: 1; font-size: 12px; letter-spacing: 1px; margin-left: 12px; -unity-font-definition: url("PlexMono-Regular.ttf"); color: rgb(112, 128, 124); }
.btn.mini { height: 34px; padding-left: 12px; padding-right: 12px; margin-left: 6px; }
.btn.mini .btn-label { font-size: 14px; }
.feed { flex-grow: 1; padding-left: 12px; padding-right: 2px; padding-top: 12px; }
.msg { margin-bottom: 12px; padding-left: 11px; padding-right: 12px; padding-top: 7px; padding-bottom: 9px; max-width: 88%; align-self: flex-start; background-color: rgb(15, 25, 25); border-left-width: 2px; border-left-color: rgb(126, 204, 186); margin-right: 8px; }
.msg.system { align-self: center; max-width: 96%; background-color: rgba(0, 0, 0, 0); border-left-width: 0; padding-top: 0; padding-bottom: 0; margin-bottom: 10px; }
.msg.unknown { background-color: rgb(36, 12, 11); border-left-color: rgb(226, 62, 50); }
.msg.player { align-self: flex-end; background-color: rgb(46, 32, 13); border-left-width: 0; border-right-width: 2px; border-right-color: rgb(236, 164, 76); margin-right: 10px; }
.msg-meta { font-size: 11px; letter-spacing: 1px; -unity-font-definition: url("PlexMono-Regular.ttf"); color: rgb(112, 128, 124); margin-bottom: 3px; }
.msg-body { font-size: 17px; white-space: normal; color: rgb(222, 230, 226); }
.msg.system .msg-body { font-size: 12px; letter-spacing: 1px; -unity-font-definition: url("PlexMono-Regular.ttf"); color: rgb(120, 136, 132); -unity-text-align: middle-center; }
.msg.unknown .msg-body { color: rgb(240, 152, 142); -unity-font-definition: url("PlexMono-Regular.ttf"); font-size: 16px; }
.msg.player .msg-body { color: rgb(240, 198, 140); }
.reply { margin-top: 8px; margin-left: 0; height: 34px; align-self: flex-start; }
.ask { padding-left: 12px; padding-right: 12px; padding-top: 9px; padding-bottom: 4px; border-top-width: 1px; border-top-color: rgb(28, 38, 38); flex-shrink: 0; }
.ask-question { font-size: 16px; color: rgb(236, 164, 76); margin-bottom: 7px; white-space: normal; }
.ask-row { flex-direction: row; flex-wrap: wrap; }
.entry-row { flex-direction: row; padding-left: 12px; padding-right: 8px; padding-bottom: 11px; padding-top: 9px; align-items: center; flex-shrink: 0; border-top-width: 1px; border-top-color: rgb(28, 38, 38); }
.entry { flex-grow: 1; height: 36px; border-width: 1px; border-color: rgb(46, 62, 60); background-color: rgb(5, 7, 8); justify-content: center; padding-left: 10px; overflow: hidden; }
.entry.focus { border-color: rgb(126, 204, 186); }
.entry-text { font-size: 15px; -unity-font-definition: url("PlexMono-Regular.ttf"); color: rgb(216, 224, 220); white-space: nowrap; }
.launcher { position: absolute; right: 18px; bottom: 92px; width: 388px; height: 50px; flex-direction: row; align-items: center; padding-left: 14px; padding-right: 12px; background-color: rgba(10, 16, 16, 0.97); border-width: 1px; border-color: rgb(58, 92, 86); }
.launcher.hot { background-color: rgb(24, 44, 42); border-color: rgb(126, 204, 186); }
.launcher.new { border-color: rgb(236, 164, 76); }
.launcher-preview { flex-grow: 1; flex-shrink: 1; font-size: 14px; color: rgb(170, 184, 178); margin-left: 12px; white-space: nowrap; overflow: hidden; }
.badge { min-width: 22px; height: 22px; padding-left: 5px; padding-right: 5px; background-color: rgb(236, 164, 76); justify-content: center; flex-shrink: 0; }
.badge-label { font-size: 13px; color: rgb(10, 10, 8); -unity-font-definition: url("PlexMono-SemiBold.ttf"); -unity-text-align: middle-center; }

''' + s[end:]
# the first screen
a = '.hex { position: absolute; left: 0; top: 0; right: 0; bottom: 0; font-size: 15px; color: rgb(36, 54, 52); -unity-font-definition: url("PlexMono-Regular.ttf"); white-space: pre; overflow: hidden; padding-left: 18px; padding-top: 10px; }\n.cipher-dial { position: absolute; }\n.cipher-status { font-size: 17px; letter-spacing: 2px; -unity-font-definition: url("PlexMono-Regular.ttf"); margin-top: 6px; }'
assert a in s
s = s.replace(a, '''.cipher-feed { -unity-background-scale-mode: scale-and-crop; }
.hex { position: absolute; left: 44px; bottom: 100px; width: 330px; height: 250px; font-size: 12px; color: rgba(126, 204, 186, 0.34); -unity-font-definition: url("PlexMono-Regular.ttf"); white-space: pre; overflow: hidden; }
.cipher-dial { position: absolute; }
.gate-mark { font-size: 104px; letter-spacing: 14px; color: rgb(232, 238, 234); -unity-font-definition: url("PlexSansCondensed-SemiBold.ttf"); margin-top: 2px; margin-left: -4px; }
.cipher-line { font-size: 22px; color: rgb(216, 224, 220); -unity-font-definition: url("PlexSans-Medium.ttf"); margin-top: 2px; width: 360px; white-space: normal; }
.cipher-help { font-size: 15px; color: rgb(150, 166, 160); margin-top: 8px; width: 330px; white-space: normal; }
.cipher-status { font-size: 15px; letter-spacing: 2px; -unity-font-definition: url("PlexMono-Regular.ttf"); margin-top: 16px; white-space: pre; }''', 1)
open(p, 'w', encoding='utf-8').write(s)

patch(G + 'BlackGateGame.cs', [
    ('bool hasEye, live, paused, devMode, devOpen, roomView, rehearsal, chatOpen = true;', 'bool hasEye, live, paused, devMode, devOpen, roomView, rehearsal, chatOpen;'),
])
# the collar a shade darker, and the section through a body in the glass a little brighter
patch(G + 'World/Figures.cs', [
    ('iron.SetColor("_BaseColor", new Color(0.62f, 0.63f, 0.66f));', 'iron.SetColor("_BaseColor", new Color(0.4f, 0.41f, 0.43f));'),
])
patch(G + 'Shaders/Surface.shader', [
    ('half3 fill = half3(0.035, 0.05, 0.06) * (0.35 + 1.3 * grain)', 'half3 fill = half3(0.075, 0.1, 0.115) * (0.35 + 1.3 * grain)'),
])
print('ui ok')
