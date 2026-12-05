using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlackGate
{
    public enum RoguePhase { Draft, Wave, Boss, Won, Lost, Opening, Title }
    public enum RogueAugment { Ember, Frost, Chain, Recall, Reservoir, Surge, Ward, Lance, Fan, Nova, Echo, Mine, Leech, Aegis, Glaive }
    public enum SpellKind { Bolt, Ember, Frost, Chain, Recall, Lance, Fan, Nova, Echo, Mine, Leech, Aegis, Glaive }
    public enum RogueKind { Ghost, Pumpkin, Wraith }
    public enum RogueEnemyState { Empty, Inside, Escaped, Returning, Dead }

    [Serializable]
    public sealed class RogueCast
    {
        public int id, branches, fanHits;
        public SpellKind spell;
        public float at, travel;
        public Vector3 from, to, branchA, branchB;
        public bool hit, wardShot;
        public bool hasSeam;
        public int realmBodyCount;
        public float realmAt;
        public Vector3 seam, realmFrom, realmTo;
        [NonSerialized] internal bool realmPending;
        [NonSerialized] internal int roomSlot, roomSeed, archiveSlot, archiveSeed;
        [NonSerialized] internal int[] gatherSeeds;
        [NonSerialized] internal int gatherMask;
        [NonSerialized] internal int primary, generation, secondaryA, generationA, secondaryB, generationB;
        [NonSerialized] internal bool pending;
        [NonSerialized] internal int rayHits;
        [NonSerialized] internal int[] rayGenerations;
        [NonSerialized] internal float[] rayArrivals;
    }

    [Serializable]
    public sealed class RogueEnemy
    {
        public int seed, hp, maxHp;
        public RogueKind kind;
        public RogueEnemyState state;
        public float at, duration, radius, hitAt = -100;
        public Vector3 start, end, via;
        [NonSerialized] internal SpellKind landingSpell;
        [NonSerialized] internal bool repelled, leadLanding;
        public bool Active => state == RogueEnemyState.Inside || state == RogueEnemyState.Escaped;

        // Positions are evaluated against the shared cue clock on both clients.
        public Vector3 Position(float time)
        {
            float f = Mathf.Clamp01((time - at) / Mathf.Max(.01f, duration));
            if (state == RogueEnemyState.Dead || state == RogueEnemyState.Empty) return start;
            if (state == RogueEnemyState.Returning) return ReturnPosition(start, via, end, f);
            // Slower movement in the archive gives the player a clean first shot;
            // the final third of the room flight commits to the stored target.
            Vector3 position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, f));
            float envelope = Mathf.Sin(f * Mathf.PI);
            float angle = f * Mathf.PI * 2 + seed % 47;
            float sway = radius * (kind == RogueKind.Wraith ? 1.45f : .78f);
            position.x += Mathf.Sin(angle) * envelope * sway;
            if (kind == RogueKind.Pumpkin)
                position.y += Mathf.Abs(Mathf.Sin(3*f*Mathf.PI)) * envelope * radius * 1.45f;
            else
                position.y += Mathf.Cos(angle * 1.45f) * envelope * sway * .7f;
            return position;
        }

        // Both clients and the hand's aim guide sample exactly the same path.
        public static Vector3 ReturnPosition(Vector3 start, Vector3 via, Vector3 end, float phase)
        {
            float p = Mathf.SmoothStep(0, 1, phase);
            if (p < .5f)
            {
                float u = p * 2, v = 1 - u;
                Vector3 before = via + Vector3.back * .11f;
                Vector3 separation = Vector3.ClampMagnitude(new Vector3(via.x,via.y,0)*3.5f,.095f);
                Vector3 arc = start + (via - start) * .30f + Vector3.up * .10f + separation;
                return v*v*v*start + 3*v*v*u*arc + 3*v*u*u*before + u*u*u*via;
            }
            float inside = (p - .5f) * 2, rem = 1 - inside;
            // For shallow targets keep the final control point inside the pane.
            Vector3 landingControl = end - Vector3.forward * Mathf.Min(.10f, end.z * .75f);
            return rem*rem*rem*via + 3*rem*rem*inside*(via + Vector3.forward*.11f)
                + 3*rem*inside*inside*landingControl + inside*inside*inside*end;
        }

        internal void Path(RogueEnemyState next, Vector3 from, Vector3 to, float t, float seconds)
        {
            state = next; start = from; end = to; at = t; duration = seconds;
        }
    }

    [Serializable]
    public sealed partial class RogueRun
    {
        public const int BossHealth = 6, MaxCardRank = 3;
        readonly struct Round
        {
            public readonly string name;
            public readonly int count, concurrency, group;
            public readonly float gap;
            public readonly RogueKind[] roster;
            public Round(string name,int count,int concurrency,float gap,int group,params RogueKind[] roster)
            {
                this.name=name; this.count=count; this.concurrency=concurrency;
                this.gap=gap; this.group=group; this.roster=roster;
            }
        }
        const RogueKind Ghost=RogueKind.Ghost, Pumpkin=RogueKind.Pumpkin, Wraith=RogueKind.Wraith;
        static readonly Round[] rounds={
            new Round("Lantern Walk",   5,2,2.60f,3,Ghost,Ghost,Pumpkin),
            new Round("Pumpkin Patch",  6,2,2.45f,3,Pumpkin,Ghost,Pumpkin,Ghost),
            new Round("Veil Crossing",  7,3,2.20f,3,Ghost,Wraith,Ghost,Pumpkin),
            new Round("Twin Lanterns",  8,3,2.17f,2,Ghost,Ghost,Wraith,Pumpkin),
            new Round("Hearthlight",    7,2,2.36f,3,Ghost,Pumpkin,Ghost),
            new Round("Witching Hour",  9,3,2.08f,3,Wraith,Ghost,Ghost,Pumpkin),
            new Round("Harvest March",  9,3,2.10f,3,Pumpkin,Ghost,Pumpkin,Wraith),
            new Round("Spirit Garden",  8,3,2.20f,3,Ghost,Wraith,Ghost,Ghost),
            new Round("Midnight Bells",10,4,2.04f,2,Wraith,Ghost,Pumpkin,Ghost),
            new Round("Royal Procession",11,4,1.99f,3,Pumpkin,Ghost,Wraith,Ghost)
        };
        public static int WaveCount => rounds.Length;
        public static int EnemiesInRound(int number) => rounds[number-1].count;
        public string RoundName => wave>=1 && wave<=WaveCount ? rounds[wave-1].name : "";
        public int LanternTier => wave>=10?3:wave>=7?2:wave>=4?1:0;
        public RoguePhase phase;
        public int seed, wave, waveKills, waveGoal, kills, maxHearts = 4;
        public int roomReturns, swipesDodged;
        public int MonstersDefeated => kills+(phase==RoguePhase.Won ? 1 : 0);
        public float mana = 65, maxMana = 65, dryAt = -100, recallAt = -100, phaseAt;
        public SpellKind spell;
        public int[] choices = new int[3], ranks = new int[CardCount];
        public int pickedSlot = -1;
        public HuntRound boss = new HuntRound { hearts = 4, bossHp = BossHealth, guidedBreach = true };
        public RogueEnemy[] enemies = new RogueEnemy[4];
        // At the .32s firing interval this keeps over two seconds of shared
        // effects, including a complete Nova transport and its landing wave.
        public RogueCast[] casts = new RogueCast[7];
        public bool RecallUnlocked => Rank(RogueAugment.Recall) > 0;
        public bool Over => phase == RoguePhase.Won || phase == RoguePhase.Lost;

        // Only the host rolls new choices and decides hits; serialized fields
        // contain every pose and arrival time needed by a joining headset.
        [NonSerialized] System.Random random;
        [NonSerialized] int spawned, identity, castId, scoutId;
        [NonSerialized] float nextSpawn, nextCast;

        readonly struct Card
        {
            public readonly string name, description;
            public readonly SpellKind spell;
            public readonly int cost;
            public Card(string name,string description,SpellKind spell=SpellKind.Bolt,int cost=0)
            { this.name=name; this.description=description; this.spell=spell; this.cost=cost; }
        }

        // The first seven indices are also the card IDs in earlier network snapshots.
        static readonly Card[] cards = {
            new Card("Cinder Bloom","Hit inside. Burn foes outside.",SpellKind.Ember,9),
            new Card("Rime Needle","Hit inside. Freeze a room foe.",SpellKind.Frost,7),
            new Card("Chain Lightning","Chain hits across the glass.",SpellKind.Chain,12),
            new Card("Gravity Well","Pull escaped enemies back through the glass.",SpellKind.Recall,24),
            new Card("Mana Spring","+20 max mana. Recharge faster."),
            new Card("Overcharge","Add one damage to direct hits."),
            new Card("Moon Ward","Gain a heart container and mend two hearts."),
            new Card("Wraith Lance","Hook a foe through the glass.",SpellKind.Lance,10),
            new Card("Witchfire Fan","Sweep room foes to the glass.",SpellKind.Fan,12),
            new Card("Hollow Nova","Pull foes inside, then burst.",SpellKind.Nova,15),
            new Card("Soul Bombs","Pinch a bomb. Throw to blast.",SpellKind.Echo,10),
            new Card("Lantern Mine","Set a trap. Pinch to detonate.",SpellKind.Mine,14),
            new Card("Soul Siphon","Drain life. Room kills arc inside.",SpellKind.Leech,12),
            new Card("Mirror Aegis","Block outside. Reflect inside.",SpellKind.Aegis,11),
            new Card("Moon Glaive","Cast a blade. Catch for mana.",SpellKind.Glaive,12)
        };
        public static int CardCount => cards.Length; // serialized ID span, including retired Gravity Well
        public static int DraftCount => CardCount-1;
        public static bool IsDraftCard(int id) => (uint)id<(uint)CardCount && id!=(int)RogueAugment.Recall;
        public int OfferedCard(int slot)
        {
            int id=choices[slot];
            if(id!=(int)RogueAugment.Recall)return id;
            // Older snapshots can hold this retired offer. Both peers show and equip
            // the first distinct active spell without advancing the run's random stream.
            for(int i=0;i<CardCount;i++)
                if(IsCastCard(i) && Array.IndexOf(choices,i)<0) return i;
            return -1;
        }
        // The selection seals and the wisps which become them have the same ink.
        static readonly Color32[] cardInks = {
            new Color32(255,154,100,255), new Color32(143,230,245,255), new Color32(243,206,107,255),
            new Color32(190,156,255,255), new Color32(105,231,206,255), new Color32(246,163,208,255),
            new Color32(198,232,145,255), new Color32(116,245,197,255), new Color32(255,166,75,255),
            new Color32(255,131,192,255), new Color32(180,155,255,255), new Color32(255,208,98,255),
            new Color32(254,95,125,255), new Color32(144,217,255,255), new Color32(132,246,214,255)
        };
        public static Color CardInk(RogueAugment card) => cardInks[(int)card];
        public static string CardName(int card) => cards[card].name;
        public static string CardDescription(int card) => cards[card].description;
        public static SpellKind CardSpell(int card) => cards[card].spell;
        public static bool IsCastCard(int card) => CardSpell(card)!=SpellKind.Bolt && CardSpell(card)!=SpellKind.Recall;
        static int CardForSpell(SpellKind kind)
        {
            if(kind!=SpellKind.Bolt)
                for(int i=0;i<cards.Length;i++) if(cards[i].spell==kind)return i;
            return -1;
        }
        public static string SpellName(SpellKind kind)
        {
            int id=CardForSpell(kind);
            return id<0?"Palm Bolt":cards[id].name;
        }
        public static int Cost(SpellKind kind)
        {
            int id=CardForSpell(kind);
            return id<0?0:cards[id].cost;
        }
        public int Rank(RogueAugment card) => ranks!=null && (uint)card<(uint)ranks.Length ? ranks[(int)card] : 0;
        public int RankOfSpell(SpellKind kind) => Rank((RogueAugment)CardForSpell(kind));

        int NextLearned(int direction)
        {
            int current=CardForSpell(spell), step=direction<0?-1:1;
            for(int i=1;i<=CardCount;i++)
            {
                int id=(current+i*step+CardCount*2)%CardCount;
                if(id!=current && IsCastCard(id) && Rank((RogueAugment)id)>0)return id;
            }
            return -1;
        }
        public bool HasOtherSpell => NextLearned(1)>=0;
        public bool CycleSpell(int direction=1)
        {
            if(direction==0 || (phase!=RoguePhase.Wave && phase!=RoguePhase.Boss))return false;
            int next=NextLearned(direction);
            if(next<0)return false;
            DropSoulBomb(bombSampleAt);
            spell=CardSpell(next);
            return true;
        }

        public static RogueRun Create(int seed)
        {
            var run = new RogueRun { seed = seed, random = new System.Random(seed) };
            for (int i = 0; i < run.enemies.Length; i++) run.enemies[i] = new RogueEnemy();
            for (int i = 0; i < run.casts.Length; i++) run.casts[i] = new RogueCast();
            run.Draft(0);
            return run;
        }

        float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
        public static bool MovesBetweenRealms(int card)
        {
            var spell=CardSpell(card);
            return spell==SpellKind.Lance || spell==SpellKind.Nova || spell==SpellKind.Echo || spell==SpellKind.Aegis || spell==SpellKind.Glaive;
        }
        void Draft(float t)
        {
            phase = RoguePhase.Draft; phaseAt = t;
            // Open on three playable abilities. Later offers can include one passive.
            int[] pool = new int[CardCount];
            int valid = 0;
            for (int i = 0; i < CardCount; i++)
            {
                if(wave==0 && CardSpell(i)==SpellKind.Bolt)continue;
                if(!IsDraftCard(i) || Rank((RogueAugment)i)>=MaxCardRank)continue;
                pool[valid++]=i;
            }
            for (int i = valid - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int old = pool[i]; pool[i] = pool[j]; pool[j] = old;
            }
            // Keep the shuffle order unless the entire opening hand lacks a way to
            // physically return a creature or its attack through the monitor.
            if(wave==0 && !MovesBetweenRealms(pool[0]) && !MovesBetweenRealms(pool[1]) && !MovesBetweenRealms(pool[2]))
            {
                int source=Array.FindIndex(pool,3,valid-3,MovesBetweenRealms);
                if(source>=0)
                {
                    int slot=random.Next(choices.Length);
                    (pool[slot],pool[source])=(pool[source],pool[slot]);
                }
            }
            bool hasPassive=false;
            int offered=0;
            for(int i=0;offered<choices.Length && i<valid;i++)
            {
                bool passive=CardSpell(pool[i])==SpellKind.Bolt;
                if(passive && hasPassive)continue;
                choices[offered++]=pool[i];
                hasPassive|=passive;
            }
            // Always leave a path to a new colour, alongside repeat or passive offers.
            bool FreshActive(int id)=>IsCastCard(id) && Rank((RogueAugment)id)==0;
            if(!Array.Exists(choices,FreshActive))
                for(int i=0;i<valid;i++)
                    if(FreshActive(pool[i])){choices[choices.Length-1]=pool[i];break;}
        }

        public bool Choose(int slot, float t)
        {
            if (phase != RoguePhase.Draft || slot < 0 || slot >= choices.Length) return false;
            var card = (RogueAugment)OfferedCard(slot);
            if((uint)card>=(uint)CardCount || Rank(card)>=MaxCardRank || wave>=WaveCount)return false;
            choices[slot]=(int)card;
            pickedSlot=slot;
            if(ranks==null || ranks.Length<CardCount)Array.Resize(ref ranks,CardCount);
            ranks[(int)card]++;
            if (IsCastCard((int)card)) spell = CardSpell((int)card);
            if (card == RogueAugment.Reservoir) maxMana += 20;
            if (card == RogueAugment.Ward) { maxHearts++; boss.hearts = Mathf.Min(maxHearts, boss.hearts + 2); }
            mana = Mathf.Min(maxMana, mana + 16 + (card == RogueAugment.Reservoir ? 20 : 0));
            wave++; waveKills = 0; waveGoal = EnemiesInRound(wave);
            if(wave==5 || wave==8)
            {
                boss.hearts=Mathf.Min(maxHearts,boss.hearts+1);
                mana=maxMana;
            }
            spawned = 0; nextSpawn = t + .28f; phaseAt = t; phase = RoguePhase.Wave;
            nextCast = t + .14f;
            return true;
        }

        void Spawn(RogueEnemy e, float t, HeadSample head)
        {
            e.repelled=e.leadLanding=false;
            e.landingSpell=SpellKind.Bolt;
            bool scout=spawned==0;
            var round=rounds[wave-1];
            int lane = scout ? ((seed^wave)&1)*2 : round.group==2 ? (spawned%2)*2 : spawned%3;
            float nx = (lane - 1) * .26f + Range(-.08f, .08f);
            float ny = Range(-.25f, .28f);
            Vector3 aperture = new Vector3(nx * head.size.x, ny * head.size.y, 0);
            float depth = Range(.24f, .42f);
            Vector3 entry = aperture + (aperture - head.eye) * (depth / Mathf.Max(.25f, -head.eye.z));
            entry.z = depth;
            e.seed = ++identity + (seed & 0x3fffff);
            e.kind = round.roster[(spawned+(seed&255))%round.roster.Length];
            bool armored=wave>=6 && wave!=8 && !scout && spawned%4==2;
            e.maxHp = (e.kind==RogueKind.Pumpkin?2:1)+(armored?1:0);
            e.hp = e.maxHp;
            e.radius = Mathf.Clamp(head.size.y * (e.kind == RogueKind.Pumpkin ? .15f : .125f), .027f, .085f);
            e.hitAt = -100;
            float approach = e.kind == RogueKind.Wraith ? 3.15f : e.kind == RogueKind.Pumpkin ? 5.2f : 4.4f;
            if (e.kind==RogueKind.Wraith && wave>=6 && spawned%2==0) approach=2.15f;
            if(scout)scoutId=e.seed;
            float flight=scout ? 1.05f : Mathf.Max(1.9f,approach+Range(0,.75f)-.06f*(wave-1));
            e.Path(RogueEnemyState.Inside, entry, aperture, t, flight);
            spawned++;
            float gap=round.gap+Range(-.12f,.12f);
            if(spawned%round.group==0)gap+=.52f;
            else if(round.group==2)gap*=.65f;
            nextSpawn=t+(scout?.82f:gap);
        }

        static bool WithinGlass(Vector3 point, Vector2 size)
        {
            return Mathf.Abs(point.x) <= size.x * .5f && Mathf.Abs(point.y) <= size.y * .5f;
        }

        internal static bool GlassRay(Vector3 origin, Vector3 dir, Vector2 size, out Vector3 hit)
        {
            hit = default;
            if (dir.z <= .0001f || origin.z > .0001f) return false;
            hit = origin - dir * (origin.z / dir.z);
            return WithinGlass(hit, size);
        }

        internal static bool CrossesGlass(Vector3 from, Vector3 to, Vector2 size)
        {
            if ((from.z <= 0) == (to.z <= 0)) return true;
            float a = -from.z / (to.z - from.z);
            return WithinGlass(Vector3.LerpUnclamped(from, to, a), size);
        }

        // Returns the first creature struck by a ray, including a little extra
        // width for hand jitter. A shot outside the rectangular aperture never
        // reaches a monster on the other side.
        internal int Aim(Vector3 from, Vector3 dir, float t, Vector2 size, out Vector3 point)
        {
            float nearest = float.PositiveInfinity;
            int selected = -1;
            point = from + dir * 1.55f;
            if (!CrossesGlass(from, point, size))
                point = from + dir * Mathf.Max(0, -from.z / dir.z - .008f);
            bool king=phase==RoguePhase.Boss;
            int count=king?2:enemies.Length;
            for (int i = 0; i < count; i++)
            {
                if (!king && !enemies[i].Active) continue;
                Vector3 p=king?boss.RoyalAimCenter(size,t,i==0):enemies[i].Position(t);
                float d = Vector3.Dot(p - from, dir);
                float margin=king?HuntRound.RoyalScale(size)*(i==0?.32f:.36f)+Mathf.Clamp(d*.019f,.004f,.018f)
                    :enemies[i].radius+Mathf.Clamp(d*.047f,.008f,.05f);
                float chord=margin*margin-(from+dir*d-p).sqrMagnitude;
                if(chord<0 || d<-.008f || d>3.2f)continue;
                var strike=p;
                if(king)
                {
                    d=Mathf.Max(0,d-Mathf.Sqrt(chord));
                    strike=from+d*dir;
                }
                if(d>=nearest || !CrossesGlass(from,from+dir*d,size) || !CrossesGlass(from,p,size))continue;
                nearest=d;selected=king?-2:i;point=strike;
            }
            return selected;
        }

        void Branch(RogueCast bolt, int primary, float t, Vector2 size)
        {
            int chain = ranks[(int)RogueAugment.Chain], fire = ranks[(int)RogueAugment.Ember];
            if (chain + fire == 0) return;
            int limit = chain > 0 ? 2 : 1;
            float range = chain > 0 ? .39f + .06f*chain : .16f + .04f*fire;
            Vector3 last = bolt.to;
            for (int b = 0; b < limit; b++)
            {
                float closest = range * range;
                int candidate = -1;
                for (int i = 0; i < enemies.Length; i++)
                {
                    if (!enemies[i].Active || i == primary || i == bolt.secondaryA) continue;
                    Vector3 p = enemies[i].Position(t);
                    float d = (p-last).sqrMagnitude;
                    if (d < closest && CrossesGlass(last,p,size)) { closest = d; candidate = i; }
                }
                if (candidate < 0) break;
                last = enemies[candidate].Position(t);
                if (b == 0) { bolt.secondaryA = candidate; bolt.generationA = enemies[candidate].seed; bolt.branchA = last; }
                else { bolt.secondaryB = candidate; bolt.generationB = enemies[candidate].seed; bolt.branchB = last; }
                bolt.branches++;
            }
        }

        public bool Cast(Vector3 origin, Vector3 direction, float t, HeadSample head)
        {
            if (spell==SpellKind.Echo || (phase != RoguePhase.Wave && phase != RoguePhase.Boss) || t < nextCast || direction.sqrMagnitude < .00001f) return false;
            direction.Normalize();
            var active = spell;
            if (active==SpellKind.Glaive && GlaiveInFlight(t)) return false;
            bool launchWard = active == SpellKind.Aegis && AegisActive(t);
            if (active == SpellKind.Mine && (MinePlaced(t) || t-mineBurstAt<.45f)) active = SpellKind.Bolt;
            if (!launchWard && mana < Cost(active)) { active = SpellKind.Bolt; dryAt = t; }
            Vector3 mineSite = default;
            if (active==SpellKind.Glaive) return ThrowGlaive(origin,direction,t,head);
            if (active == SpellKind.Mine && !GlassRay(origin,direction,head.size,out mineSite)) return false;
            if (!launchWard) mana -= Cost(active);
            nextCast = t + .32f;
            int target = Aim(origin, direction, t, head.size, out var point);
            var bolt = casts[castId % casts.Length];
            bolt.id = ++castId; bolt.at = t; bolt.from = origin; bolt.spell = active;
            bolt.rayHits = 0; bolt.wardShot = launchWard;
            bolt.hit = target >= 0 || target == -2 && boss.phase == HuntPhase.Recover;
            bolt.pending = bolt.hit; bolt.primary = target; bolt.to = point;
            bolt.branches = 0; bolt.secondaryA = -1; bolt.secondaryB = -1;
            bolt.travel = Mathf.Clamp((point-origin).magnitude / 3.5f, .065f, .38f);
            if (target >= 0)
            {
                bolt.generation = enemies[target].seed;
                // Slower shots lead a moving creature. The whole streak uses
                // precisely the same two world points on both displays.
                Vector3 led = enemies[target].Position(t + bolt.travel);
                if (CrossesGlass(origin,led,head.size)) bolt.to = led;
                if (Elemental(active)) Branch(bolt, target, t, head.size);
            }
            PrepareSpell(bolt,direction,t,head.size,mineSite);
            PrepareRealm(bolt,direction,t,head.size);
            return true;
        }

        bool Hit(int slot, int generation, int damage, bool frost, float t)
        {
            if (slot < 0) return false;
            var e = enemies[slot];
            if (!e.Active || e.seed != generation) return false;
            var p = e.Position(t);
            e.hitAt = t; e.hp = Mathf.Max(0,e.hp-damage);
            if (e.hp == 0)
            {
                e.Path(RogueEnemyState.Dead,p,p,t,.46f);
                waveKills++; kills++;
                mana = Mathf.Min(maxMana,mana+2+LanternTier);
                return true;
            }
            else if (frost)
            {
                float resume=Mathf.Max(t,e.at);
                e.Path(e.state,p,e.end,resume,Mathf.Max(.1f,e.at+e.duration-resume)+.7f*Rank(RogueAugment.Frost));
            }
            return false;
        }

        void Resolve(float t, Vector2 size)
        {
            foreach (var c in casts)
            {
                if (Over) break;
                if (c.realmPending && t>=c.realmAt) ResolveRealm(c,t,size);
                if (c.rayHits!=0) ResolveRays(c,t);
                if (!c.pending || t < c.at+c.travel) continue;
                c.pending = false;
                int damage = Damage(c.spell);
                if (c.spell == SpellKind.Nova)
                {
                    // With real cargo, the detonation travels with it; its
                    // single archive explosion is evaluated when the lead lands.
                    if(c.realmBodyCount==0)AreaContact(c.to,NovaRadius,damage,t,size);
                    continue;
                }
                DirectContact(c,damage,t,size);
                bool frost = Elemental(c.spell) && Rank(RogueAugment.Frost)>0;
                Hit(c.secondaryA,c.generationA,1,frost,t);
                Hit(c.secondaryB,c.generationB,1,frost,t);
            }
            if (phase == RoguePhase.Wave) CheckMine(t,size);
            ResolveDischarges(t,size);
        }

        public bool Recall(float t, HeadSample head)
        {
            if (!RecallUnlocked || phase != RoguePhase.Wave || t-recallAt < 1.2f) return false;
            int eligible=0;
            foreach (var e in enemies) if (e.state==RogueEnemyState.Escaped && e.Position(t).z < -.015f) eligible++;
            if (eligible==0) return false;
            int cost=Cost(SpellKind.Recall);
            if (mana < cost) { dryAt=t; return false; }
            mana-=cost; recallAt=t;
            int order=0;
            float ringRadius=eligible==1 ? 0 : Mathf.Min(head.size.x,head.size.y)*.11f;
            float turn=Range(0,2*Mathf.PI);
            foreach (var e in enemies)
            {
                if (e.state!=RogueEnemyState.Escaped) continue;
                Vector3 p=e.Position(t);
                if (p.z >= -.015f) continue;
                var destination = new Vector3(Range(-.24f,.24f)*head.size.x,Range(-.19f,.19f)*head.size.y,Range(.21f,.38f));
                // Leave a body-width gap for simultaneous arrivals. Each crown
                // meets its own point in the portal and the tail follows.
                float angle=turn+order*(2*Mathf.PI/eligible);
                e.via=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*ringRadius;
                e.Path(RogueEnemyState.Returning,p,destination,t,1.05f+order*.16f);
                order++;
            }
            return true;
        }

        void Hurt(float t,HeadSample head,Vector3 attacker)
        {
            if (t-boss.hurtAt<1.0f) return;
            if (AegisActive(t))
            {
                aegisUntil=t;
                aegisBlockAt=t;
                ReflectBlock(t,head,attacker);
                return;
            }
            boss.hurtAt=t;
            if (--boss.hearts<=0) { DropSoulBomb(t); boss.Change(HuntPhase.Lost,t); phase=RoguePhase.Lost; phaseAt=t; }
        }

        void Wave(float t, HeadSample head)
        {
            for(int slot=0;slot<enemies.Length;slot++)
            {
                var e=enemies[slot];
                if (e.state==RogueEnemyState.Dead && t-e.at>=e.duration) e.state=RogueEnemyState.Empty;
                if (e.state==RogueEnemyState.Empty)
                {
                    if(slot<rounds[wave-1].concurrency && spawned<waveGoal && t>=nextSpawn) Spawn(e,t,head);
                    continue;
                }
                if (t-e.at<e.duration || e.state==RogueEnemyState.Dead) continue;
                Vector3 p=e.end;
                switch (e.state)
                {
                    case RogueEnemyState.Inside:
                        if(e.seed==scoutId)
                        {
                            // Let the player see a single body cross before the two sides
                            // are occupied. The first pass goes wide of the player's head.
                            scoutId=0;
                            var flank=new Vector3(Mathf.Sign(p.x)*Mathf.Clamp(head.size.x*.47f,.18f,.34f),
                                head.size.y*.12f,-Mathf.Clamp(-head.eye.z*.32f,.10f,.24f));
                            e.Path(RogueEnemyState.Escaped,p,flank,t,1.45f);
                            break;
                        }
                        Vector3 target = head.eye + Vector3.down * .07f;
                        // Do not move a mesh into the headset: stop in front of
                        // the position committed to at the breach.
                        target.z += Mathf.Clamp(-head.eye.z*.32f,.15f,.25f);
                        e.Path(RogueEnemyState.Escaped,p,target,t,e.kind==RogueKind.Wraith?2.5f:3.2f);
                        break;
                    case RogueEnemyState.Escaped:
                        Vector2 delta = new Vector2(head.eye.x-p.x,head.eye.y-.07f-p.y);
                        if (!e.repelled && delta.magnitude < .105f+e.radius*.3f) Hurt(t,head,p);
                        e.repelled=false;
                        if (Over) return;
                        // Circle the player and telegraph the next approach.
                        // A miss buys time without silently removing the enemy.
                        var next=head.eye + new Vector3(Range(-.075f,.075f),Range(-.12f,-.035f),.22f);
                        e.Path(RogueEnemyState.Escaped,p,next,t,Range(2.45f,3.15f));
                        break;
                    case RogueEnemyState.Returning:
                        var aperture=new Vector3(p.x*.65f,p.y*.65f,0);
                        e.Path(RogueEnemyState.Inside,p,aperture,t,4.8f);
                        roomReturns++;
                        LandInArchive(e,p,t,head.size);
                        break;
                }
            }
            if (waveKills != waveGoal) return;
            foreach (var e in enemies) if (e.state != RogueEnemyState.Empty) return;
            mineSetAt=-100; aegisUntil=-100;
            seamWard.id=seamMine.id=0;
            seamWard.realmPending=seamMine.realmPending=false;
            // A last shot fired during the death dissolve belongs to this wave.
            // In particular a delayed area cast must not burst on the next spawn.
            foreach(var c in casts)
            {
                c.pending=false; c.realmPending=false; c.rayHits=0; c.id=0;
            }
            ResetSoulBombs(t);
            ResetGlaive();
            if (wave<WaveCount) Draft(t);
            else BeginRoyalEncounter(t,head);
        }

        public void BeginRoyalEncounter(float t,HeadSample head)
        {
            ResetSoulBombs(t);
            ResetGlaive();
            wave=WaveCount;
            phase=RoguePhase.Boss;
            phaseAt=t;
            boss.target=head.eye;
            boss.Change(HuntPhase.Summon,t);
        }

        void Boss(float t, HeadSample head)
        {
            float age=t-boss.phaseAt;
            switch (boss.phase)
            {
                case HuntPhase.Summon:
                    if (age>=HuntRound.RoyalSummonHold) boss.Windup(head.eye,head.size,t);
                    break;
                case HuntPhase.Windup:
                    if(age<HuntRound.RoyalWindupHold)break;
                    boss.Change(HuntPhase.Charge,boss.phaseAt+HuntRound.RoyalWindupHold);
                    age=t-boss.phaseAt;
                    goto case HuntPhase.Charge;
                case HuntPhase.Charge:
                    if (boss.glassAt<0 && boss.RoyalBrow(head.size,t).z<=0)
                        boss.BreakGlass(head.size,t);
                    CheckMine(t,head.size);
                    if (Over) return;
                    if(boss.CastingStorm)
                    {
                        while(boss.thunderJudged<HuntRound.ThunderCount && age>=HuntRound.StrikeTime(boss.thunderJudged))
                        {
                            int strike=boss.thunderJudged++;
                            if(boss.judgedSwipe!=boss.attacks && boss.InThunderLane(head.size,strike,head.eye))
                            {
                                boss.judgedSwipe=boss.attacks;
                                Hurt(t,head,boss.ThunderMark(head.size,strike));
                                if(Over)return;
                            }
                        }
                        if(boss.thunderJudged==HuntRound.ThunderCount && boss.judgedSwipe!=boss.attacks)
                        { boss.judgedSwipe=boss.attacks; swipesDodged++; }
                    }
                    else if(age >= HuntRound.SwipeContact && boss.judgedSwipe != boss.attacks)
                    {
                        boss.judgedSwipe=boss.attacks;
                        Vector3 ward=head.eye+(boss.SwipeGuard(head.size)-boss.target);
                        Vector3 fist=boss.SwipeHand(head.size,HuntRound.SwipeContact);
                        if(Vector3.Distance(ward,fist)<.108f)Hurt(t,head,fist);
                        else swipesDodged++;
                    }
                    if (!Over && age>=boss.ChargeEnd) boss.Change(HuntPhase.Recover,t);
                    break;
                case HuntPhase.Recover:
                    if (age>=2.15f) boss.Windup(head.eye,head.size,t);
                    break;
            }
        }

        public void Step(float t, float dt, HeadSample head)
        {
            if(HoldingSoulBomb && (!SoulBombsActive || head==null || !head.tracked)) DropSoulBomb(t);
            if (head==null || (phase!=RoguePhase.Wave && phase!=RoguePhase.Boss)) return;
            mana=Mathf.Min(maxMana,mana+Mathf.Max(0,dt)*(6+2*ranks[(int)RogueAugment.Reservoir]));
            AdvanceSoulBombs(t,head.size);
            if(Over)return;
            AdvanceGlaive(t,head);
            if(Over)return;
            Resolve(t,head.size);
            if (phase==RoguePhase.Wave) Wave(t,head);
            else if (phase==RoguePhase.Boss) Boss(t,head);
        }
    }

    public partial class BlackGateGame
    {
        readonly RogueRun[] roguePayload = new RogueRun[1];
        int rogueLastCast, rogueLastPick, rogueLastSwitch, rogueTestSequence;
        bool resumeRogueInput, gripWasLive;
        int rogueLastGrip, carriedGrip;
        float lastMenuPinchAt=float.NegativeInfinity;
        public bool RogueMenuPointer => head!=null && head.tracked && (head.fingerValid || head.handValid);
        public bool RogueMenuPressed => Time.unscaledTime-lastMenuPinchAt<.85f;
        public int RogueAimedCard { get; private set; } = -1;
        public RogueRun Rogue => s!=null && s.cue==Cue.RogueRun ? roguePayload[0] : null;

        public void OpenRogueRun()
        {
            if (!CanOpenGhostPortal) return;
            int seed = Arg("-gate-rogue-test") ? RogueTestSeed(rogueTestSequence++) : UnityEngine.Random.Range(1,int.MaxValue);
            ghostAutoStart=false;
            Begin(Cue.RogueRun,-1);
            roguePayload[0]=Arg("-gate-soul-bombs") ? OpeningFor(RogueAugment.Echo) : RogueRun.Create(seed);
            if (RoyalPreview)
                roguePayload[0].BeginRoyalEncounter(s.cueTime,head);
            else if (!rehearsal || Arg("-gate-title-review"))
                roguePayload[0].ShowTitle(s.cueTime);
            RecordRogueInput();
            gripWasLive=live;
            lastMenuPinchAt=float.NegativeInfinity;
            resumeRogueInput=false;
            RogueAimedCard=-1;
        }

        void RecordRogueInput()
        {
            rogueLastCast=head.castSerial;
            rogueLastPick=head.selectSerial;
            rogueLastSwitch=head.spellSwitchSerial;
            rogueLastGrip=head.gripSequence;
        }

        void ResetRogueInput()
        {
            if (Rogue!=null && Rogue.HoldingSoulBomb) Rogue.DropSoulBomb(s.cueTime);
            resumeRogueInput=true;
            RogueAimedCard=-1;
            if (Rogue!=null && Rogue.phase==RoguePhase.Title)
                Rogue.titleReady=Rogue.titleFocus=false;
        }

        public bool PickRogueCard(int slot)
        {
            var run=Rogue;
            if (run==null || Frozen || !run.Choose(slot,s.cueTime)) return false;
            RogueAimedCard=-1;
            s.Touch();
            return true;
        }

        public bool RetryRogueRun()
        {
            var run=Rogue;
            if (run==null || Frozen || !run.Over || s.cueTime-run.phaseAt<1f) return false;
            s.EndCue();
            OpenRogueRun();
            return true;
        }

        bool RogueMouseRay(out Vector3 from, out Vector3 dir)
        {
            from=dir=Vector3.zero;
            var mouse=Mouse.current;
            var cam=roomView ? roomCam : pcCam;
            if (mouse==null || !cam) return false;
            var pixel=mouse.position.ReadValue();
            if (pixel.x<0 || pixel.y<0 || pixel.x>Screen.width || pixel.y>Screen.height) return false;
            var ray=cam.ScreenPointToRay(pixel);
            from=gate.frame.InverseTransformPoint(ray.origin);
            dir=gate.frame.InverseTransformDirection(ray.direction).normalized;
            return true;
        }

        void AimRogueCard(bool selecting)
        {
            if (live)
            {
                RogueAimedCard=RogueDraft.Selection(head,selecting);
                return;
            }
            RogueAimedCard=-1;
            bool valid=head.fingerValid || head.handValid;
            Vector3 from=head.fingerValid ? head.finger : head.hand;
            Vector3 dir=head.fingerValid ? head.fingerForward : head.handForward;
            if (selecting && head.selectRayValid)
            { from=head.selectOrigin; dir=head.selectDirection; valid=true; }
            else if (!live && !simAimSet) valid=RogueMouseRay(out from,out dir);
            if (!valid) return;
            if (live || roomView)
                RogueAimedCard=RogueDraft.Hit(from,dir,head.size);
            else if (RogueRun.GlassRay(from,dir,head.size,out var p))
                RogueAimedCard=ui.RogueCardAt(new Vector2(.5f+p.x/head.size.x,.5f-p.y/head.size.y));
        }

        void TickRogueTitle(RogueRun run,float t,bool pick,bool ignore)
        {
            // Ignore input captured during survey, initialization, or a reconnect.
            bool prepared=stage.RogueArenaReady && stage.RogueTitlePlaqueVisible
                && (!live || (head.reportsArenaReady && head.readyArenaSeed==run.seed));
            bool armed=prepared && run.titleReady && !ignore;
            run.titleReady=prepared;
            var mouse=Mouse.current;
            bool hover=RogueMouseRay(out var origin,out var direction) && RogueOpening.StartHit(origin,direction,head.size);
            bool click=hover && mouse!=null && mouse.leftButton.wasPressedThisFrame;
            bool handHover=live && RogueOpening.StartFocus(head,false);
            bool pinched=live && pick && RogueOpening.StartFocus(head,true);
            run.titleFocus=prepared && (handHover || hover);
            if (armed && (click || pinched || Press(Key.Space)) && run.StartFromTitle(t)) s.Touch();
        }

        bool MouseBombRay(RogueRun run, float t, out Vector3 palm, out Vector3 direction)
        {
            palm=head.palmValid ? head.palm : head.hand;
            direction=Vector3.zero;
            if (simAimSet) { direction=(simAim-palm).normalized; return true; }
            if (!RogueMouseRay(out var eye,out var ray)) return false;
            Vector2 pixel=Mouse.current.position.ReadValue();
            palm.x+=(pixel.x/Screen.width-.5f)*head.size.x*.35f;
            palm.y+=(pixel.y/Screen.height-.5f)*head.size.y*.35f;
            int hit=run.Aim(eye,ray,t,head.size,out var point);
            if (hit==-1 && RogueRun.GlassRay(eye,ray,head.size,out var glass)) point=glass;
            direction=(point-palm).normalized;
            return true;
        }

        bool PickPreviewBomb(RogueRun run,float t)
        {
            if (!RogueMouseRay(out var eye,out var ray) || run.soulBombs==null) return false;
            Vector3 palm=head.palmValid ? head.palm : head.hand;
            Vector3 target=default;
            float best=float.PositiveInfinity;
            for (int i=0; i<run.soulBombs.Length; i++)
            {
                if (run.soulBombs[i].phase!=SoulBombPhase.Orbit) continue;
                Vector3 pos=run.SoulBombPosition(i,t,head);
                float distance=Vector3.Dot(pos-eye,ray);
                float error=roomView ? (eye+distance*ray-pos).sqrMagnitude : (palm-pos).sqrMagnitude;
                if ((roomView && (distance<=0 || error>.070f*.070f)) || error>=best) continue;
                best=error;
                target=pos;
            }
            return best<float.PositiveInfinity && run.TryGrabSoulBomb(palm,target-palm,t,head);
        }

        bool HandleSoulBomb(RogueRun run,float t,bool newPress)
        {
            var mouse=Mouse.current;
            bool useHand=live || rehearsal && simAimSet && head.gripSequence!=0;
            if (run.HoldingSoulBomb)
            {
                if (useHand)
                {
                    if (head.gripSequence!=carriedGrip || head.gripPhase==GripPhase.Lost ||
                        head.gripPhase==GripPhase.None) run.DropSoulBomb(t);
                    else if (head.gripPhase==GripPhase.Released)
                        run.ReleaseSoulBomb(head.gripPalm,head.gripAim,t,head);
                    else run.MoveHeldSoulBomb(head.gripPalm,head.gripAim,t,head);
                }
                else if (mouse==null || !Application.isFocused ||
                    !MouseBombRay(run,t,out var palm,out var direction)) run.DropSoulBomb(t);
                else if (mouse.leftButton.wasReleasedThisFrame) run.ReleaseSoulBomb(palm,direction,t,head);
                else if (mouse.leftButton.isPressed) run.MoveHeldSoulBomb(palm,direction,t,head);
                else run.DropSoulBomb(t);
                return true;
            }
            if (useHand)
            {
                if (!newPress || head.gripPhase!=GripPhase.Holding) return false;
                if (!run.TryGrabSoulBomb(head.gripStart,head.gripStartAim,t,head)) return false;
                carriedGrip=head.gripSequence;
                return true;
            }
            return mouse!=null && mouse.leftButton.wasPressedThisFrame && PickPreviewBomb(run,t);
        }

        void TickRogueRun(float dt)
        {
            var run=Rogue;
            if (run==null) return;
            bool cast=head.castSerial!=rogueLastCast, pick=head.selectSerial!=rogueLastPick;
            bool switchSpell=head.spellSwitchSerial!=rogueLastSwitch;
            bool gripPress=head.gripSequence!=rogueLastGrip;
            RecordRogueInput();
            bool ignore=resumeRogueInput || gripWasLive!=live;
            if (ignore && run.HoldingSoulBomb) run.DropSoulBomb(s.cueTime);
            gripWasLive=live;
            resumeRogueInput=false;
            float t=s.cueTime;
            if (live && !ignore && pick && (run.phase==RoguePhase.Title || run.phase==RoguePhase.Draft || run.Over))
                lastMenuPinchAt=Time.unscaledTime;
            if (run.phase==RoguePhase.Title)
            {
                TickRogueTitle(run,t,pick,ignore);
                return;
            }
            if (run.phase==RoguePhase.Opening)
            {
                bool remoteReady=!live || !head.reportsArenaReady || head.readyArenaSeed==run.seed;
                // If the Quest reports a stale seed (old APK), don't block forever:
                // allow the opening to auto-advance after 1.5× its normal duration.
                bool timedOut=!remoteReady && t-run.phaseAt>=RogueOpening.Duration*1.5f;
                if (run.AdvanceOpening(t,stage.RogueArenaReady && remoteReady,(!ignore && (pick || Press(Key.Space))) || timedOut))
                    s.Touch();
                return;
            }
            if (run.Over)
            {
                if (!ignore && (cast || pick || Press(Key.R))) RetryRogueRun();
                return;
            }
            if (run.phase==RoguePhase.Draft)
            {
                AimRogueCard(pick);
                if (ignore) return;
                if (Press(Key.Digit1)) PickRogueCard(0);
                else if (Press(Key.Digit2)) PickRogueCard(1);
                else if (Press(Key.Digit3)) PickRogueCard(2);
                else if (pick || (!live && roomView && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
                    PickRogueCard(RogueAimedCard);
                return;
            }
            RogueAimedCard=-1;
            // Finish outstanding projectiles and movement before committing this
            // frame's input. Neither client advances a separate combat clock.
            run.Step(t,dt,head);
            if (ignore || run.Over || run.phase==RoguePhase.Draft) return;
            var mouse=Mouse.current;
            float scroll=!live && mouse!=null?mouse.scroll.ReadValue().y:0;
            if(switchSpell || !live && (Press(Key.E) || Mathf.Abs(scroll)>.01f))
                if(run.CycleSpell(scroll<0?-1:1)) { s.Touch(); return; }
            if (run.spell==SpellKind.Echo && HandleSoulBomb(run,t,gripPress)) return;
            if (run.spell==SpellKind.Mine && run.MineActive(t))
            {
                if (live && pick && head.selectRayValid &&
                    run.LightMineFuse(head.selectOrigin,head.selectDirection,t,head.size)) return;
                if (!live && Press(Key.F))
                {
                    if (simAimSet) run.LightMineFuse(head.eye,simAim-head.eye,t,head.size);
                    else if (RogueMouseRay(out var from,out var dir)) run.LightMineFuse(from,dir,t,head.size);
                    return;
                }
            }
            if (!live && run.spell==SpellKind.Glaive && run.GlaiveCatchWindow(t) &&
                mouse!=null && mouse.leftButton.wasPressedThisFrame)
            {
                run.CatchGlaive(t);
                return;
            }
            if (cast)
            {
                run.Cast(head.castOrigin,head.castDirection,t,head);
                return;
            }
            if (live || mouse==null || !mouse.leftButton.wasPressedThisFrame) return;
            Vector3 palm=head.palmValid ? head.palm : head.hand;
            if (simAimSet) { run.Cast(palm,simAim-palm,t,head); return; }
            if (!RogueMouseRay(out var eye,out var ray)) return;
            int hover=run.Aim(eye,ray,t,head.size,out var aimPoint);
            if (hover==-1 && RogueRun.GlassRay(eye,ray,head.size,out var pixel)) aimPoint=pixel;
            run.Cast(palm,aimPoint-palm,t,head);
        }
    }
}
