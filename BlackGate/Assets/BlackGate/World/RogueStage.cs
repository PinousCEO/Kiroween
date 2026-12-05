using UnityEngine;
using UnityEngine.Rendering;
using Sculpt = BlackGate.PortalSkeleton.Sculpt;

namespace BlackGate
{
    // The same mesh, pose and clock drive both sides of every crossing. The room
    // layer contains only apparitions, hand magic and fragments in passthrough.
    sealed class RogueStage
    {
        readonly Transform root, mouth;
        readonly Mesh shroud, pumpkin, witch, lip;
        readonly Material cloth, bone, rim, well;
        readonly LanternCourt court;
        readonly Kit kit;
        SoulBombs bombs;
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        readonly bool inside, outside;
        readonly SpellRibbons ribbons;
        readonly RoyalWarden king;
        readonly HuntEffects shards;
        readonly PreviewGauntlet hand;
        Piece[,] pieces;
        sealed class Piece { public Transform t; public MeshRenderer skin; public MeshFilter filter; }
        static readonly int Clock = Shader.PropertyToID("_CueClock"), Hit = Shader.PropertyToID("_Hit");
        static readonly int Pull = Shader.PropertyToID("_Pull"), Arrival = Shader.PropertyToID("_Arrival");
        static readonly int Flash = Shader.PropertyToID("_Flash"), Intensity = Shader.PropertyToID("_Intensity");

        public RogueStage(Kit kit, Transform frame, bool inside, bool outside)
        {
            this.kit=kit;
            this.inside=inside; this.outside=outside;
            root=Kit.Node(frame,"Halloween spell run",Vector3.zero,Realm.ScreenLayer);
            shroud=GhostPortal.MakeShroud();
            var sculpt=new Sculpt();
            pumpkin=LanternSculpt.Make(sculpt);
            witch=MakeWitch(sculpt);
            cloth=kit.Own(new Material(kit.Shader("BlackGate/Apparition")));
            cloth.SetColor("_Accent",new Color(.19f,.94f,.82f));
            bone=kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            bone.SetFloat("_Enamel",1);
            mouth=Kit.Node(root,"Recall portal at calibrated glass",Vector3.zero,Realm.ScreenLayer);
            lip=GhostPortal.MakeRim();
            rim=kit.Own(new Material(kit.Shader("BlackGate/PortalRim")));
            if(inside)
            {
                court=new LanternCourt(kit,root);
                well=kit.Own(new Material(kit.Shader("BlackGate/Vortex")));
                kit.Panel(mouth,"Depth of recall portal",new Vector3(0,0,.016f),Quaternion.identity,2.8f*Vector2.one,well,Realm.ScreenLayer,Realm.ScreenLight);
                MeshPart(mouth,"Threshold / Monitor",Realm.ScreenLayer,lip,rim);
            }
            if(outside) MeshPart(mouth,"Threshold / Room",Realm.RoomLayer,lip,rim);
            ribbons=new SpellRibbons(kit,root,inside,outside);
            king=new RoyalWarden(kit,root,inside,outside);
            shards=new HuntEffects(kit,root,inside,outside);
            if(inside && outside)hand=new PreviewGauntlet(kit,root);
        }

        internal static MeshRenderer MeshPart(Transform parent,string name,int layer,Mesh mesh,Material material)
        {
            var t=Kit.Node(parent,name,Vector3.zero,layer);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material; r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false; r.allowOcclusionWhenDynamic=false;
            return r;
        }

        static Mesh MakeWitch(Sculpt s)
        {
            // A swept velvet hat, crescent pin, dark face and luminous eyes read
            // separately even when the wraith is only a few centimetres tall.
            var indigo=new Color(.21f,.10f,.40f); var lilac=new Color(.53f,.30f,.78f);
            var face=new Color(.083f,.042f,.145f); var honey=new Color(1,.71f,.27f);
            s.Oval(new Vector3(0,-.09f,0),new Vector3(.48f,.49f,.39f),face);
            s.Oval(new Vector3(-.03f,.28f,.01f),new Vector3(.77f,.092f,.54f),Quaternion.Euler(0,0,-10),lilac);
            const int ribs=40,rows=6;
            var robe=new Vector3[ribs*rows];var dye=new Color[robe.Length];var triangles=new int[ribs*(rows-1)*6];
            int kTri=0;
            for(int j=0;j<rows;j++)
            {
                float u=j/(float)(rows-1);
                for(int i=0;i<ribs;i++)
                {
                    float a=i*(2*Mathf.PI/ribs),flute=Mathf.Cos(a*6);
                    float radius=Mathf.Lerp(.48f,.28f,u)*(1+.12f*flute*(1-u));
                    int slot=j*ribs+i,right=j*ribs+(i+1)%ribs;
                    robe[slot]=new Vector3(Mathf.Sin(a)*radius-.045f*(1-u),
                        -.70f+.46f*u+.07f*flute*(1-u),Mathf.Cos(a)*radius*.72f);
                    dye[slot]=Color.Lerp(indigo,lilac,.30f+.20f*flute+.10f*u);
                    if(j+1==rows)continue;
                    triangles[kTri++]=slot;triangles[kTri++]=right;triangles[kTri++]=slot+ribs;
                    triangles[kTri++]=right;triangles[kTri++]=right+ribs;triangles[kTri++]=slot+ribs;
                }
            }
            s.Geometry(robe,dye,triangles);
            const int n=24;
            for(int i=0;i<n;i++)
            {
                float a=2*Mathf.PI*i/n,b=2*Mathf.PI*(i+1)/n;
                var left=new Vector3(Mathf.Cos(a)*.49f,.31f,Mathf.Sin(a)*.36f);
                var right=new Vector3(Mathf.Cos(b)*.49f,.31f,Mathf.Sin(b)*.36f);
                var high=new Vector3(-.16f+Mathf.Cos(a)*.25f,.80f,Mathf.Sin(a)*.17f);
                var next=new Vector3(-.16f+Mathf.Cos(b)*.25f,.80f,Mathf.Sin(b)*.17f);
                s.Facet(left,right,high,indigo); s.Facet(right,next,high,indigo);
                s.Facet(high,next,new Vector3(-.63f,.92f,.05f),lilac);
            }
            for(int k=-1;k<=1;k+=2)
            {
                s.Oval(new Vector3(k*.17f,.003f,.351f),new Vector3(.073f,.108f,.036f),Quaternion.Euler(0,0,-k*17),honey);
                s.Oval(new Vector3(k*.42f,-.38f,.03f),new Vector3(.126f,.22f,.13f),Quaternion.Euler(0,0,k*41),indigo);
                s.Oval(new Vector3(k*.52f,-.51f,.08f),new Vector3(.086f,.083f,.086f),new Color(.32f,.72f,.78f));
            }
            s.Facet(new Vector3(-.24f,-.26f,.29f),new Vector3(0,-.32f,.39f),new Vector3(-.12f,-.43f,.35f),lilac);
            s.Facet(new Vector3(.24f,-.26f,.29f),new Vector3(0,-.32f,.39f),new Vector3(.12f,-.43f,.35f),lilac);
            s.Oval(new Vector3(0,-.34f,.38f),new Vector3(.035f,.045f,.03f),honey);
            s.Oval(new Vector3(.55f,-.66f,.12f),new Vector3(.026f,.10f,.025f),honey);
            s.Oval(new Vector3(.56f,-.78f,.12f),new Vector3(.105f,.12f,.096f),new Color(.24f,.94f,.76f));
            s.Oval(new Vector3(.56f,-.67f,.12f),new Vector3(.118f,.040f,.11f),honey);
            s.Oval(new Vector3(.56f,-.88f,.12f),new Vector3(.118f,.038f,.11f),honey);
            s.Oval(new Vector3(.21f,.43f,.28f),new Vector3(.10f,.10f,.035f),honey);
            s.Oval(new Vector3(.242f,.461f,.307f),new Vector3(.080f,.084f,.022f),indigo);
            return s.Finish("Lantern witch");
        }

        void Slots(int count)
        {
            if(pieces!=null && pieces.GetLength(1)==count)return;
            if(pieces!=null)foreach(var old in pieces)if(old!=null)Object.Destroy(old.t.gameObject);
            pieces=new Piece[2,count];
            for(int s=0;s<2;s++)
            {
                if(s==0?!inside:!outside)continue;
                for(int i=0;i<count;i++)
                {
                    var r=MeshPart(root,"Apparition "+i,s==0?Realm.ScreenLayer:Realm.RoomLayer,shroud,cloth);
                    pieces[s,i]=new Piece{t=r.transform,skin=r,filter=r.GetComponent<MeshFilter>()};
                    r.gameObject.SetActive(false);
                }
            }
        }

        public void Apply(GateWire w)
        {
            var run=w.rogue;
            bool on=w.Is(Cue.RogueRun) && run!=null;
            if(root.gameObject.activeSelf!=on)root.gameObject.SetActive(on);
            if(!on)return;
            float t=w.cueTime;
            court?.Apply(w);
            if(bombs==null && run.Rank(RogueAugment.Echo)>0)bombs=new SoulBombs(kit,root,inside,outside);
            bombs?.Apply(w);
            ribbons.Begin(w);
            hand?.Apply(w,run);
            cloth.SetFloat(Clock,t);
            int count=run.enemies?.Length??0;
            Slots(count);
            for(int i=0;i<count;i++)
            {
                var e=run.enemies[i];
                bool alive=e!=null && e.state!=RogueEnemyState.Empty && e.state!=RogueEnemyState.Dead;
                Vector3 p=alive?e.Position(run.Over?run.phaseAt:t):Vector3.zero;
                float rad=alive?e.radius:0;
                bool flying=alive && e.state==RogueEnemyState.Returning;
                var dir=w.eye-p;
                dir.y*=.42f;
                var look=Quaternion.LookRotation(dir.sqrMagnitude>.00001f?dir:Vector3.back);
                float sway=Mathf.Sin(t*3.1f+i*4.7f);
                float bounce=.045f*sway;
                Vector3 squash=new Vector3(1-bounce*.45f,1+bounce,1-bounce*.45f);
                if(alive && e.kind==RogueKind.Pumpkin)
                {
                    bounce=.12f*Mathf.Sin(t*6+e.seed);
                    squash=new Vector3(1-bounce*.5f,1+bounce,1-bounce*.5f);
                }
                if(alive && e.state==RogueEnemyState.Escaped && t<e.at)
                {
                    float frozen=Mathf.Clamp01((e.at-t)*6f);
                    squash=Vector3.Lerp(squash,Vector3.one,frozen);
                    ribbons.FrostPrison(p,e.radius,frozen);
                }
                if(flying)
                {
                    var tangent=e.Position(t+.025f)-e.Position(t-.025f);
                    if(tangent.sqrMagnitude>.000001f)
                        look=Quaternion.Slerp(look,Quaternion.FromToRotation(look*Vector3.up,tangent.normalized)*look,Mathf.Clamp01((t-e.at)*7));
                    // Elongate along the travel direction as the crown fits
                    // through the glass; release the compression on arrival.
                    float flight=Mathf.Clamp01((t-e.at)/Mathf.Max(.01f,e.duration));
                    float stretch=Mathf.Sin(Mathf.PI*flight);
                    squash=Vector3.Scale(squash,new Vector3(1-.23f*stretch,1+.42f*stretch,1-.23f*stretch));
                    ribbons.Wake(w,e,t);
                }
                else look*=Quaternion.Euler(0,0,5*sway);
                float flash=alive?Mathf.Exp(-Mathf.Max(0,t-e.hitAt)*14):0;
                for(int side=0;side<2;side++)
                {
                    var f=pieces[side,i]; if(f==null)continue;
                    bool visible=alive && (side==0?p.z> -rad*2:p.z<rad*2);
                    if(f.t.gameObject.activeSelf!=visible)f.t.gameObject.SetActive(visible);
                    if(!visible)continue;
                    var model=e.kind==RogueKind.Ghost?shroud:e.kind==RogueKind.Pumpkin?pumpkin:witch;
                    if(f.filter.sharedMesh!=model)f.filter.sharedMesh=model;
                    var mat=e.kind==RogueKind.Ghost?cloth:bone;
                    if(f.skin.sharedMaterial!=mat)f.skin.sharedMaterial=mat;
                    f.t.localPosition=p; f.t.localRotation=look;
                    f.t.localScale=squash*(rad*(e.kind==RogueKind.Ghost?1.35f:1.06f));
                    properties.Clear(); properties.SetFloat(Hit,flash*.9f);
                    properties.SetFloat(Pull,flying?.80f:0);
                    f.skin.SetPropertyBlock(properties);
                }
            }
            float age=t-run.recallAt;
            float open=age>=0?Mathf.SmoothStep(0,1,age/.17f)*(1-Mathf.SmoothStep(0,1,(age-1.55f)/.40f)):0;
            if(mouth.gameObject.activeSelf!=(open>.001f))mouth.gameObject.SetActive(open>.001f);
            if(open>.001f)
            {
                mouth.localScale=Vector3.one*GhostPortal.Radius(w.size)*open;
                float pulse=Mathf.Exp(-Mathf.Pow((age-.82f)*4.2f,2));
                SetPortal(rim,age,pulse,w); if(well)SetPortal(well,age,pulse,w);
                ribbons.Infall(w,age,open);
            }
            bool bossPresent=run.phase==RoguePhase.Boss || run.phase==RoguePhase.Won ||
                (run.phase==RoguePhase.Lost && run.boss!=null && run.boss.attacks>0);
            if(bossPresent && run.boss!=null)
            {
                var pose=w.paused ? run.boss : run.boss.PresentedRoyal(w.size,t);
                king.ApplyHunt(w,pose); shards.Apply(w,pose,false);
                ribbons.RoyalEntrance(w,pose); ribbons.CrownStorm(w,pose);
            }
            else
            {
                king.Hide(); shards.Hide();

            }
            if(run.boss!=null)ribbons.Hurt(w,t-run.boss.hurtAt);
            ribbons.Draw(w);
        }

        static void SetPortal(Material mat,float t,float pulse,GateWire w)
        {
            mat.SetFloat(Clock,t); mat.SetFloat(Arrival,pulse);
            mat.SetFloat(Flash,w.flash); mat.SetFloat(Intensity,w.intensity);
        }

        public void Dispose()
        {
            ribbons.Dispose(); shards.Dispose(); king.Dispose(); hand?.Dispose(); court?.Dispose();
            bombs?.Dispose();
            if(root)Object.Destroy(root.gameObject);
            Object.Destroy(lip); Object.Destroy(shroud);
            Object.Destroy(pumpkin); Object.Destroy(witch);
        }
    }
}
