using UnityEngine;
using Sculpt=BlackGate.PortalSkeleton.Sculpt;

namespace BlackGate
{
    static class LanternSculpt
    {
        static readonly Color Gourd=new Color(.98f,.22f,.035f), Gold=new Color(1f,.59f,.075f);
        static float Triangle(Vector2 p,Vector2 a,Vector2 b,Vector2 c)
        {
            float Side(Vector2 l,Vector2 r) => ((r.x-l.x)*(p.y-l.y)-(r.y-l.y)*(p.x-l.x))/(r-l).magnitude;
            return Mathf.Min(Side(a,b),Mathf.Min(Side(b,c),Side(c,a)));
        }
        static float Cut(Vector3 point)
        {
            float x=Mathf.Abs(point.x),y=point.y;
            float eye=Triangle(new Vector2(x,y),new Vector2(.10f,.065f),new Vector2(.62f,.065f),new Vector2(.47f,.39f));
            float nose=Triangle(new Vector2(x,y),new Vector2(-.11f,-.11f),new Vector2(.11f,-.11f),new Vector2(0,.066f));
            // The opening curls up at the ends and leaves alternating carved teeth.
            float upper=-.18f+.42f*x*x;
            float lower=-.40f+.68f*x*x;
            if((x>.11f && x<.215f) || (x>.38f && x<.46f)) upper-=.09f;
            if(x<.075f || (x>.26f && x<.34f)) lower+=.075f;
            float grin=Mathf.Min(.64f-x,Mathf.Min(upper-y,y-lower));
            return Mathf.Max(eye,Mathf.Max(nose,grin));
        }
        public static Mesh Make(Sculpt s)
        {
            const int xCount=128,yCount=72;
            var p=new Vector3[(yCount+1)*xCount]; var colors=new Color[p.Length];
            var tri=new int[yCount*xCount*6]; int index=0;
            for(int j=0;j<=yCount;j++)
            {
                float latitude=Mathf.PI*(j/(float)yCount-.5f);
                float y=Mathf.Sin(latitude),ring=Mathf.Cos(latitude);
                for(int i=0;i<xCount;i++)
                {
                    float a=i*(2*Mathf.PI/xCount);
                    float fold=Mathf.Pow((1+Mathf.Cos(a*11+.21f*y))*.5f,3.4f);
                    var point=new Vector3(Mathf.Sin(a)*ring*(1-.072f*fold),.79f*y,Mathf.Cos(a)*ring*(1-.072f*fold));
                    point.y-=Mathf.Sign(y)*.087f*Mathf.Pow(Mathf.Abs(y),8);
                    float vein=.5f+.5f*Mathf.Cos(a*67+y*4+.4f*Mathf.Cos(a*13));
                    Color col=Color.Lerp(Gourd,Gold,.24f*(1-fold)+.055f*vein)*(.74f+.26f*(1-fold));
                    if(point.z>0)
                    {
                        float d=Cut(point);
                        float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.019f,.017f,d));
                        float inside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,.051f,d));
                        point.z-=edge*.095f;
                        Color cut=Color.Lerp(new Color(.21f,.042f,.013f),new Color(1,.80f,.25f),inside);
                        col=Color.Lerp(col,cut,edge);
                    }
                    int n=j*xCount+i;p[n]=point;colors[n]=col;
                    if(j==yCount)continue;
                    int next=j*xCount+(i+1)%xCount;
                    tri[index++]=n;tri[index++]=next;tri[index++]=n+xCount;
                    tri[index++]=next;tri[index++]=next+xCount;tri[index++]=n+xCount;
                }
            }
            s.Geometry(p,colors,tri);
            var leaf=new Color(.21f,.48f,.16f);
            s.Oval(new Vector3(-.043f,.74f,0),new Vector3(.103f,.20f,.09f),Quaternion.Euler(0,0,23),new Color(.30f,.38f,.09f));
            s.Oval(new Vector3(-.14f,.888f,0),new Vector3(.082f,.13f,.075f),Quaternion.Euler(0,0,48),new Color(.40f,.45f,.15f));
            var leafA=new Vector3(.025f,.73f,.08f);var leafB=new Vector3(.38f,.77f,.21f);
            var ridge=(leafA+leafB)*.5f+Vector3.up*.08f; var mid=(leafA+leafB)*.5f;
            foreach(int sign in new[]{-1,1})
            {
                var edge=mid+Vector3.forward*(.11f*sign);
                s.Facet(leafA,ridge,edge,leaf);s.Facet(ridge,leafB,edge,leaf);
            }
            for(int side=-1;side<=1;side+=2)
                s.Oval(new Vector3(side*.40f,-.68f,.075f),new Vector3(.19f,.12f,.26f),new Color(.20f,.079f,.17f));
            return s.Finish("Carved honey lantern");
        }
    }

    // Geometry exists only in the isolated, simulated PC room preview. The real
    // headset shows the player's own hands and only the runes are added over them.
    sealed class PreviewGauntlet
    {
        readonly Transform root,pivot;
        internal static readonly Vector3 PalmSurface=new Vector3(0,-.008f,.011f);
        readonly Transform[,] digits=new Transform[5,3];
        readonly Quaternion[,] digitRest=new Quaternion[5,3];
        readonly Mesh glove,cuff;

        public PreviewGauntlet(Kit kit,Transform frame)
        {
            root=Kit.Node(frame,"Simulated casting hand",Vector3.zero,Realm.RoomLayer);
            pivot=Kit.Node(root,"Casting wrist",Vector3.zero,Realm.RoomLayer);
            pivot.localScale=Vector3.one*.83f;
            glove=CastingGlove.Fit(kit,pivot,digits,digitRest);
            cuff=CastingGlove.Sleeve(kit,pivot);
            root.gameObject.SetActive(false);
        }
        public void Apply(GateWire w,RogueRun run)
        {
            bool show=w.simulatedPalm && w.palmValid && (run.phase==RoguePhase.Wave || run.phase==RoguePhase.Boss);
            if(root.gameObject.activeSelf!=show)root.gameObject.SetActive(show);
            if(!show)return;

            static float Gesture(float age,float peak,float holdUntil,float end) =>
                Ease.InOut(0,peak,age)*(1-Ease.InOut(holdUntil,end,age));
            float t=w.cueTime;
            RogueCast last=null;
            foreach(var shot in run.casts)
                if(shot!=null && shot.id>0 && shot.at<=t && (last==null || shot.id>last.id)) last=shot;
            float castAge=last==null ? -1 : t-last.at;
            float release=Gesture(castAge,.060f,.095f,.27f);
            float recoil=Gesture(castAge-.085f,.055f,.075f,.23f);
            float recall=Gesture(t-run.recallAt,.22f,.38f,.79f);
            float hit=Gesture(t-(run.boss?.hurtAt??-100),.086f,.14f,.52f);
            float relaxed=(1-release)*(1-recall)*(1-hit);

            var sightline=(w.palm-w.eye).normalized;
            if(sightline.sqrMagnitude<.1f) sightline=Vector3.forward;
            var aim=w.palmForward.sqrMagnitude>.01f ? w.palmForward.normalized : sightline;
            if(last!=null && (last.to-last.from).sqrMagnitude>.0001f)
                aim=Vector3.Slerp(aim,(last.to-last.from).normalized,release);
            // Let the cursor wander without twisting the wrist past the forearm.
            var arm=Vector3.RotateTowards(sightline,aim,(8+30*release)*Mathf.Deg2Rad,0);
            root.localPosition=w.palm;
            root.localRotation=Quaternion.LookRotation(arm,Vector3.up);
            float breath=Mathf.Sin(t*1.65f);
            var wrist=Quaternion.Euler(5+1.4f*breath-13*release+11*recoil-12*recall-22*hit,
                -42+14*relaxed+30*release-19*recall+15*hit,-24+26*release-17*recall+43*hit);
            pivot.localRotation=wrist;
            // All rotation takes place about the emitting surface. At release the
            // bolt, visual palm and tracking coordinate share the same world point.
            pivot.localPosition=-(wrist*Vector3.Scale(PalmSurface,pivot.localScale));
            for(int i=0;i<5;i++)
            {
                bool thumb=i==4;
                float delay=thumb?.01f:.007f*i;
                float spread=Gesture(castAge-delay,.052f,.105f,.25f);
                float shut=Gesture(t-run.recallAt-delay,.19f,.42f,.78f);
                float distal=Gesture(castAge-delay-.020f,.045f,.11f,.24f);
                float rest=1.2f*Mathf.Sin(t*1.65f+.59f*i);
                // The source bind already bends the distal reach 22–37 degrees.
                // Extend from that shape at release; piling a closed fist on it
                // at rest hides the fingertips behind the knuckles.
                float fan=thumb ? 4+10*spread-17*shut-5*hit : (1.18f-i)*(9+3.5f*relaxed+6*spread-6*shut);
                float mcp=thumb ? 2-6*spread+28*shut+9*hit : -2+1.8f*i-(7+1.5f*i)*spread+45*shut+13*hit;
                float pip=thumb ? 2-3*distal+35*shut+12*hit : -4+1.6f*i-(7+1.5f*i)*distal+(50-3*i)*shut+19*hit;
                float dip=thumb ? 1-4*distal+32*shut+9*hit : -1+i-(4+i)*distal+32*shut+9*hit;
                digits[i,0].localRotation=digitRest[i,0]*Quaternion.Euler(mcp+rest,thumb?-8*shut:0,fan);
                digits[i,1].localRotation=digitRest[i,1]*Quaternion.Euler(pip+rest,0,0);
                digits[i,2].localRotation=digitRest[i,2]*Quaternion.Euler(dip,0,0);
            }
        }
        public void Dispose(){Object.Destroy(glove);Object.Destroy(cuff);}
    }
}
