using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using LivingPartner.Shared;

namespace BlackGate
{
    /// <summary>
    /// The BLACK GATE site: the screen the player actually operates. Built with UI Toolkit and rendered into a
    /// texture that Shaders/Glass.shader lays over the cell, so the same glass that cracks carries the interface.
    /// Every element reads the live session; nothing here is a picture of a UI.
    /// Pointer and text input are routed by hand (pick under the cursor, call the element's action) so the site
    /// behaves the same whatever input back-end the panel itself would have used.
    /// </summary>
    public sealed partial class SiteUI
    {
        readonly BlackGateGame game;
        readonly Scenario story;
        readonly GameObject host;
        readonly UIDocument document;
        readonly PanelSettings settings;
        RenderTexture texture;
        VisualElement root, stage, relay, relayTab, badge, veil, pauseVeil, devVeil, banner, bannerHost;
        Label linkDetail, casualPrompt, huntScore, huntHint;
        VisualElement huntHud, huntResult;
        Label huntOutcome, huntReplay;
        Label mission, progress, session, infoMain, infoSub, log, liveLabel, relayTitle, theaterTag;
        VisualElement pageCipher, pageGraph, pageCell, pageReverse, pageResult, top, bottom;
        // cipher
        Dial dial; Label cipherStatus, hex, cipherKicker; VisualElement linkButton, cipherCoarse, cipherSharp, cipherShade;
        readonly VisualElement[] signalBands = new VisualElement[3];
        Label signalLabel;
        // graph
        Graph graph; VisualElement enterButton; Label enterLabel;
        string selected = "NODE_01";
        // cell
        Label cellCode, cellName, cellWard, hintText, controls; VisualElement hintBox, pips, returnButton, meter, meterFill;
        Label reverseTitle, reverseBody, reverseCount, resultKicker, resultTitle, resultBody, debugLine;
        // relay
        ScrollView feed; VisualElement ask, askRow, entry; Label askQuestion, entryText;
        readonly Dictionary<Dispatch, VisualElement> rows = new Dictionary<Dispatch, VisualElement>();
        readonly Dictionary<Dispatch, Label> bodies = new Dictionary<Dispatch, Label>();
        readonly Dictionary<Dispatch, Label> metas = new Dictionary<Dispatch, Label>();
        readonly Dictionary<Dispatch, VisualElement> typing = new Dictionary<Dispatch, VisualElement>();
        int shownCount, seenCount, lastChoices = -1;
        Label relayState, launcherPreview, badgeLabel; bool chatDismissed, lastChatOpen; string lastIncoming = "";
        string typed = "";
        bool focused, stick = true;
        // input
        readonly Dictionary<VisualElement, Action> actions = new Dictionary<VisualElement, Action>();
        readonly Dictionary<VisualElement, Func<bool>> enabled = new Dictionary<VisualElement, Func<bool>>();
        readonly List<Slider> sliders = new List<Slider>();
        VisualElement hot, pressed; Slider dragging;
        Vector2 pointer; bool pointerValid;
        float opacity = 1, hexClock, veilLevel, cellFade;
        Page lastPage = (Page)(-1);
        readonly System.Random rng = new System.Random(11);

        sealed class Slider { public VisualElement bar, fill; public Label value; public Func<float> get; public Action<float> set; public float min, max; }

        public Texture Texture => texture;
        public float Opacity => opacity;
        public bool TextFocused => focused;
        /// <summary>Centre of the free picture area in normalised device coordinates (-1..1).</summary>
        public Vector2 ViewportCentre { get; private set; }

        Session S => game.State;
        VisualElement responseRow;
        readonly Label[] responseLabels = new Label[3];
        Label resultAction;
        VisualElement defenseHud, defenseChoices, defenseEnd;
        readonly VisualElement[] defenseCards = new VisualElement[3];
        Label defenseScore, defensePrompt;
        bool CoreReady => game.LockTrial ? game.LocksComplete : S.AllVerified;
        string FirstNode => game.LockTrial ? story.cells[story.lockOrder[0]].code : "NODE_01";

        public SiteUI(BlackGateGame game, Scenario story, GateCatalog catalog, GameObject owner)
        {
            this.game = game; this.story = story;
            selected = FirstNode;
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = catalog.Get<ThemeStyleSheet>("ui/gate.tss");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1600, 900);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f;
            settings.clearColor = true; settings.colorClearValue = new Color(0, 0, 0, 0);
            settings.sortingOrder = 0;
            EnsureTexture();
            host = new GameObject("Site");
            host.SetActive(false);
            document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            host.SetActive(true);
            root = new VisualElement();
            root.AddToClassList("root");
            root.EnableInClassList("surveillance", game.LockTrial);
            root.styleSheets.Add(catalog.Get<StyleSheet>("ui/site.uss"));
            document.rootVisualElement.Add(root);
            document.rootVisualElement.style.flexGrow = 1;
            Build();
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnChar;
        }

        public void Dispose()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnChar;
            if (host) UnityEngine.Object.Destroy(host);
            if (settings) UnityEngine.Object.Destroy(settings);
            if (texture) texture.Release();
        }

        void EnsureTexture()
        {
            int w = Mathf.Max(640, Screen.width), h = Mathf.Max(360, Screen.height);
            if (texture && texture.width == w && texture.height == h) return;
            if (texture) texture.Release();
            texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Site", antiAliasing = 1, filterMode = FilterMode.Bilinear };
            texture.Create();
            settings.targetTexture = texture;
        }

        // ------------------------------------------------------------------ construction helpers
        static VisualElement El(VisualElement parent, string classes)
        {
            var e = new VisualElement();
            foreach (var c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
            parent?.Add(e);
            return e;
        }

        static Label Text(VisualElement parent, string text, string classes)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) l.AddToClassList(c);
            parent?.Add(l);
            return l;
        }

        VisualElement Button(VisualElement parent, string text, Action action, string classes = "", Func<bool> when = null)
        {
            var b = El(parent, "btn " + classes);
            Text(b, text, "btn-label");
            actions[b] = action;
            if (when != null) enabled[b] = when;
            return b;
        }

        static void SetLabel(VisualElement button, string text) { button.Q<Label>().text = text; }
        static void Show(VisualElement e, bool on) { var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (e.style.display != d) e.style.display = d; }

        void Build()
        {
            // ---- top
            top = El(root, "top");
            Text(top, story.title, "wordmark");
            session = Text(top, "", "session mono dim");
            mission = Text(top, "", "mission");
            progress = Text(top, "", "progress mono teal");
            var live = Button(top, "", () => game.ToggleLive());
            liveLabel = live.Q<Label>();
            Button(top, "II", () => game.Paused = true);

            // ---- middle
            var middle = El(root, "middle");
            stage = El(middle, "stage");
            BuildCipher(); BuildGraph(); BuildCell(); BuildReverse(); BuildResult();
            veil = El(stage, "page"); veil.pickingMode = PickingMode.Ignore; veil.style.backgroundColor = new Color(0.012f, 0.016f, 0.018f, 0);
            theaterTag = Text(stage, "", "theater-tag");
            bannerHost = El(stage, "page"); bannerHost.pickingMode = PickingMode.Ignore;
            banner = El(bannerHost, "banner"); Text(banner, story.T("hint.tracking"), "hint-text");

            // ---- bottom
            bottom = El(root, "bottom");
            var info = El(bottom, "info");
            infoMain = Text(info, "", "info-main");
            infoSub = Text(info, "", "info-sub dim");
            log = Text(bottom, "", "log");

            BuildRelay();
            BuildDefense();
            huntHud=El(root,"hunt-hud");
            huntScore=Text(huntHud,"","hunt-score"); huntHint=Text(huntHud,"","hunt-hint");
            huntHud.pickingMode=PickingMode.Ignore; Show(huntHud,false);
            casualPrompt = Text(root, "", "portal-prompt"); casualPrompt.pickingMode = PickingMode.Ignore; Show(casualPrompt, false);
            huntResult=El(root,"hunt-result");
            huntOutcome=Text(huntResult,"","hunt-outcome");
            huntReplay=Text(huntResult,"","hunt-replay");
            huntResult.pickingMode=PickingMode.Ignore;Show(huntResult,false);
            BuildRogue();
            BuildPause(); BuildDev();
        }

        void BuildCipher()
        {
            if (game.LockTrial)
            {
                pageCipher = El(stage, "page solid optical-access");
                var receiver = El(pageCipher, "access-receiver");
                cipherSharp = El(receiver, "page");
                for (int i = 0; i < signalBands.Length; i++)
                    signalBands[i] = El(receiver, "signal-band");
                signalLabel = Text(receiver, "", "signal-label");
                var console = El(pageCipher, "optical-console");
                console.pickingMode = PickingMode.Ignore;
                Text(console, story.T("cipher.title"), "optical-title");
                Text(console, story.T("cipher.how"), "optical-instruction");
                dial = new Dial(this);
                dial.AddToClassList("optical-bank");
                console.Add(dial);
                cipherStatus = Text(console, "", "optical-status");
                linkButton = Button(console, story.T("cipher.link"), () => game.EstablishLink(), "primary", () => !game.Busy);
                return;
            }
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

        void BuildGraph()
        {
            pageGraph = El(stage, "page solid");
            graph = new Graph(this); graph.AddToClassList("graph"); pageGraph.Add(graph);
            var head = El(pageGraph, "graph-head"); head.pickingMode = PickingMode.Ignore;
            if (!game.LockTrial) Text(head, story.title + "  //  INDEX", "kicker teal");
            Text(head, story.T("graph.title"), "title");
            var tools = El(pageGraph, "graph-tools");
            Button(tools, "Monster defense  [B]", game.OpenDefense, "", () => game.CanOpenGhostPortal);
            Button(tools, "Ghost portal  [G]", game.OpenGhostPortal, "", () => game.CanOpenGhostPortal);
            Button(tools, story.T("graph.fit"), () => graph.Fit());
            var action = El(pageGraph, "graph-action");
            if (game.LockTrial) Show(action, false);
            enterButton = Button(action, story.T("graph.enter"), EnterSelected, "primary", CanEnterSelected);
            enterButton.style.marginLeft = 0;
            enterLabel = enterButton.Q<Label>();
        }

        void BuildCell()
        {
            pageCell = El(stage, "page"); pageCell.pickingMode = PickingMode.Ignore;
            var head = El(pageCell, "cell-head"); head.pickingMode = PickingMode.Ignore;
            cellCode = Text(head, "", "cell-code teal");
            cellName = Text(head, "", "cell-name");
            cellWard = Text(head, "", "cell-ward dim");
            pips = El(pageCell, "pips"); pips.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 3; i++) El(pips, "pip");
            hintBox = El(pageCell, "hint"); hintBox.pickingMode = PickingMode.Ignore;
            hintText = Text(hintBox, "", "hint-text");
            if (game.LockTrial)
            {
                responseRow = El(hintBox, "ask-row");
                for (int i = 0; i < responseLabels.Length; i++)
                {
                    int answer = i;
                    var b = Button(responseRow, "", () => game.LockResponse(answer), "mini", () => game.ResponseReady);
                    responseLabels[i] = b.Q<Label>();
                }
            }
            var foot = El(pageCell, "cell-foot"); foot.pickingMode = PickingMode.Ignore;
            controls = Text(foot, "", "controls");
            returnButton = Button(foot, story.T("cell.return"), () => game.Leave(), "", () => S.page == Page.Cell && S.active >= 0 && S.cells[S.active].Verified && !game.Busy);
        }

        void BuildReverse()
        {
            pageReverse = El(stage, "page"); pageReverse.pickingMode = PickingMode.Ignore;
            var head = El(pageReverse, "cell-head"); head.pickingMode = PickingMode.Ignore;
            reverseCount = Text(head, "", "cell-code red");
            reverseTitle = Text(head, story.T("reverse.title"), "cell-name");
            meter = El(pageReverse, "meter"); meter.pickingMode = PickingMode.Ignore; meterFill = El(meter, "meter-fill");
            var box = El(pageReverse, "hint"); box.pickingMode = PickingMode.Ignore;
            reverseBody = Text(box, "", "hint-text");
        }

        void BuildResult()
        {
            pageResult = El(stage, "page solid");
            var pad = El(pageResult, "page pad"); pad.pickingMode = PickingMode.Ignore;
            resultKicker = Text(pad, story.T("result.kicker"), "kicker teal");
            resultTitle = Text(pad, "", "title");
            resultBody = Text(pad, "", "body");
            var foot = El(pageResult, "graph-action");
            Button(foot, "Monster defense  [B]", game.OpenDefense, "", () => game.CanOpenGhostPortal);
            Button(foot, "Ghost portal  [G]", game.OpenGhostPortal, "", () => game.CanOpenGhostPortal);
            var again = Button(foot, story.T("result.restart"), () => { if (S.page == Page.Failed) game.ReconnectLock(); else game.Restart(); }, "primary");
            resultAction = again.Q<Label>();
            again.style.marginLeft = 0;
        }

        void BuildDefense()
        {
            defenseHud=El(root,"defense-hud"); defenseHud.pickingMode=PickingMode.Ignore;
            defenseScore=Text(defenseHud,"","defense-score");
            defensePrompt=Text(defenseHud,"","defense-prompt");
            defenseChoices=El(defenseHud,"defense-choices");
            for(int i=0;i<3;i++)
            {
                int card=i;
                defenseCards[i]=Button(defenseChoices,"",()=>game.PickDefenseCard(card),"defense-card");
            }
            defenseEnd=El(defenseHud,"defense-choices");
            Button(defenseEnd,"Play again   [R]",()=>{game.EndDefense();game.OpenDefense();},"defense-card");
            Button(defenseEnd,"Leave arena   [Enter]",game.EndDefense,"defense-card");
            Show(defenseHud,false);
        }

        internal int DefenseCardAt(Vector2 uv)
        {
            var bounds=root.worldBound;
            Vector2 pt=bounds.min+Vector2.Scale(bounds.size,uv);
            if(game.Defense.phase==SwarmPhase.Over)
            {
                for(int i=0;i<defenseEnd.childCount;i++) if(defenseEnd[i].worldBound.Contains(pt)) return i;
                return -1;
            }
            if (game.Defense.phase!=SwarmPhase.Choosing) return -1;
            for(int i=0;i<3;i++) if(defenseCards[i].worldBound.Contains(pt)) return i;
            return -1;
        }

        void RefreshDefense()
        {
            var d=game.Defense;
            bool choose=d.phase==SwarmPhase.Choosing, over=d.phase==SwarmPhase.Over;
            int seconds=Mathf.FloorToInt(d.time);
            defenseScore.text=$"HEARTS  {d.hearts}/{d.maxHearts}       LV {d.level}    {d.xp}/{d.XpNeed} XP       {seconds/60:00}:{seconds%60:00}       {d.score} PTS";
            defensePrompt.text=over ? (d.won?"Pumpkin King defeated!":"The monsters got through!") :
                choose ? "Choose a charm  ·  Point and pinch, pull the trigger or press 1–3" :
                d.bossOut ? "Pumpkin King at the glass!" : d.time<6 ? "Point at a monster to fire" : "";
            Show(defenseChoices,choose); Show(defenseEnd,over);
            if(over) for(int i=0;i<defenseEnd.childCount;i++)
                defenseEnd[i].EnableInClassList("defense-aimed",game.AimedCard==i);
            if (!choose) return;
            for(int i=0;i<3;i++)
            {
                int a=d.choices[i];
                SetLabel(defenseCards[i],(i+1)+"   "+SwarmAug.Names[a]+"\n"+SwarmAug.Lines[a]);
                defenseCards[i].EnableInClassList("defense-aimed",game.AimedCard==i);
            }
        }

        /// <summary>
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

        void BuildPause()
        {
            pauseVeil = El(root, "veil");
            Text(pauseVeil, story.title, "kicker teal");
            Text(pauseVeil, story.T("pause.title"), "title");
            Text(pauseVeil, story.T("pause.saved"), "body");
            AddSlider(pauseVeil, story.T("pause.intensity"), 0.1f, 1f, () => game.Intensity, v => game.Intensity = v);
            AddSlider(pauseVeil, story.T("pause.volume"), 0f, 1f, () => game.Volume, v => game.Volume = v);
            AddSlider(pauseVeil, story.T("pause.flash"), 0f, 1f, () => game.Flash, v => game.Flash = v);
            var row = El(pauseVeil, "row");
            var resume = Button(row, story.T("pause.resume"), () => game.Paused = false, "primary"); resume.style.marginLeft = 0;
            Text(pauseVeil, story.T("sim.controls") + "\nEsc pause   /   Tab relay panel", "debug");
            linkDetail = Text(pauseVeil, "", "debug");
        }

        void AddSlider(VisualElement parent, string label, float min, float max, Func<float> get, Action<float> set)
        {
            var row = El(parent, "row");
            Text(row, label, "slider-label");
            var bar = El(row, "slider");
            var s = new Slider { bar = bar, fill = El(bar, "slider-fill"), get = get, set = set, min = min, max = max };
            s.fill.pickingMode = PickingMode.Ignore;
            s.value = Text(row, "", "slider-value dim");
            sliders.Add(s);
        }

        void BuildDev()
        {
            devVeil = El(root, "veil");
            Text(devVeil, "DEVELOPER  //  F1", "kicker amber");
            Text(devVeil, "Sequence lab", "title");
            debugLine = Text(devVeil, "", "debug");
            var a = El(devVeil, "row");
            Text(a, "Checkpoint", "slider-label");
            for (int i = 0; i < Subject.Count; i++) { int cell = i; Button(a, story.cells[i].code, () => game.DevCheckpoint(cell)); }
            Button(a, "ALL OUT", () => game.DevCheckpoint(Subject.Count));
            var b = El(devVeil, "row");
            Text(b, "Glass", "slider-label");
            Button(b, "FRACTURE", () => game.DevCue(Cue.Fracture, -1));
            Button(b, "BLOOD + CRACK", () => game.DevScar());
            var c = El(devVeil, "row");
            Text(c, "Crossings", "slider-label");
            Button(c, "STATUE BEHIND", () => game.DevCue(Cue.Invade, 0));
            Button(c, "WATCHER EXIT", () => game.DevCue(Cue.Exit, 1));
            Button(c, "MONITOR PEEK", () => game.DevCue(Cue.Peek, 2));
            Button(c, "CEILING", () => game.DevCue(Cue.Climb, 2));
            Button(c, "DROP", () => game.DevCue(Cue.Drop, 2));
            Button(c, "MIRROR", () => game.DevCue(Cue.Mirror, 3));
            Button(c, "BLACKOUT", () => game.DevCue(Cue.Blackout, 4));
            var d = El(devVeil, "row");
            Text(d, "Reverse seal", "slider-label");
            for (int i = 0; i < Subject.Count; i++) { int e = i; Button(d, story.cells[i].name, () => game.DevCue(Cue.Return, e)); }
            var f = El(devVeil, "row");
            Text(f, "Other", "slider-label");
            Button(f, "MESSAGE", () => game.DevMessage());
            Button(f, "SCENARIO A/B", () => game.DevMode2());
            Button(f, "ROOM VIEW (V)", () => game.ToggleRoomView());
            Button(f, "NEW SESSION", () => { game.Restart(); game.DevOpen = false; }, "danger");
            var g = El(devVeil, "row");
            var close = Button(g, "CLOSE", () => game.DevOpen = false, "primary"); close.style.marginLeft = 0;
        }

        public void Rebuild()
        {
            feed.Clear(); rows.Clear(); bodies.Clear(); metas.Clear(); typing.Clear();
            shownCount = 0; seenCount = 0; typed = ""; selected = FirstNode; lastChoices = -1; stick = true;
            focused = chatDismissed = lastChatOpen = false;
            graph.Fit();
        }

        // ------------------------------------------------------------------ per frame
        public void Refresh(float dt)
        {
            EnsureTexture();
            var s = S;
            bool portal = s.cue == Cue.GhostPortal;
            bool defense = s.cue == Cue.MonsterDefense;
            bool showPortalMenu = game.Paused || game.TrackingLost;
            if (!portal || showPortalMenu) Input();
            bool theater = s.cue == Cue.Exit || s.cue == Cue.Return || portal && !showPortalMenu;
            opacity = Mathf.MoveTowards(opacity, theater ? 0f : 1f, dt * (theater ? 2.5f : 1.4f));

            // ---- chrome
            session.text = "SESSION  " + s.id;
            mission.text = story.T(s.page == Page.Cipher ? "mission.cipher" : s.page == Page.Result ? "mission.done" : (s.AnyInRoom && s.AllVerified) || s.page == Page.Reverse ? "mission.reverse" : "mission.verify");
            int verified = 0, sealedCount = 0;
            foreach (var c in s.cells) { if (c.Verified) verified++; if (c.containmentState == Seal.Restored) sealedCount++; }
            progress.text = s.page == Page.Reverse || sealedCount > 0 ? "SEALED " + sealedCount + "/" + Subject.Count : "VERIFIED " + verified + "/" + Subject.Count;
            if (game.LockTrial) progress.text = story.T("lock.count", game.LocksCut, story.lockOrder.Length);
            if (game.InterviewDemo && s.page != Page.Cipher)
                mission.text = story.T(s.page == Page.Result ? "demo.done" : "demo.mission");
            liveLabel.text = game.LinkLabel;
            if (linkDetail != null && game.Paused) linkDetail.text = game.LinkDetail;
            log.text = s.log;

            bool casual = game.CasualStage;
            var hunt=game.Hunt;
            bool playingHunt=hunt!=null && !showPortalMenu;
            bool result=playingHunt && hunt.Over && s.cueTime-hunt.phaseAt>.76f;
            Show(huntHud,playingHunt && !result);
            Show(huntResult,result);
            if(result)
            {
                huntOutcome.text=hunt.phase==HuntPhase.Won ? "PORTAL SEALED" : "SHIELD BROKEN";
                huntReplay.text=game.Live ? "Cast to hunt again" : "Click or press R to hunt again";
                huntResult.EnableInClassList("hunt-defeat",hunt.phase==HuntPhase.Lost);
            }
            if(playingHunt)
            {
                huntScore.text=hunt.phase==HuntPhase.Hunt ? "GHOST HUNT     "+hunt.caught+" / "+GhostPortal.Count :
                    "BONE KING     "+hunt.bossHp+" / 3      |      SHIELD     "+hunt.hearts+" / 3";
                huntHint.text=game.HuntInstruction();
                huntHud.EnableInClassList("hunt-alert",hunt.phase==HuntPhase.Windup || hunt.phase==HuntPhase.Charge);
                huntHud.EnableInClassList("hunt-hurt",s.cueTime-hunt.hurtAt<.55f);
            }
            RefreshRogue(showPortalMenu || game.DevOpen);
            bool waiting = casual && !game.Paused && (game.TrackingLost || !portal && !defense && hunt==null && game.Rogue==null);
            Show(casualPrompt, waiting);
            if (waiting) casualPrompt.text = game.TrackingLost
                ? game.LinkLabel == "WAITING FOR QUEST" ? "Open the portal app on Quest" : "Finish screen calibration in Quest to continue"
                : "Open the portal again   [G]";
            if (casual) opacity = portal && !showPortalMenu ? 0 : 1;
            Show(pageCipher, !casual && s.page == Page.Cipher);
            Show(top,!casual); Show(bottom,!casual);
            Show(defenseHud,defense && !game.Paused && !game.TrackingLost);
            if(defense) RefreshDefense();
            Show(pageGraph, s.page == Page.Network && !casual);
            Show(pageCell, s.page == Page.Cell && !casual);
            Show(pageReverse, !casual && s.page == Page.Reverse);
            Show(pageResult, !casual && (s.page == Page.Result || s.page == Page.Failed));
            Show(pauseVeil, game.Paused && !game.DevOpen);
            Show(devVeil, game.DevOpen);
            Show(bannerHost, !casual && game.TrackingLost);
            Show(relay, !casual && game.ChatOpen && !game.RelayOffline);
            Show(relayTab, !casual && !game.ChatOpen && !game.RelayOffline);
            theaterTag.text = game.RoomView ? "" : "";

            if (s.page != lastPage)
            {
                if (s.page == Page.Cell || s.page == Page.Reverse) cellFade = 1;
                if (s.page == Page.Network && (lastPage == Page.Cell || lastPage == Page.Reverse))
                {
                    graph.Settle();
                    if (game.LockTrial)
                    {
                        selected = "CORE";
                        foreach (int cell in story.lockOrder)
                            if (s.cells[cell].containmentState != Seal.Severed) { selected = story.cells[cell].code; break; }
                    }
                }
                lastPage = s.page;
            }
            cellFade = Mathf.MoveTowards(cellFade, 0, dt * 1.6f);
            float fold = game.Transitioning && game.TransitionBack ? 1 - game.TransitionPhase : 0;
            veilLevel = Mathf.Max(s.page == Page.Reverse ? cellFade : cellFade * 0.35f, s.page == Page.Cell ? fold : 0);
            veil.style.backgroundColor = new Color(0.012f, 0.016f, 0.018f, casual ? 0 : veilLevel);

            if (!casual) switch (s.page)
            {
                case Page.Cipher: RefreshCipher(dt); break;
                case Page.Network: RefreshGraph(dt); break;
                case Page.Cell: RefreshCell(); break;
                case Page.Reverse: RefreshReverse(); break;
                case Page.Result:
                    var ending = story.Ending(s.mode);
                    resultKicker.text = story.T("result.kicker"); resultAction.text = story.T("result.restart");
                    resultTitle.text = ending.title; resultBody.text = ending.body;
                    if (game.InterviewDemo)
                    {
                        resultKicker.text = story.cells[Subject.Watcher].code;
                        resultTitle.text = story.T("demo.done"); resultBody.text = story.T("demo.result");
                    }
                    infoMain.text = story.T("mission.done"); infoSub.text = "SESSION " + s.id + "  //  " + Subject.Count + " / " + Subject.Count + " SEALED";
                    if (game.LockTrial) infoSub.text = progress.text;
                    if (game.InterviewDemo) infoMain.text = story.T("demo.done");
                    break;
                case Page.Failed:
                    resultKicker.text = story.cells[s.active].code; resultTitle.text = story.T("lock.failed");
                    resultBody.text = story.T("lock.fail." + s.active); resultAction.text = story.T("lock.retry");
                    infoMain.text = story.T("lock.offline"); infoSub.text = progress.text;
                    break;
            }
            if (casual || game.RelayOffline) { focused = false; } else RefreshRelay(dt);
            foreach (var sl in sliders)
            {
                float v = sl.get();
                sl.fill.style.width = Length.Percent(Mathf.InverseLerp(sl.min, sl.max, v) * 100f);
                sl.value.text = Mathf.RoundToInt(v * 100) + "%";
            }
            if (game.DevOpen) debugLine.text = game.DebugLine;
            foreach (var pair in enabled) pair.Key.EnableInClassList("off", !pair.Value());

            // where the free part of the picture is, so the cell camera can centre itself there
            var all = root.worldBound; var free = stage.worldBound;
            if (all.width > 1 && free.width > 1)
                ViewportCentre = new Vector2((free.center.x / all.width) * 2 - 1, 1 - (free.center.y / all.height) * 2);
        }

        void RefreshCipher(float dt)
        {
            var s = S;
            if (game.LockTrial)
            {
                int count = dial.RefreshOptics(dt);
                var picture = game.Preview(story.lockOrder[0], true) as RenderTexture;
                if (picture) cipherSharp.style.backgroundImage = Background.FromRenderTexture(picture);
                for (int i = 0; i < signalBands.Length; i++)
                    signalBands[i].EnableInClassList("resolved", game.RingAligned(i));
                bool opening = s.cue == Cue.Fracture;
                bool warning = opening && s.cueTime >= 0.9f;
                signalLabel.text = warning ? story.T("access.warning") : story.T("access.channel", FirstNode);
                signalLabel.EnableInClassList("warning", warning);
                cipherStatus.text = opening ? story.T("cipher.accepted") : story.T("cipher.aligned", count);
                infoMain.text = s.log;
                infoSub.text = story.T("cipher.help");
                return;
            }
            int aligned = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < 3; i++)
            {
                bool ok = game.RingAligned(i); if (ok) aligned++;
                sb.Append("RING ").Append(i + 1).Append(ok ? "   ■■■■■■   LOCKED\n" : "   ■□□□□□   OPEN\n");
            }
            cipherStatus.text = sb.ToString();
            cipherStatus.EnableInClassList("teal", aligned == 3); cipherStatus.EnableInClassList("amber", aligned != 3);
            bool handshake = s.cue == Cue.Fracture;
            cipherKicker.text = handshake ? "HANDSHAKE  //  DO NOT CLOSE THIS WINDOW" : aligned == 3 ? "KEY ACCEPTED  //  3 OF 3" : "UNLISTED HOST  //  ACCESS DENIED  //  " + aligned + " OF 3";
            cipherKicker.EnableInClassList("teal", aligned == 3); cipherKicker.EnableInClassList("red", aligned != 3);
            infoMain.text = story.T("cipher.title");
            infoSub.text = story.T("cipher.help");

            // the camera behind the lock: coarse blocks, then the true picture
            int camera = game.LockTrial ? story.lockOrder[0] : Subject.Gargoyle;
            Texture coarse = game.Preview(camera, false), fine = game.Preview(camera, true);
            float clear = aligned / 3f * 0.72f + (handshake ? Mathf.Clamp01(s.cueTime / 1.4f) * 0.28f : 0);
            if (coarse != null && fine != null)
            {
                cipherCoarse.style.backgroundImage = Background.FromRenderTexture((RenderTexture)coarse);
                cipherSharp.style.backgroundImage = Background.FromRenderTexture((RenderTexture)fine);
                float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.3f);
                cipherCoarse.style.unityBackgroundImageTintColor = new Color(0.82f * flicker, flicker, 0.96f * flicker, 1f);
                cipherSharp.style.unityBackgroundImageTintColor = new Color(1, 1, 1, clear);
            }
            cipherShade.style.backgroundColor = new Color(0.016f, 0.022f, 0.024f, Mathf.Lerp(0.3f, 0.16f, clear));

            dial.MarkDirtyRepaint();
            float size = Mathf.Min(stage.worldBound.height * 0.72f, stage.worldBound.width * 0.4f);
            dial.style.width = size; dial.style.height = size;
            dial.style.left = stage.worldBound.width * 0.56f - size * 0.5f;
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
                text.Append('\n');
            }
            hex.text = text.ToString();
        }

        // ---- graph page
        NodeDef Find(string id) { foreach (var n in story.nodes) if (n.id == id) return n; return null; }

        public bool Available(NodeDef n)
        {
            switch (n.kind)
            {
                case "local": return true;
                case "cell": return game.Unlocked(n.cell);
                case "reverse": return CoreReady;
                default: return false;
            }
        }

        bool CanEnterSelected()
        {
            var n = Find(selected);
            if (n == null || game.Busy) return false;
            if (n.kind == "cell") return game.Unlocked(n.cell) && S.cells[n.cell].containmentState != Seal.Restored && S.cells[n.cell].containmentState != Seal.Severed;
            if (n.kind == "reverse") return CoreReady && !S.AllRestored;
            return false;
        }

        void EnterSelected()
        {
            var n = Find(selected);
            if (n == null) return;
            if (n.kind == "cell") game.Open(n.cell);
            else if (n.kind == "reverse") game.OpenReverse();
        }

        public void Select(string id)
        {
            if (game.Busy) return;
            if (selected == id && CanEnterSelected()) { EnterSelected(); return; }
            selected = id;
        }

        public string Selected => selected;
        Vector2 ScreenPoint(Vector2 panelPoint)
        {
            var r = root.worldBound;
            return new Vector2((panelPoint.x - r.x) / r.width * Screen.width, (r.yMax - panelPoint.y) / r.height * Screen.height);
        }
        internal Vector2 LinkButtonCentre => ScreenPoint(linkButton.worldBound.center);
        internal Vector2 RotorCentre(int ring) => ScreenPoint(dial.RotorPoint(ring));
        internal Vector2 ResponseCentre(int i) => ScreenPoint(responseLabels[i].parent.worldBound.center);
        internal Vector2 ResultButtonCentre => ScreenPoint(resultAction.parent.worldBound.center);
        internal Vector2 NodeCentre(string id) => ScreenPoint(graph.PanelPoint(Find(id)));
        public BlackGateGame Game => game;
        public Scenario Story => story;

        /// <summary>What the site claims about a node, and whether the route has in truth been inverted.</summary>
        public void Status(NodeDef n, out string text, out string tone, out bool inverted)
        {
            inverted = false; tone = "teal";
            switch (n.kind)
            {
                case "local": text = "■ SESSION " + S.id; return;
                case "reverse":
                    if (!CoreReady) { text = "× " + story.T("graph.locked"); tone = "amber"; return; }
                    text = S.AllRestored ? "■ " + story.T("status.sealed") : "→ READY"; tone = S.AllRestored ? "teal" : "red"; return;
                case "cell":
                    var c = S.cells[n.cell];
                    if (!game.Unlocked(n.cell)) { text = "× " + story.T("graph.locked"); tone = "amber"; return; }
                    if (c.containmentState == Seal.Severed) { text = "× " + story.T("status.severed"); tone = "red"; return; }
                    inverted = c.entityLocation == Place.Room || c.entityLocation == Place.Returning || c.entityLocation == Place.Crossing;
                    string mark = c.displayedStatus == "status.verified" ? "● " : c.displayedStatus == "status.sealed" ? "■ " : c.displayedStatus == "status.observing" ? "○ " : "→ ";
                    text = mark + story.T(c.displayedStatus);
                    if (inverted) { tone = "red"; }
                    return;
                default: text = "× " + story.T("graph.locked"); tone = "amber"; return;
            }
        }

        void RefreshGraph(float dt)
        {
            graph.Tick(dt);
            var n = Find(selected);
            if (n == null) return;
            Status(n, out string status, out _, out bool inverted);
            bool cell = n.kind == "cell";
            string name = cell && S.cells[n.cell].visited ? story.cells[n.cell].name : !string.IsNullOrEmpty(n.reveal) && cell ? n.reveal : n.label;
            infoMain.text = n.kind == "local" ? story.T("graph.local")
                : n.kind == "locked" ? n.label + "  //  " + (n.@lock ?? story.T("graph.locked"))
                : n.kind == "reverse" ? (game.InterviewDemo ? story.T("graph.readOnly") : CoreReady ? story.T("mission.reverse") : story.T("graph.needAll"))
                : !game.Unlocked(n.cell) ? story.T("graph.needPrevious")
                : game.LockTrial ? story.T("lock.brief." + n.cell)
                : name + "  //  " + (S.cells[n.cell].visited ? story.cells[n.cell].brief : story.cells[n.cell].ward);
            infoSub.text = n.label + "    " + status + (inverted ? "    ← " + story.T("graph.inverted") : "");
            infoSub.EnableInClassList("red", inverted); infoSub.EnableInClassList("dim", !inverted);
            enterLabel.text = story.T(n.kind == "reverse" ? "graph.reverse" : "graph.enter");
        }

        void RefreshCell()
        {
            var s = S; int i = s.active;
            if (i < 0) return;
            var def = story.cells[i]; var c = s.cells[i];
            cellCode.text = def.code + "   //   LIVE FEED";
            cellName.text = def.name;
            cellWard.text = def.ward + "   //   " + story.T(c.displayedStatus);
            hintText.text = game.Hint;
            Show(hintBox, game.Hint.Length > 0 && !game.Busy);
            Show(pips, i != 1 && !game.Busy);
            for (int k = 0; k < 3; k++) pips[k].EnableInClassList("on", k < c.puzzleState);
            controls.text = story.T(i == 1 ? "cell.window" : i == 3 ? "cell.mirror" : i == 4 ? "cell.torch" : "cell.controls");
            infoMain.text = def.name + "  //  " + def.brief;
            string truth = c.entityLocation == Place.Room ? "← " + story.T("graph.inverted") : "";
            infoSub.text = def.code + "    " + story.T(c.displayedStatus) + "    " + truth + (game.Live ? "" : "      " + story.T("sim.controls"));
            infoSub.EnableInClassList("red", c.entityLocation == Place.Room); infoSub.EnableInClassList("dim", c.entityLocation != Place.Room);
            if (game.LockTrial)
            {
                Show(returnButton, false);
                bool watcher = i == Subject.Watcher;
                controls.text = game.CrossingPreview ? "" : story.T(watcher ? "lock.watcher.keys" : "lock.gargoyle.keys");
                infoMain.text = story.T("lock.offline");
                infoSub.text = def.code + "    " + story.T(c.displayedStatus);
                Show(responseRow, c.entityLocation == Place.Prison && (watcher ? c.learned : game.Observed));
                for (int k = 0; k < 3; k++)
                {
                    Show(responseLabels[k].parent, !watcher || k < 2);
                    responseLabels[k].text = watcher ? story.T(k == 0 ? "lock.reply.yes" : "lock.reply.no") : "[" + (k + 1) + "]  " + def.glyphs[k];
                }
            }
        }

        void RefreshReverse()
        {
            var s = S; int i = Mathf.Min(s.reverseIndex, Subject.Count - 1);
            reverseCount.text = story.T("reverse.progress", Mathf.Min(s.reverseIndex + 1, Subject.Count)) + "   //   " + story.cells[i].code;
            reverseBody.text = s.cue == Cue.Return ? story.cells[i].name : (i == 1 && s.cells[1].hooked ? story.T("reverse.1") + "  →" : story.T("reverse." + i));
            float need = i == 0 ? 3.2f : i == 1 ? 0.9f : i == 2 ? 3f : i == 3 ? 1.5f : 2.5f;
            meterFill.style.width = Length.Percent(Mathf.Clamp01(s.reverseHold / need) * 100f);
            Show(meter, s.cue != Cue.Return);
            infoMain.text = story.T("mission.reverse");
            infoSub.text = story.cells[i].name + (game.Live ? "" : "      " + story.T("sim.controls"));
            infoSub.EnableInClassList("red", false); infoSub.EnableInClassList("dim", true);
        }

        // ---- relay
        void RefreshRelay(float dt)
        {
            var s = S;
            // Tab (handled by the game) counts as the player's own choice, like the button
            if (game.ChatOpen != lastChatOpen) { chatDismissed = !game.ChatOpen; lastChatOpen = game.ChatOpen; }
            bool added = false, writing = false, needsAnswer = false, arrived = false;
            foreach (var d in s.history)
            {
                if (d.delay > 0) continue;
                if (!rows.ContainsKey(d))
                {
                    var row = El(null, "msg " + (d.from == "operator" ? "operator" : d.from));
                    metas[d] = Text(row, "", "msg-meta");
                    bodies[d] = Text(row, "", "msg-body");
                    rows[d] = row; feed.Add(row); added = true;
                    if (d.from != "player") arrived = true;
                }
                if (d.typing > 0 && d.from == "operator") writing = true;
                if (d.from != "player" && d.from != "system") lastIncoming = d.typing > 0 ? d.sender + " " + story.T("relay.typing") : d.body.Substring(0, Mathf.Min(d.body.Length, (int)d.shown));
                if (d.Complete && d.replies != null && d.replies.Count > 0 && d.chosen < 0) needsAnswer = true;
                var body = bodies[d];
                bool waiting = d.typing > 0;
                string mark = d.from == "unknown" ? "?? " : d.from == "system" ? ":: " : d.from == "player" ? "> " : "";
                metas[d].text = d.from == "system" ? "" : mark + d.sender + "   " + d.stamp;
                Show(metas[d], d.from != "system");
                metas[d].EnableInClassList("red", d.from == "unknown");
                if (waiting) body.text = d.sender + " " + story.T("relay.typing");
                else
                {
                    int n = Mathf.Min(d.body.Length, (int)d.shown);
                    body.text = d.body.Substring(0, n) + (d.cut && n >= d.body.Length ? "▌" : n < d.body.Length ? "_" : "");
                }
                body.EnableInClassList("dim", waiting);
                if (d.Complete && d.replies != null && d.replies.Count > 0 && !typing.ContainsKey(d))
                {
                    var holder = El(rows[d], "");
                    typing[d] = holder;
                    for (int k = 0; k < d.replies.Count; k++) { int index = k; var dispatch = d; Button(holder, d.replies[k].text, () => game.Reply(dispatch, index), "reply"); }
                    added = true;
                }
                if (typing.TryGetValue(d, out var replies)) Show(replies, d.chosen < 0);
                if (d.Complete) d.read = true;
            }
            if (rows.Count != shownCount) { shownCount = rows.Count; added = true; }
            if (added && stick) feed.schedule.Execute(() => feed.scrollOffset = new Vector2(0, Mathf.Max(0, feed.contentContainer.layout.height - feed.contentViewport.layout.height + 40)));
            // the window opens for a new message unless it was put away by hand; a question always brings it back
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

            // the question the Watcher's cell asks, as buttons
            var choices = game.AnswerChoices();
            Show(ask, choices.Count > 0);
            if (choices.Count != lastChoices)
            {
                lastChoices = choices.Count;
                foreach (var child in askRow.Children()) actions.Remove(child);
                askRow.Clear();
                askQuestion.text = story.cells[1].question ?? "";
                foreach (string choice in choices) { string value = choice; var b = Button(askRow, value, () => game.Answer(value)); b.style.marginLeft = 0; b.style.marginRight = 8; }
            }
            entry.EnableInClassList("focus", focused);
            bool blink = focused && (Time.unscaledTime % 1f) < 0.55f;
            entryText.text = typed.Length == 0 && !focused ? story.T("relay.placeholder") : typed + (blink ? "_" : "");
            entryText.EnableInClassList("dim", typed.Length == 0 && !focused);
        }

        void SendTyped()
        {
            if (typed.Trim().Length > 0) game.Submit(typed);
            typed = ""; focused = false;
        }

        void OnChar(char c)
        {
            if (!focused || game.Paused) return;
            if (c == '\b') { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); return; }
            if (c == '\n' || c == '\r') { SendTyped(); return; }
            if (c == 27 || c == '\t') { focused = false; return; }
            if (!char.IsControl(c) && typed.Length < 70) typed += c;
        }

        // ------------------------------------------------------------------ input
        VisualElement Actionable(VisualElement e)
        {
            while (e != null && e != root)
            {
                if (actions.ContainsKey(e) || e is Graph || e is Dial) return e;
                foreach (var s in sliders) if (s.bar == e) return e;
                e = e.parent;
            }
            return null;
        }

        void Input()
        {
            var mouse = Mouse.current;
            var panel = root.panel;
            pointerValid = false;
            if (mouse == null || panel == null || !game.PreviewPanelPoint(mouse.position.ReadValue(),out var screen)) { SetHot(null); return; }
            pointer = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            pointerValid = !(float.IsNaN(pointer.x) || float.IsNaN(pointer.y));
            if (!pointerValid || opacity < 0.5f) { SetHot(null); return; }
            bool looking = mouse.rightButton.isPressed && S.page == Page.Cell;
            var under = looking ? null : Actionable(panel.Pick(pointer));
            SetHot(under);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                pressed = under;
                if (under != entry) focused = false;
                if (under != null) under.AddToClassList("down");
                foreach (var s in sliders) if (s.bar == under) dragging = s;
                if (under is Graph g) g.Press(g.WorldToLocal(pointer));
                if (under is Dial d) d.Press(d.WorldToLocal(pointer), 1);
            }
            if (mouse.rightButton.wasPressedThisFrame && under is Dial dial2) dial2.Press(dial2.WorldToLocal(pointer), -1);
            if (dragging != null && mouse.leftButton.isPressed)
            {
                var r = dragging.bar.worldBound;
                dragging.set(Mathf.Lerp(dragging.min, dragging.max, Mathf.Clamp01((pointer.x - r.xMin) / Mathf.Max(1, r.width))));
            }
            if (mouse.leftButton.isPressed && pressed is Graph dragGraph) dragGraph.Drag(dragGraph.WorldToLocal(pointer));
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (pressed != null) pressed.RemoveFromClassList("down");
                if (pressed is Graph released) released.Release(released.WorldToLocal(pointer));
                else if (pressed != null && pressed == under && actions.TryGetValue(pressed, out var action) && (!enabled.TryGetValue(pressed, out var ok) || ok()))
                {
                    action();
                    if (pressed != entry) game.Sfx(Sound.Clip.Tick);
                }
                pressed = null; dragging = null;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f)
            {
                var over = panel.Pick(pointer);
                bool inFeed = false;
                for (var e = over; e != null; e = e.parent) if (e == feed) inFeed = true;
                if (inFeed)
                {
                    float max = Mathf.Max(0, feed.contentContainer.layout.height - feed.contentViewport.layout.height + 40);
                    float y = Mathf.Clamp(feed.scrollOffset.y - Mathf.Sign(wheel) * 70f, 0, max);
                    feed.scrollOffset = new Vector2(0, y);
                    stick = y >= max - 4;
                }
                else if (under is Graph zoomGraph) zoomGraph.Zoom(zoomGraph.WorldToLocal(pointer), Mathf.Sign(wheel));
            }
            var keys = Keyboard.current;
            if (focused && keys != null && keys.enterKey.wasPressedThisFrame) SendTyped();
        }

        void SetHot(VisualElement e)
        {
            if (hot == e) return;
            if (hot != null) hot.RemoveFromClassList("hot");
            hot = e;
            if (hot != null) hot.AddToClassList("hot");
        }

        // ------------------------------------------------------------------ the cipher dial
        sealed class Dial : VisualElement
        {
            readonly SiteUI ui;
            readonly VisualElement[] lenses = new VisualElement[3];
            readonly VisualElement[] pointers = new VisualElement[3];
            readonly float[] angles = new float[3];
            public Dial(SiteUI ui)
            {
                this.ui = ui;
                if (!ui.game.LockTrial) { generateVisualContent += Draw; return; }
                for (int i = 0; i < lenses.Length; i++)
                {
                    var slot = El(this, "optic-slot");
                    var lens = lenses[i] = El(slot, "optic-lens");
                    var pointer = pointers[i] = El(lens, "optic-pointer");
                    El(pointer, "optic-index");
                    El(slot, "optic-notch");
                    angles[i] = AngleFor(i);
                }
                RegisterCallback<GeometryChangedEvent>(e =>
                {
                    float size = Mathf.Clamp(e.newRect.width / 3f - 26f, 32f, 188f);
                    foreach (var lens in lenses)
                    {
                        lens.parent.style.width = size;
                        lens.parent.style.height = size + 16f;
                    }
                });
            }

            float AngleFor(int i) => (ui.S.rings[i] - ui.story.cipherKey[i] % 6) * 60f;
            public Vector2 RotorPoint(int i) => lenses[i].worldBound.center;

            public int RefreshOptics(float dt)
            {
                int aligned = 0;
                for (int i = 0; i < lenses.Length; i++)
                {
                    angles[i] = Mathf.MoveTowardsAngle(angles[i], AngleFor(i), 520f * dt);
                    pointers[i].style.rotate = new Rotate(Angle.Degrees(angles[i]));
                    bool ok = ui.game.RingAligned(i);
                    lenses[i].parent.EnableInClassList("aligned", ok);
                    if (ok) aligned++;
                }
                return aligned;
            }

            float Radius(int ring) => Mathf.Min(contentRect.width, contentRect.height) * (0.46f - ring * 0.105f);

            public void Press(Vector2 local, int step)
            {
                if (ui.game.LockTrial)
                {
                    Vector2 panel = this.LocalToWorld(local);
                    for (int i = 0; i < lenses.Length; i++)
                    {
                        Rect b = lenses[i].worldBound;
                        if (Vector2.Distance(panel, b.center) > b.width * 0.5f) continue;
                        ui.game.TurnRing(i, step);
                        break;
                    }
                    return;
                }
                float r = Vector2.Distance(local, contentRect.center), band = Mathf.Min(contentRect.width, contentRect.height) * 0.05f;
                for (int i = 0; i < 3; i++) if (r <= Radius(i) + band * 0.5f && r >= Radius(i) - band * 1.5f) { ui.game.TurnRing(i, step); return; }
            }

            void Draw(MeshGenerationContext ctx)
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

        // ------------------------------------------------------------------ the node graph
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
                    c.box.EnableInClassList("terminal", n.cell < 0);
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
            public Vector2 PanelPoint(NodeDef n) => this.LocalToWorld(Centre(n));
            /// <summary>Called when the index reappears after a cell: the card you came out of folds back into place.</summary>
            public void Settle() { settle = 1; }

            Vector2 Centre(NodeDef n)
            {
                var r = contentRect;
                if (ui.game.LockTrial)
                    return r.center + new Vector2((n.x - 0.5f) * r.width, (n.y - 0.5f) * r.height) * zoom + pan;
                // the index keeps clear of the corner where the relay window lives
                float usable = Mathf.Max(r.width * 0.6f, r.width - 400f);
                return new Vector2(usable * 0.5f, r.height * 0.5f) + new Vector2((n.x - 0.5f) * (usable - CardW * 0.9f), (n.y - 0.5f) * r.height * 0.92f + r.height * 0.03f) * zoom + pan;
            }

            Rect Slot(NodeDef n)
            {
                Vector2 c = Centre(n);
                if (ui.game.LockTrial)
                {
                    var area = contentRect;
                    bool lead = n.id == ui.FirstNode;
                    float w = n.cell < 0 ? Mathf.Min(154, area.width * 0.12f)
                        : Mathf.Min(area.width * (lead ? 0.31f : 0.225f), area.height * (lead ? 0.74f : 0.56f));
                    Vector2 size = new Vector2(w, n.cell < 0 ? 63 : w * 9f / 16f) * zoom;
                    return new Rect(c - size * 0.5f, size);
                }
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
                    bool camera = cell || (ui.game.LockTrial && n.cell >= 0);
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
                    Texture coarse = cell && !ui.game.LockTrial ? ui.game.Preview(n.cell, false) : null;
                    Texture fine = camera ? ui.game.Preview(n.cell, true) : null;
                    var entry = grows && opening && ui.game.LockTrial ? ui.game.EntryPreview(n.cell) : null;
                    if (entry) { coarse = fine; fine = entry; }
                    Show(c.feed, coarse != null); Show(c.sharp, fine != null);
                    if (fine != null)
                    {
                        if (coarse != null) c.feed.style.backgroundImage = Background.FromRenderTexture((RenderTexture)coarse);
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
                        float clarity = ui.game.LockTrial ? 1 : available && visited ? 1 : 0;
                        if (grows) clarity = Mathf.Max(clarity, Mathf.Clamp01((phase - 0.25f) * 1.6f));
                        if (entry) clarity = Ease.InOut(0.45f, 0.98f, phase);
                        c.sharp.style.opacity = clarity;
                        Color tint = !available ? new Color(0.16f, 0.22f, 0.22f) : inverted ? new Color(1f, 0.62f, 0.58f) : new Color(0.62f, 0.9f, 0.86f);
                        if (grows) tint = Color.Lerp(tint, Color.white, phase);
                        c.feed.style.unityBackgroundImageTintColor = tint;
                        c.sharp.style.unityBackgroundImageTintColor = grows ? Color.Lerp(inverted ? new Color(1f, 0.8f, 0.78f) : new Color(0.86f, 0.96f, 0.94f), Color.white, phase) : (inverted ? new Color(1f, 0.8f, 0.78f) : new Color(0.86f, 0.96f, 0.94f));
                        if (ui.game.LockTrial) c.sharp.style.unityBackgroundImageTintColor = Color.white;
                    }
                    float chrome = grows ? 1 - Mathf.Clamp01(phase * 3f) : 1;
                    c.shade.style.opacity = chrome; c.code.style.opacity = chrome; c.id.parent.style.opacity = chrome;
                    string stamp = !cell ? "" : !available ? "ENCRYPTED" : inverted ? ui.story.T("graph.inverted") : record.containmentState == Seal.Restored ? ui.story.T("status.sealed") : !visited ? "CIPHER FEED" : "";
                    if (ui.game.LockTrial)
                    {
                        stamp = "";
                        bool canOpen = sel && ui.CanEnterSelected();
                        c.code.text = canOpen ? ui.story.T(n.kind == "reverse" ? "graph.reverse" : "graph.enter")
                            : camera && n.kind == "locked" ? ui.story.T("graph.readOnly") : "";
                        Show(c.code, c.code.text.Length != 0 && chrome > 0.5f);
                        c.code.EnableInClassList("action", canOpen);
                        if (cell && !visited && available) c.status.text = ui.story.T("graph.recorded");
                    }
                    if (cell && record.containmentState == Seal.Severed) { stamp = ui.story.T("status.severed"); Show(c.feed, false); Show(c.sharp, false); }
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

            void DrawCameraRoutes(Painter2D p, float fade)
            {
                foreach (var n in ui.story.nodes)
                foreach (var id in n.links)
                {
                    var other = ui.Find(id);
                    if (other == null) continue;
                    bool cut = n.kind == "cell" && ui.S.cells[n.cell].containmentState == Seal.Severed;
                    float opacity = cut ? 1f - Ease.InOut(0.45f, 1.8f, ui.S.cells[n.cell].poseTime) : 1f;
                    if (opacity <= 0) continue;
                    bool selected = n.id == ui.selected || n.id == hover;
                    Color line = selected ? new Color(1f, 0.72f, 0.37f) : new Color(0.52f, 0.54f, 0.55f);
                    line.a = fade * opacity * (selected ? 1f : 0.63f);
                    Vector2 a = Centre(n), b = Centre(other);
                    bool horizontal = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y);
                    Vector2 tangent = horizontal ? new Vector2((b.x - a.x) * 0.62f, 0) : new Vector2(0, (b.y - a.y) * 0.62f);
                    Vector2 c = a + tangent, d = b - tangent;
                    p.strokeColor = line; p.lineWidth = selected ? 2f : 1.2f;
                    p.BeginPath(); p.MoveTo(a); p.BezierCurveTo(c, d, b); p.Stroke();
                    if (!selected || !ui.Available(n) || cut) continue;
                    float t = 1f - flow, u = 1f - t;
                    Vector2 point = u*u*u*a + 3*u*u*t*c + 3*u*t*t*d + t*t*t*b;
                    p.fillColor = line; p.BeginPath(); p.Arc(point, 3f, 0, 360); p.Fill();
                }
            }

            void Draw(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D; var r = contentRect; var story = ui.story; var s = ui.S;
                Color teal = new Color(0.49f, 0.8f, 0.73f), red = new Color(0.89f, 0.24f, 0.2f), rule = new Color(0.085f, 0.125f, 0.125f), grey = new Color(0.3f, 0.37f, 0.36f);
                bool opening = ui.game.Transitioning && !ui.game.TransitionBack;
                float fade = opening ? 1 - Mathf.Clamp01(ui.game.TransitionPhase * 2.4f) : 1 - Mathf.Clamp01(settle * 1.5f);
                if (ui.game.LockTrial) { DrawCameraRoutes(p, fade); return; }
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
                        Vector2 mid = Mathf.Abs(a.x - b.x) < Mathf.Abs(a.y - b.y) ? new Vector2(a.x, b.y) : new Vector2(b.x, a.y);
                        bool lockRoute = ui.game.LockTrial && n.kind == "cell";
                        if (lockRoute && s.cells[n.cell].containmentState == Seal.Severed)
                        {
                            float gap = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1.8f, s.cells[n.cell].poseTime));
                            if (gap < 1)
                            {
                                p.strokeColor = new Color(1f, 0.53f, 0.25f, fade * (1 - gap)); p.lineWidth = 3;
                                p.BeginPath(); p.MoveTo(a); p.LineTo(Vector2.Lerp(mid, a, gap));
                                p.MoveTo(b); p.LineTo(Vector2.Lerp(mid, b, gap)); p.Stroke();
                            }
                            continue;
                        }
                        bool inverted = m.kind == "cell" && s.cells[m.cell].entityLocation != Place.Prison;
                        if (m.kind == "local" && s.AnyInRoom) inverted = false;
                        bool live = lockRoute || (ui.Available(m) && ui.Available(n));
                        bool hot = m.id == ui.selected || n.id == ui.selected || m.id == hover || n.id == hover;
                        Color col = inverted ? red : hot && live ? teal : live ? grey : new Color(0.15f, 0.19f, 0.19f);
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
