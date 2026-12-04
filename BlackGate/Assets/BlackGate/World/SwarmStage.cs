using System;
using LivingPartner.Shared;
using UnityEngine;
using UnityEngine.Rendering;
using Sculpt = BlackGate.PortalSkeleton.Sculpt;

namespace BlackGate
{
    // Both screens render the same poses in metres. Meshes straddling the glass are cut
    // in the fragment shader, independently of when their centre crosses the plane.
    sealed class SwarmStage
    {
        const int Count = SwarmPicture.Slots;
        sealed class Piece { public Transform root; public MeshFilter filter; public MeshRenderer body; }
        readonly Piece[,] pieces = new Piece[2,Count];
        readonly Transform[] roots = new Transform[2];
        readonly bool[] active = new bool[Count], snap = new bool[Count], flash = new bool[Count];
        readonly int[] kinds = new int[Count];
        readonly float[] sizes = new float[Count];
        readonly Vector3[] goals = new Vector3[Count], positions = new Vector3[Count];
        readonly Mesh[] meshes = new Mesh[SwarmPicture.Arc+1];
        readonly Material body, hit;
        string last;

        public SwarmStage(Kit kit,Transform frame,bool inside,bool outside)
        {
            body = kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            hit = kit.Own(new Material(body)); hit.SetFloat("_Hit",.85f);
            for(int i=0;i<2;i++)
                if(i==0 ? inside : outside)
                    roots[i]=Kit.Node(frame,"Monster world",Vector3.zero,i==0 ? Realm.ScreenLayer : Realm.RoomLayer);
            var s=new Sculpt();
            for(int i=0;i<meshes.Length;i++) meshes[i]=MonsterSculpt.Make(s,i);
        }

        Piece Get(int side,int slot)
        {
            var piece=pieces[side,slot];
            if(piece!=null) return piece;
            Transform t=Kit.Node(roots[side],"Swarm "+slot,Vector3.zero,roots[side].gameObject.layer);
            var r=t.gameObject.AddComponent<MeshRenderer>(); r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
            piece=new Piece { root=t, filter=t.gameObject.AddComponent<MeshFilter>(),body=r };
            return pieces[side,slot]=piece;
        }

        void Read(string payload)
        {
            // Clear old slots on every complete snapshot, including an empty arena.
            System.Array.Clear(active,0,Count);
            if(string.IsNullOrEmpty(payload) || payload.Length>((Count*SwarmPicture.Stride+2)/3)*4) return;
            byte[] bytes;
            try { bytes=Convert.FromBase64String(payload); } catch(FormatException) { return; }
            if(bytes.Length%SwarmPicture.Stride!=0) return;
            for(int j=0;j<bytes.Length;j+=SwarmPicture.Stride)
            {
                int i=bytes[j],kind=bytes[j+1];
                if(i>=Count || kind>=meshes.Length) continue;
                var p=new Vector3(SwarmPicture.Axis(bytes,j+2),SwarmPicture.Axis(bytes,j+4),SwarmPicture.Axis(bytes,j+6));
                snap[i]=sizes[i]<=0 || kinds[i]!=kind || (goals[i]-p).sqrMagnitude>.09f;
                goals[i]=p; kinds[i]=kind; sizes[i]=bytes[j+8]*.001f; flash[i]=bytes[j+9]!=0; active[i]=true;
            }
            for(int i=0;i<Count;i++) if(!active[i]) sizes[i]=0;
        }

        public void Apply(GateWire wire,float dt)
        {
            bool on=wire.Is(Cue.MonsterDefense);
            foreach(var root in roots) if(root && root.gameObject.activeSelf!=on) root.gameObject.SetActive(on);
            if(!on) { last=null; Array.Clear(sizes,0,Count); return; }
            if(last!=wire.swarm || last==null) { Read(wire.swarm); last=wire.swarm; }
            for(int i=0;i<Count;i++)
            {
                if(active[i])
                {
                    positions[i]=snap[i] ? goals[i] : Vector3.Lerp(positions[i],goals[i],1-Mathf.Exp(-40*dt));
                    snap[i]=false;
                }
                int kind=kinds[i];
                float beat=wire.cueTime*(kind==SwarmKind.Flyer?18:8)+i*2.41f, wave=Mathf.Sin(beat);
                var p=positions[i]; var facing=Quaternion.identity;
                var scale=Vector3.one*sizes[i];
                if(active[i] && kind<SwarmKind.Count)
                {
                    p.y+=sizes[i]*(kind==SwarmKind.Flyer?.12f:.055f)*wave;
                    Vector3 dir=wire.eye-p; dir.y=0;
                    facing=Quaternion.LookRotation(dir.sqrMagnitude>.0001f?dir:Vector3.back)*Quaternion.Euler(0,0,wave*(kind==SwarmKind.Flyer?10:4));
                    scale.y*=1+.06f*wave; scale.x*=1-.035f*wave;
                }
                else if(kind==SwarmPicture.Gem || kind==SwarmPicture.Moon)
                    facing=Quaternion.Euler(8,wire.cueTime*115+i*19,12);
                for(int side=0;side<2;side++)
                {
                    if(!roots[side]) continue;
                    var piece=pieces[side,i];
                    // Only draw the duplicate while its bounds touch this side of the display.
                    bool visible=active[i] && (side==0 ? p.z>=-sizes[i]*2.1f : p.z<=sizes[i]*2.1f);
                    if(!visible) { if(piece!=null && piece.root.gameObject.activeSelf) piece.root.gameObject.SetActive(false); continue; }
                    piece=piece??Get(side,i);
                    if(!piece.root.gameObject.activeSelf) piece.root.gameObject.SetActive(true);
                    if(piece.filter.sharedMesh!=meshes[kind]) piece.filter.sharedMesh=meshes[kind];
                    var mat=flash[i]?hit:body; if(piece.body.sharedMaterial!=mat) piece.body.sharedMaterial=mat;
                    piece.root.SetLocalPositionAndRotation(p,facing); piece.root.localScale=scale;
                }
            }
        }
        public void Dispose() { foreach(var m in meshes) UnityEngine.Object.Destroy(m); }
    }

    static class MonsterSculpt
    {
        static readonly Color Ink=new Color(.055f,.026f,.075f), Gold=new Color(1,.70f,.16f),
            Orange=new Color(.97f,.25f,.036f), Plum=new Color(.32f,.12f,.57f), Mint=new Color(.22f,.90f,.70f),
            Cream=new Color(.99f,.88f,.58f), Berry=new Color(.88f,.09f,.26f);
        static Vector3 V(float x,float y,float z=0)=>new Vector3(x,y,z);
        static void Eyes(Sculpt s,float y,float z,float x,float length)
        {
            foreach(int side in new[]{-1,1})
            {
                s.Oval(V(x*side,y,z),V(.14f,length,.085f),Ink);
                s.Oval(V(x*side-.033f,y+.055f,z+.068f),V(.039f,.050f,.023f),Cream);
            }
        }
        static void Pumpkin(Sculpt s,bool king)
        {
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*.2f;
                s.Oval(V(.47f*Mathf.Cos(a),-.04f,.47f*Mathf.Sin(a)),V(.47f,.70f,.47f),
                    Color.Lerp(Orange,Gold,.09f*(i%3)));
            }
            s.Oval(V(-.06f,.75f,0),V(.12f,.30f,.12f),Quaternion.Euler(0,0,18),new Color(.21f,.37f,.13f));
            foreach(int k in new[]{-1,1})
            {
                float x=k*.32f;
                s.Facet(V(x-k*.21f,.04f,.94f),V(x+k*.17f,.38f,.86f),V(x+k*.20f,.02f,.90f),Ink);
                s.Oval(V(x,.11f,.925f),V(.043f,.052f,.023f),Gold);
                s.Oval(V(k*.45f,-.69f,.1f),V(.24f,.17f,.33f),king?Plum:Ink);
                if(king)
                {
                    s.Oval(V(k*.85f,-.18f,.05f),V(.24f,.44f,.25f),Plum);
                    s.Oval(V(k*.88f,-.38f,.22f),V(.19f,.19f,.20f),Gold);
                }
            }
            s.Oval(V(0,-.26f,.887f),V(.34f,.11f,.055f),Ink);
            s.Oval(V(-.13f,-.20f,.94f),V(.055f,.060f,.015f),Gold);
            if(king)
            {
                s.Oval(V(0,.62f,0),V(.62f,.16f,.62f),Gold);
                for(int i=0;i<6;i++)
                {
                    float a=i*Mathf.PI/3;
                    Vector3 p=V(Mathf.Cos(a)*.54f,.64f,Mathf.Sin(a)*.54f);
                    Vector3 tangent=V(-Mathf.Sin(a)*.18f,0,Mathf.Cos(a)*.18f);
                    s.Facet(p-tangent,p+V(0,.46f,0)+p*.10f,p+tangent,Gold);
                    s.Oval(p+V(0,.45f,0)+p*.1f,V(.080f,.080f,.080f),Berry);
                }
                s.Oval(V(0,-.65f,0),V(.92f,.20f,.70f),Plum);
            }
        }
        static void Bat(Sculpt s)
        {
            s.Oval(V(0,-.04f),V(.42f,.52f,.34f),Plum);
            for(int k=-1;k<=1;k+=2)
            {
                s.Facet(V(k*.10f,.28f,.10f),V(k*.47f,.83f,0),V(k*.40f,.27f,.10f),Plum);
                s.Facet(V(k*.19f,.37f,.12f),V(k*.43f,.66f,.02f),V(k*.34f,.36f,.12f),Berry);
                Vector3 basePoint=V(k*.27f,.14f,.02f), ridge=V(k*.82f,.47f,-.1f);
                Vector3[] edge={V(k*1.44f,.27f),V(k*1.19f,.05f,.04f),V(k*1.09f,-.21f,.06f),
                    V(k*.86f,-.08f,.06f),V(k*.63f,-.32f,.04f),V(k*.46f,-.19f,.05f),V(k*.30f,-.32f,.02f)};
                s.Facet(basePoint,ridge,edge[0],Plum);
                for(int j=0;j<edge.Length-1;j++) s.Facet(ridge,edge[j],edge[j+1],j%2==0?Plum:new Color(.43f,.18f,.64f));
                s.Facet(ridge,edge[edge.Length-1],basePoint,Plum);
                s.Facet(V(k*.13f,-.16f,.31f),V(k*.10f,-.29f,.29f),V(k*.06f,-.16f,.32f),Cream);
            }
            Eyes(s,.10f,.296f,.17f,.14f);
        }
        static void Candy(Sculpt s,bool mini)
        {
            Color c=mini?Mint:Berry;
            s.Oval(Vector3.zero,V(.62f,.53f,.44f),c);
            for(int k=-1;k<=1;k+=2)
            {
                Quaternion q=Quaternion.Euler(0,0,k*20);
                s.Oval(V(k*.33f,.01f,.06f),V(.10f,.49f,.34f),q,Cream);
                s.Facet(V(k*.50f,0,0),V(k*1.02f,.43f,-.08f),V(k*.92f,0,.17f),c);
                s.Facet(V(k*.50f,0,0),V(k*.92f,0,.17f),V(k*1.03f,-.38f,-.09f),Color.Lerp(c,Cream,.38f));
            }
            Eyes(s,.075f,.405f,.17f,.11f);
            s.Oval(V(0,-.15f,.419f),V(.075f,.052f,.018f),Ink);
        }
        static void Golem(Sculpt s)
        {
            s.Oval(V(0,-.16f),V(.65f,.64f,.41f),Mint);
            s.Oval(V(0,.50f,.06f),V(.49f,.40f,.39f),Cream);
            for(int k=-1;k<=1;k+=2)
            {
                s.Oval(V(k*.64f,.03f),V(.27f,.43f,.30f),Mint);
                s.Oval(V(k*.75f,-.25f,.14f),V(.28f,.25f,.32f),Cream);
                s.Oval(V(k*.38f,-.75f,.08f),V(.31f,.24f,.40f),Plum);
            }
            s.Oval(V(0,-.09f,.38f),V(.29f,.29f,.06f),Cream);
            for(int i=0;i<8;i+=2)
            {
                float a=i*Mathf.PI/4;
                s.Facet(V(0,-.09f,.45f),V(.26f*Mathf.Cos(a),-.09f+.26f*Mathf.Sin(a),.44f),
                    V(.26f*Mathf.Cos(a+.58f),-.09f+.26f*Mathf.Sin(a+.58f),.44f),Berry);
            }
            Eyes(s,.53f,.418f,.20f,.085f);
        }
        public static Mesh Make(Sculpt s,int kind)
        {
            switch(kind)
            {
                case SwarmKind.Hopper: case SwarmKind.Boss: Pumpkin(s,kind==SwarmKind.Boss); break;
                case SwarmKind.Flyer: Bat(s); break;
                case SwarmKind.Tank: Golem(s); break;
                case SwarmKind.Splitter: case SwarmKind.Mini: Candy(s,kind==SwarmKind.Mini); break;
                case SwarmPicture.Bolt:
                    s.Oval(Vector3.zero,V(.65f,.65f,1.3f),Mint);
                    s.Oval(V(0,0,.84f),V(.48f,.48f,.65f),Cream); break;
                case SwarmPicture.Gem: case SwarmPicture.Moon:
                    int points=kind==SwarmPicture.Moon?10:6;
                    for(int i=0;i<points;i++)
                    {
                        Vector3 Edge(int k) { float a=k*2*Mathf.PI/points; float r=kind==SwarmPicture.Moon && k%2==1?.45f:1; return V(Mathf.Sin(a)*r,Mathf.Cos(a)*r); }
                        s.Facet(Edge(i),Edge(i+1),V(0,0,.74f),kind==SwarmPicture.Moon?Gold:Mint);
                        s.Facet(Edge(i),Edge(i+1),V(0,0,-.74f),kind==SwarmPicture.Moon?Cream:new Color(.20f,.58f,.84f));
                    } break;
                case SwarmPicture.Aim:
                    for(int i=0;i<4;i++) { float a=i*Mathf.PI*.5f;s.Oval(V(Mathf.Cos(a)*.86f,Mathf.Sin(a)*.86f),V(.17f,.17f,.12f),Cream); } break;
                case SwarmPicture.Spark: case SwarmPicture.Ward:
                    int count=kind==SwarmPicture.Spark?7:18;
                    for(int i=0;i<count;i++)
                    {
                        float a=i*Mathf.PI*2/count;
                        var radial=V(Mathf.Cos(a),Mathf.Sin(a));
                        s.Oval(radial,V(kind==SwarmPicture.Spark?.23f:.14f,.047f,.052f),Quaternion.Euler(0,0,a*Mathf.Rad2Deg+(kind==SwarmPicture.Ward?90:0)),
                            kind==SwarmPicture.Ward?Berry:(i%2==0?Gold:Cream));
                    } break;
                case SwarmPicture.Arc:
                    s.Oval(Vector3.zero,V(.55f,1,.55f),Mint);break;
            }
            return s.Finish(kind<6 ? SwarmKind.Names[kind] : "Cast "+kind);
        }
    }
}
