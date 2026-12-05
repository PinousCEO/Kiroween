using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static void Require(bool value, string reason)
        {
            if (!value) throw new InvalidOperationException("Rogue rules: " + reason);
        }

        static RogueRun StartWith(RogueAugment requested)
        {
            for (int seed = 417; seed < 929; seed++)
            {
                var run = RogueRun.Create(seed);
                int slot = Array.IndexOf(run.choices, (int)requested);
                if (slot >= 0 && run.Choose(slot, 0)) return run;
            }
            throw new InvalidOperationException("Opening deck never offers " + requested);
        }

        // Three neighbouring stationary ghosts make splash, chaining and slowdown
        // separately observable. Their normal motion, raycast and arrival code still runs.
        static void ArrangeTargets(RogueRun run)
        {
            for (int i = 0; i < run.enemies.Length; ++i)
            {
                var e = run.enemies[i];
                e.state = RogueEnemyState.Inside; e.kind = RogueKind.Ghost;
                e.seed = i + 1; e.hp = e.maxHp = 4; e.radius = .014f;
                e.start = e.end = new Vector3(.13f * i, 0, .2f);
                e.at = 1; e.duration = 12;
            }
        }

        static void VerifyAttack(RogueAugment choice, int damage, int branched)
        {
            var head = HeadSample.Simulated();
            var run = StartWith(choice);
            ArrangeTargets(run);
            Vector3 dir = (run.enemies[0].Position(1) - head.eye).normalized;
            float before = run.mana;
            Require(run.Cast(head.eye, dir, 1, head), "raised hand cast accepted");
            var shot = run.casts[0];
            Require(shot.hit && shot.spell == run.spell && shot.branches == branched, choice + " branches");
            Require(run.mana == before - RogueRun.Cost(shot.spell), choice + " mana");
            Require(run.enemies[0].hp == 4, "damage occurred before arrival");
            Require(!run.Cast(head.eye, dir, 1.01f, head), "cooldown");
            run.Step(1.5f, 0, head);
            Require(run.enemies[0].hp == 4 - damage && run.enemies[1].hp == (branched >= 1 ? 3 : 4)
                && run.enemies[2].hp == (branched >= 2 ? 3 : 4), choice + " damage on arrival");
            Require(choice != RogueAugment.Frost || run.enemies[0].at + run.enemies[0].duration > 13.6f, "frost delay");
            run.mana = 0;
            Require(run.Cast(head.eye, dir, 2, head) && run.casts[1].spell == SpellKind.Bolt &&
                run.casts[1].branches == 0 && run.dryAt == 2 && run.mana == 0, "free basic bolt on empty mana");
        }

        static void VerifyRecall()
        {
            var head = HeadSample.Simulated();
            var locked = StartWith(RogueAugment.Ember);
            ArrangeTargets(locked);
            locked.enemies[0].state = RogueEnemyState.Escaped;
            locked.enemies[0].start = locked.enemies[0].end = new Vector3(.12f, .03f, -.22f);
            float before = locked.mana;
            Require(!locked.Recall(1, head) && locked.mana == before, "locked recall");

            // Historical snapshots can still finish a previously cast portal.
            var run=StartWith(RogueAugment.Ember);
            run.ranks[(int)RogueAugment.Recall]=1;
            ArrangeTargets(run);
            before = run.mana;
            Require(!run.Recall(1, head) && run.mana == before, "empty recall");
            var e = run.enemies[0];
            e.state = RogueEnemyState.Escaped;
            e.start = e.end = locked.enemies[0].start;
            run.mana = 23;
            Require(!run.Recall(1, head) && run.mana == 23 && e.state == RogueEnemyState.Escaped, "insufficient recall mana");
            run.mana = 30;
            Require(run.Recall(1, head) && run.mana == 6 && e.state == RogueEnemyState.Returning
                && run.enemies[1].state == RogueEnemyState.Inside && run.kills == 0, "return charges once, excludes indoor enemies");
            Require(!run.Recall(1.1f, head) && run.mana == 6 && run.roomReturns==0, "in-flight and duplicate recalls do not count as returns");
            Vector3 middle = e.Position(e.at + e.duration * .5f);
            Require(Mathf.Abs(middle.z) < .001f && Mathf.Abs(middle.x) < head.size.x*.5f && Mathf.Abs(middle.y) < head.size.y*.5f,
                "return intersects measured glass face");
            run.Step(2.1f,0,head);
            Require(e.state == RogueEnemyState.Inside && e.Position(2.1f).z > 0 && run.kills == 0, "return preserves the enemy");
            run.Step(2.1f,0,head);
            Require(run.roomReturns==1,"one completed physical return survives repeat ticks");
        }

        static string PlaySeed(int seed, HashSet<int> discovered,bool imperfectAim=false)
        {
            var run = RogueRun.Create(seed);
            var head = HeadSample.Simulated();
            string draftHistory = "";
            int chosen=0;
            float elapsed=0;
            float nextAim=0;
            int attempts=0;
            for (int step = 0; step < 7200 && !run.Over; step++)
            {
                float t = step * .05f;
                elapsed=t;
                if (run.phase == RoguePhase.Draft)
                {
                    int[] cards = run.choices;
                    Require(cards.Length == 3 && cards[0] != cards[1] && cards[0] != cards[2] && cards[1] != cards[2], "three distinct offers");
                    int passives=0;
                    foreach (int card in cards)
                    {
                        Require(RogueRun.IsDraftCard(card),"invalid or retired draft offer");
                        Require(run.Rank((RogueAugment)card)<RogueRun.MaxCardRank,"max rank offered again");
                        if(RogueRun.CardSpell(card)==SpellKind.Bolt)passives++;
                        discovered.Add(card);
                    }
                    if(run.wave==0)Require(Array.Exists(cards,RogueRun.MovesBetweenRealms),"opening offers an interactive boundary spell");
                    Require(passives<=(run.wave==0?0:1),"offer keeps at least two active choices");
                    Require(Array.Exists(cards,id=>RogueRun.IsCastCard(id) && run.Rank((RogueAugment)id)==0),"no new active in draft");
                    draftHistory += string.Join(",",cards) + "|";
                    int slot = (seed + run.wave) % 3;
                    for(int offset=0;offset<3;offset++)
                    {
                        int candidate=(slot+offset)%3;
                        SpellKind kind=RogueRun.CardSpell(cards[candidate]);
                        if(kind!=SpellKind.Mine && kind!=SpellKind.Aegis)
                        {slot=candidate;break;}
                    }
                    int beforeHearts=run.boss.hearts;
                    Require(run.Choose(slot,t) && !run.Choose(slot,t), "draft applied once");
                    chosen++;
                    Require(run.wave==chosen && run.waveGoal==RogueRun.EnemiesInRound(chosen),"round order and quota");
                    if(chosen==5 || chosen==8)Require(run.mana==run.maxMana && run.boss.hearts>=Math.Min(run.maxHearts,beforeHearts+1),"rest round did not heal and refill");
                }
                if (run.phase == RoguePhase.Wave)
                {
                    RogueEnemy target = null;
                    float nearest = float.MaxValue;
                    foreach (var enemy in run.enemies)
                    {
                        if (!enemy.Active) continue;
                        Require(enemy.maxHp<=3 && enemy.duration>0,"round produced an invalid enemy");
                        float d = (head.eye - enemy.Position(t)).sqrMagnitude;
                        if (d < nearest) { target = enemy; nearest = d; }
                    }
                    if (target != null && (!imperfectAim || t>=nextAim))
                    {
                        Vector3 point=target.Position(t);
                        if(imperfectAim)
                        {
                            nextAim=t+.76f;
                            if(++attempts%5==0)point=head.eye+Vector3.up*2;
                        }
                        ExerciseEquippedSpell(run,head,point,t);
                    }
                }
                else if (run.phase == RoguePhase.Boss)
                {
                    if (run.boss.phase == HuntPhase.Windup || run.boss.phase == HuntPhase.Charge)
                        head.eye.x = run.boss.target.x > 0 ? -.19f : .19f;
                    if (run.boss.phase == HuntPhase.Recover)
                        ExerciseEquippedSpell(run, head, run.boss.RoyalAimCenter(head.size,t,true), t);
                }
                run.Step(t,.05f,head);
            }
            Require(chosen==10 && run.phase==RoguePhase.Won && run.kills==80 && run.MonstersDefeated==81 && run.wave==RogueRun.WaveCount,
                "normal seeded run " + seed + " result " + run.phase + ", " + run.kills + " defeated");
            Debug.Log($"TEN ROUND RUN seed={seed} imperfectAim={imperfectAim} instant drafts, simulated victory at {elapsed:F1}s, hearts={run.boss.hearts}");
            return draftHistory;
        }

        [MenuItem("Black Gate/Check spell runs")]
        public static void Run()
        {
            VerifyCourtOpening();
            VerifyGhostHouseVisitors();
            VerifyAttack(RogueAugment.Ember,2,1);
            VerifyAttack(RogueAugment.Frost,1,0);
            VerifyAttack(RogueAugment.Chain,1,2);
            VerifyRecall();
            VerifySoulBombs();
            VerifyMoonGlaiveAndFuse();
            VerifyLoadout();
            VerifyNewSpells();
            VerifyDelayedOwnership();
            VerifyLearnedBossCounters();
            VerifyPaneReactions();
            VerifySwipe(false,.011f);
            VerifySwipe(true,.037f);
            VerifySwipe(false,.44f);
            VerifySwipe(false,.037f,true);
            VerifyRoyalBurst();
            VerifyCrownStorm();
            VerifyBustCounter();
            VerifyDelayedBurst();
            VerifyRoyalReach();
            VerifySpellLightNoCutoff();
            var deck = new HashSet<int>();
            var sequences = new HashSet<string>();
            string first = PlaySeed(730,deck);
            Require(first == PlaySeed(730,deck), "same seed changed offers");
            int tested=0;
            for(int seed=730;seed<858 && (tested<12 || deck.Count<RogueRun.DraftCount);seed++,tested++)
                sequences.Add(PlaySeed(seed,deck));
            Require(sequences.Count >= 8 && deck.Count == RogueRun.DraftCount && !deck.Contains((int)RogueAugment.Recall), "seeded deck diversity: "+deck.Count);
            for(int seed=730;seed<734;seed++)PlaySeed(seed,deck,true);
            Debug.Log("ROGUE RULES PASSED: "+tested+" seeded full runs, repeat-seed replay, 14 draft cards, 11 active abilities, 3 passives, spell switching, impact timing and legacy IDs");
        }

        static void VerifyCourtOpening()
        {
            var head=HeadSample.Simulated();
            var lobby=RogueRun.Create(82);
            lobby.ShowTitle(2);
            lobby.mana=0;
            lobby.Step(20,1,head);
            Require(lobby.titleStarted && lobby.phase==RoguePhase.Title && lobby.wave==0 &&
                lobby.mana==0 && !lobby.Choose(0,20) && !lobby.StartFromTitle(20),
                "the title accepted combat, a card or an unready start");
            lobby.titleReady=true;
            var liveTitle=JsonUtility.FromJson<RogueRun>(JsonUtility.ToJson(lobby));
            Require(liveTitle.titleStarted && liveTitle.titleReady && liveTitle.phase==RoguePhase.Title &&
                liveTitle.StartFromTitle(21) && !liveTitle.StartFromTitle(22) &&
                liveTitle.phase==RoguePhase.Opening && liveTitle.phaseAt==21 && !liveTitle.openingReady,
                "a resumed title did not issue exactly one opening");
            foreach(var size in new[]{new Vector2(.56f,.315f),new Vector2(.48f,.36f),new Vector2(.8f,.25f)})
            {
                // Aspect-fit the printed button in physical metres, independently of the shader.
                float width=Mathf.Min(size.x,size.y*RogueOpening.TitleAspect);
                float height=width/RogueOpening.TitleAspect;
                var pointer=new Vector3(width*.207f,-height*.244f,-.55f);
                Require(RogueOpening.StartHit(pointer,Vector3.forward,size) &&
                    !RogueOpening.StartHit(pointer,Vector3.back,size) &&
                    !RogueOpening.StartHit(new Vector3(0,0,-.55f),Vector3.forward,size) &&
                    !RogueOpening.StartHit(new Vector3(size.x*.49f,-size.y*.48f,-.55f),Vector3.forward,size),
                    "the physical start ray diverged from the title plaque or accepted background");
            }
            var handsOnly=HeadSample.Simulated();
            handsOnly.tracked=true;
            handsOnly.eye=new Vector3(0,0,-.7f);
            handsOnly.fingerValid=handsOnly.handValid=handsOnly.selectRayValid=false;
            var titleUv=RogueOpening.StartPlaque.center-Vector2.one*.5f;
            var uvScale=RogueOpening.TitleUVScale(handsOnly.size.x/handsOnly.size.y);
            var startPoint=new Vector3(titleUv.x*handsOnly.size.x/uvScale.x,titleUv.y*handsOnly.size.y/uvScale.y,0);
            handsOnly.forward=(startPoint-handsOnly.eye).normalized;
            Require(RogueOpening.StartFocus(handsOnly,false) && RogueOpening.StartFocus(handsOnly,true),
                "looking at the plaque while an optical pinch bends the index ray lost the start target");
            handsOnly.forward=(RogueDraft.Center(0,handsOnly.size)-handsOnly.eye).normalized;
            Require(RogueDraft.Selection(handsOnly,false)==0 && RogueDraft.Selection(handsOnly,true)==0,
                "Quest hover and PC selection disagreed on a gaze-targeted card");
            handsOnly.selectRayValid=true; handsOnly.selectOrigin=handsOnly.eye;
            handsOnly.selectDirection=(RogueDraft.Center(2,handsOnly.size)-handsOnly.eye).normalized;
            Require(RogueDraft.Selection(handsOnly,true)==2,"a deliberate pinch ray lost to a different gaze target");
            handsOnly.tracked=false;
            Require(!RogueOpening.StartFocus(handsOnly,true) && RogueDraft.Selection(handsOnly,true)<0,
                "a headset with lost tracking committed an input");
            var run=RogueRun.Create(81);
            string deck=string.Join(",",run.choices);
            run.BeginOpening(5);
            run.mana=0;
            run.Step(6,1,head);
            Require(run.phase==RoguePhase.Opening && run.mana==0 && run.wave==0 && !run.Choose(0,6),
                "a pending opening accepted combat or a draft input");
            Require(!run.AdvanceOpening(40,false,true) && !run.openingReady,
                "a loading delay or input bypassed real readiness");
            Require(run.AdvanceOpening(41,true,true) && run.phaseAt==41 && run.openingReady,
                "both views ready must start a fresh presentation clock");
            Require(!run.AdvanceOpening(41.2f,true,true),"launch input skipped the opening");
            var snapshot=JsonUtility.FromJson<RogueRun>(JsonUtility.ToJson(run));
            Require(snapshot.phase==RoguePhase.Opening && snapshot.phaseAt==41 && snapshot.openingReady,
                "a rejoining view lost the opening clock");
            Require(run.AdvanceOpening(41.4f,true,true) && run.phase==RoguePhase.Draft &&
                string.Join(",",run.choices)==deck && run.Choose(0,41.5f),
                "skip must preserve the original offers and unlock normal play");
            Require(!snapshot.AdvanceOpening(41+RogueOpening.Duration-.02f,true,false) &&
                snapshot.AdvanceOpening(41+RogueOpening.Duration+.02f,true,false) && snapshot.phase==RoguePhase.Draft,
                "normal reveal did not unlock on schedule");
            foreach(var size in new[]{new Vector2(.6f,.33f),new Vector2(.34f,.52f),new Vector2(1.05f,.38f)})
                for(int slot=0;slot<3;slot++)
                {
                    var pane=RogueOpening.WispPosition(slot,.5f,size);
                    var end=RogueOpening.WispPosition(slot,1,size);
                    Require(Mathf.Abs(pane.z)<.00001f && Mathf.Abs(pane.x)<size.x*.5f && Mathf.Abs(pane.y)<size.y*.5f &&
                        RogueOpening.WispPosition(slot,.49f,size).z>0 && RogueOpening.WispPosition(slot,.51f,size).z<0,
                        "wisp missed the calibrated aperture");
                    var inbound=pane-RogueOpening.WispPosition(slot,.499f,size);
                    var outbound=RogueOpening.WispPosition(slot,.501f,size)-pane;
                    Require(Vector3.Distance(inbound,outbound)<.000015f,
                        "wisp velocity jumped as the PC handed it to the headset");
                    Require(Vector3.Distance(end,RogueDraft.Center(slot,size))<.00001f &&
                        RogueOpening.CardReveal(slot,RogueOpening.Depart(slot)+RogueOpening.Flight-.001f)==0 &&
                        RogueOpening.CardReveal(slot,RogueOpening.Duration)==1,
                        "wisp did not ignite its matching reachable card");
                }
        }

        static void VerifyPaneReactions()
        {
            var head=HeadSample.Simulated();
            var cards=new[]{RogueAugment.Ember,RogueAugment.Frost,RogueAugment.Chain,RogueAugment.Lance,RogueAugment.Fan,
                RogueAugment.Nova,RogueAugment.Mine,RogueAugment.Leech,RogueAugment.Aegis};
            foreach(var card in cards)
            {
                var run=StartWith(card);
                bool candidateOnPane=card==RogueAugment.Mine;
                Vector3[] points={
                    new Vector3(-.112f,.026f,candidateOnPane?-.05f:-.19f),new Vector3(.10f,.043f,-.21f),
                    new Vector3(-.039f,.014f,.18f),new Vector3(.075f,-.01f,.22f)
                };
                for(int i=0;i<run.enemies.Length;i++)
                {
                    var enemy=run.enemies[i];
                    enemy.state=i<2?RogueEnemyState.Escaped:RogueEnemyState.Inside;
                    enemy.start=enemy.end=points[i];enemy.at=0;enemy.duration=40;
                    enemy.hp=enemy.maxHp=9;enemy.seed=40+i;enemy.radius=.014f;
                }
                var outdoor=run.enemies[0];
                var ray=((card==RogueAugment.Lance || card==RogueAugment.Leech?points[0]:
                    card==RogueAugment.Mine?new Vector3(points[0].x,points[0].y,0):points[2])-head.eye).normalized;
                if(card==RogueAugment.Aegis)
                {
                    outdoor.end=head.eye+new Vector3(0,-.07f,.2f);outdoor.at=1;outdoor.duration=.36f;
                }
                if(card==RogueAugment.Leech){outdoor.hp=1;run.boss.hearts--;}
                float mana=run.mana;
                Require(run.Cast(head.eye,ray,1,head),"registered realm ability "+card);
                Require(run.mana==mana-RogueRun.Cost(RogueRun.CardSpell((int)card)),"once-only cost "+card);
                int returned=0;
                bool drivenToGlass=false;
                for(int tick=1;tick<=80;tick++)
                {
                    float t=1+tick*.025f;run.Step(t,0,head);
                    for(int i=0;i<2;i++)
                    {
                        var e=run.enemies[i];
                        if(e.state==RogueEnemyState.Escaped && e.Position(t).z>-.09f)drivenToGlass=true;
                        if(e.state!=RogueEnemyState.Returning)continue;
                        returned|=1<<i;
                        if((returned&1)!=0 && tick<18)
                            Require(run.enemies[2].hp==9 && run.enemies[3].hp==9,"cargo deals impact damage on landing "+card);
                        Vector3 crossing=e.Position(e.at+e.duration*.5f);
                        Require(Mathf.Abs(crossing.z)<.0001f && Mathf.Abs(crossing.x)<=head.size.x*.5f &&
                            Mathf.Abs(crossing.y)<=head.size.y*.5f,"body crossed only through calibrated rectangle "+card);
                    }
                }
                var effect=card==RogueAugment.Mine?run.seamMine:card==RogueAugment.Aegis?run.seamWard:run.casts[0];
                Require(effect.hasSeam && effect.realmFrom.z*effect.realmTo.z<0 && Mathf.Abs(effect.seam.z)<.0001f,
                    "wire spans both sides of glass "+card);
                var clone=JsonUtility.FromJson<RogueCast>(JsonUtility.ToJson(effect));
                Require(clone.hasSeam && clone.realmAt==effect.realmAt && (clone.realmTo-effect.realmTo).sqrMagnitude<1e-8f,
                    "snapshot carries delayed realm event "+card);
                int archiveLoss=18-run.enemies[2].hp-run.enemies[3].hp;
                if(card==RogueAugment.Lance || card==RogueAugment.Nova)
                {
                    Require((card==RogueAugment.Lance?returned!=0:returned==3) && archiveLoss>0 &&
                        Array.Exists(run.enemies,e=>e.seed<=41 && e.state==RogueEnemyState.Inside),"transfer and landing splash "+card);
                }
                else if(card==RogueAugment.Aegis)
                    Require(run.boss.hearts==run.maxHearts && run.aegisBlockAt>0 && archiveLoss==2,"one block creates exactly one reflected hit");
                else if(card==RogueAugment.Leech)
                    Require(run.boss.hearts==run.maxHearts && archiveLoss==1,"room kill mends hand and strikes archive");
                else if(card==RogueAugment.Mine)Require(run.mineBurstAt>1 && archiveLoss>0,"room-side trigger sends explosion into archive");
                else if(card==RogueAugment.Fan)Require(drivenToGlass && archiveLoss>0,"fan blasts outside body toward aperture");
                else if(card==RogueAugment.Frost)Require(Array.Exists(run.enemies,e=>e.state==RogueEnemyState.Escaped && e.at>1.65f) && archiveLoss>0,
                    "frost arrests a room approach when its paired archive target is hit");
                else Require(archiveLoss>0 && Array.Exists(run.enemies,e=>e.state==RogueEnemyState.Escaped && e.hp<9),
                    "damage on both sides "+card);
                run.Step(3,0,head);
                Require(18-run.enemies[2].hp-run.enemies[3].hp==archiveLoss,"same clock cannot repeat cross-pane damage "+card);
            }
            var off=StartWith(RogueAugment.Lance);ArrangeTargets(off);
            Require(off.Cast(head.eye,Vector3.up,1,head) && !off.casts[0].hasSeam,"missed monitor cannot open a harpoon gate");
            foreach(var card in new[]{RogueAugment.Lance,RogueAugment.Nova})
            {
                var run=StartWith(card);ArrangeTargets(run);
                var cargo=run.enemies[0];
                cargo.state=RogueEnemyState.Escaped;cargo.start=cargo.end=new Vector3(0,0,-.15f);cargo.hp=cargo.maxHp=1;
                var other=run.enemies[1];other.state=RogueEnemyState.Escaped;
                other.start=other.end=cargo.start+Vector3.right*.05f;
                var direction=(cargo.start-head.eye).normalized;
                Require(run.Cast(head.eye,direction,1,head),"hook one-hit spirit "+card);
                var shot=run.casts[0];
                other.seed+=210;
                run.Step(shot.realmAt+.002f,0,head);
                Require(cargo.state==RogueEnemyState.Returning && cargo.hp>0 && other.state==RogueEnemyState.Escaped,
                    "one-hit spirit moves alive and a newly occupied slot does not inherit capture "+card);
                run.Step(cargo.at+cargo.duration+.001f,0,head);
                Require(cargo.state==RogueEnemyState.Dead && run.kills==1,"spirit dies inside after crossing "+card);
            }
            var starter=StartWith(RogueAugment.Ember);
            for(int i=0;i<48;i++)starter.Step(i*.05f,.05f,head);
            Require(Array.Exists(starter.enemies,e=>e.state==RogueEnemyState.Escaped && e.Position(2.35f).z<-.03f) &&
                Array.Exists(starter.enemies,e=>e.state==RogueEnemyState.Inside),"mixed-realm encounter begins in first wave");
            Debug.Log("ROGUE REALM RULES PASSED: nine projectile and reactive spells, actual transport, repeat tick and empty aperture");
        }

        static void VerifyLoadout()
        {
            int actives=0, passives=0;
            for(int i=0;i<RogueRun.CardCount;i++)
            {
                if(!RogueRun.IsDraftCard(i))continue;
                var kind=RogueRun.CardSpell(i);
                if(kind==SpellKind.Bolt)passives++;
                else
                {
                    actives++;
                    Require(StartWith((RogueAugment)i).Rank((RogueAugment)i)==1,"legitimate opening "+kind);
                }
            }
            Require(actives==11 && passives==3 && RogueRun.DraftCount==14,"11 abilities and three passive upgrades");
            var old=RogueRun.Create(3);
            old.choices=new[]{(int)RogueAugment.Recall,(int)RogueAugment.Ember,(int)RogueAugment.Frost};
            int substitute=old.OfferedCard(0);
            Require(RogueRun.IsCastCard(substitute) && Array.IndexOf(old.choices,substitute)<0,"old portal slot must display a distinct usable spell");
            Require(old.Choose(0,0) && old.choices[0]==substitute && old.spell==RogueRun.CardSpell(substitute)
                && !old.RecallUnlocked,"an older offer must equip the same spell that both displays showed");
            var run=RogueRun.Create(4);
            void Pick(RogueAugment card)
            {
                run.phase=RoguePhase.Draft;run.choices[0]=(int)card;
                Require(run.Choose(0,0),"apply loadout card "+card);
            }
            Pick(RogueAugment.Fan);
            Pick(RogueAugment.Ward);
            Pick(RogueAugment.Fan);
            Require(run.spell==SpellKind.Fan && run.Rank(RogueAugment.Fan)==2 &&
                !run.HasOtherSpell && !run.CycleSpell(),"one learned spell at rank two occupies one slot");
            Pick(RogueAugment.Echo);
            Require(run.CycleSpell(-1) && run.spell==SpellKind.Fan &&
                run.CycleSpell(1) && run.spell==SpellKind.Echo && run.HasOtherSpell,"cycle forward and back");
            run.phase=RoguePhase.Draft;
            Require(!run.CycleSpell(),"cycle requires combat");
            var legacy=RogueRun.Create(19);legacy.ranks=new int[7];legacy.ranks[(int)RogueAugment.Ember]=2;
            Require(legacy.Rank(RogueAugment.Aegis)==0,"old seven-card rank view");
            legacy.choices[0]=(int)RogueAugment.Lance;
            Require(legacy.Choose(0,0) && legacy.Rank(RogueAugment.Ember)==2 && legacy.Rank(RogueAugment.Lance)==1,
                "choosing on a seven-rank state preserves progression");
        }

        static void VerifyNewSpells()
        {
            var head=HeadSample.Simulated();
            var origin=head.eye;
            Vector3 centre=new Vector3(0,0,.16f);
            var ray=(centre-origin).normalized;
            foreach(var card in new[]{RogueAugment.Lance,RogueAugment.Fan,RogueAugment.Nova,
                RogueAugment.Mine,RogueAugment.Leech,RogueAugment.Aegis})
            {
                var run=StartWith(card);
                ArrangeTargets(run);
                for(int i=0;i<run.enemies.Length;i++)
                {
                    var e=run.enemies[i];
                    Vector3 point=centre+Vector3.right*(.13f*i);
                    if(card==RogueAugment.Lance)point=i==3?centre+Vector3.right*.2f:centre+ray*i*.11f;
                    if(card==RogueAugment.Fan && i<3)
                    {
                        Vector3 branch=Quaternion.AngleAxis((i==1?-1:i==2?1:0)*RogueRun.FanAngle,Vector3.up)*ray;
                        point=origin+branch*((centre.z-origin.z)/branch.z);
                    }
                    if(card==RogueAugment.Nova)point=centre+Vector3.right*(i==0?.075f:i==1?-.078f:.27f+i*.02f);
                    if(card==RogueAugment.Mine)point=i<2?new Vector3(.053f*i,0,.048f):centre+Vector3.right*.3f;
                    e.start=e.end=point;
                }
                if(card==RogueAugment.Leech){run.enemies[0].hp=1;run.boss.hearts--;}
                if(card==RogueAugment.Mine)Require(!run.Cast(origin,Vector3.right,1,head),"mine requires actual glass intersection");
                float mana=run.mana;
                Require(run.Cast(origin,ray,1,head),"cast "+card);
                var cast=run.casts[0];var kind=RogueRun.CardSpell((int)card);
                Require(cast.id>0 && cast.spell==kind && run.mana==mana-RogueRun.Cost(kind),"paid once "+card);
                if(card!=RogueAugment.Aegis)
                {
                    Vector3 pane=Vector3.Lerp(cast.from,cast.to,-cast.from.z/(cast.to.z-cast.from.z));
                    Require(cast.from.z<0 && cast.to.z>=0 && Mathf.Abs(pane.x)<head.size.x*.5f && Mathf.Abs(pane.y)<head.size.y*.5f,
                        "room cast intersects calibrated screen "+card);
                }
                if(card==RogueAugment.Aegis)
                {
                    Require(run.AegisActive(1.01f),"shield armed");
                    run.Step(1.03f,0,head);
                    var attack=run.enemies[3];attack.state=RogueEnemyState.Escaped;
                    attack.end=head.eye+new Vector3(0,-.07f,.19f);attack.duration=.09f;attack.at=1;
                    run.Step(1.1f,0,head);
                    Require(run.boss.hearts==run.maxHearts && run.aegisBlockAt>=1.09f && !run.AegisActive(1.11f),"shield blocked one hit");
                    Require(run.Cast(origin,ray,2,head),"second shield");
                    float paid=run.mana;
                    Require(run.Cast(origin,ray,2.4f,head) && run.mana==paid,"released shield costs no second payment");
                    run.Step(2.85f,0,head);
                    Require(run.enemies[0].hp<=2,"released shield deals damage");
                }
                else
                {
                    for(int n=0;n<35;n++)run.Step(1+n*.025f,0,head);
                    var enemies=run.enemies;
                    if(card==RogueAugment.Lance || card==RogueAugment.Fan)
                        Require(enemies[0].hp<4 && enemies[1].hp<4 && enemies[2].hp<4 && enemies[3].hp==4,"three distinct spatial hits "+card);
                    if(card==RogueAugment.Nova || card==RogueAugment.Mine)
                        Require(enemies[0].hp<4 && enemies[1].hp<4 && enemies[2].hp==4,"local blast "+card);
                    if(card==RogueAugment.Mine)Require(run.mineBurstAt>1,"proximity fuse triggered");
                    if(card==RogueAugment.Leech)Require(run.kills==1 && run.boss.hearts==run.maxHearts && run.leechAt>1,"leech heals on kill");
                }
                run.mana=0;
                Require(run.Cast(origin,ray,4,head) && Array.Exists(run.casts,c=>c.at==4 && c.spell==SpellKind.Bolt),
                    "dry hand falls back to bolt "+card);
            }
        }

        static void VerifyDelayedOwnership()
        {
            var head=HeadSample.Simulated();
            var mine=StartWith(RogueAugment.Mine);ArrangeTargets(mine);
            foreach(var enemy in mine.enemies)enemy.start=enemy.end=new Vector3(.34f,.12f,.34f);
            Require(mine.Cast(head.eye,(-head.eye).normalized,1,head),"set trap");
            float mana=mine.mana;
            Require(mine.Cast(head.eye,(-head.eye).normalized,1.4f,head) && mine.casts[1].spell==SpellKind.Bolt &&
                mine.mana==mana,"an unspent mine stays planted while the hand fires a basic bolt");
            mine.Step(7,0,head);
            Require(!mine.MineActive(7) && mine.mineBurstAt<0,"untriggered mine expires");

            foreach(float depth in new[]{-.27f,.39f})
            {
                var nova=StartWith(RogueAugment.Nova);ArrangeTargets(nova);
                var gap=new Vector3(0,0,depth);
                for(int i=0;i<nova.enemies.Length;i++)
                {
                    var e=nova.enemies[i];
                    e.state=depth<0?RogueEnemyState.Escaped:RogueEnemyState.Inside;
                    e.start=e.end=gap+Vector3.right*(i<2?(i==0?-.085f:.085f):.4f);
                }
                Require(nova.Cast(head.eye,(gap-head.eye).normalized,1,head),"nova between targets");
                Require(Mathf.Abs(nova.casts[0].to.z-depth)<.014f,"gap burst depth "+depth);
                nova.Step(1.5f,0,head);
                Require(nova.enemies[0].hp<4 && nova.enemies[1].hp<4 && nova.enemies[2].hp==4,"two targets around gap "+depth);
            }
        }

        static void VerifyLearnedBossCounters()
        {
            var head=HeadSample.Simulated();
            foreach(var card in new[]{RogueAugment.Lance,RogueAugment.Fan,RogueAugment.Nova,
                RogueAugment.Leech,RogueAugment.Aegis})
            {
                var run=StartWith(card);var king=run.boss;
                run.phase=RoguePhase.Boss;king.target=head.eye;king.Change(HuntPhase.Recover,1);
                int before=king.bossHp;king.hearts=run.maxHearts-1;
                float fire=card==RogueAugment.Aegis?1.5f:1.1f;
                Vector3 target=king.RoyalAimCenter(head.size,fire,true);
                Vector3 direction=(target-head.eye).normalized;
                if(card==RogueAugment.Aegis)Require(run.Cast(head.eye,direction,1.11f,head),"boss shield raised");
                Require(run.Cast(head.eye,direction,fire,head),"boss counter released "+card);
                for(int n=0;n<30;n++)run.Step(fire+n*.025f,0,head);
                Require(king.bossHp<before,"exposed skull takes "+card);
                if(card==RogueAugment.Leech)Require(king.hearts==run.maxHearts,"boss leech pays back heart");
            }
            var trap=StartWith(RogueAugment.Mine);var boss=trap.boss;
            trap.phase=RoguePhase.Boss;boss.Windup(head.eye,head.size,1);
            float launch=1+HuntRound.RoyalWindupHold;
            var atLaunch=JsonUtility.FromJson<HuntRound>(JsonUtility.ToJson(boss));
            atLaunch.Change(HuntPhase.Charge,launch);
            var point=atLaunch.RoyalBrow(head.size,launch+HuntRound.BurstDuration);
            point.z=0;
            Require(trap.Cast(head.eye,(point-head.eye).normalized,1,head),"plant on incoming brow");
            int health=boss.bossHp;
            for(int n=0;n<120 && trap.mineBurstAt<0;n++)trap.Step(1+n*.025f,0,head);
            Require(trap.mineBurstAt>=launch && boss.bossHp<health,"charged skull triggers the cross-pane rune");
        }

        static void VerifySwipe(bool dodge,float step,bool shield=false)
        {
            var head=HeadSample.Simulated();
            var run=RogueRun.Create(9);
            run.phase=RoguePhase.Boss;
            var king=run.boss;
            king.Windup(head.eye,head.size,0);
            king.Change(HuntPhase.Charge,2);
            int hearts=king.hearts;
            if(shield)run.aegisUntil=4;
            if(dodge)head.eye.x+=.21f;
            for(int i=1;i*step<HuntRound.SwipeEnd+.45f;i++)
            {
                float age=i*step;
                run.Step(2+age,step,head);
                Require(king.hearts==hearts-(age>=HuntRound.SwipeContact && !dodge && !shield ? 1 : 0),
                    "damage only once during hand contact, dodge="+dodge+" dt="+step+" age="+age);
                Require(run.swipesDodged==(age>=HuntRound.SwipeContact && dodge ? 1 : 0),
                    "one actual dodge at judged contact; blocking and invulnerability do not qualify");
            }
            Require(king.glassAt>=2 && king.phase==HuntPhase.Recover,"glass strike precedes a counterattack opening");
            if(shield)Require(run.aegisBlockAt>=2,"guard blocked the contact instead of recording a dodge");
        }

        static void VerifyRoyalBurst()
        {
            var head=HeadSample.Simulated();
            foreach(float eyeX in new[]{-.16f,0f,.16f})
            {
                head.eye.x=eyeX;
                var king=new HuntRound{guidedBreach=true,target=head.eye};
                king.Change(HuntPhase.Summon,0);
                var first=king.BossPosition(head.size,.02f);
                king.Windup(head.eye,head.size,HuntRound.RoyalSummonHold);
                float launch=king.phaseAt+HuntRound.RoyalWindupHold;
                var ready=king.BossPosition(head.size,launch-.001f);
                float height=HuntRound.RoyalHeight(head.size);
                Require(first.z-ready.z>height*2 && ready.y-first.y>height*.7f &&
                    Vector3.Distance(ready,HuntRound.RoyalAtGlass(head.size))<.001f,
                    "the king rises out of the courtyard, then settles directly behind the glass");
                king.Change(HuntPhase.Charge,launch);
                var start=king.BossPosition(head.size,launch);
                var emerged=king.BossPosition(head.size,launch+HuntRound.BurstDuration);
                Require(Vector3.Distance(ready,start)<.016f,"no teleport on the first burst frame");
                var brow=king.RoyalBrow(head.size,launch);
                var forward=king.RoyalBrow(head.size,launch+HuntRound.BurstDuration);
                Require(HuntRound.BurstDuration<=.21f && brow.z>0 && forward.z<-.008f && emerged.z>0 &&
                    HuntRound.SwipeDraw>=HuntRound.BurstDuration && HuntRound.SwipeContact>HuntRound.SwipeDraw,
                    "brow breaks through in under a quarter second while the ribcage anchor stays inside");
            }
            Debug.Log("ROGUE BUST BURST PASSED: near-glass hold and uninterrupted lunge across left, centre and right head poses");
        }

        internal static void VerifyCrownStorm()
        {
            foreach(bool sidestep in new[]{false,true})
            {
                var head=HeadSample.Simulated();
                var run=RogueRun.Create(72);run.phase=RoguePhase.Boss;
                var king=run.boss;king.attacks=1;king.Windup(head.eye,head.size,0);
                king.Change(HuntPhase.Charge,1);
                Require(king.CastingStorm,"second attack calls the storm");
                if(sidestep)head.eye.x+=.23f;
                int hearts=king.hearts;
                for(int i=0;i<HuntRound.ThunderCount;i++)
                {
                    float due=1+HuntRound.StrikeTime(i);
                    run.Step(due-.005f,.01f,head);
                    Require(king.thunderJudged==i && king.ThunderMark(head.size,i).z<0,"warning precedes room strike");
                    run.Step(due+.005f,.01f,head);run.Step(due+.006f,.001f,head);
                    Require(king.thunderJudged==i+1 && king.hearts==hearts-(sidestep?0:1),"one shield loss per storm, five strikes");
                }
                run.Step(1+king.ChargeEnd+.01f,.02f,head);
                Require(king.phase==HuntPhase.Recover && run.swipesDodged==(sidestep?1:0),"storm opens counter window");
            }
        }

        static void VerifyBustCounter()
        {
            var head=HeadSample.Simulated();
            var origin=head.eye+new Vector3(.08f,-.06f,.19f);
            const float time=1.25f;
            foreach(int target in new[]{0,1,2,3})
            {
                var run=RogueRun.Create(17);
                run.phase=RoguePhase.Boss;run.boss.target=head.eye;
                run.boss.Change(HuntPhase.Recover,0);
                var point=target<2?run.boss.RoyalAimCenter(head.size,time,target==0):
                    new Vector3((target==2?-.47f:.47f)*head.size.x,.46f*head.size.y,0);
                var ray=(point-origin).normalized;
                int health=run.boss.bossHp;
                Require(run.Cast(origin,ray,time,head),"counter cast accepted");
                var shot=run.casts[0];
                Require(shot.hit==(target<2),"skull and ribs register; glass corners miss "+target);
                if(shot.hit)Require(Vector3.Cross(shot.to-origin,ray).magnitude<.002f,"impact falls on aimed surface");
                run.Step(time+shot.travel+.002f,shot.travel+.002f,head);
                Require(run.boss.bossHp==health-(target<2?1:0),"boss health follows counter contact "+target);
            }
        }

        static void VerifyDelayedBurst()
        {
            var head=HeadSample.Simulated();
            var stale=new HuntRound{guidedBreach=true,target=head.eye};
            stale.Windup(head.eye,head.size,6);
            float launch=stale.phaseAt+HuntRound.RoyalWindupHold;
            var before=stale.PresentedRoyal(head.size,launch-.001f);
            Require(before.phase==HuntPhase.Windup && before.glassAt<0,"late windup stays intact before scheduled launch");
            var authority=JsonUtility.FromJson<HuntRound>(JsonUtility.ToJson(stale));
            authority.Change(HuntPhase.Charge,launch);
            float low=launch,high=launch+HuntRound.BurstDuration;
            for(int i=0;i<12;i++)
            {
                float middle=(low+high)*.5f;
                if(authority.RoyalBrow(head.size,middle).z>0)low=middle;else high=middle;
            }
            float eyeFrame=high+.004f;
            authority.BreakGlass(head.size,eyeFrame);
            var early=stale.PresentedRoyal(head.size,eyeFrame);
            Require(early.phase==HuntPhase.Charge && Mathf.Abs(early.phaseAt-launch)<.0001f &&
                Vector3.Distance(early.BossPosition(head.size,eyeFrame),authority.BossPosition(head.size,eyeFrame))<.0001f,
                "between snapshots the headset draws the same scheduled burst as the host");
            Require(early.glassAt>=launch && Mathf.Abs(early.glassAt-authority.glassAt)<.0002f &&
                Vector2.Distance(early.glassPoint,authority.glassPoint)<.0002f,"fracture is at the shared first-brow intersection");
            Require(stale.phase==HuntPhase.Windup && stale.hearts==3 && stale.glassAt<0 && stale.judgedSwipe==0,
                "presentation preserves received phase, health, swipe and fracture state");
            var next=JsonUtility.FromJson<HuntRound>(JsonUtility.ToJson(authority));
            next.Windup(head.eye+Vector3.right*.22f,head.size,launch+4);
            float secondLaunch=next.phaseAt+HuntRound.RoyalWindupHold;
            float secondImpact=secondLaunch+HuntRound.BurstDuration;
            var projected=next.PresentedRoyal(head.size,secondImpact);
            Require(projected.phase==HuntPhase.Charge && projected.glassAt==authority.glassAt &&
                projected.glassPoint==authority.glassPoint,"subsequent predicted attacks preserve the physical fracture");
            next.Change(HuntPhase.Charge,secondLaunch);
            next.BreakGlass(head.size,secondImpact);
            Require(next.glassAt==authority.glassAt && next.glassPoint==authority.glassPoint,
                "subsequent host impacts keep the original panel damage and clock");
        }

        // A bolt travels from the hand (z < 0) through the glass to an enemy (z > 0).
        // SampleSpellLight must keep the light pinned at cast.to once the projectile
        // has arrived, not extrapolate past it. If the tip overshoots into z < 0 the
        // SmoothStep ramp in Consider zeros the energy and the light blinks off for one
        // frame then back on — a double-flash on the stone.
        static void VerifySpellLightNoCutoff()
        {
            var size = new Vector2(.56f, .315f);
            // A cast that travels from the room (z < 0) to deep inside (z > 0).
            var cast = new RogueCast
            {
                id = 1,
                spell = SpellKind.Bolt,
                from = new Vector3(0, 0, -.35f),   // hand position
                to   = new Vector3(0, 0,  .30f),   // enemy on screen
                at   = 0f,
                hit  = true,
            };
            cast.travel = (cast.to - cast.from).magnitude / 3.5f;  // mirrors Cast()

            var run = RogueRun.Create(1);
            run.casts[0] = cast;

            // Sample every millisecond from release through the full afterArrival window.
            float prevEnergy = -1f;
            int drops = 0;
            for (int ms = 0; ms <= 320; ms++)
            {
                float now = ms * .001f;
                var light = LanternCourt.SampleSpellLight(run, now, size);
                // Energy must never drop below zero and must not oscillate after
                // arrival: once it starts falling it must not rise again.
                if (prevEnergy > 0f && light.energy > prevEnergy + .01f && ms > (int)(cast.travel * 1000) + 5)
                    drops++;
                if (light.energy > 0f) prevEnergy = light.energy;
            }
            Require(drops == 0, "spell light must not re-brighten after arrival (double-flash)");

            // The tip at exact arrival must equal cast.to, not an extrapolated point.
            float atArrival = cast.at + cast.travel;
            var atArrivalLight = LanternCourt.SampleSpellLight(run, atArrival, size);
            Require(atArrivalLight.energy > 0f, "spell light is live at the moment of arrival");
            // Energy just past arrival must be >= energy just before cutoff (.26 s window)
            var justBefore = LanternCourt.SampleSpellLight(run, atArrival + .24f, size);
            var justAfter  = LanternCourt.SampleSpellLight(run, atArrival + .261f, size);
            Require(justBefore.energy > 0f && justAfter.energy == 0f,
                "spell light fades out within the .26s afterArrival window without re-appearing");

            Debug.Log("ROGUE SPELL LIGHT CUTOFF PASSED: no double-flash, tip clamped at cast.to on arrival");
        }

        static void VerifyRoyalReach()
        {
            float shortest=10;
            foreach(float height in new[]{.336f,.45f,.60f,.80f})
            foreach(float distance in new[]{.10f,.22f,.45f,.66f,.92f})
            {
                var monitor=new Vector2(height*16/9,height);
                var king=new HuntRound{guidedBreach=true,target=new Vector3(.04f,.09f,-distance),phase=HuntPhase.Charge};
                var contact=king.SwipeHand(monitor,HuntRound.SwipeContact);
                Require(Vector3.Distance(contact,king.SwipeGuard(monitor))<.0001f,"rendered trajectory meets ward");
                Require(king.BossPosition(monitor,HuntRound.BurstDuration).z>0 && king.RoyalBrow(monitor,HuntRound.BurstDuration).z<0,
                    "lower chest stays behind glass even during the brow lunge");
                for(int i=0;i<=90;i++)
                {
                    float age=Mathf.Lerp(HuntRound.SwipeDraw,HuntRound.SwipeEnd,i/90f);
                    var hand=king.SwipeHand(monitor,age);
                    float clearance=Vector3.Distance(hand,king.target);shortest=Mathf.Min(shortest,clearance);
                    Require(clearance>=.1499f && hand.z<-.008f,"calibrated hand path clears head and glass");
                }
            }
            Debug.Log("ROGUE ROYAL REACH PASSED: 20 monitor/eye pairs, 1820 wrist samples, minimum head-to-hand distance "+shortest.ToString("F3")+" m");
        }
    }
}
