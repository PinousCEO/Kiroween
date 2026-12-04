using UnityEngine;

namespace BlackGate
{
    // Shared by the authority, both render cameras and the card hit volumes.
    public static class RogueOpening
    {
        public const float Duration=4.40f, Flight=1.65f;
        public const string CourtCapture="RogueOpening/CourtStandby";
        public const float CourtFade=.65f;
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

    // Only the PC covers its camera with the last loading frame. Once the live
    // court is ready the cover fades away across the whole calibrated screen.
    sealed class RogueOpeningPanel
    {
        readonly Transform panel;
        readonly Material ink;
        readonly Texture2D capture;
        static readonly int Frame=Shader.PropertyToID("_CourtFrame");
        float revealedAt=-1;
        public RogueOpeningPanel(Kit kit,Transform frame)
        {
            ink=kit.Own(new Material(kit.Shader("BlackGate/CourtStandby")));
            panel=kit.Panel(frame,"Lantern Court loading frame",Vector3.zero,Quaternion.identity,
                Vector2.one,ink,Realm.ScreenLayer,Realm.ScreenLight);
            capture=Resources.Load<Texture2D>(RogueOpening.CourtCapture);
            if (capture) ink.mainTexture=capture;
        }

        public void Apply(GateWire w,bool opening,bool standby)
        {
            if (opening) revealedAt=w.rogue.openingReady ? w.rogue.phaseAt : -1;
            else if (!w.Is(Cue.RogueRun)) revealedAt=-1;
            // Skip unlocks the draft immediately. Finish any short pending
            // visual blend without keeping input or the game clock waiting.
            float age=revealedAt<0 ? 0 : Mathf.Max(0,w.cueTime-revealedAt);
            bool blending=revealedAt>=0 && age<RogueOpening.CourtFade;
            bool visible=capture && (standby || (opening && revealedAt<0) || blending);
            if (panel.gameObject.activeSelf!=visible) panel.gameObject.SetActive(visible);
            if (!visible) return;
            const float depth=.002f;
            float eyeDistance=Mathf.Max(.045f,-w.eye.z);
            float overscan=1+depth/eyeDistance;
            panel.localPosition=new Vector3(w.eye.x*(1-overscan),w.eye.y*(1-overscan),depth);
            panel.localScale=new Vector3(w.size.x*overscan*1.004f,w.size.y*overscan*1.004f,1);
            float displayAspect=w.size.x/Mathf.Max(.01f,w.size.y);
            float ratio=displayAspect*capture.height/capture.width;
            ink.SetVector(Frame,new Vector4(Mathf.Min(1,ratio),Mathf.Min(1,1/ratio),
                1-Mathf.SmoothStep(0,1,age/RogueOpening.CourtFade),0));
        }

        public void Dispose() { if(panel) Object.Destroy(panel.gameObject); }
    }

    sealed partial class SpellRibbons
    {
        void DrawOpeningWisps(GateWire w,float age)
        {
            var choices=w.rogue.choices;
            if(choices==null) return;
            float scale=Mathf.Min(w.size.x*.82f,w.size.y);
            for (int slot=0;slot<Mathf.Min(3,choices.Length);slot++)
            {
                if((uint)choices[slot]>=(uint)RogueRun.CardCount) continue;
                Color ink=RogueRun.CardInk((RogueAugment)choices[slot]);
                float flight=(age-RogueOpening.Depart(slot))/RogueOpening.Flight;
                if(flight<0)
                {
                    float kindle=Mathf.SmoothStep(0,1,(age-.20f-slot*.12f)/.42f);
                    Vector3 source=RogueOpening.WispPosition(slot,0,w.size);
                    Glow(source,scale*.069f*kindle,Alpha(ink,.73f*kindle));
                    Glow(source,scale*.030f*kindle,Alpha(Pearl,kindle));
                    continue;
                }
                if(flight>1.30f) continue;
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
