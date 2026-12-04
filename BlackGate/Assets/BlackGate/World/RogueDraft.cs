using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    /// <summary>Three physical spell cards. Their draw transforms and picking volume share the surveyed monitor frame.</summary>
    public sealed class RogueDraft
    {
        static readonly Vector2[] corners = {
            new Vector2(-.45f,-.75f),new Vector2(.45f,-.75f),new Vector2(.5f,-.70f),new Vector2(.5f,.70f),
            new Vector2(.45f,.75f),new Vector2(-.45f,.75f),new Vector2(-.5f,.70f),new Vector2(-.5f,-.70f)
        };
        readonly Transform root, instruction;
        readonly Transform[] slots = new Transform[3], trims = new Transform[3];
        readonly Material[] ink = new Material[3], rankInk = new Material[3];
        readonly Texture2D[] ranks = new Texture2D[RogueRun.WaveCount];
        readonly int[] shownRank = { -1,-1,-1 };
        readonly int[] shown = { -1, -1, -1 };
        readonly Texture2D[] prints = new Texture2D[RogueRun.CardCount];
        readonly TextMesh instructionText;
        const string HandHelp="Point or look at a card, then pinch";
        readonly Mesh face, band, brightBorder;
        readonly Kit kit;
        SoulBombCard bombCard;
        bool desktopInstructions;

        public RogueDraft(Kit kit, Transform frame)
        {
            this.kit=kit;
            root=Kit.Node(frame,"Floating augment hand",Vector3.zero,Realm.RoomLayer);
            face=MakeFace();
            band=MakeBand(.966f,1,.048f);
            brightBorder=MakeBand(1.005f,1.046f,.012f);
            Material brass=Paper(kit,new Color(.81f,.57f,.29f));
            Material light=Paper(kit,new Color(1.4f,1.08f,.62f));
            Material reverse=Paper(kit,new Color(.13f,.10f,.19f));

            for(int i=0;i<ranks.Length;i++) ranks[i]=Resources.Load<Texture2D>("RogueCards/Rank"+(i+1));
            for(int i=0;i<3;i++)
            {
                Transform slot=slots[i]=Kit.Node(root,"Augment "+(i+1),Vector3.zero,Realm.RoomLayer);
                ink[i]=Paper(kit,Color.white);
                Print(slot,"Printed face",face,ink[i],Vector3.back*.002f);
                Print(slot,"Gilded edge",band,brass,Vector3.zero);
                rankInk[i]=Paper(kit,Color.white);
                kit.Panel(slot,"Offered rank",new Vector3(0,-.652f,-.003f),Quaternion.identity,
                    new Vector2(.217f,.059f),rankInk[i],Realm.RoomLayer,Realm.RoomLight);
                var back=Print(slot,"Enamel back",face,reverse,Vector3.forward*.048f);
                back.localRotation=Quaternion.Euler(0,180,0);
                trims[i]=Print(slot,"Selection trim",brightBorder,light,Vector3.back*.004f);
                trims[i].gameObject.SetActive(false);
            }

            instruction=Kit.Node(root,"Selection gesture",Vector3.zero,Realm.RoomLayer);
            kit.Panel(instruction,"Brass edge",Vector3.zero,Quaternion.identity,new Vector2(2.19f,.19f),
                brass,Realm.RoomLayer,Realm.RoomLight);
            kit.Panel(instruction,"Plum enamel",Vector3.back*.001f,Quaternion.identity,new Vector2(2.16f,.165f),
                reverse,Realm.RoomLayer,Realm.RoomLight);
            var type=Kit.Node(instruction,"Hand control",Vector3.back*.002f,Realm.RoomLayer);
            instructionText=type.gameObject.AddComponent<TextMesh>();
            instructionText.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            instructionText.fontSize=72;
            instructionText.characterSize=.014f;
            instructionText.anchor=TextAnchor.MiddleCenter;
            instructionText.alignment=TextAlignment.Center;
            instructionText.color=new Color32(255,235,193,255);
            instructionText.text=HandHelp;
            var letters=type.GetComponent<MeshRenderer>();
            letters.sharedMaterial=instructionText.font.material;
            letters.renderingLayerMask=Realm.RoomLight;
            letters.shadowCastingMode=ShadowCastingMode.Off;
            letters.receiveShadows=false;
            var bounds=letters.localBounds.size;
            if(bounds.x>.0001f && bounds.y>.0001f)
                type.localScale=Vector3.one*Mathf.Min(2.02f/bounds.x,.132f/bounds.y);
            root.gameObject.SetActive(false);
        }

        static Material Paper(Kit kit,Color color)
        {
            var m=kit.Own(new Material(kit.Shader("BlackGate/Screen")));
            m.SetColor("_Color",color);
            m.SetTexture("_MainTex",Texture2D.whiteTexture);
            return m;
        }

        static Transform Print(Transform parent,string name,Mesh mesh,Material material,Vector3 offset)
        {
            Transform t=Kit.Node(parent,name,offset,Realm.RoomLayer);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.renderingLayerMask=Realm.RoomLight;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return t;
        }

        static Mesh MakeFace()
        {
            var vertices=new Vector3[9];
            var uv=new Vector2[9];
            var tri=new int[24];
            uv[0]=new Vector2(.5f,.5f);
            for(int i=0;i<8;i++)
            {
                vertices[i+1]=corners[i]; uv[i+1]=new Vector2(.5f+corners[i].x,.5f+corners[i].y/1.5f);
                tri[i*3]=0;tri[i*3+1]=1+(i+1)%8;tri[i*3+2]=i+1;
            }
            return new Mesh {name="Spell card face",vertices=vertices,uv=uv,triangles=tri};
        }

        static Mesh MakeBand(float inner,float outer,float thickness)
        {
            var vertices=new Vector3[24];
            var triangles=new int[96];
            for(int i=0;i<8;i++)
            {
                Vector3 p=corners[i];int n=(i+1)%8;
                vertices[i]=p*inner; vertices[i+8]=p*outer; vertices[i+16]=p*outer+Vector3.forward*thickness;
                int at=i*12;
                triangles[at]=i;triangles[at+1]=n;triangles[at+2]=n+8;
                triangles[at+3]=i;triangles[at+4]=n+8;triangles[at+5]=i+8;
                triangles[at+6]=i+8;triangles[at+7]=n+8;triangles[at+8]=n+16;
                triangles[at+9]=i+8;triangles[at+10]=n+16;triangles[at+11]=i+16;
            }
            return new Mesh {name="Spell card bevel",vertices=vertices,uv=new Vector2[24],triangles=triangles};
        }

        static float Width(Vector2 size) => Mathf.Clamp(Mathf.Min(size.x*.248f,size.y*.46f),.107f,.20f);

        public static Vector3 Center(int slot,Vector2 size)
        {
            int side=slot-1;
            float width=Width(size);
            return new Vector3(side*width*1.15f,width*(.08f-.035f*Mathf.Abs(side)),
                -Mathf.Clamp(size.y*.44f,.087f,.162f)+Mathf.Abs(side)*width*.09f);
        }

        static Quaternion Rotation(int slot) => Quaternion.Euler(0,(slot-1)*10f,-(slot-1)*2.8f);

        static bool WithinCard(Vector3 p)
        {
            float x=Mathf.Abs(p.x), y=Mathf.Abs(p.y);
            return x<=.5f && y<=.75f && x+y<=1.20f;
        }

        /// <summary>Cast into the three clipped card faces, including a short fingertip contact region behind each face.</summary>
        public static int Hit(Vector3 origin,Vector3 direction,Vector2 size)
        {
            if(direction.sqrMagnitude<.0001f || size.x<=0 || size.y<=0) return -1;
            float width=Width(size), nearest=float.PositiveInfinity;
            int hit=-1;
            for(int i=0;i<3;i++)
            {
                var inv=Quaternion.Inverse(Rotation(i));
                Vector3 p=inv*(origin-Center(i,size))/width;
                Vector3 d=inv*direction.normalized;
                if(d.z<=.025f) continue;
                float t=-p.z*width/d.z;
                if(t<0)
                {
                    if(p.z>.12f) continue;
                    t=0;
                }
                if(t>=nearest || !WithinCard(p+d*(t/width))) continue;
                nearest=t;
                hit=i;
            }
            return hit;
        }

        // Resolve the rendered MR cards the same way on the PC and the headset.
        // A committed hand ray wins over gaze when they indicate different cards.
        public static int Selection(HeadSample pose,bool pressed)
        {
            if (!pose.tracked) return -1;
            int slot=-1;
            if (pressed && pose.selectRayValid) slot=Hit(pose.selectOrigin,pose.selectDirection,pose.size);
            else if (!pressed && pose.fingerValid) slot=Hit(pose.finger,pose.fingerForward,pose.size);
            else if (!pressed && pose.handValid) slot=Hit(pose.hand,pose.handForward,pose.size);
            return slot>=0 ? slot : Hit(pose.eye,pose.forward,pose.size);
        }

        public void Apply(GateWire w)
        {
            var run=w.rogue;
            bool revealing=run!=null && run.phase==RoguePhase.Opening;
            bool open=w.Is(Cue.RogueRun) && !w.paused && run!=null && (revealing || run.phase==RoguePhase.Draft)
                && run.choices!=null && run.choices.Length==slots.Length;
            bool visible=open && (!revealing || run.openingReady);
            if(root.gameObject.activeSelf!=visible) root.gameObject.SetActive(visible);
            if(!open) return;
            float width=Width(w.size);
            Transform bombSlot=null;
            for(int i=0;i<slots.Length;i++)
            {
                var t=slots[i];
                float unfurl=revealing ? (run.openingReady ? RogueOpening.CardReveal(i,w.cueTime-run.phaseAt) : 0) : 1;
                if(t.gameObject.activeSelf!=(unfurl>0)) t.gameObject.SetActive(unfurl>0);
                t.localPosition=Center(i,w.size);
                t.localRotation=Rotation(i)*Quaternion.Euler(0,(1-unfurl)*74,0);
                t.localScale=Vector3.one*(width*unfurl);
                var id=run.OfferedCard(i);
                bool isBomb=id==(int)RogueAugment.Echo;
                if(isBomb)bombSlot=t;
                if(id>=0 && id<prints.Length && shown[i]!=id)
                {
                    if(!isBomb && !prints[id]) prints[id]=Resources.Load<Texture2D>("RogueCards/"+(RogueAugment)id);
                    ink[i].mainTexture=isBomb?Texture2D.whiteTexture:prints[id];
                    ink[i].SetColor("_Color",isBomb?new Color(.115f,.08f,.18f):Color.white);
                    shown[i]=id;
                }
                if (id>=0 && id<prints.Length)
                {
                    int rank=Mathf.Clamp(run.Rank((RogueAugment)id),0,ranks.Length-1);
                    if (rank!=shownRank[i]) {rankInk[i].mainTexture=ranks[rank]; shownRank[i]=rank;}
                }
                bool focus=i==w.draftFocus;
                if(trims[i].gameObject.activeSelf!=focus) trims[i].gameObject.SetActive(focus);
                if(focus) trims[i].localScale=Vector3.one*(1+.007f*Mathf.Sin(w.time*6f));
            }
            if(bombSlot && bombCard==null)bombCard=new SoulBombCard(kit,bombSlot);
            bombCard?.Show(bombSlot);
            if(desktopInstructions!=w.simulatedPalm)
            {
                desktopInstructions=w.simulatedPalm;
                instructionText.text=desktopInstructions?"Click a spell or press 1, 2, 3":HandHelp;
            }
            instruction.localPosition=Center(1,w.size)+Vector3.down*(width*.90f);
            if(instruction.gameObject.activeSelf==revealing) instruction.gameObject.SetActive(!revealing);
            instruction.localScale=Vector3.one*width;
        }

        public void Dispose()
        {
            bombCard?.Dispose();
            if(root) Object.Destroy(root.gameObject);
            Object.Destroy(face); Object.Destroy(band); Object.Destroy(brightBorder);
        }
    }
}
