using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // Distances are metres in the surveyed screen frame. A visitor circles
    // the seated position, so looking over a shoulder reveals the same game
    // of tag that was taking place beside the screen.
    public static class GhostHouseFlight
    {
        public const int Count=8;
        public const float PortalClosed=4.17f, CourtFlight=2.56f;
        const float FlightDuration=2.24f, GlassFraction=.84f, CaptureFraction=.27f;
        const float SpiralSeconds=(GlassFraction-CaptureFraction)*FlightDuration;
        const float Sweep=1.35f*2*Mathf.PI;
        const float StartSweepRate=.45f, EndSweepRate=1.23f;
        const float AlignedFraction=.22f;
        const float ApproachSweep=.5f*Sweep*StartSweepRate*CaptureFraction/(GlassFraction-CaptureFraction);
        public static float Departed => CrossAge(Count-1)+CourtFlight;
        static float Launch(int slot) => .37f+.17f*slot;
        public static float Flight(int slot,float age) => Mathf.Clamp01((age-Launch(slot))/FlightDuration);
        public static bool FollowsTangent(int slot,float age) => Flight(slot,age)>=AlignedFraction;
        public static float CrossAge(int slot) => Launch(slot)+FlightDuration*GlassFraction;
        public static Vector3 PortalCentre(Vector2 size) => new Vector3(0,size.y*.065f,0);
        static readonly Color[] colours = {
            new Color32(131,229,219,255), new Color32(199,180,244,255),
            new Color32(255,208,145,255), new Color32(161,207,248,255),
            new Color32(249,181,193,255), new Color32(181,234,181,255),
            new Color32(156,198,247,255), new Color32(239,188,232,255)
        };
        public static Color Accent(int slot) => colours[slot];

        static float Ease(float t,float begin,float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(begin,end,t));

        static float Unwind(float seconds) => Sweep*EndSweepRate/SpiralSeconds*seconds/(1+2.15f*seconds);

        static float Peek(float t)
        {
            // The little one holds its hiding place, then peeks from the
            // opposite side. Its partner turns and answers each reveal.
            float beat=Mathf.Repeat(t+1.1f,7.6f);
            return Ease(beat,.85f,1.7f)-2*Ease(beat,3.5f,4.65f)+Ease(beat,6.5f,7.5f);
        }

        static Vector3 HangOut(int slot,float t,Vector3 seat,Vector2 size)
        {
            float front=Mathf.Clamp(-seat.z-.16f,.08f,.68f);
            if(slot<2)
            {
                // On each pass the leader eases off while the chaser overtakes
                // it. Their paths separate vertically at the point of tagging.
                float side=slot==0?-1f:1f;
                float turn=t*.46f+.80f;
                float pass=Mathf.Sin(turn);
                float angle=.46f*t-.30f+.33f*Mathf.Sin(turn*2)+side*.26f*pass;
                float z=Mathf.Cos(angle);
                float depth=.80f*z/(1+(.80f/front-1)*Mathf.Max(0,z));
                float cross=1-pass*pass;
                float height=.22f+.055f*Mathf.Sin(t*1.8f+slot)+side*(.05f+.03f*cross);
                // Fly higher at the front when the chair is close to the glass.
                height+=Mathf.Max(0,.54f-front)*Mathf.Max(0,z);
                float orbitX=.77f*Mathf.Sin(angle);
                // The greeter and its little friend own the front-left pocket.
                // Hop over them when the chase passes rather than intersecting.
                height+=.42f*(1-Ease(Mathf.Abs(orbitX+.37f),.16f,.39f))*Ease(z,.12f,.68f);
                return seat+new Vector3(orbitX,height,depth);
            }

            if(slot>=4 && slot<6)
            {
                // Two low playmates weave within a seated player's reach.
                float beat=t*.93f+(slot-4)*Mathf.PI;
                float lateral=.365f+.135f*Mathf.Sin(beat);
                float depth=front*(.77f+.13f*Mathf.Cos(beat));
                float height=-.13f+.085f*Mathf.Cos(beat)+.026f*Mathf.Sin(2*beat);
                return seat+new Vector3(lateral,height,depth);
            }
            if(slot>=6)
            {
                // A second chase takes the long way around the chair at elbow height.
                float angle=-t*.51f+1.50f+(slot-6)*.42f+.13f*Mathf.Sin(t*.91f+slot);
                float z=Mathf.Cos(angle);
                float depth=.69f*z/(1+(.69f/front-1)*Mathf.Max(0,z));
                return seat+new Vector3(.68f*Mathf.Sin(angle),-.29f+.047f*Mathf.Sin(2*angle+slot),depth);
            }

            float peek=Peek(t);
            float x=-Mathf.Clamp(size.x*.52f+.06f,.32f,.49f);
            float near=front*.76f;
            if(slot==2)
                return seat+new Vector3(x-.046f*peek, .12f+.036f*Mathf.Sin(t*2f)
                    +.045f*Mathf.Abs(peek), near+.024f*Mathf.Sin(t*1.7f));
            return seat+new Vector3(x+.17f*peek, .29f+.042f*Mathf.Cos(t*2.2f)
                +.06f*Mathf.Abs(peek), near+.08f+.017f*Mathf.Cos(t*1.4f));
        }

        public static Vector3 Position(int slot,float cueTime,Vector3 seat,Vector2 monitor,float openingAge=-1f)
        {
            float u=Flight(slot,openingAge);
            Vector3 launch=HangOut(slot,u<=0?cueTime:cueTime-openingAge+Launch(slot),seat,monitor);
            launch.z=Mathf.Min(-.115f,launch.z);
            if(u<=0)return launch;
            var centre=PortalCentre(monitor);
            float aperture=GhostHouseMouth.Radius(monitor);
            float intakeRadius=Mathf.Clamp(aperture*2.42f,.125f,.28f);
            float throatRadius=aperture*(.32f+.05f*(slot%3));
            float entryDepth=Mathf.Clamp(-seat.z*.40f,.085f,.29f);
            var initial=new Vector2(launch.x-centre.x,(launch.y-centre.y)/.90f);
            float initialAngle=Mathf.Atan2(initial.y,initial.x);
            float startAngle=initialAngle+ApproachSweep;
            float spiralTime=Mathf.Clamp01((u-CaptureFraction)/(GlassFraction-CaptureFraction));
            float angle=startAngle+Sweep*spiralTime*(StartSweepRate+spiralTime*(.87f-.32f*spiralTime));
            float radius=Mathf.Lerp(intakeRadius,throatRadius,Mathf.SmoothStep(0,1,spiralTime));
            float insideTime=openingAge-CrossAge(slot);
            if(insideTime>=0)
            {
                // Keep the exact angular and axial velocity through the glass.
                // The vortex unwinds into eight outward arcs down the courtyard.
                float depth=entryDepth*2.7f/SpiralSeconds*insideTime+.50f*insideTime*insideTime;
                float unwind=Unwind(insideTime);
                angle+=unwind;
                float spread=1-Mathf.Exp(-3.2f*insideTime*insideTime);
                // Neighbours that joined from the same side fan out toward
                // separate arches. The lateral offset and its speed start at zero.
                float lane=slot*2.399963f+Sweep+unwind;
                float laneRadius=throatRadius+Mathf.Min(monitor.x,monitor.y)*.81f;
                var offset=Vector2.Lerp(new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,
                                        new Vector2(Mathf.Cos(lane),Mathf.Sin(lane))*laneRadius,spread);
                // The distant arches stand just above the causeway. Flatten the
                // vertical arc there so even the highest ghost stays in the picture.
                return centre+new Vector3(offset.x,offset.y*(.90f-.25f*spread),depth);
            }
            var rimOffset=new Vector3(Mathf.Cos(angle),.90f*Mathf.Sin(angle),0)*radius;
            if(u<=CaptureFraction)
            {
                // Enter from this visitor's own side of the ring. Accelerating
                // in angle before tightening the radius avoids a braking U-turn.
                float f=u/CaptureFraction,t=Mathf.SmoothStep(0,1,f);
                float a=initialAngle+ApproachSweep*f*f;
                float r=Mathf.Lerp(initial.magnitude,intakeRadius,t);
                var approach=centre+new Vector3(r*Mathf.Cos(a),.90f*r*Mathf.Sin(a),Mathf.Lerp(launch.z,-entryDepth,t));
                float behind=Ease(seat.z-launch.z,-.06f,.16f);
                float shoulder=Mathf.Cos(initialAngle+ApproachSweep*.25f)>=0?1:-1;
                approach.x+=shoulder*.30f*behind*16*t*t*(1-t)*(1-t);
                var idle=HangOut(slot,cueTime,seat,monitor);
                idle.z=Mathf.Min(-.115f,idle.z);
                return Vector3.Lerp(idle,approach,Ease(f,0,.38f));
            }
            float pull=spiralTime*spiralTime*(.30f+.70f*spiralTime);
            var q=centre+rimOffset;
            q.z=-entryDepth*(1-pull);
            return q;
        }

        public static float Scale(int slot,float cueTime,float openingAge=-1f)
        {
            float size=slot==2?.089f:slot==3||slot==5?.065f:.079f;
            float u=Flight(slot,openingAge);
            float since=openingAge-CrossAge(slot);
            float silhouette=1-.12f*Ease(u,.46f,GlassFraction);
            return size*Ease(cueTime,0,.47f)*silhouette*(1-Ease(since,CourtFlight-.28f,CourtFlight));
        }

        static float Facing(int slot,float cueTime,Vector3 seat,Vector2 monitor,float openingAge)
        {
            Vector3 at=Position(slot,cueTime,seat,monitor,openingAge);
            int partner=slot^1;
            Vector3 friend=Position(partner,cueTime,seat,monitor,openingAge)-at;
            Vector3 viewer=seat-at;
            viewer.y=friend.y=0;
            // Remain readable from the chair, with enough play in the turn
            // for the two faces to follow each other through a pass.
            Vector3 look=viewer.normalized*.75f+friend.normalized*.67f;
            return Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg;
        }

        public static float EyeVisibility(float distance) => Ease(distance,.25f,.45f);

        public static Vector3 Tangent(int slot,float clock,Vector3 seat,Vector2 monitor,float age)
        {
            // Lead the bend by a few milliseconds. This short chord damps sharp
            // changes at the shoulder and points the hood toward its next footprint.
            const float ahead=1f/60f,behind=1f/480f;
            return (Position(slot,clock+ahead,seat,monitor,age+ahead)-
                    Position(slot,clock-behind,seat,monitor,age-behind)).normalized;
        }

        public static Quaternion Rotation(int slot,float clock,Vector3 seat,Vector2 monitor,float age,Vector3 position,Vector3 tangent)
        {
            // The crown is local +Y. Local +Z is the embroidered face.
            float flight=Flight(slot,age);
            float weight=Ease(flight,0,AlignedFraction);
            Quaternion rest=Quaternion.identity;
            if(weight<1)
            {
                float launch=Launch(slot);
                float idleClock=clock-Mathf.Max(0,age-launch);
                float yaw=Facing(slot,Mathf.Max(0,idleClock-.16f),seat,monitor,Mathf.Min(age,launch));
                rest=Quaternion.Euler(3*Mathf.Sin(idleClock*2.2f+slot),yaw,5*Mathf.Cos(idleClock*1.6f+slot));
                if(weight<=0)return rest;
                // Aim the pickup at a fixed point of the approaching curve. A
                // changing target can switch sides of the 180-degree arc mid-turn.
                float join=launch+AlignedFraction*FlightDuration,joinClock=idleClock+join-launch;
                position=Position(slot,joinClock,seat,monitor,join);
                tangent=Tangent(slot,joinClock,seat,monitor,join);
            }
            // Use the ring as the roll reference. It remains well-defined at the
            // top and bottom of the orbit and as the flight turns into screen depth.
            var radius=position-PortalCentre(monitor);
            float angle=Mathf.Atan2(radius.y/.90f,radius.x);
            float inside=age-CrossAge(slot);
            if(inside>0)
            {
                // Carry the last orbital frame through the crossing. Looking up
                // the angle from the outgoing lane could spin the face at its centre.
                float cross=CrossAge(slot);
                var seam=Position(slot,clock-inside,seat,monitor,cross)-PortalCentre(monitor);
                float entry=Mathf.Atan2(seam.y/.90f,seam.x);
                float lane=slot*2.399963f+Sweep;
                float toLane=Mathf.DeltaAngle(entry*Mathf.Rad2Deg,lane*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                angle=entry+toLane*Ease(inside,0,.44f)+Unwind(inside);
            }
            var rimTangent=new Vector3(-Mathf.Sin(angle),.90f*Mathf.Cos(angle),0).normalized;
            var rimPose=Quaternion.LookRotation(Vector3.back,rimTangent);
            var steer=Quaternion.FromToRotation(rimTangent,tangent);
            var pose=steer*rimPose;
            if(weight<1)return Quaternion.Slerp(rest,pose,weight);
            float bank=-140*Ease(inside,-.16f,.44f);
            return Quaternion.AngleAxis(bank,tangent)*pose;
        }
    }

    // One contact cycle per visitor. Track motion relative to the moving cloak
    // so a finger passing through between two hand samples still reaches it.
    public struct GhostHouseTap
    {
        Vector3? previousLeft, previousRight;
        Vector3 recoil;
        bool touching, playing;
        float age;
        public Vector3 Offset { get; private set; }
        public float Squash { get; private set; }
        public bool Triggered { get; private set; }

        static bool Entered(Vector3? previous,Vector3? current,float radius,out Vector3 contact)
        {
            contact=default;
            if(!previous.HasValue || !current.HasValue)return false;
            Vector3 a=previous.Value, travel=current.Value-a;
            float length=travel.sqrMagnitude;
            if(a.sqrMagnitude<=radius*radius || length>.35f*.35f || length<1e-9f)return false;
            float along=Mathf.Clamp01(-Vector3.Dot(a,travel)/length);
            Vector3 closest=a+along*travel;
            if(closest.sqrMagnitude>radius*radius)return false;
            // Recover the entry face, including for a fast poke through the centre.
            float entry=along-Mathf.Sqrt(Mathf.Max(0,radius*radius-closest.sqrMagnitude)/length);
            contact=a+Mathf.Clamp01(entry)*travel;
            return true;
        }

        public void Step(float dt,Vector3 centre,float scale,Vector3? left,Vector3? right)
        {
            Triggered=false;
            if(dt<=0 || dt>.15f || scale<.03f){this=default;return;}
            Vector3? l=left-centre, r=right-centre;
            float radius=.66f*scale+.012f;
            if(!touching && (!playing || age>.26f) &&
                (Entered(previousLeft,l,radius,out var face) || Entered(previousRight,r,radius,out face)))
            {
                recoil=(-face.normalized+Vector3.up*.30f).normalized*(scale*.88f);
                touching=playing=Triggered=true;
                age=0;
            }
            float release=radius+.035f;
            if(!(l.HasValue && l.Value.sqrMagnitude<release*release) &&
               !(r.HasValue && r.Value.sqrMagnitude<release*release))touching=false;
            previousLeft=l; previousRight=r;
            if(!playing)return;
            age+=dt;
            if(age>=.62f){playing=false;Offset=Vector3.zero;Squash=0;return;}
            float push=Mathf.SmoothStep(0,1,age/.10f)*(1-Mathf.SmoothStep(0,1,(age-.105f)/.49f));
            Offset=recoil*push+Vector3.up*(scale*.13f*Mathf.Sin(push*Mathf.PI));
            Squash=.19f*Mathf.Sin(Mathf.Min(1,age/.14f)*Mathf.PI)
                  -.085f*Mathf.Sin(Mathf.Clamp01((age-.14f)/.31f)*Mathf.PI);
        }
    }

    sealed class GhostHouseVisitors
    {
        readonly Transform root;
        readonly Transform[] figures=new Transform[GhostHouseFlight.Count];
        readonly MeshRenderer[] roomBodies=new MeshRenderer[GhostHouseFlight.Count];
        readonly MeshRenderer[] courtBodies=new MeshRenderer[GhostHouseFlight.Count];
        readonly Material[] fabrics=new Material[GhostHouseFlight.Count];
        readonly GhostHouseTap[] taps=new GhostHouseTap[GhostHouseFlight.Count];
        int seed;
        readonly Mesh shroud;
        static readonly int Motion=Shader.PropertyToID("_VeilMotion");
        static readonly int Eyes=Shader.PropertyToID("_Eyes");
        static readonly int Lamp=Shader.PropertyToID("_LampDirection");

        public GhostHouseVisitors(Kit kit,Transform frame,bool inside,bool outside)
        {
            root=Kit.Node(frame,"Lantern house visitors",Vector3.zero,Realm.RoomLayer);
            root.gameObject.SetActive(false);
            shroud=LanternVeil.Create();
            var shader=kit.Shader("BlackGate/LanternVisitor");
            for(int i=0;i<figures.Length;i++)
            {
                var cloth=fabrics[i]=kit.Own(new Material(shader));
                cloth.SetColor("_Accent",GhostHouseFlight.Accent(i));
                var t=figures[i]=Kit.Node(root,"Lantern spirit "+(i+1),Vector3.zero,Realm.RoomLayer);
                if(outside) roomBodies[i]=Half(t,cloth,false);
                if(inside) courtBodies[i]=Half(t,cloth,true);
            }
        }

        MeshRenderer Half(Transform figure,Material cloth,bool screen)
        {
            var mesh=Kit.Node(figure,screen?"Court half":"Room half",Vector3.zero,screen?Realm.ScreenLayer:Realm.RoomLayer);
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=shroud;
            var body=mesh.gameObject.AddComponent<MeshRenderer>();
            body.sharedMaterial=cloth;
            body.renderingLayerMask=screen?Realm.ScreenLight:Realm.RoomLight;
            body.shadowCastingMode=ShadowCastingMode.Off; body.receiveShadows=false;
            var side=new MaterialPropertyBlock();
            side.SetFloat("_GhostHalf",screen?1:-1);
            body.SetPropertyBlock(side);
            return body;
        }

        public void Apply(GateWire w,float dt)
        {
            var run=w.rogue;
            bool playing=w.Is(Cue.RogueRun) && run!=null && run.titleStarted &&
                (run.phase==RoguePhase.Title || run.phase==RoguePhase.Opening);
            float age=playing && run.phase==RoguePhase.Opening && run.openingReady ? w.cueTime-run.phaseAt : -1f;
            bool show=playing && age<GhostHouseFlight.Departed;
            if(root.gameObject.activeSelf!=show || (show && seed!=run.seed))
            {
                System.Array.Clear(taps,0,taps.Length);
                if(show)seed=run.seed;
                root.gameObject.SetActive(show);
            }
            if(!show)return;
            bool interactive=run.phase==RoguePhase.Title && !w.paused;
            Vector3? left=(w.titleTipsMask&1)!=0?(Vector3?)w.titleLeftTip:null;
            Vector3? right=(w.titleTipsMask&2)!=0?(Vector3?)w.titleRightTip:null;
            for(int i=0;i<figures.Length;i++)
            {
                var t=figures[i];
                float clock=w.cueTime;
                Vector3 p=GhostHouseFlight.Position(i,clock,w.seat,w.size,age);
                float scale=GhostHouseFlight.Scale(i,clock,age)*GhostHouseFlight.EyeVisibility(Vector3.Distance(p,w.eye));
                bool drawCourt=courtBodies[i] && p.z > -scale*1.8f;
                bool drawRoom=roomBodies[i] && p.z < scale*1.8f;
                bool visible=scale>.0001f && (drawCourt || drawRoom);
                if(t.gameObject.activeSelf!=visible)t.gameObject.SetActive(visible);
                if(!visible){taps[i]=default;continue;}
                if(courtBodies[i])courtBodies[i].enabled=drawCourt;
                if(roomBodies[i])roomBodies[i].enabled=drawRoom;
                taps[i].Step(w.paused ? 0 : dt,p,scale,interactive ? left : null,interactive ? right : null);
                Vector3 nudged=p+taps[i].Offset;
                if(age<0)nudged.z=Mathf.Min(-.115f,nudged.z);
                t.localPosition=nudged;
                var friend=GhostHouseFlight.Position(i^1,clock,w.seat,w.size,age)-p;
                var previous=GhostHouseFlight.Position(i,Mathf.Max(0,clock-.07f),w.seat,w.size,age-.07f);
                float nod=Mathf.Sin(clock*2.2f+i);
                var tangent=age>=0 ? GhostHouseFlight.Tangent(i,clock,w.seat,w.size,age) : Vector3.zero;
                var rotation=GhostHouseFlight.Rotation(i,clock,w.seat,w.size,age,p,tangent);
                t.localRotation=rotation;
                float flight=GhostHouseFlight.Flight(i,age);
                float funnelStretch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.76f,flight))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1,flight)));
                float squeeze=taps[i].Squash-.035f*Mathf.Sin(flight*Mathf.PI)-.045f*funnelStretch;
                t.localScale=new Vector3(1-.026f*nod+.56f*squeeze,1+.045f*nod-squeeze,1-.026f*nod+.56f*squeeze)*scale;
                var localFriend=Quaternion.Inverse(rotation)*friend.normalized;
                var drag=Quaternion.Inverse(rotation)*Vector3.ClampMagnitude((previous-p)*5f,.19f);
                float blinkPhase=Mathf.Repeat(clock+i*1.43f,4.35f+.37f*i);
                float eyeOpen=Mathf.SmoothStep(.12f,1,Mathf.InverseLerp(.025f,.118f,Mathf.Abs(blinkPhase-1.8f)));
                var cloth=fabrics[i];
                cloth.SetVector(Eyes,new Vector4(localFriend.x*.044f,localFriend.y*.026f,eyeOpen*(1-3*Mathf.Max(0,squeeze)),0));
                cloth.SetVector(Motion,new Vector4(drag.x,drag.z,clock,i*1.72f));
                cloth.SetVector(Lamp,root.TransformDirection(-p.normalized));
            }
        }

        public void Dispose()
        {
            if(root)Object.Destroy(root.gameObject);
            if(shroud)Object.Destroy(shroud);
        }
    }

    // A closed veil with a domed crown, rolled petal hem and a cupped underside.
    // Analytic sample normals join both sides of the UV seam, including under the hem.
    public static class LanternVeil
    {
        public const int Sectors=48, Bands=28;
        public static readonly Bounds AnimatedBounds=new Bounds(new Vector3(0,.04f,0),new Vector3(1.75f,1.75f,1.75f));
        static float Cubic(float a,float b,float c,float d,float t)
        {
            float s=1-t;
            return s*s*s*a+3*s*s*t*b+3*s*t*t*c+t*t*t*d;
        }

        static Vector3 Surface(float angle,float h)
        {
            float radius,y;
            if(h<.16f)
            {
                float t=h/.16f;
                radius=Cubic(0,.30f,.57f,.57f,t);
                y=Cubic(-.39f,-.39f,-.70f,-.47f,t);
            }
            else if(h<.55f)
            {
                float t=(h-.16f)/.39f;
                radius=Cubic(.57f,.57f,.51f,.51f,t);
                y=Cubic(-.47f,-.25f,-.025f,.155f,t);
            }
            else
            {
                float t=(h-.55f)/.45f*Mathf.PI*.5f;
                radius=.51f*Mathf.Cos(t);
                y=.155f+.57f*Mathf.Sin(t);
            }
            float skirt=Mathf.SmoothStep(0,1,Mathf.Clamp01((.53f-h)/.37f))
                *Mathf.SmoothStep(0,1,Mathf.Clamp01(radius/.47f));
            float pleat=Mathf.Cos(angle*4+.35f+.45f*h);
            radius*=1+skirt*(.064f*pleat+.025f*Mathf.Sin(3*angle-.45f));
            y-=skirt*(.079f*pleat+.021f*Mathf.Cos(3*angle-.45f));
            return new Vector3(radius*Mathf.Sin(angle),y,radius*.89f*Mathf.Cos(angle)-.045f*skirt);
        }

        public static void BuildGeometry(out Vector3[] vertices,out Vector3[] normals,out Vector2[] tex,out int[] triangles)
        {
            int stride=Sectors+1;
            vertices=new Vector3[stride*(Bands+1)];
            normals=new Vector3[vertices.Length];
            tex=new Vector2[vertices.Length];
            triangles=new int[Sectors*(Bands-1)*6];
            int write=0;
            for(int j=0;j<=Bands;j++)
            {
                float h=j/(float)Bands;
                for(int i=0;i<=Sectors;i++)
                {
                    int index=j*stride+i;
                    float u=i/(float)Sectors, angle=(u-.5f)*2*Mathf.PI;
                    vertices[index]=Surface(angle,h);
                    tex[index]=new Vector2(u,h);
                    if(j==0 || j==Bands)
                        normals[index]=j==0?Vector3.down:Vector3.up;
                    else
                    {
                        var longitude=Surface(angle+.001f,h)-Surface(angle-.001f,h);
                        var latitude=Surface(angle,h+.001f)-Surface(angle,h-.001f);
                        normals[index]=Vector3.Cross(longitude.normalized,latitude.normalized).normalized;
                    }
                    if(i==Sectors || j==Bands)continue;
                    if(j>0)
                    {
                        triangles[write++]=index; triangles[write++]=index+1; triangles[write++]=index+stride;
                    }
                    if(j<Bands-1)
                    {
                        triangles[write++]=index+1; triangles[write++]=index+stride+1; triangles[write++]=index+stride;
                    }
                }
            }
        }

        public static Mesh Create()
        {
            BuildGeometry(out var vertices,out var normals,out var tex,out var triangles);
            var veil=new Mesh{name="Lantern spirit · pearl veil"};
            veil.vertices=vertices; veil.normals=normals; veil.uv=tex; veil.triangles=triangles;
            // Vertex animation includes a small cloth displacement outside the rest pose.
            veil.bounds=AnimatedBounds;
            return veil;
        }
    }
}
