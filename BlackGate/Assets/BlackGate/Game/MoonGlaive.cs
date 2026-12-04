using System;
using UnityEngine;

namespace BlackGate
{
    [Serializable]
    public sealed class MoonGlaive
    {
        public float thrownAt=-100, caughtAt=-100;
        public Vector3 start, entry, turn, exit, dock;
        public bool throughGlass;

        Vector3 Knot(int i) => i==0?start:i==1?entry:i==2?turn:i==3?exit:dock;

        Vector3 Handle(int i)
        {
            if(i==0)return (entry-start)*.28f;
            if(i==4)return (dock-exit)*.28f;
            Vector3 prev=Knot(i-1), here=Knot(i), next=Knot(i+1);
            float span=Mathf.Min(Vector3.Distance(prev,here),Vector3.Distance(here,next))*.31f;
            if(throughGlass && i==1)return (entry-start).normalized*Mathf.Min(span,turn.z*.75f);
            if(throughGlass && i==3)return (dock-exit).normalized*Mathf.Min(span,turn.z*.75f);
            var tangent=next-prev;
            if(throughGlass && i==2)tangent.z=0;
            return tangent.normalized*span;
        }

        // Equal tangents on both sides of the two calibrated crossings avoid a
        // kink as the physical blade changes displays. Its turn stays indoors.
        public Vector3 Position(float u)
        {
            float scaled=Mathf.Clamp01(u)*4;
            int leg=Mathf.Min(3,(int)scaled);
            float f=scaled-leg;
            Vector3 a=Knot(leg), b=Knot(leg+1);
            Vector3 left=a+Handle(leg), right=b-Handle(leg+1);
            if(!throughGlass) { left.z=Mathf.Min(-.003f,left.z);right.z=Mathf.Min(-.003f,right.z); }
            float v=1-f;
            return a*(v*v*v)+left*(3*v*v*f)+right*(3*v*f*f)+b*(f*f*f);
        }
    }

    public sealed partial class RogueRun
    {
        public const float GlaiveDuration=1.04f, GlaiveCatchTime=.26f, GlaiveRadius=.048f;
        public const int GlaiveRefund=6;
        public MoonGlaive glaive;
        [NonSerialized] int[] glaiveVictims;
        [NonSerialized] bool glaiveBossOut, glaiveBossBack;
        [NonSerialized] float glaiveProgress;

        public bool GlaiveInFlight(float t) => glaive!=null && glaive.thrownAt>=0 &&
            glaive.caughtAt<glaive.thrownAt && t<=glaive.thrownAt+GlaiveDuration+GlaiveCatchTime;
        public bool GlaiveCatchWindow(float t) => GlaiveInFlight(t) && t>=glaive.thrownAt+GlaiveDuration*.94f;

        void ResetGlaive() { if(glaive!=null) glaive.thrownAt=-100; }

        bool ThrowGlaive(Vector3 from, Vector3 direction, float t, HeadSample head)
        {
            if (head==null || !head.tracked || from.z>=-.01f) return false;
            bool pane=GlassRay(from,direction,head.size,out var entry);
            int slot=Aim(from,direction,t,head.size,out var aimed);
            bool roomHit=slot!=-1 && aimed.z<-.012f;
            if (!pane && !roomHit) return false;
            if (glaive==null) glaive=new MoonGlaive();
            var flight=glaive;
            float side=from.x>=head.eye.x?-1:1;
            flight.start=from;
            flight.dock=from+new Vector3(side*.14f,.03f,-.015f);
            flight.dock.z=Mathf.Min(flight.dock.z,-.065f);
            flight.throughGlass=pane;
            if (pane)
            {
                flight.entry=entry;
                flight.turn=entry+direction*Mathf.Min(.70f,.32f/direction.z);
                if (slot!=-1 && !roomHit) flight.turn=aimed;
                if (slot>=0 && !roomHit)
                {
                    var lead=enemies[slot].Position(t+GlaiveDuration*.5f);
                    if (lead.z>.008f) flight.turn=lead;
                }
                flight.turn.z=Mathf.Max(.012f,flight.turn.z);
                float exitSide=entry.x>=0?-1:1;
                flight.exit=new Vector3(exitSide*head.size.x*.36f,
                    Mathf.Clamp(entry.y+.08f,-head.size.y*.41f,head.size.y*.41f),0);
            }
            else
            {
                flight.turn=aimed;
                flight.entry=Vector3.Lerp(from,aimed,.5f);
                flight.exit=Vector3.Lerp(aimed,flight.dock,.48f)+Vector3.right*(side*.11f);
            }
            flight.thrownAt=t; flight.caughtAt=-100; glaiveProgress=0;
            int count=enemies.Length*2;
            if(glaiveVictims==null || glaiveVictims.Length!=count) glaiveVictims=new int[count];
            for(int i=0;i<count;i++)glaiveVictims[i]=int.MinValue;
            glaiveBossOut=glaiveBossBack=false;
            mana-=Cost(SpellKind.Glaive);
            nextCast=t+.32f;
            return true;
        }

        public bool CatchGlaive(float t)
        {
            if (!GlaiveCatchWindow(t) || Over || phase==RoguePhase.Draft) return false;
            glaive.caughtAt=t;
            mana=Mathf.Min(maxMana,mana+GlaiveRefund);
            nextCast=Mathf.Max(nextCast,t+.18f);
            return true;
        }

        static bool BladeTouches(Vector3 a,Vector3 b,Vector3 point,float radius,Vector2 size)
        {
            Vector3 ab=b-a;
            float along=Mathf.Clamp01(Vector3.Dot(point-a,ab)/Mathf.Max(.0000001f,ab.sqrMagnitude));
            Vector3 closest=a+ab*along;
            return (closest-point).sqrMagnitude<=radius*radius && CrossesGlass(closest,point,size);
        }

        void AdvanceGlaive(float t,HeadSample head)
        {
            if(glaive==null || glaive.thrownAt<0 || glaive.caughtAt>=glaive.thrownAt)return;
            float end=Mathf.Clamp01((t-glaive.thrownAt)/GlaiveDuration);
            while(glaiveProgress<end)
            {
                // Sample on a fixed grid for frame stalls and always split at
                // the seams and halfway turn. Four targets share this sweep.
                float next=Mathf.Min(end,(Mathf.Floor(glaiveProgress*32)+1)/32f);
                float middle=(glaiveProgress+next)*.5f;
                float when=glaive.thrownAt+middle*GlaiveDuration;
                var a=glaive.Position(glaiveProgress); var b=glaive.Position(next);
                glaiveProgress=next;
                bool returning=middle>=.5f;
                if(phase==RoguePhase.Boss)
                {
                    if(returning?glaiveBossBack:glaiveBossOut)continue;
                    for(int part=0;part<2;part++)
                    {
                        Vector3 pos=boss.RoyalAimCenter(head.size,when,part==0);
                        float radius=GlaiveRadius+HuntRound.RoyalScale(head.size)*(part==0?.32f:.36f);
                        if(!BladeTouches(a,b,pos,radius,head.size) ||
                           !DamageBoss(Damage(SpellKind.Glaive),t,head.size,pos.z<0))continue;
                        if(returning)glaiveBossBack=true;else glaiveBossOut=true;
                        break;
                    }
                    if(Over)return;
                }
                else for(int i=0;i<enemies.Length;i++)
                {
                    var e=enemies[i];
                    int marker=returning?i+enemies.Length:i;
                    if(!e.Active || glaiveVictims[marker]==e.seed || e.at>when ||
                       !BladeTouches(a,b,e.Position(when),GlaiveRadius+e.radius,head.size))continue;
                    glaiveVictims[marker]=e.seed;
                    Hit(i,e.seed,Damage(SpellKind.Glaive),false,t);
                }
            }
            if(head.tracked && GlaiveCatchWindow(t) && (head.palmValid || head.handValid))
            {
                var palm=head.palmValid?head.palm:head.hand;
                if((palm-glaive.Position(end)).sqrMagnitude<.074f*.074f) CatchGlaive(t);
            }
        }
    }
}
