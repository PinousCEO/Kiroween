G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b, 1)
    open(p, 'w', encoding='utf-8').write(s)


patch(G + 'BlackGateGame.cs', [
    # the PC goes over to the headset by itself the moment one reports in
    ('            if (live) roomView = false;\n            head = live ? (link?.head ?? new HeadSample()) : sim;',
     '''            bool linked = link != null && link.Fresh;
            if (!linked) simChosen = false;
            if (linked && !live && !simChosen && !rehearsal) { live = true; hasEye = false; Log("QUEST LINKED  //  " + link.PeerAddress); }
            if (live) roomView = false;
            head = live ? (link?.head ?? new HeadSample()) : sim;'''),
    ('''            live = !live; roomView = false; hasEye = false;
            PlayerPrefs.SetInt("gate.live", live ? 1 : 0);''',
     '''            live = !live; roomView = false; hasEye = false;
            simChosen = !live;                                   // chosen by hand: stay on the simulator even with a headset present
            PlayerPrefs.SetInt("gate.live", live ? 1 : 0);'''),
    ('        public bool Live => live;',
     '''        public bool Live => live;
        bool simChosen;
        string addresses;
        /// <summary>What the top bar and the pause screen say about the headset.</summary>
        public string LinkLabel => !live ? story.T("mode.sim") : link != null && link.Fresh ? "QUEST LINKED" : "WAITING FOR QUEST";
        public string LinkDetail
        {
            get
            {
                if (addresses == null) addresses = string.Join("  /  ", GateLink.LocalAddresses());
                string state = link == null ? "LAN link could not be opened" : link.Fresh ? "headset linked from " + link.PeerAddress : "no headset heard yet";
                return "QUEST LINK   this PC: " + (addresses.Length > 0 ? addresses : "no network") + "   UDP " + GateLink.Port + "   //   " + state;
            }
        }'''),
])
patch(G + 'Game/SiteUI.cs', [
    ('            liveLabel.text = story.T(game.Live ? "mode.live" : "mode.sim");', '            liveLabel.text = game.LinkLabel;\n            if (linkDetail != null && game.Paused) linkDetail.text = game.LinkDetail;'),
    ('            Text(pauseVeil, story.T("sim.controls") + "\\nEsc pause   /   Tab relay panel", "debug");',
     '            Text(pauseVeil, story.T("sim.controls") + "\\nEsc pause   /   Tab relay panel", "debug");\n            linkDetail = Text(pauseVeil, "", "debug");'),
    ('        VisualElement root, stage, relay, relayTab, badge, veil, pauseVeil, devVeil, banner, bannerHost;',
     '        VisualElement root, stage, relay, relayTab, badge, veil, pauseVeil, devVeil, banner, bannerHost;\n        Label linkDetail;'),
])
patch(G + 'Game/Headset.cs', [
    ('            survey.Tick(connected);', '            survey.Tick(connected, link == null ? "LAN link could not be opened" : connected ? "PC " + link.PeerAddress : "asking " + link.RouteCount + " routes on UDP " + GateLink.Port);'),
    ('        public void Tick(bool connected)\n        {', '        public void Tick(bool connected, string linkState)\n        {'),
    ('''                : connected ? "" : "Looking for BLACK GATE on this network...\\nStart the PC game and choose QUEST LINK");''',
     '''                : connected ? "" : "Looking for BLACK GATE on this network...\\nStart the PC game. It links by itself.\\n" + linkState);
            if (!Complete) guide.text += "\\n" + (connected ? "linked: " : "") + linkState;'''),
])
print('link ok')
