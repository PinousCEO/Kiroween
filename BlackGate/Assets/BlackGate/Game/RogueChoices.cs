using UnityEngine;
using UnityEngine.UIElements;

namespace BlackGate
{
    public sealed partial class SiteUI
    {
        VisualElement spellbook, battleStrip, draftSheet, battleFooter, hpFill, manaFill, bossFill, bossBar, endSheet;
        Label battleWave, battleCount, battleHearts, battleMana, castHint, recallHint, switchHint, battleAction;
        Label draftTitle, draftInput, endTitle, endStage, endKills, endReturns, endDodges, endBook, endCharms, endInput, openingHint;
        VisualElement breachFlag, fuseRow, warningTrack;
        readonly VisualElement[] fuseInks=new VisualElement[RogueRun.WaveCount];
        Label breachTitle, breachOrder, focusedCard;
        RogueRun printedResult;
        readonly DraftCard[] offers = new DraftCard[3];
        int lastMana = -1, lastMaxMana = -1, lastHearts = -1, lastMaxHearts = -1;

        sealed class DraftCard
        {
            public VisualElement panel;
            public Label type, name, effect, rank;
            public RuneSeal seal;
            public int id = -1, printedRank = -1;
        }

        void BuildRogue()
        {
            spellbook = El(root, "rg-overlay");
            spellbook.pickingMode = PickingMode.Ignore;
            openingHint=Text(spellbook,"","portal-prompt");
            openingHint.pickingMode=PickingMode.Ignore;
            battleStrip = El(spellbook, "rg-header");
            var vitality = El(battleStrip, "rg-vitals");
            var hp = El(vitality, "rg-gauge");
            battleHearts = Text(hp, "", "rg-health-text");
            hpFill = El(El(hp, "rg-track"), "rg-health-fill");
            var mana = El(vitality, "rg-gauge");
            battleMana = Text(mana, "", "rg-mana-text");
            manaFill = El(El(mana, "rg-track"), "rg-mana-fill");
            var progressBlock = El(battleStrip, "rg-wave-block");
            battleWave = Text(progressBlock, "", "rg-wave-number");
            battleCount = Text(progressBlock, "", "rg-count");
            bossBar = El(progressBlock, "rg-track");
            bossFill = El(bossBar, "rg-boss-fill");
            breachFlag=El(spellbook,"rg-breach");
            breachFlag.pickingMode=PickingMode.Ignore;
            breachTitle=Text(breachFlag,"","rg-breach-title");
            breachOrder=Text(breachFlag,"","rg-breach-order");
            warningTrack=El(breachFlag,"rg-breach-timer");
            focusedCard=Text(spellbook,"","rg-focused-card");
            battleFooter = El(spellbook, "rg-footer");
            var spell = El(battleFooter, "rg-equipped");
            fuseRow=El(spell,"rg-spectrum");
            for(int i=0;i<fuseInks.Length;i++)fuseInks[i]=El(fuseRow,"rg-spectrum-ink");
            castHint = Text(spell, "", "rg-equipped-spell");
            recallHint = Text(spell, "", "rg-cast-controls");
            switchHint = Text(spell, "", "rg-cast-controls");
            battleAction = Text(battleFooter, "", "rg-callout");

            draftSheet = El(spellbook, "rg-draft");
            draftTitle = Text(draftSheet, "", "rg-title");
            var row = El(draftSheet, "rg-hand");
            for (int i = 0; i < offers.Length; ++i)
            {
                int slot = i;
                var card = offers[i] = new DraftCard();
                card.panel = El(row, "rg-card");
                actions[card.panel] = () => game.PickRogueCard(slot);
                var art = El(card.panel, "rg-art");
                card.seal = new RuneSeal();
                art.Add(card.seal);
                Text(art, (i + 1).ToString(), "rg-card-key");
                var body = El(card.panel, "rg-card-body");
                card.type = Text(body, "", "rg-card-type");
                card.name = Text(body, "", "rg-card-title");
                card.effect = Text(body, "", "rg-card-desc");
                card.rank = Text(body, "", "rg-card-rank");
            }
            draftInput = Text(draftSheet, "", "rg-draft-input");
            endSheet = El(spellbook, "rg-end");
            endStage = Text(endSheet, "", "rg-end-stage");
            endTitle = Text(endSheet, "", "rg-title");
            var tally = El(endSheet, "rg-end-tally");
            Label Stat(string name)
            {
                var cell=El(tally,"rg-end-stat");
                var number=Text(cell,"","rg-end-value");
                Text(cell,name,"rg-end-stat-name");
                return number;
            }
            endKills=Stat("Monsters defeated");
            endReturns=Stat("Sent back inside");
            endDodges=Stat("Swipes dodged");
            endBook=Text(endSheet,"","rg-end-loadout");
            endCharms=Text(endSheet,"","rg-end-loadout");
            var replay = El(endSheet, "rg-retry");
            actions[replay] = () => game.RetryRogueRun();
            endInput = Text(replay, "", "rg-end-retry");
            Show(spellbook, false);
        }

        internal int RogueCardAt(Vector2 uv)
        {
            if (game.Rogue == null || game.Rogue.phase != RoguePhase.Draft || game.Paused || game.TrackingLost) return -1;
            Rect all = root.worldBound;
            Vector2 point = all.min + Vector2.Scale(uv, all.size);
            for (int i = 0; i < offers.Length; ++i)
                if (offers[i].panel.worldBound.Contains(point)) return i;
            return -1;
        }

        internal Vector2 RogueCardCenter(int slot)
        {
            if (slot < 0 || slot >= offers.Length) return new Vector2(-1, -1);
            Rect all = root.worldBound;
            Vector2 point = offers[slot].panel.worldBound.center - all.min;
            return new Vector2(point.x / all.width, point.y / all.height);
        }

        void RefreshRogue(bool hidden)
        {
            var run = game.Rogue;
            bool visible = run != null && !hidden;
            Show(spellbook, visible);
            if (!visible) return;
            bool draft = run.phase == RoguePhase.Draft;
            bool ended = run.phase == RoguePhase.Lost || run.phase == RoguePhase.Won;
            bool opening=run.phase==RoguePhase.Opening;
            bool title=run.phase==RoguePhase.Title;
            bool battle = run.phase==RoguePhase.Wave || run.phase==RoguePhase.Boss;
            bool flatDraft = draft && !game.Live && !game.RoomView;
            bool warning=battle && run.phase==RoguePhase.Boss &&
                (run.boss.phase==HuntPhase.Summon || run.boss.phase==HuntPhase.Windup ||
                 run.boss.phase==HuntPhase.Charge && S.cueTime-run.boss.phaseAt<HuntRound.SwipeContact);
            Show(breachFlag,warning);
            if(warning)
            {
                bool summon=run.boss.phase==HuntPhase.Summon;
                bool raised=run.boss.phase==HuntPhase.Charge;
                float duration=summon?HuntRound.RoyalSummonHold:raised?HuntRound.SwipeContact:HuntRound.RoyalWindupHold;
                float progress=Mathf.Clamp01((S.cueTime-run.boss.phaseAt)/duration);
                breachTitle.text=summon?"BOSS INCOMING":run.boss.CastingStorm?"CROWN STORM":raised?"ROYAL CLEAVE":"BREACH WARNING";
                breachOrder.text=summon?"THE BONE KING":run.boss.CastingStorm?"FIVE STRIKES   /   LEAN CLEAR":"LEAN TO DODGE";
                breachFlag.style.opacity=Mathf.Lerp(.80f,1f,Mathf.SmoothStep(0,1,progress*9));
                warningTrack.style.width=Length.Percent(100*(1-progress));
            }
            int focus=game.RogueAimedCard;
            bool inspect=draft && !flatDraft && (uint)focus<3;
            Show(focusedCard,inspect);
            if(inspect)
            {
                int id=run.OfferedCard(focus);
                focusedCard.text=RogueRun.CardName(id)+"   /   "+RogueRun.CardDescription(id);
            }
            if(battle)
            {
                int inks=0;
                for(int i=0;i<RogueRun.CardCount && inks<fuseInks.Length;i++)
                    if(RogueRun.IsCastCard(i) && run.Rank((RogueAugment)i)>0)
                    {
                        var chip=fuseInks[inks++];Show(chip,true);
                        chip.style.backgroundColor=RogueRun.CardInk((RogueAugment)i);
                    }
                for(int i=inks;i<fuseInks.Length;i++)Show(fuseInks[i],false);
                Show(fuseRow,inks>0);
            }
            Show(draftSheet, flatDraft);
            Show(battleStrip, battle);
            Show(battleFooter, battle);
            Show(endSheet, ended);
            Show(openingHint,(opening || title || draft && game.Live) && !game.Paused && !game.TrackingLost);
            if (title)
            {
                openingHint.text=!run.titleReady ? "Preparing the courtyard" : game.Live
                    ? (game.RogueMenuPressed ? "Pinch received. Aim at START RUN"
                       : !game.RogueMenuPointer ? "Show a hand to Quest"
                       : run.titleFocus ? "START RUN selected. Pinch thumb and index"
                       : "Hand tracked. Point or look at START RUN")
                    : "Click START RUN or press Space";
                return;
            }
            if (opening)
            {
                openingHint.text=run.openingReady
                    ? (game.Live ? (game.RogueMenuPressed ? "Starting run" : "Pinch to skip") : "Space to skip")
                    : "Preparing the court";
                return;
            }
            if (draft)
            {
                if (!flatDraft)
                {
                    if (game.Live) openingHint.text=game.RogueMenuPressed ? "Pinch received. Aim at a spell card"
                        : !game.RogueMenuPointer ? "Show a hand to Quest"
                        : game.RogueAimedCard>=0 ? "Card " + (game.RogueAimedCard+1) + " selected. Pinch to equip"
                        : "Hand tracked. Point or look at a spell card";
                    return;
                }
                draftTitle.text = run.wave == 0 ? "Choose your first spell" : "Choose an augment";
                draftInput.text = game.Live ? "Point at a card and pinch" : "Click a card or press 1, 2 or 3";
                for (int i = 0; i < offers.Length; ++i)
                {
                    int id = run.OfferedCard(i);
                    var card = offers[i];
                    card.panel.EnableInClassList("rg-aimed", game.RogueAimedCard == i);
                    var aug = (RogueAugment)id;
                    int currentRank=run.Rank(aug);
                    if (card.id == id && card.printedRank == currentRank) continue;
                    card.id = id;
                    card.printedRank = currentRank;
                    card.seal.SetRune(aug);
                    card.type.text = aug == RogueAugment.Aegis ? "WARD MAGIC"
                        : RogueRun.IsCastCard(id) ? "CAST MAGIC" : "PASSIVE CHARM";
                    card.type.style.color = RuneSeal.Ink(aug);
                    card.name.text = RogueRun.CardName(id);
                    card.effect.text = RogueRun.CardDescription(id);
                    card.rank.text = "RANK " + (card.printedRank + 1);
                    if (RogueRun.IsCastCard(id))
                        card.rank.text += "    ·    " + RogueRun.Cost(RogueRun.CardSpell(id)) + " MP";
                }
                return;
            }
            if (ended)
            {
                if (printedResult!=run)
                {
                    printedResult=run;
                    bool won=run.phase==RoguePhase.Won;
                    endSheet.EnableInClassList("rg-lost",!won);
                    endTitle.text=won ? "The portal is sealed" : "Your ward shattered";
                    endStage.text=game.RoyalPreview ? "BONE KING ENCOUNTER" : "WAVE "+run.wave+" / "+RogueRun.WaveCount;
                    endKills.text=run.MonstersDefeated.ToString();
                    endReturns.text=run.roomReturns.ToString();
                    endDodges.text=run.swipesDodged.ToString();
                    endBook.text="Spellbook   "+RunLoadout(run,false);
                    string charms=RunLoadout(run,true);
                    Show(endCharms,charms.Length>0);
                    endCharms.text="Charms   "+charms;
                }
                endInput.text = game.Live ? (game.RogueMenuPointer ? "New run    Pinch thumb and index" : "New run    Show a hand to Quest, then pinch") : "New run    [R]";
                return;
            }
            int currentMana = Mathf.FloorToInt(run.mana);
            int maxMana = Mathf.RoundToInt(run.maxMana);
            if (lastMana != currentMana || lastMaxMana != maxMana)
            {
                battleMana.text = "MANA   " + currentMana + " / " + maxMana;
                manaFill.style.width = Length.Percent(100f * currentMana / Mathf.Max(1, maxMana));
                lastMana = currentMana; lastMaxMana = maxMana;
            }
            if (run.boss.hearts != lastHearts || run.maxHearts != lastMaxHearts)
            {
                lastHearts = run.boss.hearts;
                lastMaxHearts = run.maxHearts;
                battleHearts.text = "HP   " + lastHearts + " / " + lastMaxHearts;
                hpFill.style.width = Length.Percent(100f * lastHearts / Mathf.Max(1, lastMaxHearts));
            }
            bool boss = run.phase == RoguePhase.Boss;
            Show(bossBar, boss);
            battleWave.text = boss ? "Bone King" : "Wave " + run.wave + " / " + RogueRun.WaveCount;
            battleCount.text = boss ? "BOSS   " + run.boss.bossHp + " / " + RogueRun.BossHealth : run.RoundName+"   "+run.waveKills+" / "+run.waveGoal;
            if (boss) bossFill.style.width = Length.Percent(run.boss.bossHp * (100f / RogueRun.BossHealth));
            bool shieldReady=run.spell==SpellKind.Aegis && run.AegisActive(S.cueTime);
            bool mineLive=run.spell==SpellKind.Mine && run.MineActive(S.cueTime);
            castHint.text = shieldReady ? "Mirror Aegis   ·   Release shield" : mineLive ? "Lantern Mine   ·   Palm Bolt ready"
                : RogueRun.SpellName(run.spell) + "   ·   " + RogueRun.Cost(run.spell) + " MP";
            if (run.SoulBombsActive)
            {
                int ready=0;
                foreach (var bomb in run.soulBombs)
                    if (bomb.phase==SoulBombPhase.Orbit || bomb.phase==SoulBombPhase.Held) ready++;
                castHint.text="Soul Bombs   ·   " + ready + "/" + RogueRun.SoulBombCount + "   ·   " + RogueRun.Cost(run.spell) + " MP";
            }
            string controls = game.Live ? "Raise your hand and thrust to cast" : "Click to cast";
            if (mineLive)
                controls=game.Live ? "Point at the fuse and pinch" : "Aim at the fuse + F to detonate";
            if (run.spell==SpellKind.Glaive && run.GlaiveInFlight(S.cueTime))
                controls=game.Live ? "Meet the returning blade at the gold ring" : "Click when the blade reaches the gold ring";
            if (run.spell==SpellKind.Echo)
                controls = game.Live ? "Pinch a bomb   /   Throw and release"
                    : game.RoomView ? "Hold a bomb with the mouse   /   Aim and release" : "Hold to pick up a bomb   /   Aim and release";
            recallHint.text = controls;
            Show(switchHint, run.HasOtherSpell);
            if (run.HasOtherSpell) switchHint.text = game.Live ? "Switch spells with a thumb and middle finger pinch" : "Switch: wheel or E";
            string action = "";
            if (S.cueTime - run.dryAt < .9f) action = "Not enough mana";
            else if (run.HoldingSoulBomb)
                action=run.bombAimed ? (run.bombRoomAim ? "Release for a room blast" : "Release for an arena blast")
                    : "Aim at the arena or a monster in your room";
            else if (run.phase == RoguePhase.Wave && S.cueTime - run.phaseAt < 7f)
            {
                bool outside = false;
                foreach (var enemy in run.enemies)
                    outside |= enemy.state == RogueEnemyState.Escaped && enemy.Position(S.cueTime).z < -.045f;
                if (outside)
                {
                    switch (run.spell)
                    {
                        case SpellKind.Lance: action = "Hook the ghost outside"; break;
                        case SpellKind.Nova: action = "Aim at the glass to draw them in"; break;
                        case SpellKind.Aegis: action = "Raise your shield as the ghost reaches you"; break;
                        case SpellKind.Mine: action = "Trap the glass near the escaping ghost"; break;
                        case SpellKind.Chain: action = "Link a room foe to a screen foe"; break;
                        case SpellKind.Bolt: action = "Aim at the ghost and cast"; break;
                    }
                }
            }
            else if (boss)
            {
                switch (run.boss.phase)
                {
                    case HuntPhase.Summon:
                    case HuntPhase.Windup: action = game.Live ? "Lean aside to dodge" : "Lean to dodge   A / D"; break;
                    case HuntPhase.Charge: action = game.Live ? "Dodge the sweep!" : "Dodge the sweep!   A / D"; break;
                    case HuntPhase.Recover: action = "Counterspell now!"; break;
                }
            }
            battleAction.EnableInClassList("rg-tactic", run.phase == RoguePhase.Wave && S.cueTime - run.dryAt >= .9f);
            Show(battleAction, action.Length > 0 && !warning);
            battleAction.text = action;
        }
        internal static string RunLoadout(RogueRun run,bool charms)
        {
            var text=new System.Text.StringBuilder();
            for(int i=0;i<RogueRun.CardCount;i++)
            {
                int rank=run.Rank((RogueAugment)i);
                if(rank==0 || !RogueRun.IsDraftCard(i) || (RogueRun.CardSpell(i)==SpellKind.Bolt)!=charms)continue;
                if(text.Length>0)text.Append("   /   ");
                text.Append(RogueRun.CardName(i)).Append("  R").Append(rank);
            }
            if(!charms && text.Length==0)text.Append("Palm Bolt (base)");
            return text.ToString();
        }

        // Crests are drawn in the card's local space so they remain crisp
        // at the rectangular monitor's changing aspect ratio and projected size.
        sealed class RuneSeal : VisualElement
        {
            RogueAugment rune;
            public static Color Ink(RogueAugment value) => RogueRun.CardInk(value);
            public RuneSeal()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("rg-seal");
                generateVisualContent += Paint;
            }
            public void SetRune(RogueAugment value)
            {
                rune = value;
                MarkDirtyRepaint();
            }

            void Paint(MeshGenerationContext context)
            {
                var p = context.painter2D;
                var rect = contentRect;
                if (rect.height < 1 || rect.width < 1) return;
                Vector2 centre = rect.center;
                float scale = Mathf.Min(rect.height / 184f, rect.width / 200f);
                Color ink = Ink(rune), deep = Color.Lerp(new Color(.10f,.075f,.16f), ink, .14f);
                Color shade = Color.Lerp(deep, ink, .54f), ivory = Color.Lerp(ink, Color.white, .74f);
                Vector2 At(float x, float y) => centre + new Vector2(x, y) * scale;
                void Start(float x, float y) { p.BeginPath(); p.MoveTo(At(x,y)); }
                void Line(float x, float y) => p.LineTo(At(x,y));
                void Curve(float x1,float y1,float x2,float y2,float x3,float y3) =>
                    p.BezierCurveTo(At(x1,y1),At(x2,y2),At(x3,y3));
                void Fill(Color color) { p.ClosePath(); p.fillColor=color; p.Fill(); }
                void Stroke(Color color, float width) { p.strokeColor=color; p.lineWidth=width*scale; p.Stroke(); }
                void Star(float x, float y, float size, Color color)
                {
                    Start(x,y-size); Line(x+size*.24f,y-size*.21f); Line(x+size*.75f,y);
                    Line(x+size*.24f,y+size*.21f); Line(x,y+size); Line(x-size*.24f,y+size*.21f);
                    Line(x-size*.75f,y); Line(x-size*.24f,y-size*.21f); Fill(color);
                }
                void Orbit(float radius,float start,float end,float width, Color color)
                {
                    p.BeginPath(); p.Arc(centre, radius * scale, start, end); Stroke(color,width);
                }

                p.fillColor = deep; p.BeginPath(); p.Arc(centre, 66*scale, 0,360); p.Fill();
                for (int i = 0; i < 4; i++)
                {
                    Orbit(74, i*90+8, i*90+76, 1.2f, shade);
                    Orbit(68, i*90+16, i*90+41, 2.3f, shade);
                }
                for (int i = -1; i <= 1; i += 2)
                {
                    Start(i*79,0); Line(i*108,0); Stroke(shade,1);
                    Star(i*118,0,4,ink); Star(i*84,-37,3,ivory);
                    Star(i*96,24,5,shade); Star(i*62,59,3,shade);
                }
                switch (rune)
                {
                    case RogueAugment.Ember:
                        Start(-3,-49); Curve(7,-26,29,-22,24,-4);
                        Curve(33,-7,34,-16,35,-19); Curve(54,26,23,53,-2,49);
                        Curve(-34,47,-47,21,-33,-5); Curve(-30,9,-24,10,-21,12);
                        Curve(-24,-16,-5,-20,-3,-49); Fill(ink);
                        Start(4,-3); Curve(7,13,20,17,16,30); Curve(15,44,-6,45,-12,32);
                        Curve(-19,22,-5,11,4,-3); Fill(ivory); break;
                    case RogueAugment.Frost:
                        for (int i=0;i<6;++i)
                        {
                            float angle = (i*60f-90f)*Mathf.Deg2Rad;
                            Vector2 axis = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                            Vector2 normal = new Vector2(-axis.y,axis.x);
                            Vector2 Point(float length, float offset) => centre + (axis*length+normal*offset)*scale;
                            p.BeginPath(); p.MoveTo(Point(9,0)); p.LineTo(Point(47,0)); Stroke(ink,4);
                            p.BeginPath(); p.MoveTo(Point(37,-10)); p.LineTo(Point(28,0)); p.LineTo(Point(37,10)); Stroke(ivory,2.5f);
                        }
                        Star(0,0,18,ivory); break;
                    case RogueAugment.Chain:
                        Start(12,-52); Line(-29,5); Line(-5,5); Line(-18,50); Line(34,-13); Line(8,-10); Fill(ink);
                        Start(-6,3); Line(8,-14); Line(0,0); Line(10,-2); Line(-4,17); Fill(ivory);
                        Star(-33,-19,7,ivory); Star(31,27,8,ivory); break;
                    case RogueAugment.Recall:
                        for (int i=0;i<3;++i)
                        {
                            p.BeginPath();
                            for(int j=0;j<=28;++j)
                            {
                                float t=j/28f, a=(i*120f+205f*t)*Mathf.Deg2Rad, r=Mathf.Lerp(49,10,t);
                                Vector2 point=At(Mathf.Cos(a)*r,Mathf.Sin(a)*r*.79f);
                                if(j==0)p.MoveTo(point);else p.LineTo(point);
                            }
                            Stroke(ink,5.5f);
                        }
                        Star(0,0,13,ivory); break;
                    case RogueAugment.Reservoir:
                        Start(-12,-34); Line(12,-34); Line(12,-13); Curve(12,-8,35,6,35,25);
                        Curve(35,55,-35,56,-35,25); Curve(-35,6,-12,-8,-12,-13); p.ClosePath(); Stroke(ink,3.5f);
                        Start(-28,20); Curve(-12,9,10,27,28,17); Curve(37,48,-34,52,-28,20); Fill(ink);
                        Start(-16,-40); Line(16,-40); Stroke(ivory,5); Star(8,27,6,ivory); break;
                    case RogueAugment.Surge:
                        for (int i=0; i<3; ++i)
                        {
                            float y=i*17-18, shift=i*4;
                            Start(-37+shift,y+23); Curve(-17+shift,y+19,6+shift,y,37+shift,y-29);
                            Curve(18+shift,y+9,-1+shift,y+20,-37+shift,y+23); Fill(i==1?ivory:ink);
                        }
                        Star(-25,-29,9,ivory); break;
                    case RogueAugment.Ward:
                        Start(0,-41); Curve(7,-32,24,-27,35,-28); Line(30,8);
                        Curve(28,27,14,38,0,49); Curve(-15,38,-28,27,-30,8); Line(-35,-28);
                        Curve(-20,-27,-7,-32,0,-41); Fill(ink);
                        Start(0,-33); Line(24,-21); Line(21,7); Curve(20,20,10,31,0,38); Fill(shade);
                        Star(0,-1,18,ivory); break;
                    case RogueAugment.Lance:
                        Start(-36,35); Line(8,-25); Line(42,-45); Line(25,-10); Fill(ink);
                        Start(-36,35); Line(42,-45); Line(18,-6); Fill(shade);
                        Start(-40,41); Line(13,-13); Stroke(ivory,2.8f);
                        Start(-23,5); Line(-10,16); Line(2,27); Stroke(ink,4); break;
                    case RogueAugment.Fan:
                        for(int i=-1;i<=1;i++)
                        {
                            float x=i*42,y=i==0?-47:-24;
                            Start(-4,39); Curve(x*.5f-9,4,x-11,y+18,x,y);
                            Curve(x-2,y+11,x+16,y+16,x*.56f+7,5); Line(4,39); Fill(ink);
                            Start(0,36); Line(x,y+9); Stroke(ivory,1.8f);
                        }
                        Star(0,34,10,ivory); break;
                    case RogueAugment.Nova:
                        Orbit(42,0,360,2,ink); Orbit(28,5,155,4,shade); Orbit(28,185,335,4,shade);
                        Star(0,0,38,ivory); Star(-29,-30,9,ink); Star(32,29,7,ink); break;
                    case RogueAugment.Echo:
                        for (int i=0;i<3;i++)
                        {
                            float x=i==0?-32:i==1?31:0, y=i==2?16:-15, r=i==2?24:13;
                            p.BeginPath(); p.Arc(At(x,y),r*scale,0,360); Fill(deep); Stroke(ink,2.5f);
                            Start(x-r*.78f,y+r*.11f); Curve(x-r*.4f,y+r*.5f,x+r*.42f,y+r*.5f,x+r*.78f,y+r*.11f); Stroke(shade,3);
                            Start(x,y-r); Curve(x,y-r-8,x+5,y-r-5,x+9,y-r-12); Stroke(ivory,2);
                            Star(x+10,y-r-13,5,ivory);
                        }
                        break;
                    case RogueAugment.Mine:
                        Start(-25,-21); Line(25,-21); Line(20,26); Line(0,40); Line(-20,26); Fill(shade);
                        Start(-24,-20); Line(-11,-34); Line(11,-34); Line(24,-20); p.ClosePath(); Stroke(ink,3);
                        Start(-24,-18); Line(-18,26); Line(0,38); Line(18,26); Line(24,-18); Stroke(ink,3);
                        Start(0,-31); Line(0,-44); Stroke(ivory,3); Star(0,3,21,ivory); break;
                    case RogueAugment.Leech:
                        Start(28,-42); Curve(2,-14,25,-10,7,14); Curve(-9,29,-30,11,-22,-7);
                        Curve(-16,-22,2,-26,28,-42); Fill(ink);
                        Start(26,-37); Curve(8,-16,14,-5,0,8); Stroke(ivory,3);
                        Start(7,21); Curve(-8,35,-29,25,-38,43); Stroke(ink,3); break;
                    case RogueAugment.Aegis:
                        Start(0,-47); Line(31,-24); Line(31,18); Line(0,47); Line(-31,18); Line(-31,-24); Fill(ink);
                        Start(0,-35); Line(22,-18); Line(22,12); Line(0,33); Line(-22,12); Line(-22,-18); Fill(shade);
                        Start(-13,9); Line(13,-14); Stroke(ivory,4);
                        Start(0,13); Line(12,2); Stroke(ivory,2); break;
                    case RogueAugment.Glaive:
                        Start(28,-44);Curve(-44,-39,-49,24,23,40);
                        Curve(-10,25,-11,-17,28,-44);Fill(ink);
                        Start(33,25);Curve(65,-9,-42,-45,-38,9);Stroke(shade,3);
                        Star(31,24,8,ivory);break;
                }
            }
        }
    }
}
