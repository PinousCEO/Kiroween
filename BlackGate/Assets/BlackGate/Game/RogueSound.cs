using System;
using UnityEngine;

namespace BlackGate
{
    // The host mutates its run in place. Track event identities and timestamps, never a reference to last frame's run.
    public sealed class RogueSound
    {
        readonly Sound sound;
        int seed, dodges, held, crossedVisitors;
        bool initialized, lowMana, synchronizing;
        RoguePhase phase;
        HuntPhase bossPhase;
        float swingStamp=-100, thunderStamp=-100;
        float lastTime, nextOrbit, dry, glass, hurt, counter, mine, burst, block, drain, recall, launchedBlade, caughtBlade;
        int[] shots={}, seams={}, impacts={}, enemyIds={};
        RogueEnemyState[] enemyStates={};
        float[] enemyHits={}, bombThrows={}, bombBursts={};

        public RogueSound(Sound sound) { this.sound=sound; }

        static bool Due(float stamp,float now,ref float seen)
        {
            if(stamp<0 || stamp==seen || stamp>now)return false;
            seen=stamp;
            return now-stamp<.45f;
        }

        public void Tick(GateWire w, bool rebase = false)
        {
            var run=w?.rogue;
            if(run==null || w.paused || !w.Is(Cue.RogueRun))return;
            float now=w.cueTime;
            synchronizing = rebase;
            bool restart=rebase || !initialized || seed!=run.seed || (run.phase==RoguePhase.Title && phase!=RoguePhase.Title);
            if(restart)
            {
                if(initialized && run.phase==RoguePhase.Title) Play(Sound.Clip.NewRun,Vector3.zero,.65f);
                initialized=true; seed=run.seed; phase=(RoguePhase)(-1); bossPhase=HuntPhase.Hunt;
                dry=glass=hurt=counter=mine=burst=block=drain=recall=launchedBlade=caughtBlade=-100;
                swingStamp=thunderStamp=-100; held=-1; dodges=run.swipesDodged; nextOrbit=now+.5f; lowMana=false;
                shots=new int[run.casts.Length]; seams=new int[shots.Length]; impacts=new int[shots.Length];
                enemyIds=new int[run.enemies.Length]; enemyStates=new RogueEnemyState[enemyIds.Length];
                enemyHits=new float[enemyIds.Length];
                bombThrows=new float[RogueRun.SoulBombCount]; bombBursts=new float[bombThrows.Length];
            }
            else if(now+.5f<lastTime){lastTime=Mathf.Min(lastTime,now);return;}
            lastTime=now;
            if(run.phase!=phase)
            {
                switch(run.phase)
                {
                    case RoguePhase.Title: Play(Sound.Clip.TitleBeat,Vector3.zero,.55f); break;
                    case RoguePhase.Opening: crossedVisitors=0; Play(Sound.Clip.RecallCharge,Vector3.zero,.78f); break;
                    case RoguePhase.Draft:
                        if(phase==RoguePhase.Wave)Play(Sound.Clip.WaveEnd,Vector3.zero,.72f);
                        Play(Sound.Clip.CardReveal,Vector3.zero,.75f);break;
                    case RoguePhase.Wave:
                        if(phase==RoguePhase.Draft)Play(Sound.Clip.CardSelect,w.palm,.8f);
                        Play(Sound.Clip.WaveStart,Vector3.forward*.25f,.70f);break;
                    case RoguePhase.Boss: Play(Sound.Clip.BossAppear,Vector3.forward*.5f,.94f);break;
                    case RoguePhase.Won: Play(Sound.Clip.Victory,Vector3.zero,.93f);break;
                    case RoguePhase.Lost: Play(Sound.Clip.Defeat,Vector3.zero,.89f);break;
                }
                phase=run.phase;
            }
            if(run.phase==RoguePhase.Opening && run.openingReady)
            {
                float age=now-run.phaseAt;
                while(crossedVisitors<GhostHouseFlight.Count && age>=GhostHouseFlight.CrossAge(crossedVisitors))
                {
                    int visitor=crossedVisitors++;
                    float cross=GhostHouseFlight.CrossAge(visitor);
                    if(age-cross>.12f)continue;
                    var seam=GhostHouseFlight.Position(visitor,now-age+cross,w.seat,w.size,cross);
                    Play(visitor==GhostHouseFlight.Count-1?Sound.Clip.RecallPull:Sound.Clip.CastSeam,seam,visitor==GhostHouseFlight.Count-1?.61f:.22f);
                }
            }
            for(int i=0;i<run.casts.Length;i++)
            {
                var c=run.casts[i];
                if(c==null || c.id<=0 || c.spell==SpellKind.Echo)continue;
                float age=now-c.at;
                if(age<0)continue;
                if(shots[i]!=c.id)
                {
                    shots[i]=c.id;
                    if(age<.30f)Play(LaunchClipFor(c.spell),c.from,.82f);
                }
                float span=c.to.z-c.from.z;
                if(seams[i]!=c.id && c.from.z*c.to.z<0 && Mathf.Abs(span)>.0001f)
                {
                    float u=-c.from.z/span, crossing=c.travel*u;
                    if(age>=crossing)
                    {
                        seams[i]=c.id;
                        if(age-crossing<.18f)Play(Sound.Clip.CastSeam,Vector3.Lerp(c.from,c.to,u),.46f);
                    }
                }
                if(c.hit && impacts[i]!=c.id && age>=c.travel)
                {
                    impacts[i]=c.id;
                    if(age-c.travel<.23f)Play(c.spell==SpellKind.Nova?Sound.Clip.BombBurst:Sound.Clip.CastImpact,c.to,.76f);
                }
            }
            if(Due(run.mineSetAt,now,ref mine))Play(Sound.Clip.MineArmed,run.minePoint,.58f);
            if(Due(run.mineBurstAt,now,ref burst))Play(Sound.Clip.MineDetonate,run.minePoint,.93f);
            if(Due(run.aegisBlockAt,now,ref block))
            {
                Play(Sound.Clip.AegisBlock,w.palm,.85f);
                Play(Sound.Clip.AegisReflect,run.seamWard.seam,.63f);
            }
            if(Due(run.leechAt,now,ref drain))Play(Sound.Clip.ManaRestore,w.palm,.54f);
            if(Due(run.dryAt,now,ref dry))Play(Sound.Clip.ManaDry,w.palm,.58f);
            if(lowMana && run.mana>=run.maxMana*.5f){Play(Sound.Clip.ManaRestore,w.palm,.48f);lowMana=false;}
            if(run.mana<run.maxMana*.25f)lowMana=true;
            if(Due(run.recallAt,now,ref recall))Play(Sound.Clip.RecallPull,Vector3.zero,.8f);
            if(run.glaive!=null)
            {
                if(Due(run.glaive.thrownAt,now,ref launchedBlade))Play(Sound.Clip.CastGlaive,run.glaive.start,.83f);
                if(Due(run.glaive.caughtAt,now,ref caughtBlade))Play(Sound.Clip.GlaiveReturn,run.glaive.dock,.76f);
            }
            for(int i=0;i<run.enemies.Length;i++)
            {
                var e=run.enemies[i];
                if(e==null || e.state==RogueEnemyState.Empty)continue;
                var pos=e.Position(now);
                if(enemyIds[i]!=e.seed)
                {
                    enemyIds[i]=e.seed; enemyHits[i]=-100; enemyStates[i]=RogueEnemyState.Empty;
                    if(e.state==RogueEnemyState.Inside && now-e.at<.4f)
                        Play(e.kind==RogueKind.Ghost?Sound.Clip.GhostWail:e.kind==RogueKind.Pumpkin?Sound.Clip.PumpkinBounce:Sound.Clip.WraithScythe,pos,.53f);
                }
                if(e.state==RogueEnemyState.Dead && enemyStates[i]!=e.state && now-e.at<.4f)
                    Play(Sound.Clip.EnemyDie,pos,.76f);
                else if(Due(e.hitAt,now,ref enemyHits[i]) && e.Active)Play(Sound.Clip.EnemyHit,pos,.66f);
                enemyStates[i]=e.state;
            }
            if(run.soulBombs!=null)
            {
                if(run.HoldingSoulBomb && held!=run.heldBombSlot)Play(Sound.Clip.BombGrab,run.bombPalm,.75f);
                held=run.heldBombSlot;
                bool orbiting=false;
                for(int i=0;i<Math.Min(run.soulBombs.Length,bombThrows.Length);i++)
                {
                    var bomb=run.soulBombs[i];
                    if(bomb==null)continue;
                    if(bomb.phase==SoulBombPhase.Flying && Due(bomb.at,now,ref bombThrows[i]))Play(Sound.Clip.BombThrow,bomb.start,.83f);
                    if(Due(bomb.impactAt,now,ref bombBursts[i]))Play(Sound.Clip.BombBurst,bomb.end,.96f);
                    orbiting|=bomb.phase==SoulBombPhase.Orbit;
                }
                if(run.SoulBombsActive && orbiting && now>=nextOrbit){Play(Sound.Clip.BombOrbit,w.palm,.25f);nextOrbit=now+1.25f;}
            }
            var king=run.boss;
            if(king==null)return;
            if(run.phase==RoguePhase.Boss && king.phase!=bossPhase)
            {
                if(king.phase==HuntPhase.Windup)Play(Sound.Clip.BossWindup,king.BossPosition(w.size,now),.89f);

            }
            if(king.phase==HuntPhase.Charge)
            {
                if(!king.CastingStorm && Due(king.phaseAt+HuntRound.SwipeDraw,now,ref swingStamp))
                    Play(Sound.Clip.BossSwipe,king.SwipeGuard(w.size),.95f);
                if(king.CastingStorm)
                {
                    int bolt=Mathf.Min(HuntRound.ThunderCount-1,Mathf.FloorToInt((now-king.phaseAt-HuntRound.SwipeContact)/HuntRound.ThunderStep));
                    if(bolt>=0 && Due(king.phaseAt+HuntRound.StrikeTime(bolt),now,ref thunderStamp))
                        Play(Sound.Clip.CrownThunder,king.ThunderMark(w.size,bolt),bolt==4?1f:.82f);
                }
            }
            bossPhase=king.phase;
            if(Due(king.glassAt,now,ref glass))Play(Sound.Clip.BossGlassBreak,(Vector3)king.glassPoint,1);
            if(Due(king.hurtAt,now,ref hurt))Play(Sound.Clip.PlayerHurt,w.eye,.92f);
            if(Due(king.counterAt,now,ref counter))Play(Sound.Clip.BossHit,king.BossPosition(w.size,now),.84f);
            if(run.swipesDodged>dodges)Play(Sound.Clip.BossDodge,w.eye,.72f);
            dodges=run.swipesDodged;
        }

        void Play(Sound.Clip clip,Vector3 position,float gain)
        {
            if (!synchronizing) sound.Play(clip,position,position.z<0,gain);
        }

        static Sound.Clip LaunchClipFor(SpellKind spell)
        {
            switch (spell)
            {
                case SpellKind.Ember:  return Sound.Clip.CastEmber;
                case SpellKind.Frost:  return Sound.Clip.CastFrost;
                case SpellKind.Chain:  return Sound.Clip.CastChain;
                case SpellKind.Recall: return Sound.Clip.RecallCharge;
                case SpellKind.Lance:  return Sound.Clip.CastLance;
                case SpellKind.Fan:    return Sound.Clip.CastFan;
                case SpellKind.Nova:   return Sound.Clip.CastNova;
                case SpellKind.Echo:   return Sound.Clip.BombThrow;
                case SpellKind.Mine:   return Sound.Clip.CastMine;
                case SpellKind.Leech:  return Sound.Clip.CastLeech;
                case SpellKind.Aegis:  return Sound.Clip.CastAegis;
                case SpellKind.Glaive: return Sound.Clip.CastGlaive;
                default:               return Sound.Clip.CastBolt;
            }
        }
    }
}
