using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlackGate
{
    public enum HuntPhase { Hunt, Summon, Windup, Charge, Recover, Won, Lost }

    // All event times use the gameplay cue clock, which stops on tracking loss.
    [Serializable]
    public sealed class HuntRound
    {
        public HuntPhase phase;
        public float phaseAt, lastCatch, glassAt = -1, hurtAt = -100, counterAt = -100, castAt = -100;
        public int hearts = 3, bossHp = 3, caught, attacks;
        public float[] capture = new float[GhostPortal.Count];
        public Vector3 windupFrom, target, castFrom, castTo;
        public bool castHit, guidedBreach;
        public Vector2 glassPoint;
        public int judgedSwipe, thunderJudged;
        public bool CastingStorm => guidedBreach && attacks>0 && attacks%2==0;
        public const int ThunderCount=5;
        public const float ThunderStep=.38f, ThunderRadius=.092f;
        public static float StrikeTime(int i)=>SwipeContact+i*ThunderStep;
        public Vector3 ThunderMark(Vector2 size,int i)
        {
            // The line of fire stays in front of the monitor at the position committed on windup.
            float lane=i==4?0:((i%2==0?-1:1)*(i<2?.072f:.041f));
            float spread=Mathf.Min(1f,size.x/.52f);
            return new Vector3(target.x+lane*spread,
                Mathf.Clamp(target.y-.13f,-.22f,size.y*.10f),
                Mathf.Clamp(target.z*.52f,-.52f,-.14f)+(.016f*(i%3)));
        }
        public bool InThunderLane(Vector2 size,int i,Vector3 eye) =>
            Mathf.Abs(eye.x-ThunderMark(size,i).x)<ThunderRadius;
        public float ChargeEnd=>CastingStorm?StrikeTime(ThunderCount-1)+.45f:SwipeEnd;
        public float recoveryAgeAtDefeat;
        public const float RoyalSummonHold=1.72f, RoyalWindupHold=.88f;
        public const float BurstDuration=.20f, LiftBegin=.32f, LiftPeak=1.02f,
            SwipeDraw=1.29f, SwipeContact=1.57f, SwipeRelease=1.83f, SwipeEnd=2.03f;
        public HuntRound() { for (int i=0;i<capture.Length;i++) capture[i]=-1; }
        public float CaptureTime(int i) => capture[i]<0 ? float.PositiveInfinity : capture[i];
        public bool Over => phase == HuntPhase.Won || phase == HuntPhase.Lost;

        public float PortalScale(float t)
        {
            if (caught==0) return 0;
            float first=lastCatch;
            foreach (float f in capture) if(f>=0) first=Mathf.Min(f,first);
            float open=Mathf.SmoothStep(0,1,(t-first)/.52f);
            if (Over) return open*(1-Mathf.SmoothStep(0,1,(t-phaseAt-.15f)/.9f));
            return open*(phase==HuntPhase.Windup ? 1-.55f*Mathf.SmoothStep(0,1,(t-phaseAt)/1.0f) : 1);
        }

        public void Change(HuntPhase next,float now)
        {
            if(next==HuntPhase.Won && phase==HuntPhase.Recover)recoveryAgeAtDefeat=now-phaseAt;
            phase=next; phaseAt=now;
        }
        // The attack commits to a position, so leaning out of its path really evades it.
        public void Windup(Vector3 eye,Vector2 size,float now)
        {
            windupFrom=BossPosition(size,now);
            target=eye;
            attacks++; thunderJudged=0;
            Change(HuntPhase.Windup,now);
        }
        public Vector3 BossPosition(Vector2 size,float t)
        {
            float age=t-phaseAt;
            if(guidedBreach)
            {
                var waiting=RoyalAtGlass(size);
                // The lower sternum bears the weight against the inside of the pane.
                // The head and leading shoulder breach by rotation about this anchor.
                if (phase==HuntPhase.Summon)
                {
                    float lift=Rise(.16f,1.38f,age);
                    float settle=Mathf.Sin(Mathf.PI*Rise(1.06f,RoyalSummonHold,age));
                    waiting+=RoyalHeight(size)*new Vector3(.24f*(1-lift),-.85f*(1-lift)+.035f*settle,2.7f*(1-lift));
                }
                return waiting + new Vector3(-.05f,.035f,-.21f)*RoyalScale(size)*RoyalLunge(t);
            }
            Vector3 rest=new Vector3(0,size.y*.07f,size.y*.31f);
            Vector3 cock=rest+new Vector3(0,size.y*.05f,size.y*.36f);
            Vector3 tip=target+Vector3.forward*Mathf.Clamp(-target.z*.40f,.18f,.38f)+Vector3.down*.035f;
            switch(phase)
            {
                case HuntPhase.Summon: return Vector3.Lerp(rest+Vector3.forward*.4f,rest,Mathf.SmoothStep(0,1,age/.8f));
                case HuntPhase.Windup: return Vector3.Lerp(windupFrom,cock,Mathf.SmoothStep(0,1,age/.85f));
                case HuntPhase.Charge: return Vector3.Lerp(cock,tip,Mathf.SmoothStep(0,1,age/.29f));
                case HuntPhase.Recover: return Vector3.Lerp(tip,rest,Mathf.SmoothStep(0,1,age/1.5f));
                case HuntPhase.Won: return Vector3.Lerp(defeatPosition,rest+Vector3.forward*.45f,Mathf.SmoothStep(0,1,age/.8f));
                case HuntPhase.Lost: return Vector3.Lerp(tip,rest,Mathf.SmoothStep(0,1,age/.95f));
                default: return rest;
            }
        }
        // Room-space reach is measured in metres even on a television-sized panel.
        public static float RoyalHeight(Vector2 size)=>Mathf.Min(size.y,.48f);
        public static float RoyalScale(Vector2 size)=>RoyalHeight(size)*.91f;
        // The face, including the bridge of the nose, stands just inside the pane.
        // Calibrated projection does the framing; the camera never moves toward the king.
        public static Vector3 RoyalAtGlass(Vector2 size)=>new Vector3(0,-.34f*RoyalHeight(size),.46f*RoyalScale(size));
        public static float BurstProgress(float seconds)
        {
            float u=Mathf.Clamp01(seconds/BurstDuration), remaining=1-u;
            return 1-remaining*remaining*remaining*(1+3*u);
        }
        static float Rise(float start,float end,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
        public float RoyalRecoveryAge(float t)=>t-phaseAt+(phase==HuntPhase.Won?recoveryAgeAtDefeat:0);
        public float RoyalLunge(float t)
        {
            float age=t-phaseAt;
            if(phase==HuntPhase.Charge)return BurstProgress(age);
            if(phase==HuntPhase.Recover || Over)return 1-Rise(.13f,1.04f,RoyalRecoveryAge(t));
            return 0;
        }
        public float RoyalDraw(float t)
        {
            float age=t-phaseAt;
            return phase==HuntPhase.Charge?Rise(LiftBegin,LiftPeak,age)*(1-Rise(SwipeDraw,SwipeContact,age)):0;
        }
        public float RoyalFollow(float t)
        {
            float age=t-phaseAt;
            if(phase==HuntPhase.Charge)return Rise(SwipeDraw,SwipeRelease,age);
            if(phase==HuntPhase.Recover || phase==HuntPhase.Won)return 1-Rise(0,.63f,RoyalRecoveryAge(t));
            if(phase==HuntPhase.Lost)return Rise(SwipeDraw,SwipeRelease,SwipeContact+age)*(1-Rise(.20f,.63f,age));
            return 0;
        }
        public Quaternion RoyalFacing(Vector2 size,float t,Vector3 eye)
        {
            var position=BossPosition(size,t);
            var viewer=(phase==HuntPhase.Charge || phase==HuntPhase.Recover || Over)?target:eye;
            float angle=Mathf.Atan2(position.x-viewer.x,Mathf.Max(.05f,position.z-viewer.z))*Mathf.Rad2Deg;
            float yawLimit=Mathf.Lerp(27,6,RoyalLunge(t));
            return Quaternion.Euler(0,180+Mathf.Clamp(angle,-yawLimit,yawLimit),0);
        }
        public Quaternion RoyalChest(float t)
        {
            float draw=RoyalDraw(t),swing=RoyalFollow(t),lunge=RoyalLunge(t);
            float recoil=Mathf.Exp(-Mathf.Max(0,t-counterAt)*7);
            return Quaternion.Euler(1.1f*Mathf.Sin(t*2.15f)+50*lunge+2*draw-5*swing-8*recoil,
                -27*lunge-8*draw+7*swing,-4*lunge+3*draw-6*swing);
        }
        public Quaternion RoyalNeck(float t)
        {
            float draw=RoyalDraw(t),swing=RoyalFollow(t),lunge=RoyalLunge(t);
            return Quaternion.Euler(-3-1.6f*Mathf.Sin(t*2.15f)-39*lunge,21*lunge+8*draw-5*swing,2*draw+5*swing);
        }
        // Fracture and hit testing use the same neck hierarchy as the rendered skull.
        public Vector3 RoyalBrow(Vector2 size,float t)
        {
            var brow=new Vector3(0,.56f,.018f)+RoyalNeck(t)*new Vector3(0,.119f,.251f);
            return BossPosition(size,t)+RoyalFacing(size,t,target)*RoyalChest(t)*(brow*RoyalScale(size));
        }
        public Vector3 RoyalAimCenter(Vector2 size,float t,bool skull)
        {
            var pose=RoyalFacing(size,t,target)*RoyalChest(t);
            var p=skull?new Vector3(0,.56f,.018f)+RoyalNeck(t)*new Vector3(0,.076f,.055f)
                :new Vector3(0,.052f,.036f);
            return BossPosition(size,t)+pose*(p*RoyalScale(size));
        }
        const float WardClearance=.15f;
        public Vector3 SwipeGuard(Vector2 size)
        {
            // Meet the ward at arm's reach from the glass. Its screen coordinates follow
            // the committed eye position, so leaning afterwards still dodges the swipe.
            float height=RoyalHeight(size);
            return SafePalm(new Vector3(.22f*height+Mathf.Clamp(target.x*.18f,-.06f*height,.06f*height),
                Mathf.Clamp(target.y*.16f,-.06f*height,.06f*height)-.24f*height,-.53f*height));
        }

        // A headset can render several eye frames between host snapshots. The windup
        // has already committed its target and launch time. Project its pose only.
        public HuntRound PresentedRoyal(Vector2 size,float t)
        {
            if(!guidedBreach)return this;
            float launch=phaseAt+RoyalWindupHold;
            bool entering=phase==HuntPhase.Windup && t>=launch;
            if(!entering && (phase!=HuntPhase.Charge || glassAt>=0 || RoyalBrow(size,t).z>0))
                return this;
            var pose=(HuntRound)MemberwiseClone();
            if(entering)pose.Change(HuntPhase.Charge,launch);
            if(pose.glassAt<0 && pose.RoyalBrow(size,t).z<=0)pose.BreakGlass(size,t);
            return pose;
        }

        public void BreakGlass(Vector2 size,float t)
        {
            // Later attacks pass through the existing break in this run.
            if(glassAt>=0)return;
            // A slow/network-delayed frame may already show the king clear of the
            // surface. Sample his continuous trajectory to fix the fracture in place.
            float before=phaseAt,after=t;
            for(int i=0;i<12;i++)
            {
                float centre=(before+after)*.5f;
                if(RoyalBrow(size,centre).z>0)before=centre;else after=centre;
            }
            var hit=RoyalBrow(size,after);
            glassPoint=new Vector2(Mathf.Clamp(hit.x,-size.x*.44f,size.x*.44f),
                Mathf.Clamp(hit.y,-size.y*.44f,size.y*.44f));
            glassAt=after;
        }

        // Shared by the rig and the authority. The wrist describes an arc across the
        // committed ward, rather than the skull moving directly into the viewer.
        public Vector3 SwipeHand(Vector2 size,float chargeAge)
        {
            var guard=SwipeGuard(size);
            // A single Hermite swing. The two pieces have exactly the same
            // nonzero velocity at contact, so the hand carries its weight through.
            var velocity=new Vector3(3.15f,-1.48f,0);
            if(chargeAge<SwipeContact)
            {
                float u=Mathf.InverseLerp(SwipeDraw,SwipeContact,chargeAge);
                return SafePalm(guard+RoyalHeight(size)*(new Vector3(-.83f,.68f,.25f)*(1-u)*(1-u)*(1+2*u)
                    + velocity*((SwipeContact-SwipeDraw)*(u-1)*u*u)));
            }
            float v=Mathf.InverseLerp(SwipeContact,SwipeRelease,chargeAge);
            return SafePalm(guard+RoyalHeight(size)*(new Vector3(.24f,-.23f,.21f)*v*v*(3-2*v)
                + velocity*((SwipeRelease-SwipeContact)*v*(1-v)*(1-v))));
        }
        Vector3 SafePalm(Vector3 p)
        {
            p.z=Mathf.Min(p.z,-.009f);
            Vector3 d=p-target;
            float verticalGapSquared=WardClearance*WardClearance-d.x*d.x-d.z*d.z;
            if(verticalGapSquared>0)
            {
                float gap=Mathf.Sqrt(verticalGapSquared);
                p.y=target.y>=0?Mathf.Min(p.y,target.y-gap):Mathf.Max(p.y,target.y+gap);
            }
            return p;
        }
        public Vector3 defeatPosition;
    }

    // Sampling on Quest preserves the full frequency of the wrist pose. Only a
    // completed stroke crosses the link; carrying its serial tolerates packet loss.
    sealed class PalmStroke
    {
        struct Pose { public Vector3 wrist,eye; public float time; }
        readonly Pose[] history=new Pose[32];
        int next,count;
        bool latched;
        float fullExtension;
        public void Reset() { count=next=0; latched=false; }
        public bool Sample(Vector3 wrist,Vector3 eye,float now,out Vector3 direction)
        {
            direction=Vector3.zero;
            if(count>0)
            {
                var last=history[(next+history.Length-1)%history.Length];
                if(now-last.time>.12f || (wrist-last.wrist).sqrMagnitude>.09f) Reset();
            }
            var outward=wrist-eye+Vector3.up*.11f;
            if(latched)
            {
                fullExtension=Mathf.Max(fullExtension,outward.magnitude);
                if(fullExtension-outward.magnitude<.037f)
                {
                    history[(next+history.Length-1)%history.Length]=new Pose{wrist=wrist,eye=eye,time=now};
                    return false;
                }
                Reset();
            }
            history[next]=new Pose{wrist=wrist,eye=eye,time=now};
            next=(next+1)%history.Length; count=Mathf.Min(count+1,history.Length);
            for(int i=2;i<=count;i++)
            {
                var start=history[(next+history.Length-i)%history.Length];
                float dt=now-start.time;
                if(dt>.20f)break;
                if(dt<.035f)continue;
                Vector3 travel=wrist-start.wrist, relative=travel-(eye-start.eye);
                if(travel.magnitude<.07f || relative.magnitude<.07f || relative.magnitude/dt<.43f ||
                    Vector3.Dot(relative.normalized,outward.normalized)<.48f) continue;
                direction=Vector3.Slerp(travel.normalized,outward.normalized,.40f).normalized;
                latched=true; fullExtension=outward.magnitude;
                return true;
            }
            return false;
        }
    }

    public partial class BlackGateGame
    {
        HuntRound round;
        readonly HuntRound[] huntPayload=new HuntRound[1];
        bool huntLaunch, resetHuntInput;
        int lastCast, huntSelect;
        public HuntRound Hunt => s.cue==Cue.GhostHunt ? round : null;
        void OpenGhostHunt()
        {
            if (!CanOpenGhostPortal) return;
            ghostAutoStart=false;
            Begin(Cue.GhostHunt,-1);
            round=huntPayload[0]=new HuntRound();
            lastCast=head.castSerial; huntSelect=head.selectSerial; resetHuntInput=false;
        }

        bool ReadCast(out Vector3 from,out Vector3 dir)
        {
            from=head.castOrigin; dir=head.castDirection;
            bool gesture=head.castSerial!=lastCast;
            lastCast=head.castSerial;
            if (gesture) return dir.sqrMagnitude>.5f;
            var mouse=Mouse.current;
            if (live || mouse==null || !mouse.leftButton.wasPressedThisFrame) return false;
            var cam=roomView ? roomCam : pcCam;
            Ray ray=cam.ScreenPointToRay(mouse.position.ReadValue());
            from=gate.frame.InverseTransformPoint(ray.origin);
            dir=gate.frame.InverseTransformDirection(ray.direction);
            return true;
        }

        static bool InCast(Vector3 from,Vector3 dir,Vector3 point,float radius,out float distance)
        {
            Vector3 offset=point-from;
            distance=Vector3.Dot(offset,dir);
            float allowed=radius+Mathf.Min(.15f,Mathf.Max(0,distance)*.10f);
            return distance>=-.025f && distance<=4.0f && (offset-distance*dir).sqrMagnitude<=allowed*allowed;
        }

        void HuntCast(Vector3 from,Vector3 dir,float t)
        {
            if(t-round.castAt<.24f || round.Over || dir.sqrMagnitude<.5f) return;
            dir.Normalize();
            round.castAt=t; round.castHit=false; round.castFrom=from; round.castTo=from+dir*1.55f;
            if(round.phase==HuntPhase.Hunt)
            {
                int best=-1;
                float nearest=float.PositiveInfinity;
                var scene=Snapshot();
                for(int i=0;i<GhostPortal.Count;i++)
                {
                    if(round.capture[i]>=0)continue;
                    Vector3 point=GhostPortal.Position(scene,i,t,out _);
                    float size=GhostPortal.BodySize(scene,i,t,0);
                    if(size>.015f && InCast(from,dir,point,size*.92f,out float distance) && distance<nearest)
                    { nearest=distance; best=i; round.castTo=point; }
                }
                if(best<0)return;
                round.capture[best]=t; round.lastCatch=t; round.caught++; round.castHit=true;
            }
            else if(round.phase==HuntPhase.Recover && t-round.counterAt>.42f)
            {
                Vector3 skull=round.BossPosition(head.size,t);
                if(!InCast(from,dir,skull,head.size.y*.38f,out _)) return;
                round.castTo=skull; round.castHit=true; round.bossHp--; round.counterAt=t;
                if(round.bossHp==0){ round.defeatPosition=skull; round.Change(HuntPhase.Won,t); }
                else round.Windup(head.eye,head.size,t);
            }
        }

        string GhostBearing()
        {
            var scene=wire;
            if(scene==null || scene.hunt!=round) return "";
            float closest=181; Vector3 chosen=Vector3.zero;
            for(int i=0;i<GhostPortal.Count;i++)
            {
                if(round.capture[i]>=0) continue;
                Vector3 ray=GhostPortal.Position(scene,i,s.cueTime,out _)-head.eye;
                float angle=Vector3.Angle(head.forward,ray);
                if(angle<closest){closest=angle;chosen=ray;}
            }
            if(closest<35 || chosen.sqrMagnitude<.0001f)return "";
            Vector3 local=Quaternion.Inverse(Quaternion.LookRotation(head.forward))*chosen.normalized;
            if(local.y>.59f) return "Look up for a ghost";
            if(local.y<-.59f) return "Look down for a ghost";
            if(local.z<-.78f) return "There's a ghost behind you";
            return local.x<0 ? "Look left for a ghost" : "Look right for a ghost";
        }

        void TickGhostHunt()
        {
            float t=s.cueTime;
            bool select=head.selectSerial!=huntSelect;
            huntSelect=head.selectSerial;
            bool cast=ReadCast(out var origin,out var direction);
            if(resetHuntInput){cast=select=false;resetHuntInput=false;}
            if(round.Over)
            {
                bool retry=select || cast || Press(Key.R);
                if(t-round.phaseAt>1.0f && retry){s.EndCue();OpenGhostHunt();}
                return;
            }
            if(cast) HuntCast(origin,direction,t);
            float age=t-round.phaseAt;
            switch(round.phase)
            {
                case HuntPhase.Hunt:
                    if(round.caught==GhostPortal.Count && t-round.lastCatch>2.60f) round.Change(HuntPhase.Summon,t);
                    break;
                case HuntPhase.Summon:
                    if(age>1.10f) round.Windup(head.eye,head.size,t);
                    break;
                case HuntPhase.Windup:
                    if(age>1.32f) round.Change(HuntPhase.Charge,t);
                    break;
                case HuntPhase.Charge:
                    if(round.BossPosition(head.size,t).z<=0 && round.glassAt<round.phaseAt)
                    {
                        round.glassAt=t;
                        sound?.Play(Sound.Clip.Slam,Vector3.zero,false,.82f);
                        sound?.Play(Sound.Clip.Glass,Vector3.zero,false,.65f);
                    }
                    if(age>=.31f)
                    {
                        Vector3 evade=head.eye-round.target; evade.z=0;
                        if(evade.magnitude<.115f){round.hearts--;round.hurtAt=t;}
                        round.Change(round.hearts==0 ? HuntPhase.Lost : HuntPhase.Recover,t);
                    }
                    break;
                case HuntPhase.Recover:
                    if(age>2.05f) round.Windup(head.eye,head.size,t);
                    break;
            }
        }

        public string HuntInstruction()
        {
            switch(round.phase)
            {
                case HuntPhase.Hunt:
                    if(round.caught==GhostPortal.Count) return "All caught!   Watch the glass.";
                    if(round.caught>0 && s.cueTime-round.lastCatch>2.5f)
                    {
                        string bearing=GhostBearing();
                        if(bearing.Length!=0)return bearing;
                    }
                    return live ? "Cast your hand toward a ghost" : "Click a ghost   /   Arrow keys to look";
                case HuntPhase.Summon: return "Something followed them back.";
                case HuntPhase.Windup: return live ? "Lean aside!" : "Dodge!   Hold A or D";
                case HuntPhase.Charge: return "Incoming!";
                case HuntPhase.Recover: return "Strike the skull!";
                case HuntPhase.Won: return "Portal sealed!   Cast again to replay";
                default: return "Shield broken   /   Cast again to retry";
            }
        }
    }
}
