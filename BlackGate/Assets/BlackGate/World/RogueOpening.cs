using UnityEngine;

namespace BlackGate
{
    // Shared by the authority, both render cameras and the card hit volumes.
    public static class RogueOpening
    {
        public const float Duration=4.40f, Flight=1.65f;
        public static float Depart(int slot) => 1.12f+.23f*slot;
        public static float CardReveal(int slot,float age) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.43f,age-Depart(slot)-Flight));

        public static Vector3 WispPosition(int slot,float fraction,Vector2 size)
        {
            float u=Mathf.Clamp01(fraction), h=Mathf.Min(size.y,size.x*.82f), side=slot-1;
            Vector3 end=RogueDraft.Center(slot,size);
            Vector3 start=new Vector3(side*.048f,.065f+.045f*side,.35f)*h;
            Vector3 seam=new Vector3(side*.29f,.14f+.06f*(1-side*side),0)*h;
            // The two cubics share a tangent at the measured glass. Even at
            // close range the wisp keeps its velocity and heading across it.
            Vector3 through=(end-start)*.145f;
            bool inside=u<.5f;
            float t=inside?u*2:u*2-1, v=1-t;
            Vector3 a=inside?start:seam, d=inside?seam:end;
            Vector3 b=inside?start+(seam-start)*.24f+Vector3.up*(h*.16f):seam+through;
            Vector3 c=inside?seam-through:end+(seam-end)*.12f+Vector3.up*(h*.12f);
            return v*v*v*a+3*v*v*t*b+3*v*t*t*c+t*t*t*d;
        }
    }

    public sealed partial class RogueRun
    {
        public bool openingReady;

        public void BeginOpening(float now)
        {
            if (phase!=RoguePhase.Draft || wave!=0) return;
            phase=RoguePhase.Opening;
            phaseAt=now;
            openingReady=false;
        }

        // Changes state only on the authoritative PC. No encounters, damage
        // or card picks can occur while waiting for the arena to be prepared.
        public bool AdvanceOpening(float now,bool prepared,bool skip)
        {
            if (phase!=RoguePhase.Opening) return false;
            if (!openingReady)
            {
                if (!prepared) return false;
                openingReady=true;
                phaseAt=now;
                return true;
            }
            float age=now-phaseAt;
            if (age<RogueOpening.Duration && !(skip && age>=.30f)) return false;
            phase=RoguePhase.Draft;
            phaseAt=now;
            return true;
        }
    }

    // Only the physical PC paints the illustration. Quest sees the real
    // monitor in passthrough and draws only the part of a wisp in the room.
    sealed class RogueOpeningPanel
    {
        readonly Transform panel;
        readonly Material ink;
        ResourceRequest art;
        static readonly int Dial=Shader.PropertyToID("_Dial"), HasArt=Shader.PropertyToID("_HasArt");
        public RogueOpeningPanel(Kit kit,Transform frame)
        {
            ink=kit.Own(new Material(kit.Shader("BlackGate/MoonDial")));
            panel=kit.Panel(frame,"Moon dial inside the glass",Vector3.zero,Quaternion.identity,
                Vector2.one,ink,Realm.ScreenLayer,Realm.ScreenLight);
            art=Resources.LoadAsync<Texture2D>("RogueOpening/MoonCourt");
        }

        public void Apply(GateWire w,bool opening,bool standby)
        {
            float age=opening && w.rogue.openingReady ? w.cueTime-w.rogue.phaseAt : -1;
            bool visible=(opening || standby) && age<3.45f;
            if (panel.gameObject.activeSelf!=visible) panel.gameObject.SetActive(visible);
            if (!visible) return;
            if (art!=null && art.isDone)
            {
                var texture=art.asset as Texture2D;
                if (texture) { ink.mainTexture=texture; ink.SetFloat(HasArt,1); }
                art=null;
            }
            const float depth=.002f;
            float eyeDistance=Mathf.Max(.045f,-w.eye.z);
            float overscan=1+depth/eyeDistance;
            panel.localPosition=new Vector3(w.eye.x*(1-overscan),w.eye.y*(1-overscan),depth);
            panel.localScale=new Vector3(w.size.x*overscan*1.004f,w.size.y*overscan*1.004f,1);
            ink.SetVector(Dial,new Vector4(age<0 ? Time.unscaledTime : age,
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.10f,3.05f,age)),
                Mathf.InverseLerp(2.55f,3.45f,age),w.size.x/Mathf.Max(.01f,w.size.y)));
        }

        public void Dispose() { if(panel) Object.Destroy(panel.gameObject); }
    }

    sealed partial class SpellRibbons
    {
        void DrawOpeningWisps(GateWire w,float age)
        {
            for (int slot=0;slot<3;slot++)
            {
                float flight=(age-RogueOpening.Depart(slot))/RogueOpening.Flight;
                if (flight<0 || flight>1.30f) continue;
                Color ink=slot==0?Teal:slot==1?Gold:Lilac;
                float scale=Mathf.Min(w.size.x*.82f,w.size.y);
                float tail=Mathf.Clamp01(flight-.27f), nose=Mathf.Clamp01(flight);
                Vector3 p=RogueOpening.WispPosition(slot,nose,w.size);
                // Two counterwound strands tighten to the same point at the glass.
                for (int strand=0;strand<2;strand++)
                {
                    for (int i=0;i<corePath.Length;i++)
                    {
                        float k=i/(float)(corePath.Length-1);
                        float f=Mathf.Lerp(tail,nose,k);
                        var q=RogueOpening.WispPosition(slot,f,w.size);
                        float width=Mathf.Min(1,Mathf.Abs(q.z)/.022f)*(1-k)*scale*.022f;
                        corePath[i]=q+XY(f*22+strand*Mathf.PI)*width;
                    }
                    if(tail<nose)
                        Strip(corePath,scale*(strand==0?.015f:.006f),strand==0?ink:Pearl,
                            .85f*(1-Mathf.InverseLerp(1,1.27f,flight)));
                }
                if (flight<1)
                {
                    Glow(p,scale*.069f,Alpha(ink,.73f));
                    Glow(p,scale*.030f,Pearl);
                    var d=RogueOpening.WispPosition(slot,Mathf.Min(1,nose+.01f),w.size)-p;
                    if(d.sqrMagnitude>.00000001f)
                        Crystal(p+d.normalized*scale*.027f,p-d.normalized*scale*.033f,
                            Vector3.right*scale*.013f,Vector3.up*scale*.012f,Pearl,.92f);
                }
                float crossing=Mathf.InverseLerp(.44f,.66f,flight);
                if (crossing>0 && crossing<1)
                {
                    var gate=RogueOpening.WispPosition(slot,.5f,w.size);
                    for(int face=-1;face<=1;face+=2)
                        Arc(gate+Vector3.forward*.0025f*face,Vector3.right,Vector3.up,
                            scale*(.018f+crossing*.105f),slot*.76f,Tau,30,scale*.007f,
                            Alpha(ink,(1-crossing)*.80f));
                }
                if (flight>=1)
                {
                    float kindle=Mathf.InverseLerp(1,1.30f,flight);
                    Glow(p+Vector3.back*.008f,scale*(.066f+.10f*kindle),Alpha(ink,(1-kindle)*.70f));
                    Arc(p+Vector3.back*.010f,Vector3.right,Vector3.up,scale*(.05f+.19f*kindle),
                        slot*.76f,Tau,32,scale*.006f,Alpha(Pearl,(1-kindle)*.65f));
                }
            }
        }
    }
}
