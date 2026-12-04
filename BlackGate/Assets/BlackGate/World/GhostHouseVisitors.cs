using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // Distances are metres in the surveyed screen frame. A visitor circles
    // the seated position, so looking over a shoulder reveals the same game
    // of tag that was taking place beside the screen.
    public static class GhostHouseFlight
    {
        public const int Count=4;
        public const float Departed=3.30f;
        static readonly Color[] colours = {
            new Color32(131,229,219,255), new Color32(199,180,244,255),
            new Color32(255,208,145,255), new Color32(161,207,248,255)
        };
        public static Color Accent(int slot) => colours[slot];

        static float Ease(float t,float begin,float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(begin,end,t));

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
            Vector3 p=HangOut(slot,cueTime,seat,monitor);
            // Follow the same idle path through START; add a gradual outward
            // flourish as the cards light. Front guests clear the card fan.
            float goodbye=Ease(openingAge,1.45f,Departed);
            Vector3 radial=p-seat; radial.y=0;
            if(radial.sqrMagnitude>.0001f)
            {
                radial.Normalize();
                p+=new Vector3(radial.x*.30f,.23f,Mathf.Min(0,radial.z)*.22f)*goodbye;
            }
            p.z=Mathf.Min(-.115f,p.z);
            return p;
        }

        public static float Scale(int slot,float cueTime,float openingAge=-1f)
        {
            float size=slot==3?.087f:slot==2?.119f:.106f;
            return size*Ease(cueTime,0,.47f)*(1-Ease(openingAge,2.15f,Departed));
        }

        public static float Facing(int slot,float cueTime,Vector3 seat,Vector2 monitor,float openingAge=-1f)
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
    }

    sealed class GhostHouseVisitors
    {
        readonly Transform root;
        readonly Transform[] figures=new Transform[GhostHouseFlight.Count];
        readonly Material[] fabrics=new Material[GhostHouseFlight.Count];
        readonly Mesh shroud;
        static readonly int Clock=Shader.PropertyToID("_CueClock");
        static readonly int Bend=Shader.PropertyToID("_Bend");

        public GhostHouseVisitors(Kit kit,Transform frame)
        {
            root=Kit.Node(frame,"Lantern house visitors",Vector3.zero,Realm.RoomLayer);
            root.gameObject.SetActive(false);
            shroud=GhostPortal.MakeShroud();
            var shader=kit.Shader("BlackGate/Apparition");
            for(int i=0;i<figures.Length;i++)
            {
                var cloth=fabrics[i]=kit.Own(new Material(shader));
                cloth.SetColor("_Accent",GhostHouseFlight.Accent(i));
                var t=figures[i]=Kit.Node(root,"Lantern spirit "+(i+1),Vector3.zero,Realm.RoomLayer);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=shroud;
                var mesh=t.gameObject.AddComponent<MeshRenderer>();
                mesh.sharedMaterial=cloth;
                mesh.renderingLayerMask=Realm.RoomLight;
                mesh.shadowCastingMode=ShadowCastingMode.Off; mesh.receiveShadows=false;
            }
        }

        public void Apply(GateWire w)
        {
            var run=w.rogue;
            bool playing=w.Is(Cue.RogueRun) && run!=null && run.titleStarted &&
                (run.phase==RoguePhase.Title || run.phase==RoguePhase.Opening);
            float age=playing && run.phase==RoguePhase.Opening && run.openingReady ? w.cueTime-run.phaseAt : -1f;
            bool show=playing && age<GhostHouseFlight.Departed;
            if(root.gameObject.activeSelf!=show)root.gameObject.SetActive(show);
            if(!show)return;
            for(int i=0;i<figures.Length;i++)
            {
                var t=figures[i];
                float clock=w.cueTime;
                Vector3 p=GhostHouseFlight.Position(i,clock,w.seat,w.size,age);
                t.localPosition=p;
                float facing=GhostHouseFlight.Facing(i,clock,w.seat,w.size,age);
                float nod=Mathf.Sin(clock*2.2f+i);
                t.localRotation=Quaternion.Euler(4*nod,facing,6*Mathf.Cos(clock*1.6f+i));
                float scale=GhostHouseFlight.Scale(i,clock,age)*GhostHouseFlight.EyeVisibility(Vector3.Distance(p,w.eye));
                t.localScale=new Vector3(1-.026f*nod,1+.045f*nod,1-.026f*nod)*scale;
                var cloth=fabrics[i];
                cloth.SetFloat(Clock,clock);
                cloth.SetVector(Bend,new Vector4(-.105f*Mathf.Sin(clock*1.65f+i),0,-.085f,0));
            }
        }

        public void Dispose()
        {
            if(root)Object.Destroy(root.gameObject);
            if(shroud)Object.Destroy(shroud);
        }
    }
}
