using UnityEngine;

namespace BlackGate
{
    public sealed partial class RogueRun
    {
        public const float FanAngle=13f, NovaRadius=.19f;
        public const float MineArmDelay=.13f, MineLifetime=5f, MineTriggerRadius=.14f, MineBurstRadius=.19f;
        public const float AegisDuration=1.35f;
        public Vector3 minePoint, leechFrom;
        public float mineSetAt=-100, mineBurstAt=-100, aegisUntil=-100, aegisBlockAt=-100, leechAt=-100;

        bool MinePlaced(float t) => mineSetAt>=0 && mineBurstAt<mineSetAt && t<mineSetAt+MineLifetime;
        public bool MineActive(float t) => MinePlaced(t) && t>=mineSetAt;
        public bool AegisActive(float t) => t<aegisUntil;

        static bool Elemental(SpellKind kind) =>
            kind==SpellKind.Ember || kind==SpellKind.Frost || kind==SpellKind.Chain;

        int Damage(SpellKind kind)
        {
            int baseHit=kind==SpellKind.Ember || kind==SpellKind.Lance || kind==SpellKind.Mine || kind==SpellKind.Aegis || kind==SpellKind.Glaive ? 2 : 1;
            int mastery=kind==SpellKind.Bolt ? 0 : Mathf.Max(0,RankOfSpell(kind)-1);
            return baseHit+mastery+Rank(RogueAugment.Surge);
        }

        static float Flight(Vector3 from,Vector3 to) => Mathf.Clamp((to-from).magnitude/3.5f,.065f,.38f);

        void PrepareSpell(RogueCast c,Vector3 direction,float t,Vector2 size,Vector3 mineSite)
        {
            c.fanHits=0;
            switch(c.spell)
            {
                case SpellKind.Lance:
                    if(phase==RoguePhase.Wave) PrepareLance(c,direction,t,size);
                    break;
                case SpellKind.Fan:
                    PrepareFan(c,direction,t,size);
                    break;
                case SpellKind.Nova:
                    if(c.primary==-1)c.to=NovaPoint(c.from,direction,c.to,t,size);
                    c.travel=Flight(c.from,c.to);
                    c.pending=true; c.hit=true;
                    break;
                case SpellKind.Mine:
                    minePoint=mineSite+Vector3.forward*.012f;
                    c.to=minePoint; c.travel=Flight(c.from,c.to);
                    mineSetAt=t+c.travel; c.hit=true; c.pending=false;
                    break;
                case SpellKind.Aegis:
                    if(c.wardShot)
                        aegisUntil=t;
                    else
                    {
                        aegisUntil=t+AegisDuration;
                        c.to=c.from+direction*.035f; c.travel=.065f;
                        c.hit=false; c.pending=false;
                    }
                    break;
            }
        }

        Vector3 NovaPoint(Vector3 from,Vector3 dir,Vector3 miss,float t,Vector2 size)
        {
            if(GlassRay(from,dir,size,out var window))
            {
                float reach=Mathf.Min(3.2f,Vector3.Distance(from,window)+.16f/dir.z);
                miss=from+dir*reach;
            }
            if(phase!=RoguePhase.Wave)return miss;
            // A point between two creatures has no collider. Keep the reticle on
            // the palm ray and infer depth from the closest creature beside it.
            float bestOffset=float.PositiveInfinity;
            foreach(var enemy in enemies)
            {
                if(!enemy.Active)continue;
                var point=enemy.Position(t);
                float distance=Vector3.Dot(point-from,dir);
                if(distance<0 || distance>3.2f)continue;
                var centre=from+dir*distance;
                float offset=(centre-point).sqrMagnitude, reach=NovaRadius+enemy.radius;
                if(offset>=bestOffset || offset>reach*reach || !CrossesGlass(from,centre,size) ||
                    !CrossesGlass(centre,point,size))continue;
                bestOffset=offset;
                miss=centre;
            }
            return miss;
        }

        // Capture identities at release. A respawn in a reused enemy slot cannot
        // inherit an old spear or pellet. The same victim can appear on two fan rays.
        void QueueRayHit(RogueCast c,int index,float arrival)
        {
            if(c.rayGenerations==null)
            {
                c.rayGenerations=new int[enemies.Length];
                c.rayArrivals=new float[enemies.Length];
            }
            int bit=1<<index;
            c.rayArrivals[index]=(c.rayHits&bit)==0 ? arrival : Mathf.Min(arrival,c.rayArrivals[index]);
            c.rayGenerations[index]=enemies[index].seed;
            c.rayHits|=bit;
        }

        void PrepareLance(RogueCast c,Vector3 direction,float t,Vector2 size)
        {
            float last=0;
            for(int i=0;i<enemies.Length;i++)
            {
                var e=enemies[i];
                if(!e.Active)continue;
                var p=e.Position(t);
                float along=Vector3.Dot(p-c.from,direction);
                if(along<0 || along>3.2f)continue;
                var axis=c.from+direction*along;
                float width=e.radius+Mathf.Clamp(along*.047f,.008f,.05f);
                if((p-axis).sqrMagnitude>width*width || !CrossesGlass(c.from,axis,size) ||
                    !CrossesGlass(c.from,p,size))continue;
                QueueRayHit(c,i,along);
                last=Mathf.Max(last,along);
            }
            if(c.rayHits!=0)
            {
                float reach=last+.11f;
                var tip=c.from+direction*reach;
                if(!CrossesGlass(c.from,tip,size))reach=Mathf.Max(last,-c.from.z/direction.z-.002f);
                c.to=c.from+direction*reach; c.travel=Flight(c.from,c.to);
                for(int i=0;i<enemies.Length;i++)if((c.rayHits&(1<<i))!=0)
                    c.rayArrivals[i]=t+c.travel*Mathf.Clamp01(c.rayArrivals[i]/Mathf.Max(.001f,reach));
            }
            c.hit=c.rayHits!=0; c.pending=false;
        }

        void PrepareFan(RogueCast c,Vector3 direction,float t,Vector2 size)
        {
            // Rotate within the fan plane even if the palm points straight up.
            var side=Vector3.Cross(Vector3.up,direction);
            if(side.sqrMagnitude<.0001f)side=Vector3.right;
            var axis=Vector3.Cross(direction,side).normalized;
            c.pending=false; c.branches=2;
            bool bossHit=false;
            float longest=0;
            for(int ray=0;ray<3;ray++)
            {
                float angle=ray==0 ? 0 : ray==1 ? -FanAngle : FanAngle;
                var dir=Quaternion.AngleAxis(angle,axis)*direction;
                int index=Aim(c.from,dir,t,size,out var end);
                bool hit=index>=0 || index==-2 && boss.phase==HuntPhase.Recover;
                if(hit)c.fanHits|=1<<ray;
                if(index>=0)
                {
                    var led=enemies[index].Position(t+Flight(c.from,end));
                    if(CrossesGlass(c.from,led,size))end=led;
                    QueueRayHit(c,index,0);
                }
                else if(hit)bossHit=true;
                if(ray==0)c.to=end;
                else if(ray==1)c.branchA=end;
                else c.branchB=end;
                longest=Mathf.Max(longest,Flight(c.from,end));
            }
            c.travel=longest;
            for(int i=0;i<enemies.Length;i++)if((c.rayHits&(1<<i))!=0)c.rayArrivals[i]=t+c.travel;
            c.hit=c.fanHits!=0;
            if(bossHit){c.primary=-2;c.pending=true;}
        }

        void ResolveRays(RogueCast c,float t)
        {
            for(int i=0;i<enemies.Length;i++)
            {
                int bit=1<<i;
                if((c.rayHits&bit)==0 || t<c.rayArrivals[i])continue;
                c.rayHits &= ~bit;
                Hit(i,c.rayGenerations[i],Damage(c.spell),false,t);
            }
        }

        bool DamageBoss(int damage,float t,Vector2 size,bool atBreach=false)
        {
            if(phase!=RoguePhase.Boss || (boss.phase!=HuntPhase.Recover &&
                !(atBreach && boss.phase==HuntPhase.Charge)))return false;
            boss.bossHp=Mathf.Max(0,boss.bossHp-damage); boss.counterAt=t;
            if(boss.bossHp==0)
            {
                boss.defeatPosition=boss.BossPosition(size,t);
                boss.Change(HuntPhase.Won,t); phase=RoguePhase.Won; phaseAt=t;
            }
            return true;
        }

        void DirectContact(RogueCast c,int damage,float t,Vector2 size)
        {
            bool harvest=c.primary==-2
                ? DamageBoss(damage,t,size)
                : Hit(c.primary,c.generation,damage,Elemental(c.spell) && Rank(RogueAugment.Frost)>0,t);
            if(c.spell!=SpellKind.Leech || !harvest)return;
            SiphonAcross(c,t);
            if(boss.hearts<maxHearts){boss.hearts++; leechAt=t; leechFrom=c.to;}
        }

        bool Touches(Vector3 centre,Vector3 point,float radius,Vector2 size) =>
            (centre-point).sqrMagnitude<=radius*radius && CrossesGlass(centre,point,size);

        void AreaContact(Vector3 centre,float radius,int damage,float t,Vector2 size)
        {
            if(phase==RoguePhase.Boss)
            {
                for(int i=0;i<2;i++)
                    if(Touches(centre,boss.RoyalAimCenter(size,t,i==0),radius,size))
                    {
                        DamageBoss(damage,t,size);
                        break;
                    }
                return;
            }
            for(int i=0;i<enemies.Length;i++)
            {
                var e=enemies[i];
                if(e.Active && Touches(centre,e.Position(t),radius+e.radius,size))
                    Hit(i,e.seed,damage,false,t);
            }
        }

        public bool LightMineFuse(Vector3 from,Vector3 direction,float t,Vector2 size)
        {
            if (spell!=SpellKind.Mine || (phase!=RoguePhase.Wave && phase!=RoguePhase.Boss) ||
                !MineActive(t) || t<mineSetAt+MineArmDelay ||
                !GlassRay(from,direction.normalized,size,out var point)) return false;
            Vector3 seam=new Vector3(minePoint.x,minePoint.y,0);
            if ((point-seam).sqrMagnitude>.055f*.055f) return false;
            mineBurstAt=t;
            var outer=seam+Vector3.back*.14f;
            StartDischarge(seamMine,SpellKind.Mine,outer,seam,t,size);
            if(phase==RoguePhase.Boss)
            {
                if(boss.phase==HuntPhase.Charge && Touches(outer,boss.RoyalBrow(size,t),MineBurstRadius,size))
                    DamageBoss(Damage(SpellKind.Mine),t,size,true);
                else if(boss.phase==HuntPhase.Recover)
                {
                    var target=boss.RoyalAimCenter(size,t,false);
                    if((new Vector2(target.x-seam.x,target.y-seam.y)).sqrMagnitude<=MineBurstRadius*MineBurstRadius)
                        seamMine.primary=-2;
                }
            }
            else for(int i=0;i<enemies.Length;i++)
            {
                var enemy=enemies[i];
                if(enemy.state==RogueEnemyState.Escaped && Touches(outer,enemy.Position(t),MineBurstRadius+enemy.radius,size))
                    Hit(i,enemy.seed,Damage(SpellKind.Mine),false,t);
            }
            return true;
        }

        void CheckMine(float t,Vector2 size)
        {
            if(!MineActive(t) || t<mineSetAt+MineArmDelay)return;
            if(phase==RoguePhase.Boss)
            {
                Vector3 brow=boss.RoyalBrow(size,t);
                if(brow.z<=0 && Touches(minePoint,brow,MineTriggerRadius,size))
                {
                    mineBurstAt=t;
                    StartDischarge(seamMine,SpellKind.Mine,brow,GatePoint(minePoint,size),t,size);
                    DamageBoss(Damage(SpellKind.Mine),t,size,true);
                }
                return;
            }
            foreach(var enemy in enemies)
            {
                if(!enemy.Active)continue;
                var p=enemy.Position(t);
                bool room=enemy.state==RogueEnemyState.Escaped && p.z<-.01f;
                var sensor=room?minePoint+Vector3.back*.17f:minePoint;
                if(!Touches(sensor,p,MineTriggerRadius+enemy.radius,size))continue;
                mineBurstAt=t;
                if(room)
                {
                    Hit(System.Array.IndexOf(enemies,enemy),enemy.seed,Damage(SpellKind.Mine),false,t);
                    StartDischarge(seamMine,SpellKind.Mine,p,GatePoint(minePoint,size),t,size);
                }
                else AreaContact(minePoint,MineBurstRadius,Damage(SpellKind.Mine),t,size);
                return;
            }
        }
    }
}
