using System;
using LivingPartner.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using N = System.Numerics.Vector3;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        readonly SwarmSim defense = new SwarmSim();
        readonly SwarmPicture swarmWriter = new SwarmPicture();
        bool defenseAfterPortal, hadDefenseAim;
        int lastPick;
        float publishDefenseAt;
        Vector3 defenseDirection;
        string swarmPicture;
        public SwarmSim Defense => defense;
        public int AimedCard { get; private set; } = -1;
        static N Num(Vector3 p) => new N(p.x,p.y,p.z);
        static Vector3 UnityPoint(N p) => new Vector3(p.X,p.Y,p.Z);

        public void OpenDefense()
        {
            if (!CanOpenGhostPortal) return;
            Save();
            Begin(Cue.MonsterDefense,-1);
            defense.Start((uint)UnityEngine.Random.Range(1,int.MaxValue), new SwarmArena {
                center=N.Zero, right=N.UnitX, up=N.UnitY, outward=-N.UnitZ,
                halfW=head.size.x*.5f, halfH=head.size.y*.5f, deskY=head.desk.y,
                pace=Mathf.Max(1,Mathf.Abs(head.seat.z)/.70f)
            });
            lastPick=head.selectSerial;
            hadDefenseAim=false; AimedCard=-1; publishDefenseAt=0;
            swarmWriter.ResetEffects();
            swarmPicture=swarmWriter.Encode(defense,false,Vector3.zero,Vector3.forward);
        }

        public void EndDefense()
        {
            if (s.cue!=Cue.MonsterDefense) return;
            defense.Stop(); s.EndCue(); swarmPicture=null; AimedCard=-1;
        }

        public void PickDefenseCard(int i)
        {
            if (s.cue==Cue.MonsterDefense && !Frozen && i>=0 && i<3) defense.Choose(i);
        }

        void TickDefense(float dt)
        {
            bool select=head.selectSerial!=lastPick; lastPick=head.selectSerial;
            Vector3 origin=head.fingerValid ? head.finger : head.hand;
            Vector3 aim=head.fingerValid ? head.fingerForward : head.handForward;
            if (!live && !simAimSet && Mouse.current!=null)
            {
                var shown=roomView ? roomCam : pcCam;
                Ray ray=shown.ScreenPointToRay(Mouse.current.position.ReadValue());
                origin=gate.frame.InverseTransformPoint(ray.origin);
                aim=gate.frame.InverseTransformDirection(ray.direction);
            }
            bool valid=(head.fingerValid || head.handValid) && aim.sqrMagnitude>.5f;
            if (valid)
                defenseDirection=hadDefenseAim ? Vector3.Slerp(defenseDirection,aim,1-Mathf.Exp(-24*dt)).normalized : aim.normalized;
            hadDefenseAim=valid;
            // The choices are physically on the calibrated monitor. The same UVs
            // hit the same card on the PC, on an index-ray or on a controller ray.
            AimedCard=-1;
            if (valid && defenseDirection.z>.001f && origin.z<0)
            {
                Vector3 hit=origin-defenseDirection*(origin.z/defenseDirection.z);
                AimedCard=ui.DefenseCardAt(new Vector2(hit.x/head.size.x+.5f,.5f-hit.y/head.size.y));
            }
            if (defense.phase==SwarmPhase.Choosing)
            {
                if (Press(Key.Digit1)) PickDefenseCard(0);
                else if (Press(Key.Digit2)) PickDefenseCard(1);
                else if (Press(Key.Digit3)) PickDefenseCard(2);
                else if (select) PickDefenseCard(AimedCard);
            }
            if (defense.phase==SwarmPhase.Over)
            {
                if (Press(Key.R) || select && AimedCard==0) { EndDefense(); OpenDefense(); }
                else if (Press(Key.Enter) || select && AimedCard==1) EndDefense();
                return;
            }
            var input=new SwarmInput { target=Num(head.eye+Vector3.down*.20f), aimValid=valid,
                aimOrigin=Num(origin), aimDir=Num(defenseDirection), handValid=valid, hand=Num(origin-defenseDirection*.09f) };
            // The upstream kernel caps one step at 50 ms. Split a slow frame so a hitch
            // can't change the wave time or lengthen the player's invulnerability.
            float remaining=dt;
            while (remaining>.00001f)
            {
                float step=Mathf.Min(.033333f,remaining); defense.Step(step,input);
                swarmWriter.Effects(defense,step); remaining-=step;
            }
            if (s.time>=publishDefenseAt || defense.phase==SwarmPhase.Over)
            {
                swarmPicture=swarmWriter.Encode(defense,valid,origin,defenseDirection);
                publishDefenseAt=s.time+.025f;
            }
        }

        internal bool PreviewPanelPoint(Vector2 screen,out Vector2 panelScreen)
        {
            panelScreen=screen;
            if (!roomView) return true;
            if (!ghostPreview) return false;
            Ray ray=roomCam.ScreenPointToRay(screen);
            Vector3 from=gate.frame.InverseTransformPoint(ray.origin), dir=gate.frame.InverseTransformDirection(ray.direction);
            if (from.z>=0 || dir.z<=.001f) return false;
            Vector3 p=from-dir*(from.z/dir.z);
            Vector2 uv=new Vector2(p.x/gate.size.x+.5f,p.y/gate.size.y+.5f);
            panelScreen=Vector2.Scale(uv,new Vector2(Screen.width,Screen.height));
            return uv.x>=0 && uv.x<=1 && uv.y>=0 && uv.y<=1;
        }
    }

    // One record is 10 bytes: stable pool slot, appearance, position in millimetres,
    // radius in millimetres and a flash flag. Even an entirely full wave fits the
    // link's existing 8 KiB limit. Dropped snapshots never leave a stale monster.
    sealed class SwarmPicture
    {
        public const int Bolt = 6, Gem = 7, Moon = 8, Aim = 9;
        public const int Spark = 10, Ward = 11, Arc = 12;
        const int FirstEffect = SwarmSim.MaxMonsters + SwarmSim.MaxBolts + SwarmSim.MaxGems + SwarmSim.MaxOrbit;
        const int EffectCount = 24;
        public const int Slots = FirstEffect + EffectCount + 1;
        public const int Stride = 10;
        readonly byte[] bytes = new byte[Slots*Stride];
        struct Effect { public int kind; public N p; public float age,life,radius; }
        readonly Effect[] effects=new Effect[EffectCount];
        int nextEffect;
        int size;
        public void ResetEffects() { Array.Clear(effects,0,effects.Length); nextEffect=0; }
        void Spawn(int kind,N p,float life,float radius)
        {
            effects[nextEffect]=new Effect {kind=kind,p=p,life=life,radius=radius};
            nextEffect=(nextEffect+1)%EffectCount;
        }
        public void Effects(SwarmSim s,float dt)
        {
            for(int i=0;i<effects.Length;i++) effects[i].age+=dt;
            for(int i=0;i<s.eventCount;i++)
            {
                var e=s.events[i];
                switch(e.type)
                {
                    case SwarmEv.Pop: Spawn(Spark,e.pos,.24f,SwarmKind.Radius[e.a]*1.7f); break;
                    case SwarmEv.HeartLost: Spawn(Ward,e.pos,.42f,.20f); break;
                    case SwarmEv.Explosion: Spawn(Spark,e.pos,.31f,e.f); break;
                    case SwarmEv.Chain:
                        for(int j=1;j<=5;j++) Spawn(Arc,N.Lerp(e.pos,e.pos2,j/6f),.16f,.013f);
                        break;
                }
            }
        }
        void Put(int slot,int kind,N position,float radius,bool flash=false)
        {
            bytes[size++]=(byte)slot; bytes[size++]=(byte)kind;
            Short(position.X); Short(position.Y); Short(position.Z);
            bytes[size++]=(byte)Mathf.Clamp(Mathf.RoundToInt(radius*1000),1,255); bytes[size++]=(byte)(flash?1:0);
        }
        void Short(float x)
        {
            int mm=Mathf.Clamp(Mathf.RoundToInt(x*1000),short.MinValue,short.MaxValue);
            bytes[size++]=(byte)mm; bytes[size++]=(byte)(mm>>8);
        }
        internal static float Axis(byte[] b,int k) => (short)(b[k]|b[k+1]<<8)*.001f;
        public string Encode(SwarmSim s,bool aiming,Vector3 origin,Vector3 dir)
        {
            size=0;
            for (int i=0;i<s.monsters.Length;i++)
            {
                var m=s.monsters[i]; if (m.alive) Put(i,m.kind,m.pos,m.radius,m.flash>0);
            }
            int start=SwarmSim.MaxMonsters;
            for (int i=0;i<s.bolts.Length;i++)
            { var b=s.bolts[i]; if (b.alive) Put(start+i,Bolt,b.pos,b.radius); }
            start+=SwarmSim.MaxBolts;
            for (int i=0;i<s.gems.Length;i++)
            { var g=s.gems[i]; if (g.alive) Put(start+i,Gem,g.pos,.015f); }
            start+=SwarmSim.MaxGems;
            for (int i=0;i<s.orbitCount;i++) Put(start+i,Moon,s.orbit[i],.035f);
            for(int i=0;i<effects.Length;i++)
            {
                var e=effects[i]; if(e.age>=e.life) continue;
                float t=e.age/e.life;
                Put(FirstEffect+i,e.kind,e.p,e.radius*(e.kind==Arc?1-t:.20f+.80f*t));
            }
            if (aiming && dir.z>.001f)
            {
                Vector3 p=origin+dir*Mathf.Max(0,(-.004f-origin.z)/dir.z);
                if (Mathf.Abs(p.x)<s.arena.halfW && Mathf.Abs(p.y)<s.arena.halfH)
                    Put(Slots-1,Aim,new N(p.x,p.y,0),.007f);
            }
            return Convert.ToBase64String(bytes,0,size);
        }
    }
}
