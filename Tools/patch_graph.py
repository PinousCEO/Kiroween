G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a)
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


p = G + 'Game/SiteUI.cs'
s = open(p, encoding='utf-8').read()
a = s.index('        // ------------------------------------------------------------------ the node graph')
new = r'''        // ------------------------------------------------------------------ the node graph
        /// <summary>
        /// The containment network. Every cell node is a card showing that cell's real camera feed: a coarse,
        /// tinted mosaic until you have been inside, the true picture afterwards (so an empty plinth or an empty
        /// chair is visible from the index). Opening a node grows its card into the picture area and sharpens the
        /// feed into exactly the frame the cell opens on.
        /// </summary>
        sealed class Graph : VisualElement
        {
            readonly SiteUI ui;
            readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
            Vector2 pan, pressAt, panAt; float zoom = 1, flow, settle; bool moved; string pressNode, hover;
            const float CardW = 268, CardH = 156;

            sealed class Card
            {
                public VisualElement box, feed, sharp, shade, stamp;
                public Label id, status, code, stampText;
            }

            public Graph(SiteUI ui)
            {
                this.ui = ui;
                generateVisualContent += Draw;
                foreach (var n in ui.story.nodes)
                {
                    var c = new Card();
                    c.box = El(this, "card"); c.box.pickingMode = PickingMode.Ignore;
                    c.feed = El(c.box, "card-feed"); c.feed.pickingMode = PickingMode.Ignore;
                    c.sharp = El(c.box, "card-feed"); c.sharp.pickingMode = PickingMode.Ignore;
                    c.shade = El(c.box, "card-shade"); c.shade.pickingMode = PickingMode.Ignore;
                    var head = El(c.box, "card-head"); head.pickingMode = PickingMode.Ignore;
                    c.id = Text(head, n.label, "card-id");
                    c.status = Text(head, "", "card-status");
                    c.code = Text(c.box, n.code ?? "", "card-code");
                    c.stamp = El(c.box, "card-stamp"); c.stamp.pickingMode = PickingMode.Ignore;
                    c.stampText = Text(c.stamp, "", "card-stamp-text");
                    cards[n.id] = c;
                }
            }

            public void Fit() { pan = Vector2.zero; zoom = 1; }
            /// <summary>Called when the index reappears after a cell: the card you came out of folds back into place.</summary>
            public void Settle() { settle = 1; }

            Vector2 Centre(NodeDef n)
            {
                var r = contentRect;
                return new Vector2(r.width * 0.5f, r.height * 0.5f) + new Vector2((n.x - 0.5f) * r.width, (n.y - 0.5f) * r.height * 0.92f + r.height * 0.03f) * zoom + pan;
            }

            Rect Slot(NodeDef n)
            {
                Vector2 c = Centre(n);
                return new Rect(c.x - CardW * 0.5f, c.y - CardH * 0.5f, CardW, CardH);
            }

            NodeDef At(Vector2 local)
            {
                foreach (var n in ui.story.nodes) if (Slot(n).Contains(local)) return n;
                return null;
            }

            public void Press(Vector2 local) { pressAt = local; panAt = pan; moved = false; pressNode = At(local)?.id; }
            public void Drag(Vector2 local)
            {
                if ((local - pressAt).magnitude > 6) moved = true;
                if (moved && pressNode == null)
                {
                    pan = panAt + (local - pressAt);
                    pan.x = Mathf.Clamp(pan.x, -contentRect.width * 0.45f, contentRect.width * 0.45f);
                    pan.y = Mathf.Clamp(pan.y, -contentRect.height * 0.4f, contentRect.height * 0.4f);
                }
            }
            public void Release(Vector2 local)
            {
                if (moved) return;
                var n = At(local);
                if (n != null && n.id == pressNode) { ui.Select(n.id); ui.game.Sfx(Sound.Clip.Tick); }
            }
            public void Zoom(Vector2 local, float dir) { zoom = Mathf.Clamp(zoom + dir * 0.08f, 0.7f, 1.35f); }

            public void Tick(float dt)
            {
                flow = Mathf.Repeat(flow + dt * 0.3f, 1f);
                settle = Mathf.MoveTowards(settle, 0, dt * 1.9f);
                hover = ui.pointerValid && ui.hot == this ? At(this.WorldToLocal(ui.pointer))?.id : null;
                bool opening = ui.game.Transitioning && !ui.game.TransitionBack;
                float phase = opening ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(ui.game.TransitionPhase * 1.08f)) : settle > 0 ? Mathf.SmoothStep(0, 1, settle) : 0;
                var full = contentRect; var screen = ui.root.worldBound; var origin = this.worldBound;
                foreach (var n in ui.story.nodes)
                {
                    var c = cards[n.id];
                    ui.Status(n, out string status, out string tone, out bool inverted);
                    bool available = ui.Available(n), sel = n.id == ui.selected, hov = n.id == hover;
                    bool cell = n.kind == "cell";
                    var record = cell ? ui.S.cells[n.cell] : null;
                    bool visited = cell && record.visited;
                    bool grows = phase > 0 && sel && cell;
                    Rect slot = Slot(n);
                    Rect r = grows ? new Rect(Mathf.Lerp(slot.x, 0, phase), Mathf.Lerp(slot.y, 0, phase), Mathf.Lerp(slot.width, full.width, phase), Mathf.Lerp(slot.height, full.height, phase)) : slot;
                    c.box.style.left = r.x; c.box.style.top = r.y; c.box.style.width = r.width; c.box.style.height = r.height;
                    c.box.style.opacity = phase > 0 && !grows ? 1 - Mathf.Clamp01(phase * 2.2f) : 1;
                    if (grows) c.box.BringToFront();
                    c.box.EnableInClassList("selected", sel); c.box.EnableInClassList("hover", hov && available && !sel);
                    c.box.EnableInClassList("locked", !available); c.box.EnableInClassList("inverted", inverted);
                    c.id.text = n.label;
                    c.id.EnableInClassList("dim", !available);
                    c.status.text = status;
                    c.status.EnableInClassList("teal", tone == "teal"); c.status.EnableInClassList("amber", tone == "amber"); c.status.EnableInClassList("red", tone == "red");
                    c.code.text = visited ? ui.story.cells[n.cell].name + "\n" + ui.story.cells[n.cell].ward : (n.code ?? "");
                    c.code.EnableInClassList("named", visited);

                    // the feed: a mosaic while it is still a cipher, the real picture once you have been inside
                    Texture coarse = cell ? ui.game.Preview(n.cell, false) : null, fine = cell ? ui.game.Preview(n.cell, true) : null;
                    Show(c.feed, coarse != null); Show(c.sharp, fine != null);
                    if (cell && coarse != null && fine != null)
                    {
                        c.feed.style.backgroundImage = Background.FromRenderTexture((RenderTexture)coarse);
                        c.sharp.style.backgroundImage = Background.FromRenderTexture((RenderTexture)fine);
                        // as the card grows the feed stops being a thumbnail and becomes the screen itself: the
                        // picture is laid out in screen space so its last frame is exactly the view the cell opens on
                        float k = grows ? phase : 0;
                        Rect fit = Cover(r.width, r.height, screen.width / Mathf.Max(1, screen.height));
                        Rect onScreen = new Rect(-(origin.x - screen.x) - r.x, -(origin.y - screen.y) - r.y, screen.width, screen.height);
                        foreach (var layer in new[] { c.feed, c.sharp })
                        {
                            layer.style.left = Mathf.Lerp(fit.x, onScreen.x, k); layer.style.top = Mathf.Lerp(fit.y, onScreen.y, k);
                            layer.style.width = Mathf.Lerp(fit.width, onScreen.width, k); layer.style.height = Mathf.Lerp(fit.height, onScreen.height, k);
                        }
                        float clarity = !available ? 0 : visited ? 1 : 0;
                        if (grows) clarity = Mathf.Max(clarity, Mathf.Clamp01((phase - 0.25f) * 1.6f));
                        c.sharp.style.opacity = clarity;
                        Color tint = !available ? new Color(0.16f, 0.22f, 0.22f) : inverted ? new Color(1f, 0.62f, 0.58f) : new Color(0.62f, 0.9f, 0.86f);
                        if (grows) tint = Color.Lerp(tint, Color.white, phase);
                        c.feed.style.unityBackgroundImageTintColor = tint;
                        c.sharp.style.unityBackgroundImageTintColor = grows ? Color.Lerp(inverted ? new Color(1f, 0.8f, 0.78f) : new Color(0.86f, 0.96f, 0.94f), Color.white, phase) : (inverted ? new Color(1f, 0.8f, 0.78f) : new Color(0.86f, 0.96f, 0.94f));
                    }
                    float chrome = grows ? 1 - Mathf.Clamp01(phase * 3f) : 1;
                    c.shade.style.opacity = chrome; c.code.style.opacity = chrome; c.id.parent.style.opacity = chrome;
                    string stamp = !cell ? "" : !available ? "ENCRYPTED" : inverted ? ui.story.T("graph.inverted") : record.containmentState == Seal.Restored ? ui.story.T("status.sealed") : !visited ? "CIPHER FEED" : "";
                    c.stampText.text = stamp; Show(c.stamp, stamp.Length > 0 && chrome > 0.5f);
                    c.stamp.EnableInClassList("red", inverted);
                }
                MarkDirtyRepaint();
            }

            /// <summary>Rectangle that fills a card of the given size with a picture of the given aspect, cropping the excess.</summary>
            static Rect Cover(float w, float h, float aspect)
            {
                float pw = Mathf.Max(w, h * aspect), ph = pw / aspect;
                return new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            }

            void Draw(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D; var r = contentRect; var story = ui.story; var s = ui.S;
                Color teal = new Color(0.49f, 0.8f, 0.73f), red = new Color(0.89f, 0.24f, 0.2f), rule = new Color(0.085f, 0.125f, 0.125f), grey = new Color(0.3f, 0.37f, 0.36f);
                bool opening = ui.game.Transitioning && !ui.game.TransitionBack;
                float fade = opening ? 1 - Mathf.Clamp01(ui.game.TransitionPhase * 2.4f) : 1 - Mathf.Clamp01(settle * 1.5f);
                // survey grid with heavier lines every fourth cell, and range rings around the local session
                float step = 48 * zoom; Vector2 o = new Vector2(Mathf.Repeat(pan.x + r.width * 0.5f, step * 4), Mathf.Repeat(pan.y + r.height * 0.5f, step * 4));
                for (int pass = 0; pass < 2; pass++)
                {
                    float st = pass == 0 ? step : step * 4;
                    p.lineWidth = 1; p.strokeColor = new Color(rule.r, rule.g, rule.b, (pass == 0 ? 0.55f : 1f) * fade);
                    p.BeginPath();
                    for (float x = o.x - step * 4; x < r.width; x += st) { p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); }
                    for (float y = o.y - step * 4; y < r.height; y += st) { p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); }
                    p.Stroke();
                }
                var local = ui.Find("LOCAL");
                if (local != null)
                {
                    Vector2 lc = Centre(local);
                    for (int k = 1; k <= 5; k++)
                    {
                        p.strokeColor = new Color(teal.r, teal.g, teal.b, 0.055f * fade); p.lineWidth = 1;
                        p.BeginPath(); p.Arc(lc, k * 190 * zoom + Mathf.Repeat(Time.unscaledTime * 14f, 190 * zoom), 0, 360); p.Stroke();
                    }
                }
                // routes: a soft halo, a core line and packets. Data runs toward the node you are reading and back
                // toward LOCAL once the route has been inverted.
                foreach (var n in story.nodes)
                {
                    foreach (string to in n.links)
                    {
                        var m = ui.Find(to); if (m == null) continue;
                        Vector2 a = Centre(n), b = Centre(m);
                        bool inverted = m.kind == "cell" && s.cells[m.cell].entityLocation != Place.Prison;
                        if (m.kind == "local" && s.AnyInRoom) inverted = false;
                        bool live = ui.Available(m) && ui.Available(n);
                        bool hot = m.id == ui.selected || n.id == ui.selected || m.id == hover || n.id == hover;
                        Color col = inverted ? red : hot && live ? teal : live ? grey : new Color(0.15f, 0.19f, 0.19f);
                        Vector2 mid = Mathf.Abs(a.x - b.x) < Mathf.Abs(a.y - b.y) ? new Vector2(a.x, b.y) : new Vector2(b.x, a.y);
                        float[] widths = { 9f, 4f, 1.4f }; float[] alphas = { live || inverted ? 0.07f : 0f, live || inverted ? 0.16f : 0f, 1f };
                        for (int k = 0; k < 3; k++)
                        {
                            if (alphas[k] <= 0) continue;
                            p.strokeColor = new Color(col.r, col.g, col.b, alphas[k] * fade); p.lineWidth = widths[k] * (inverted ? 1.25f : 1f);
                            p.BeginPath(); p.MoveTo(a); p.LineTo(mid); p.LineTo(b); p.Stroke();
                        }
                        if (!live && !inverted) continue;
                        float la = (mid - a).magnitude, lb = (b - mid).magnitude, total = la + lb;
                        for (int k = 0; k < 4; k++)
                        {
                            float t = Mathf.Repeat(flow + k / 4f, 1f); if (inverted) t = 1 - t;
                            for (int tail = 0; tail < 5; tail++)
                            {
                                float d = Mathf.Clamp(t * total - (inverted ? -1 : 1) * tail * 7f, 0, total);
                                Vector2 q = d < la ? Vector2.Lerp(a, mid, d / Mathf.Max(1, la)) : Vector2.Lerp(mid, b, (d - la) / Mathf.Max(1, lb));
                                float size = 3.2f - tail * 0.5f;
                                p.fillColor = new Color(col.r, col.g, col.b, (1 - tail * 0.2f) * fade);
                                p.BeginPath(); p.MoveTo(q + new Vector2(-size, -size)); p.LineTo(q + new Vector2(size, -size)); p.LineTo(q + new Vector2(size, size)); p.LineTo(q + new Vector2(-size, size)); p.ClosePath(); p.Fill();
                            }
                        }
                    }
                }
            }
        }
    }
}
'''
s = s[:a] + new
# the cards replace the old per-node labels; fold-back when the index returns
s = s.replace('''                if (s.page == Page.Cell || s.page == Page.Reverse) cellFade = 1;
                lastPage = s.page;''', '''                if (s.page == Page.Cell || s.page == Page.Reverse) cellFade = 1;
                if (s.page == Page.Network && (lastPage == Page.Cell || lastPage == Page.Reverse)) graph.Settle();
                lastPage = s.page;''')
s = s.replace('''            float fold = game.Transitioning ? (game.TransitionBack ? 1 - game.TransitionPhase : Mathf.Clamp01((game.TransitionPhase - 0.75f) * 4f)) : 0;
            veilLevel = Mathf.Max(cellFade, s.page == Page.Cell ? fold : 0);''', '''            float fold = game.Transitioning && game.TransitionBack ? 1 - game.TransitionPhase : 0;
            veilLevel = Mathf.Max(s.page == Page.Reverse ? cellFade : cellFade * 0.35f, s.page == Page.Cell ? fold : 0);''')
s = s.replace('''            if (all.width > 1 && free.width > 1 && s.page == Page.Cell)
                ViewportCentre = new Vector2((free.center.x / all.width) * 2 - 1, 1 - (free.center.y / all.height) * 2);
            else ViewportCentre = Vector2.zero;''', '''            if (all.width > 1 && free.width > 1)
                ViewportCentre = new Vector2((free.center.x / all.width) * 2 - 1, 1 - (free.center.y / all.height) * 2);''')
open(p, 'w', encoding='utf-8').write(s)

# ---- style
p = G + 'Art/UI/site.uss'
s = open(p, encoding='utf-8').read()
a = s.index('/* ---- node graph */'); b = s.index('/* ---- cell overlay */')
s = s[:a] + r'''/* ---- node graph: every node is a monitor on the wall of the archive */
.graph { position: absolute; left: 0; top: 0; right: 0; bottom: 0; }
.card { position: absolute; overflow: hidden; background-color: rgb(5, 8, 9); border-width: 1px; border-color: rgb(52, 70, 68); }
.card.hover { border-color: rgb(126, 204, 186); }
.card.selected { border-width: 2px; border-color: rgb(126, 204, 186); }
.card.locked { border-color: rgb(34, 42, 42); }
.card.inverted { border-color: rgb(196, 50, 42); }
.card.inverted.selected { border-color: rgb(238, 80, 66); }
.card-feed { position: absolute; -unity-background-scale-mode: stretch-to-fill; }
.card-shade { position: absolute; left: 0; right: 0; top: 0; bottom: 0; background-color: rgba(4, 7, 8, 0.42); border-top-width: 38px; border-top-color: rgba(4, 7, 8, 0.86); border-bottom-width: 46px; border-bottom-color: rgba(4, 7, 8, 0.8); }
.card.locked .card-shade { background-color: rgba(4, 7, 8, 0.74); }
.card-head { position: absolute; left: 12px; right: 10px; top: 7px; flex-direction: row; align-items: center; }
.card-id { flex-grow: 1; font-size: 18px; letter-spacing: 2px; color: rgb(232, 238, 234); -unity-font-definition: url("PlexMono-SemiBold.ttf"); }
.card-status { font-size: 12px; letter-spacing: 1px; -unity-font-definition: url("PlexMono-Medium.ttf"); }
.card-code { position: absolute; left: 12px; bottom: 6px; right: 8px; font-size: 12px; color: rgb(104, 132, 126); -unity-font-definition: url("PlexMono-Regular.ttf"); white-space: pre; }
.card-code.named { font-size: 14px; letter-spacing: 1px; color: rgb(216, 224, 220); -unity-font-definition: url("PlexSansCondensed-SemiBold.ttf"); }
.card-stamp { position: absolute; left: 0; right: 0; top: 46%; align-items: center; }
.card-stamp-text { font-size: 13px; letter-spacing: 6px; color: rgba(126, 204, 186, 0.8); -unity-font-definition: url("PlexMono-Medium.ttf"); padding-left: 10px; padding-right: 4px; padding-top: 2px; padding-bottom: 2px; background-color: rgba(4, 7, 8, 0.72); border-width: 1px; border-color: rgba(126, 204, 186, 0.4); }
.card-stamp.red .card-stamp-text { color: rgb(238, 90, 76); border-color: rgba(226, 62, 50, 0.7); }
.graph-head { position: absolute; left: 34px; top: 22px; }
.graph-tools { position: absolute; right: 20px; top: 20px; flex-direction: row; }
.graph-action { position: absolute; left: 34px; bottom: 24px; flex-direction: row; align-items: center; }

''' + s[b:]
open(p, 'w', encoding='utf-8').write(s)

# ---- the game renders the feeds
patch(G + 'BlackGateGame.cs', [
    ('        Camera pcCam, roomCam;\n', '        Camera pcCam, roomCam, feedCam;\n        readonly RenderTexture[] feeds = new RenderTexture[3], mosaics = new RenderTexture[3];\n        readonly bool[] feedStale = { true, true, true };\n        Page feedPage = (Page)(-1);\n'),
    ('            roomCam.enabled = false; roomCam.depth = 2; roomCam.fieldOfView = 78;\n',
     '            roomCam.enabled = false; roomCam.depth = 2; roomCam.fieldOfView = 78;\n            feedCam = new GameObject("Node feed camera").AddComponent<Camera>();\n            Configure(feedCam, 1 << Realm.ScreenLayer);\n            feedCam.enabled = false;\n'),
    ('            if (cam == roomCam) gate.Clip(-1);\n            else if (cam == pcCam) gate.Clip(1);', '            if (cam == roomCam) gate.Clip(-1);\n            else if (cam == pcCam || cam == feedCam) gate.Clip(1);'),
    ('            PlaceCameras(dt);\n            wire = Snapshot();', '            TickFeeds();\n            PlaceCameras(dt);\n            wire = Snapshot();'),
    ('        void TickGrade(float dt)', '''        /// <summary>The picture a node card shows: the cell exactly as it will open, rendered when its state changes.</summary>
        public Texture Preview(int cell, bool sharp) => sharp ? feeds[cell] : mosaics[cell];

        void TickFeeds()
        {
            if (s.page != feedPage)
            {
                // anything may have happened inside a cell: redraw all three when the index comes back
                if (s.page == Page.Network || s.page == Page.Cipher) for (int i = 0; i < 3; i++) feedStale[i] = true;
                feedPage = s.page;
            }
            if (s.page != Page.Network && s.page != Page.Cipher || transition > 0 || roomView) return;
            int w = Mathf.Max(640, Screen.width * 3 / 4), h = Mathf.Max(360, Screen.height * 3 / 4);
            for (int i = 0; i < 3; i++)
            {
                if (feeds[i] && feeds[i].width != w) { feeds[i].Release(); feeds[i] = null; feedStale[i] = true; }
                if (!feedStale[i]) continue;
                if (!feeds[i])
                {
                    feeds[i] = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Feed " + i };
                    mosaics[i] = new RenderTexture(40, 22, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Mosaic " + i, filterMode = FilterMode.Point };
                }
                var frame = Snapshot();
                frame.cell = i; frame.view = (int)(i == 1 ? View.Window : View.Explore); frame.cue = (int)Cue.None; frame.cueEntity = -1;
                stage.Apply(frame, 0);
                feedCam.ResetProjectionMatrix();
                feedCam.aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
                if (i == 1) gate.Project(feedCam, head.seat);
                else
                {
                    feedCam.fieldOfView = 58f;
                    Vector3 start = Layout.ExploreStart; start.y = Realm.FloorY + EyeHeight;
                    feedCam.transform.SetPositionAndRotation(gate.frame.TransformPoint(start), gate.frame.rotation);
                    var p = feedCam.projectionMatrix; Vector2 centre = ui.ViewportCentre;
                    p[0, 2] = -centre.x; p[1, 2] = -centre.y; feedCam.projectionMatrix = p;
                }
                feedCam.targetTexture = feeds[i];
                feedCam.Render();
                Graphics.Blit(feeds[i], mosaics[i]);
                feedStale[i] = false;
                return;                                   // one feed per frame
            }
        }

        void TickGrade(float dt)'''),
    ('            if (monitorPicture) monitorPicture.Release();', '            if (monitorPicture) monitorPicture.Release();\n            foreach (var t in feeds) if (t) t.Release();\n            foreach (var t in mosaics) if (t) t.Release();'),
])
patch(G + 'Game/Flow.cs', [
    ('                case Cue.Invade:\n                    if (s.cueTime >= InvadeLength) { s.EndCue(); Save(); }',
     '                case Cue.Invade:\n                    if (s.cueTime >= InvadeLength) { s.EndCue(); feedStale[0] = true; Save(); }'),
])
print('graph ok')
