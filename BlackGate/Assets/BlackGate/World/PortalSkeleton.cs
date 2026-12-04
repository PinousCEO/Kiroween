using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // One sculpt, drawn on complementary sides of the monitor. The skull and
    // mandible pivot independently of the little ribcage during the double take.
    sealed class PortalSkeleton
    {
        readonly Mesh skull, jaw, ribs, humerus, forearm, crown;
        readonly Transform[,] elbows=new Transform[2,2], shoulders=new Transform[2,2];
        readonly Transform[] diadem=new Transform[2];
        readonly Material material;
        readonly Transform[] roots = new Transform[2], necks = new Transform[2], hinges = new Transform[2];
        static readonly Color Bone = new Color(.89f, .77f, .53f), Tooth = new Color(.98f, .91f, .72f);
        static readonly Color Hollow = new Color(.064f,.037f,.08f), Amber = new Color(1f,.66f,.13f);

        public PortalSkeleton(Kit kit, Transform parent, bool inside, bool outside)
        {
            var sculpt = new Sculpt();
            sculpt.Cranium();
            for (int side = -1; side <= 1; side += 2)
            {
                sculpt.Oval(new Vector3(side*.32f,-.11f,.23f), new Vector3(.155f,.081f,.13f), Bone);
                sculpt.BoneBetween(new Vector3(side*.075f,.24f,.35f), new Vector3(side*.35f,.28f,.235f), .040f);
                sculpt.Oval(new Vector3(side*.196f,.083f,.235f),new Vector3(.028f,.049f,.025f), Amber);
            }
            for (int i=0;i<7;i++)
            {
                float x=(i-3)*.074f;
                sculpt.Oval(new Vector3(x,-.305f + x*x*.36f,.27f-x*x*1.25f),new Vector3(.039f,.073f,.055f), Tooth);
            }
            skull = sculpt.Finish("Socketed skull");

            // The jaw geometry is relative to a hinge just below and behind the sockets.
            sculpt.Oval(new Vector3(0,-.235f,.235f),new Vector3(.245f,.064f,.117f),Bone);
            for (int k=-1;k<=1;k+=2) sculpt.BoneBetween(new Vector3(k*.26f,.03f,-.04f),new Vector3(k*.205f,-.215f,.24f),.043f);
            for (int i=0;i<6;i++)
            {
                float x=(i-2.5f)*.074f;
                sculpt.Oval(new Vector3(x,-.177f+x*x*.25f,.288f-x*x),new Vector3(.037f,.048f,.044f), Tooth);
            }
            jaw = sculpt.Finish("Loose mandible");

            for (int i=0;i<6;i++)
                sculpt.Oval(new Vector3(0,-.36f-i*.13f,-.11f),new Vector3(.09f,.083f,.10f),Bone);
            sculpt.BoneBetween(new Vector3(0,-.65f,.15f),new Vector3(0,-1.02f,.18f),.054f);
            for (int k=-1;k<=1;k+=2)
            {
                sculpt.BoneBetween(new Vector3(0,-.61f,.10f),new Vector3(k*.34f,-.57f,-.02f),.044f);
                for (int i=0;i<4;i++)
                {
                    float y=-.65f-i*.105f, width=.29f-i*i*.009f;
                    var last=new Vector3(0,y,-.12f);
                    for (int j=1;j<=8;j++)
                    {
                        float a=j*Mathf.PI/8;
                        var next=new Vector3(k*Mathf.Sin(a)*width,y-.07f*Mathf.Sin(a)-.046f*j/8,-Mathf.Cos(a)*.16f);
                        sculpt.BoneBetween(last,next,.029f-i*.002f); last=next;
                    }
                }
            }
            ribs = sculpt.Finish("Visitor ribcage");
            sculpt.BoneBetween(Vector3.zero,Vector3.down*.46f,.046f);
            sculpt.Oval(Vector3.down*.45f,Vector3.one*.067f,Bone);
            humerus=sculpt.Finish("Shoulder to elbow");
            sculpt.BoneBetween(Vector3.zero,new Vector3(-.025f,-.41f,0),.036f);
            sculpt.BoneBetween(Vector3.right*.046f,new Vector3(.045f,-.41f,0),.024f);
            sculpt.Oval(Vector3.down*.45f,new Vector3(.088f,.10f,.032f),Bone);
            for(int f=0;f<4;f++)
            {
                float x=(f-1.5f)*.043f;
                var knuckle=new Vector3(x,-.50f,0);
                var joint=knuckle+new Vector3(x*.31f,-.105f,.03f);
                sculpt.BoneBetween(knuckle,joint,.017f);
                sculpt.BoneBetween(joint,joint+new Vector3(0,-.055f,.052f),.013f);
            }
            sculpt.BoneBetween(new Vector3(.06f,-.43f,0),new Vector3(.13f,-.51f,.05f),.024f);
            forearm=sculpt.Finish("Forearm and reaching hand");
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                var l=new Vector3(Mathf.Cos(a)*.28f,.45f,Mathf.Sin(a)*.25f);
                var r=new Vector3(Mathf.Cos(b)*.28f,.45f,Mathf.Sin(b)*.25f);
                var tip=(l+r)*.5f+Vector3.up*(i%2==0?.16f:.075f);
                sculpt.Facet(l,r,tip,Amber); sculpt.Facet(l-Vector3.up*.048f,r-Vector3.up*.048f,r,Amber);
                sculpt.Facet(l-Vector3.up*.048f,r,l,Amber);
                if(i%2==0)sculpt.Oval((l+r)*.5f+Vector3.up*.025f,new Vector3(.027f,.038f,.027f),new Color(.52f,.052f,.15f));
            }
            sculpt.Oval(new Vector3(0,.412f,0),new Vector3(.295f,.032f,.269f),new Color(.80f,.38f,.079f));
            crown=sculpt.Finish("Bone King's crown");
            material = kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            for (int side=0;side<2;side++)
            {
                if (side==0 ? !inside : !outside) continue;
                int layer=side==0 ? Realm.ScreenLayer : Realm.RoomLayer;
                roots[side]=Kit.Node(parent,"Portal visitor",Vector3.zero,layer);
                necks[side]=Kit.Node(roots[side],"Atlas",Vector3.zero,layer);
                hinges[side]=Kit.Node(necks[side],"Jaw hinge",new Vector3(0,-.18f,-.005f),layer);
                diadem[side]=Kit.Node(necks[side],"Crown",Vector3.zero,layer);
                Draw(diadem[side],crown,material); diadem[side].gameObject.SetActive(false);
                for(int arm=0;arm<2;arm++)
                {
                    float sign=arm==0 ? -1 : 1;
                    var shoulder=Kit.Node(roots[side],"Shoulder",new Vector3(sign*.34f,-.57f,0),layer);
                    shoulders[side,arm]=shoulder; Draw(shoulder,humerus,material);
                    elbows[side,arm]=Kit.Node(shoulder,"Elbow",Vector3.down*.46f,layer);
                    Draw(elbows[side,arm],forearm,material); shoulder.gameObject.SetActive(false);
                }
                Draw(roots[side],ribs,material); Draw(necks[side],skull,material); Draw(hinges[side],jaw,material);
            }
        }

        static void Draw(Transform owner, Mesh mesh, Material mat)
        {
            owner.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=owner.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
        }

        public void Apply(GateWire w)
        {
            BossParts(false);
            material.SetFloat("_Hit",0);
            float t = w.cueTime - 12.55f;
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float peek=Ease(0,.66f), pop=Ease(.88f,1.14f), settle=Ease(1.14f,1.49f), retreat=Ease(2.25f,2.68f);
            float h=w.size.y;
            var point=new Vector3(w.size.x*Mathf.Lerp(-.08f,.018f,pop),h*(-.12f+.17f*peek+.11f*pop-.035f*settle-.20f*retreat),
                h*(1.02f-.80f*peek-.72f*pop+.08f*settle+1.85f*retreat));
            var facing=Quaternion.LookRotation(new Vector3(Mathf.Clamp(w.eye.x-point.x,-.28f,.28f),0,Mathf.Min(-.12f,w.eye.z-point.z)));
            for (int i=0;i<2;i++)
            {
                var root=roots[i]; if (!root) continue;
                bool on=t>=0 && t<2.70f;
                if (root.gameObject.activeSelf!=on) root.gameObject.SetActive(on);
                if (!on) continue;
                root.localPosition=point; root.localRotation=facing;
                root.localScale=Vector3.one*h*.55f*(.10f+.90f*peek)*(1-.98f*retreat);
                necks[i].localRotation=Quaternion.Euler(-10+11*peek-12*pop+8*settle,16*(1-pop)-12*settle,18*peek-24*pop+5*settle);
                hinges[i].localRotation=Quaternion.Euler(6+41*pop-14*settle+4*settle*Mathf.Sin(t*18),0,0);
            }
        }

        void BossParts(bool show)
        {
            for(int i=0;i<2;i++) if(roots[i] && diadem[i].gameObject.activeSelf!=show)
            {
                diadem[i].gameObject.SetActive(show);
                for(int k=0;k<2;k++) shoulders[i,k].gameObject.SetActive(show);
            }
        }

        public void ApplyHunt(GateWire w) => ApplyHunt(w,w.hunt);

        internal void ApplyHunt(GateWire w,HuntRound h)
        {
            float t=w.cueTime, age=Mathf.Max(0,t-h.phaseAt);
            if(h.phase==HuntPhase.Hunt || h.Over && age>1.2f) { Hide();return; }
            BossParts(true);
            Vector3 position=h.BossPosition(w.size,t);
            Vector3 facing=h.phase==HuntPhase.Charge || h.phase==HuntPhase.Recover ? h.target-position : w.eye-position;
            facing.z=Mathf.Min(-.10f,facing.z); facing.y*=.3f;
            float recoil=Mathf.Exp(-Mathf.Max(0,t-h.counterAt)*7);
            float load=h.phase==HuntPhase.Windup ? Mathf.SmoothStep(0,1,age/.9f) :
                h.phase==HuntPhase.Charge ? 1-Mathf.Clamp01(age/.18f) : 0;
            float reach=h.phase==HuntPhase.Charge ? Mathf.SmoothStep(0,1,age/.19f) :
                h.phase==HuntPhase.Recover || h.phase==HuntPhase.Lost ? 1-Mathf.SmoothStep(0,1,age/1.2f) : 0;
            float fade=h.Over ? 1-Mathf.SmoothStep(0,1,age/.98f) :
                h.phase==HuntPhase.Summon ? Mathf.SmoothStep(.08f,1,age/.7f) : 1;
            material.SetFloat("_Hit",recoil*.94f);
            material.SetFloat("_Enamel",h.guidedBreach?1:0);
            for(int side=0;side<2;side++)
            {
                if(!roots[side]) continue;
                var root=roots[side];
                bool on=side==0 || !h.guidedBreach || h.phase!=HuntPhase.Windup && h.phase!=HuntPhase.Summon;
                if(root.gameObject.activeSelf!=on)root.gameObject.SetActive(on);
                if(!on)continue;
                root.localPosition=position;
                root.localRotation=Quaternion.LookRotation(facing)*Quaternion.Euler(-16*load+22*reach-12*recoil,0,5*load+recoil*15);
                root.localScale=Vector3.one*(w.size.y*.55f*fade);
                necks[side].localRotation=Quaternion.Euler(7*load-12*reach,0,4*Mathf.Sin(t*3)*(1-reach));
                hinges[side].localRotation=Quaternion.Euler(8+12*load+39*reach+2*Mathf.Sin(t*4),0,0);
                for(int k=0;k<2;k++)
                {
                    float sign=k==0?-1:1;
                    float strike=k==h.attacks%2 ? 1 : .62f;
                    float fold=h.guidedBreach && (h.phase==HuntPhase.Summon || h.phase==HuntPhase.Windup)?1:
                        h.guidedBreach && h.phase==HuntPhase.Charge?1-Mathf.Clamp01(age/.16f):0;
                    shoulders[side,k].localRotation=Quaternion.Euler(-24+42*load-84*reach*strike+23*fold,0,sign*(22+28*load+12*reach));
                    elbows[side,k].localRotation=Quaternion.Euler(-38-47*load+30*reach+27*fold,0,-sign*9);
                }
            }
        }

        public void Hide()
        {
            foreach (var part in roots) if (part && part.gameObject.activeSelf) part.gameObject.SetActive(false);
        }
        public void Dispose() { Object.Destroy(skull); Object.Destroy(jaw); Object.Destroy(ribs); Object.Destroy(humerus); Object.Destroy(forearm); Object.Destroy(crown); }

        internal sealed class Sculpt
        {
            readonly List<Vector3> points=new List<Vector3>();
            readonly List<Color> colours=new List<Color>();
            readonly List<int> triangles=new List<int>();

            public void Cranium() => Surface(Vector3.zero,Vector3.one,Quaternion.identity,Bone,true);
            public void Geometry(Vector3[] pointsIn,Color[] colorsIn,int[] trianglesIn)
            {
                int offset=points.Count;
                points.AddRange(pointsIn); colours.AddRange(colorsIn);
                foreach(int index in trianglesIn)triangles.Add(offset+index);
            }
            public void Oval(Vector3 centre,Vector3 radius,Color colour) => Surface(centre,radius,Quaternion.identity,colour,false);
            public void Oval(Vector3 centre,Vector3 radius,Quaternion rotation,Color colour) => Surface(centre,radius,rotation,colour,false);
            public void Facet(Vector3 a,Vector3 b,Vector3 c,Color colour)
            {
                int n=points.Count;
                points.AddRange(new[]{a,b,c,c,b,a});
                for(int i=0;i<6;i++) { colours.Add(colour); triangles.Add(n+i); }
            }
            public void BoneBetween(Vector3 a,Vector3 b,float r)
            {
                var d=b-a;
                Surface((a+b)*.5f,new Vector3(r,r,d.magnitude*.5f+r*.55f),Quaternion.LookRotation(d),Bone,false);
            }
            void Surface(Vector3 centre,Vector3 radius,Quaternion rotation,Color colour,bool head)
            {
                int nx=head?84:12, ny=head?58:8, offset=points.Count;
                for(int j=0;j<=ny;j++)
                {
                    float latitude=Mathf.PI*(j/(float)ny-.5f), y=Mathf.Sin(latitude), ring=Mathf.Cos(latitude);
                    for(int i=0;i<nx;i++)
                    {
                        float a=i*Mathf.PI*2/nx;
                        Vector3 p=new Vector3(Mathf.Sin(a)*ring,y,Mathf.Cos(a)*ring);
                        Color c=colour;
                        if(head)
                        {
                            float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.5f,p.z));
                            float x=p.x*(.39f+.09f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.65f,.15f,y)));
                            float sy=y*.43f+.10f, z=p.z*.365f;
                            float ox=(Mathf.Abs(x)-.19f)/.14f, oy=(sy-.079f-(Mathf.Abs(x)-.19f)*.17f)/.145f;
                            float socket=Mathf.Sqrt(ox*ox+oy*oy);
                            float nose=Mathf.Sqrt(Mathf.Pow(x/(.033f+.019f*Mathf.Clamp01((-sy-.02f)*9)),2)+Mathf.Pow((sy+.115f)/.064f,2));
                            float cavity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1.12f,Mathf.Min(socket,nose)));
                            z-=front*(.19f*cavity+.044f*Mathf.Clamp01(-y));
                            z+=front*.032f*Mathf.Exp(-Mathf.Pow((socket-1.07f)*7,2));
                            p=new Vector3(x,sy,z);
                            c=Color.Lerp(Bone,Hollow,front*cavity);
                        }
                        points.Add(centre+rotation*Vector3.Scale(radius,p)); colours.Add(c);
                        if(j==ny) continue;
                        int n=offset+j*nx+i, b=offset+j*nx+(i+1)%nx;
                        triangles.AddRange(new[]{n,b,n+nx,b,b+nx,n+nx});
                    }
                }
            }
            public Mesh Finish(string label)
            {
                var mesh=new Mesh{name=label}; mesh.SetVertices(points); mesh.SetColors(colours); mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); points.Clear(); colours.Clear(); triangles.Clear(); return mesh;
            }
        }
    }
}
