using UnityEngine;

namespace BlackGate
{
    public sealed partial class RogueRun
    {
        // A shield or trap can trigger after its casting slot has been reused.
        public RogueCast seamWard=new RogueCast(), seamMine=new RogueCast();
        public const float HarpoonFlight=.74f, CollapseFlight=.84f, DischargeFlight=.22f;
        Vector3 wardSeam;
        bool wardAimed;

        static Vector3 GatePoint(Vector3 p,Vector2 size) =>
            new Vector3(Mathf.Clamp(p.x,-size.x*.46f,size.x*.46f),Mathf.Clamp(p.y,-size.y*.45f,size.y*.45f),0);

        // The volume belongs to the physical pane, not to the headset or the
        // exploration camera. A calibrated large monitor admits a wider column.
        static bool InColumn(Vector3 pos,Vector3 seam,Vector2 size,bool room)
        {
            float x=(pos.x-seam.x)/Mathf.Max(.19f,size.x*(room?.85f:.70f));
            float y=(pos.y-seam.y)/Mathf.Max(.16f,size.y*(room?1.15f:1f));
            return x*x+y*y<=1 && (room ? pos.z<-.012f && pos.z>=-1.30f : pos.z>=0 && pos.z<1.10f);
        }

        int NearSeam(Vector3 seam,Vector2 size,bool room,float t)
        {
            if(phase!=RoguePhase.Wave)return -1;
            int best=-1;
            float nearest=float.MaxValue;
            var wanted=room?RogueEnemyState.Escaped:RogueEnemyState.Inside;
            for(int i=0;i<enemies.Length;i++)
            {
                var e=enemies[i];
                if(e.state!=wanted)continue;
                var p=e.Position(t);
                if(!InColumn(p,seam,size,room))continue;
                var offset=p-seam;
                float score=offset.x*offset.x+offset.y*offset.y+.1f*offset.z*offset.z;
                if(score<nearest){nearest=score;best=i;}
            }
            return best;
        }

        void PrepareRealm(RogueCast c,Vector3 direction,float t,Vector2 size)
        {
            c.hasSeam=c.realmPending=false; c.roomSlot=c.archiveSlot=-1;
            c.realmBodyCount=c.gatherMask=0;
            c.realmFrom=c.realmTo=c.seam=Vector3.zero;
            if(c.spell==SpellKind.Bolt || c.spell==SpellKind.Mine)return;
            bool aimed=GlassRay(c.from,direction,size,out var seam);
            bool roomHit=c.primary>=0 && enemies[c.primary].state==RogueEnemyState.Escaped;
            if(!aimed && roomHit)seam=GatePoint(enemies[c.primary].Position(t),size);
            if(c.spell==SpellKind.Aegis && !c.wardShot)
            {
                wardAimed=aimed || roomHit;
                wardSeam=GatePoint(seam,size);
                return;
            }
            if(!aimed && !roomHit)return;
            c.seam=GatePoint(seam,size);
            c.roomSlot=roomHit ? c.primary : NearSeam(c.seam,size,true,t);
            c.archiveSlot=c.primary>=0 && !roomHit ? c.primary : NearSeam(c.seam,size,false,t);
            c.roomSeed=c.roomSlot>=0?enemies[c.roomSlot].seed:-1;
            c.archiveSeed=c.archiveSlot>=0?enemies[c.archiveSlot].seed:-1;
            Vector3 outer=c.roomSlot>=0?enemies[c.roomSlot].Position(t):c.seam+Vector3.back*.24f;
            Vector3 inner=c.archiveSlot>=0?enemies[c.archiveSlot].Position(t):c.seam+Vector3.forward*.19f;
            if(c.primary==-2 && c.to.z>0)inner=c.to;
            // Even a ghost immediately behind the screen lands far enough
            // through it for the trailing cloth and the splash to be visible.
            if(c.spell==SpellKind.Lance || c.spell==SpellKind.Nova)inner.z=Mathf.Max(.16f,inner.z);
            bool outward=c.spell==SpellKind.Ember || c.spell==SpellKind.Frost ||
                ((c.spell==SpellKind.Chain || c.spell==SpellKind.Leech) && !roomHit);
            c.realmFrom=outward?inner:outer;
            c.realmTo=outward?outer:inner;
            c.realmAt=t+c.travel;
            c.hasSeam=c.spell!=SpellKind.Leech && (c.hit || c.spell==SpellKind.Nova ||
                c.roomSlot>=0 && (c.spell==SpellKind.Lance || c.spell==SpellKind.Fan));
            c.realmPending=c.hasSeam;
            if(c.hasSeam && c.spell==SpellKind.Lance && c.roomSlot>=0)
            {
                c.rayHits&=~(1<<c.roomSlot);
                // While towing a body, the projectile is the body itself.
                // The indoor targets take their damage when it lands.
                for(int i=0;i<enemies.Length;i++)
                    if(enemies[i].state==RogueEnemyState.Inside)c.rayHits&=~(1<<i);
            }
            if(c.hasSeam && (c.spell==SpellKind.Nova || c.spell==SpellKind.Fan))
            {
                if(c.gatherSeeds==null)c.gatherSeeds=new int[enemies.Length];
                for(int i=0;i<enemies.Length;i++)
                {
                    var e=enemies[i];
                    if(e.state!=RogueEnemyState.Escaped || !InColumn(e.Position(t),c.seam,size,true))continue;
                    c.gatherMask|=1<<i; c.gatherSeeds[i]=e.seed;
                }
            }
            // Launching the barrier manually is a direct shot. Only a genuine
            // guard contact may produce the return strike through the screen.
            if(c.spell==SpellKind.Aegis)c.hasSeam=c.realmPending=false;
        }

        bool StillOnSide(int slot,int seed,bool room) =>
            slot>=0 && enemies[slot].seed==seed &&
            enemies[slot].state==(room?RogueEnemyState.Escaped:RogueEnemyState.Inside);

        void Transfer(RogueEnemy e,RogueCast c,Vector3 offset,float duration,float t,bool lead)
        {
            Vector3 start=e.Position(t);
            e.repelled=false; e.landingSpell=c.spell; e.leadLanding=lead;
            e.via=c.seam+offset;
            e.Path(RogueEnemyState.Returning,start,c.realmTo+offset,t,duration);
        }

        void LandInArchive(RogueEnemy e,Vector3 p,float t,Vector2 size)
        {
            var spell=e.landingSpell;
            if(spell!=SpellKind.Lance && spell!=SpellKind.Nova)return;
            e.landingSpell=SpellKind.Bolt;
            int damage=Damage(spell);
            if(e.leadLanding)
                foreach(var other in enemies)
                    if(other!=e && other.state==RogueEnemyState.Inside &&
                       Touches(p,other.Position(t),NovaRadius+other.radius,size))
                        Hit(System.Array.IndexOf(enemies,other),other.seed,damage,false,t);
            e.leadLanding=false;
            Hit(System.Array.IndexOf(enemies,e),e.seed,damage,false,t);
        }

        void ResolveRealm(RogueCast c,float t,Vector2 size)
        {
            c.realmPending=false;
            if(phase!=RoguePhase.Wave)return;
            bool outer=StillOnSide(c.roomSlot,c.roomSeed,true);
            switch(c.spell)
            {
                case SpellKind.Lance:
                    if(outer)
                    {
                        c.realmBodyCount=1;
                        c.realmFrom=enemies[c.roomSlot].Position(t);
                        Transfer(enemies[c.roomSlot],c,Vector3.zero,HarpoonFlight,t,true);
                    }
                    break;
                case SpellKind.Nova:
                    int pulled=0;
                    for(int i=0;i<enemies.Length;i++)
                    {
                        var e=enemies[i];
                        if((c.gatherMask&(1<<i))==0 || !StillOnSide(i,c.gatherSeeds[i],true) ||
                            !InColumn(e.Position(t),c.seam,size,true))continue;
                        if(e.hp>1 && Touches(c.to,e.Position(t),NovaRadius+e.radius,size))
                            Hit(i,e.seed,Mathf.Min(e.hp-1,Damage(c.spell)),false,t);
                        float spread=pulled==0?0:(pulled==1?1:-1)*Mathf.Min(.03f,size.x*.035f);
                        Transfer(e,c,Vector3.right*spread,CollapseFlight+.08f*pulled,t,pulled==0);
                        if(++pulled==3)break;
                    }
                    c.realmBodyCount=pulled;
                    break;
                case SpellKind.Fan:
                    for(int i=0;i<enemies.Length;i++)
                    {
                        var e=enemies[i];
                        var p=e.Position(t);
                        if((c.gatherMask&(1<<i))==0 || !StillOnSide(i,c.gatherSeeds[i],true) ||
                            !InColumn(p,c.seam,size,true))continue;
                        e.repelled=true;
                        var end=Vector3.Lerp(p,c.seam,.83f); end.z=Mathf.Min(end.z,-.035f);
                        e.Path(RogueEnemyState.Escaped,p,end,t,.55f);
                    }
                    break;
                case SpellKind.Frost:
                    if(outer)
                    {
                        var e=enemies[c.roomSlot];
                        var p=e.Position(t);
                        float remaining=Mathf.Max(.22f,e.at+e.duration-t);
                        // An offset start clock arrests the actual approach on
                        // both peers, then resumes it from the same position.
                        e.Path(e.state,p,e.end,t+.80f,remaining);
                    }
                    break;
                case SpellKind.Ember:
                    if(outer)Hit(c.roomSlot,c.roomSeed,1,false,t);
                    break;
                case SpellKind.Chain:
                    bool toRoom=c.realmTo.z<0;
                    // A mirror links two occupied realms. Never award an extra
                    // hit in a single-realm encounter for an empty room anchor.
                    if(c.roomSlot>=0 && c.archiveSlot>=0 && enemies[c.roomSlot].seed==c.roomSeed &&
                        enemies[c.archiveSlot].seed==c.archiveSeed)
                    {
                        int slot=toRoom?c.roomSlot:c.archiveSlot;
                        if(StillOnSide(slot,toRoom?c.roomSeed:c.archiveSeed,toRoom))
                            Hit(slot,toRoom?c.roomSeed:c.archiveSeed,1,false,t);
                    }
                    break;
            }
        }

        void SiphonAcross(RogueCast c,float t)
        {
            // A spent life travels from the inside through the real aperture
            // to the casting hand. Energy from an outdoor kill strikes an
            // indoor foe as it returns to the archive.
            if(c.realmFrom==c.realmTo)return;
            c.hasSeam=true; c.realmAt=t;
            if(c.realmTo.z<0)c.realmTo=c.from;
            else if(StillOnSide(c.archiveSlot,c.archiveSeed,false))
                Hit(c.archiveSlot,c.archiveSeed,1,false,t);
        }

        void StartDischarge(RogueCast c,SpellKind spell,Vector3 source,Vector3 seam,float t,Vector2 size)
        {
            c.primary=-1;
            c.id++; c.spell=spell; c.hasSeam=true; c.realmAt=t; c.seam=seam;
            c.realmFrom=source; c.realmFrom.z=Mathf.Min(-.04f,c.realmFrom.z);
            int target=NearSeam(seam,size,false,t);
            c.archiveSlot=target; c.archiveSeed=target<0?-1:enemies[target].seed;
            c.realmTo=target>=0?enemies[target].Position(t):seam+Vector3.forward*.19f;
            if(phase==RoguePhase.Boss)c.realmTo=boss.RoyalAimCenter(size,t,false);
            c.realmTo.z=Mathf.Max(c.realmTo.z,.018f);
            c.realmPending=true;
        }

        void ReflectBlock(float t,HeadSample head,Vector3 source)
        {
            Vector3 aperture=wardAimed?wardSeam:GatePoint(source,head.size);
            StartDischarge(seamWard,SpellKind.Aegis,source,aperture,t,head.size);
        }

        void ResolveDischarges(float t,Vector2 size)
        {
            if(seamWard.realmPending && t>=seamWard.realmAt+DischargeFlight)
            {
                seamWard.realmPending=false;
                if(phase==RoguePhase.Boss)DamageBoss(2,t,size,true);
                else if(StillOnSide(seamWard.archiveSlot,seamWard.archiveSeed,false))
                    Hit(seamWard.archiveSlot,seamWard.archiveSeed,2,false,t);
            }
            if(seamMine.realmPending && t>=seamMine.realmAt+DischargeFlight)
            {
                seamMine.realmPending=false;
                if(phase==RoguePhase.Boss && seamMine.primary==-2)
                    DamageBoss(Damage(SpellKind.Mine),t,size);
                if(phase==RoguePhase.Wave)
                    foreach(var e in enemies)
                        if(e.state==RogueEnemyState.Inside &&
                            Touches(seamMine.realmTo,e.Position(t),MineBurstRadius+e.radius,size))
                            Hit(System.Array.IndexOf(enemies,e),e.seed,Damage(SpellKind.Mine),false,t);
            }
        }
    }
}
