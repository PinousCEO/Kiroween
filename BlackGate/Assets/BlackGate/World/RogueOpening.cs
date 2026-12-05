using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlackGate
{
    // Shared by the authority, both render cameras and the card hit volumes.
    public static class RogueOpening
    {
        public const float Duration=6.55f, Flight=1.55f;
        public const string CourtCapture="RogueOpening/CourtStandby";
        public const string TitleFolder="RogueOpening/Title05/";
        public const string TitleCourt=TitleFolder+"Court";
        public const float TitleAspect=1672f/941f;
        public const float CourtFade=.65f;
        public const float PlaqueVisibleAt=1.20f;
        // Coordinates of the clickable brass plaque in the source artwork, bottom-left origin.
        public static readonly Rect StartPlaque=Rect.MinMaxRect(.532f,.183f,.882f,.329f);

        public static Vector2 TitleUVScale(float displayAspect)
        {
            float ratio=Mathf.Max(.01f,displayAspect)/TitleAspect;
            return new Vector2(Mathf.Max(1,ratio),Mathf.Max(1,1/ratio));
        }

        public static bool StartHit(Vector3 origin,Vector3 direction,Vector2 size)
        {
            if (size.x<=0 || size.y<=0 || !RogueRun.GlassRay(origin,direction,size,out var hit)) return false;
            var uv=new Vector2(hit.x/size.x,hit.y/size.y);
            return StartPlaque.Contains(Vector2.one*.5f+Vector2.Scale(uv,TitleUVScale(size.x/size.y)));
        }
        // Pinching can briefly fold the index ray away from the small plaque.
        // Looking at that same plaque is a fallback; the caller still requires a new pinch.
        public static bool StartFocus(HeadSample pose,bool pressed)
        {
            if (!pose.tracked) return false;
            if (pressed && pose.selectRayValid && StartHit(pose.selectOrigin,pose.selectDirection,pose.size)) return true;
            if (!pressed && pose.fingerValid && StartHit(pose.finger,pose.fingerForward,pose.size)) return true;
            if (!pressed && !pose.fingerValid && pose.handValid && StartHit(pose.hand,pose.handForward,pose.size)) return true;
            return StartHit(pose.eye,pose.forward,pose.size);
        }
        public static float Depart(int slot) => 4.05f+.20f*slot;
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
        public bool titleStarted,titleReady,titleFocus;

        public void ShowTitle(float now)
        {
            if (phase!=RoguePhase.Draft || wave!=0) return;
            phase=RoguePhase.Title;
            phaseAt=now;
            titleStarted=true;
            titleReady=titleFocus=false;
        }

        public bool StartFromTitle(float now)
        {
            if (phase!=RoguePhase.Title || !titleReady) return false;
            titleFocus=false;
            phase=RoguePhase.Opening;
            phaseAt=now;
            openingReady=false;
            return true;
        }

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

    // This material is rendered on the physical monitor. Room companions are
    // drawn separately by the headset over its passthrough camera.
    sealed class RogueOpeningPanel
    {
        readonly Transform panel;
        readonly Material ink;
        readonly Texture2D capture,courtyard;
        readonly bool completeTitle;
        static readonly int Frame=Shader.PropertyToID("_CourtFrame");
        static readonly int Motion=Shader.PropertyToID("_TitleMotion");
        static readonly int View=Shader.PropertyToID("_TitleView");
        bool houseVisible,readyBefore;
        float titleClock,focusAmount,welcomeAt=-1;
        Vector2 viewOffset;
        float revealedAt=-1;
        public bool Visible => panel.gameObject.activeSelf;
        public bool PlaqueVisible => houseVisible && titleClock>=RogueOpening.PlaqueVisibleAt;
        public RogueOpeningPanel(Kit kit,Transform frame)
        {
            ink=kit.Own(new Material(kit.Shader("BlackGate/CourtStandby")));
            panel=kit.Panel(frame,"Lantern house title stage",Vector3.zero,Quaternion.identity,
                Vector2.one,ink,GlassComposite.Layer,Realm.ScreenLight);
            capture=Resources.Load<Texture2D>(RogueOpening.CourtCapture);
            courtyard=Resources.Load<Texture2D>(RogueOpening.TitleCourt);
            completeTitle=courtyard && SetPlate("_LanternTex","Lantern") && SetPlate("_LetteringTex","Lettering")
                && SetPlate("_MascotTex","Mascot") && SetPlate("_PlaqueTex","Plaque");
            if (!completeTitle) Debug.LogError("Missing an illustration plate in "+RogueOpening.TitleFolder);
        }

        bool SetPlate(string property,string name)
        {
            var image=Resources.Load<Texture2D>(RogueOpening.TitleFolder+name);
            if (image) ink.SetTexture(property,image);
            return image;
        }

        public void Apply(GateWire w,bool opening,bool standby)
        {
            bool atTitle=w.rogue?.phase==RoguePhase.Title;
            bool useTitle=standby || w.rogue?.titleStarted==true;
            var texture=useTitle && courtyard ? courtyard : capture;
            if (opening) revealedAt=w.rogue.openingReady ? w.rogue.phaseAt : -1;
            else if (atTitle || !w.Is(Cue.RogueRun)) revealedAt=-1;
            // Skip unlocks the draft immediately. Finish any short pending
            // visual blend without keeping input or the game clock waiting.
            float age=revealedAt<0 ? 0 : Mathf.Max(0,w.cueTime-revealedAt);
            bool blending=revealedAt>=0 && age<RogueOpening.CourtFade;
            bool visible=texture && (atTitle || standby || (opening && revealedAt<0) || blending);
            if (panel.gameObject.activeSelf!=visible) panel.gameObject.SetActive(visible);
            if (!visible)
            {
                houseVisible=false;
                return;
            }
            const float depth=.002f;
            float eyeDistance=Mathf.Max(.045f,-w.eye.z);
            float overscan=1+depth/eyeDistance;
            panel.localPosition=new Vector3(w.eye.x*(1-overscan),w.eye.y*(1-overscan),depth);
            panel.localScale=new Vector3(w.size.x*overscan,w.size.y*overscan,1);
            float displayAspect=w.size.x/Mathf.Max(.01f,w.size.y);
            float ratio=displayAspect*texture.height/texture.width;
            Vector2 uv=useTitle?RogueOpening.TitleUVScale(displayAspect):new Vector2(Mathf.Min(1,ratio),Mathf.Min(1,1/ratio));
            ink.mainTexture=texture;
            ink.SetVector(Frame,new Vector4(uv.x,uv.y,1-Mathf.SmoothStep(0,1,age/RogueOpening.CourtFade),0));
            if (useTitle)
            {
                if (!houseVisible)
                {
                    titleClock=focusAmount=0;
                    viewOffset=Vector2.zero;
                    welcomeAt=-1;
                    readyBefore=false;
                }
                // The waiting title already plays while the Quest survey runs.
                // Once the run exists, pausing or losing tracking freezes the
                // illustration along with the room visitors. A new run restages it.
                float dt=standby || !w.paused ? Mathf.Min(Time.unscaledDeltaTime,.1f) : 0f;
                titleClock+=dt;
                bool ready=atTitle && w.rogue.titleReady;
                if (ready && !readyBefore) welcomeAt=titleClock;
                readyBefore=ready;
                float focused=atTitle && w.rogue.titleFocus ? 1f : 0f;
                focusAmount=Mathf.MoveTowards(focusAmount,focused,dt*5);
                Vector3 offset=w.eye-w.seat;
                var aim=new Vector2(Mathf.Clamp(offset.x/.20f,-1,1),Mathf.Clamp(offset.y/.14f,-1,1));
                viewOffset=Vector2.Lerp(viewOffset,aim,1-Mathf.Exp(-7*dt));
                ink.SetVector(Motion,new Vector4(titleClock,focusAmount,revealedAt>=0?age:-1,
                    welcomeAt>=0 ? titleClock-welcomeAt : -1));
            }
            houseVisible=useTitle;
            ink.SetVector(View,new Vector4(viewOffset.x,viewOffset.y,useTitle && completeTitle ? 1 : 0,0));
        }

        public void Dispose() { if(panel) Object.Destroy(panel.gameObject); }
    }

    public partial class BlackGateGame
    {
        Camera courtOverlay;

        void ReleaseCourtOverlay()
        {
            if(!courtOverlay) return;
            if(pcCam)
            {
                pcCam.GetUniversalAdditionalCameraData().cameraStack.Remove(courtOverlay);
                pcCam.cullingMask|=1<<GlassComposite.Layer;
            }
            Destroy(courtOverlay.gameObject);
        }

        void CompositeCourtCapture()
        {
            bool show=stage.DrawingCourtCapture;
            if(show && !courtOverlay)
            {
                // The texture contains the PC camera's final color. Composite it
                // after that camera's tonemap, including when it targets the
                // monitor inside the desktop room preview. No headset camera
                // participates. The calibration UI draws above the cover.
                var go=new GameObject("Court capture after PC grading");
                go.transform.SetParent(pcCam.transform,false);
                courtOverlay=go.AddComponent<Camera>();
                courtOverlay.cullingMask=1<<GlassComposite.Layer;
                courtOverlay.useOcclusionCulling=false;
                var data=courtOverlay.GetUniversalAdditionalCameraData();
                data.renderType=CameraRenderType.Overlay;
                data.renderPostProcessing=false;
                data.renderShadows=false;
                data.allowXRRendering=false;
                pcCam.GetUniversalAdditionalCameraData().cameraStack.Add(courtOverlay);
            }
            if(!courtOverlay) return;
            courtOverlay.enabled=show;
            if(!show)
            {
                // A direct render can cross the fade between two Update calls.
                // Restore the base camera as soon as its overlay relinquishes the pane.
                pcCam.cullingMask|=1<<GlassComposite.Layer;
                return;
            }
            pcCam.cullingMask&=~(1<<GlassComposite.Layer);
            courtOverlay.nearClipPlane=pcCam.nearClipPlane;
            courtOverlay.farClipPlane=pcCam.farClipPlane;
            courtOverlay.aspect=pcCam.aspect;
            courtOverlay.projectionMatrix=pcCam.projectionMatrix;
        }
    }

    sealed partial class SpellRibbons
    {
        // Two soft sheets unwrap from the hem. Broad immediately behind the
        // traveller, each splits into a drawn-out wisp with an intermittent pearl edge.
        void VisitorWake(GateWire w,int slot,float age,float speed,float fade)
        {
            var tint=GhostHouseFlight.Accent(slot);
            float scale=GhostHouseFlight.Scale(slot,w.cueTime,age);
            if(scale<.005f)return;
            float after=age-GhostHouseFlight.CrossAge(slot);
            float strength=Mathf.SmoothStep(0,1,speed/.23f)*fade;
            float length=Mathf.Lerp(.35f,.22f,Mathf.SmoothStep(0,1,after/.47f));
            for(int j=0;j<corePath.Length;j++)
            {
                float lag=length*(1-j/(float)(corePath.Length-1));
                corePath[j]=GhostHouseFlight.Position(slot,w.cueTime-lag,w.seat,w.size,age-lag);
            }
            var velocity=corePath[corePath.Length-1]-corePath[corePath.Length-3];
            if(velocity.sqrMagnitude<.0000001f)return;
            // Each sample is the hem's historical location. The newest sample
            // uses exactly the body's tangent, including where it crosses the pane.
            for(int j=0;j<corePath.Length;j++)
            {
                float lag=length*(1-j/(float)(corePath.Length-1));
                float clock=w.cueTime-lag,past=age-lag;
                float pastScale=GhostHouseFlight.Scale(slot,clock,past);
                var delta=corePath[Mathf.Min(corePath.Length-1,j+1)]-corePath[Mathf.Max(0,j-1)];
                var crown=j==corePath.Length-1 ? GhostHouseFlight.Tangent(slot,clock,w.seat,w.size,past) : delta.normalized;
                if(!GhostHouseFlight.FollowsTangent(slot,past))
                    crown=GhostHouseFlight.Rotation(slot,clock,w.seat,w.size,past,corePath[j],crown)*Vector3.up;
                helixPath[j]=corePath[j]-crown*(.48f*pastScale);
            }
            float width=Mathf.Min(.75f*scale,Mathf.Min(w.size.x,w.size.y)*.13f)*strength;
            Color rich=Color.Lerp(tint,new Color(.12f,.44f,.52f),.35f);
            if(slot%3==1) rich=Color.Lerp(tint,new Color(.44f,.20f,.66f),.48f);
            for(int layer=0;layer<3;layer++)
            {
                int first=vertices.Count;
                Vector3 previousSide=Vector3.zero;
                for(int j=0;j<helixPath.Length;j++)
                {
                    float u=j/(float)(helixPath.Length-1);
                    var tangent=helixPath[Mathf.Min(helixPath.Length-1,j+1)]-helixPath[Mathf.Max(0,j-1)];
                    var side=Vector3.Cross(tangent,eye-helixPath[j]);
                    if(side.sqrMagnitude<1e-10f)side=Vector3.Cross(tangent,Vector3.up);
                    side.Normalize();
                    if(Vector3.Dot(side,previousSide)<0)side=-side;
                    previousSide=side;
                    float flutter=Mathf.Sin(u*7-slot*2+w.cueTime*5);
                    float belly=Mathf.Sin(Mathf.PI*u);
                    float pocket=Mathf.SmoothStep(0,1,u/.69f)*Mathf.Lerp(1,.28f,Mathf.SmoothStep(0,1,(u-.73f)/.27f));
                    float drift=width*belly*(.28f*flutter+(layer==0?0:layer==1?.40f:-.57f));
                    var centre=helixPath[j]+side*drift;
                    float halfWidth=width*pocket*(layer==0?1.25f:layer==1?.62f:.23f);
                    vertices.Add(centre-side*halfWidth); vertices.Add(centre+side*halfWidth);
                    uv.Add(new Vector2(0,2)); uv.Add(new Vector2(1,2));
                    float alpha=layer==0?.47f:layer==1?.73f:.39f*(.56f+.44f*flutter);
                    Color colour=layer==0?rich:layer==1?tint:Color.Lerp(tint,Pearl,.77f);
                    var ink=(Color32)Alpha(colour,alpha*strength*Mathf.SmoothStep(0,1,u/.43f));
                    colors.Add(ink); colors.Add(ink);
                    if(j==0)continue;
                    int n=first+j*2-2;
                    tris.Add(n);tris.Add(n+1);tris.Add(n+3);tris.Add(n);tris.Add(n+3);tris.Add(n+2);
                }
            }
            // Scattered, uneven motes spaced along travelled world positions.
            for(int mote=0;mote<4;mote++)
            {
                float phase=Mathf.Repeat(w.cueTime*(1.46f+.09f*mote)+slot*.618f+mote*.247f,1);
                float lag=phase*(helixPath.Length-1);
                int j=Mathf.Min(helixPath.Length-2,Mathf.FloorToInt(lag));
                int k=helixPath.Length-1-j;
                var p=Vector3.Lerp(helixPath[k],helixPath[k-1],lag-j);
                var forward=(helixPath[k]-helixPath[k-1]).normalized;
                Basis(forward,out var right,out var up);
                float roll=mote*2.40f+slot+.85f*phase;
                p+=(right*Mathf.Cos(roll)+up*Mathf.Sin(roll))*(width*(.47f+1.32f*phase));
                float life=Mathf.Sin(phase*Mathf.PI);
                float radius=Mathf.Min(scale*.085f,.0054f)*(.44f+.63f*life)*strength;
                Glow(p,radius*1.9f,Alpha(tint,.24f*life));
                Glow(p,radius,Alpha(Pearl,.83f*life));
            }
        }
        void DrawOpeningWisps(GateWire w,float age)
        {
            if(w.rogue.titleStarted && age<GhostHouseFlight.Departed)
            {
                if(age<GhostHouseFlight.PortalClosed)
                {
                    float radius=GhostHouseMouth.Radius(w.size)*Mathf.SmoothStep(0,1,age/.62f)
                        *(1-Mathf.SmoothStep(0,1,(age-GhostHouseFlight.PortalClosed+.64f)/.64f));
                    Vector3 centre=GhostHouseFlight.PortalCentre(w.size);
                    for(int j=0;j<18;j++)
                    {
                        float seed=Hash(j+9.71f);
                        float fall=Mathf.Repeat(seed*3+age*(.56f+.53f*seed),1);
                        float a=j*2.39996f+.38f*age+fall*fall*4.2f;
                        var radial=XY(a);
                        var p=centre+radial*(radius*(1.37f-.55f*fall*fall));
                        p.z=radius*Mathf.Lerp(-.53f,.32f,fall);
                        float spark=radius*(.013f+.013f*seed)*Mathf.Sin(Mathf.PI*fall);
                        Glow(p,spark*2f,Alpha(Gold,.26f));
                        Glow(p,spark,Alpha(Pearl,.83f));
                    }
                }
                // Sample the same trajectories as the bodies instead of keeping
                // local trail history; catch-up snapshots and both eyes agree.
                for(int i=0;i<GhostHouseFlight.Count;i++)
                {
                    float flight=GhostHouseFlight.Flight(i,age);
                    float tailLife=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,1.65f,age-GhostHouseFlight.CrossAge(i)));
                    if(flight<=0 || tailLife<=0)continue;
                    VisitorWake(w,i,age,flight,tailLife);
                }
            }
            var choices=w.rogue.choices;
            if(choices==null) return;
            float scale=Mathf.Min(w.size.x*.82f,w.size.y);
            for (int slot=0;slot<Mathf.Min(3,choices.Length);slot++)
            {
                int id=w.rogue.OfferedCard(slot);
                if(!RogueRun.IsDraftCard(id)) continue;
                Color ink=RogueRun.CardInk((RogueAugment)id);
                float flight=(age-RogueOpening.Depart(slot))/RogueOpening.Flight;
                if(flight<0)
                {
                    float kindle=Mathf.SmoothStep(0,1,(age-3.88f-slot*.12f)/.35f);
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
