using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // At the START pinch the residents are called through one aperture. The
    // physical display supplies the well. The Quest only adds the lip that
    // projects into the room, using the same mesh, clock and monitor frame.
    internal sealed class GhostHouseMouth
    {
        readonly Transform root;
        readonly Transform wellPanel,screenLip,throat;
        readonly Mesh sleeve,recess;
        readonly Material screenRim, roomRim, well, innerWall;
        static readonly int House=Shader.PropertyToID("_HouseIntake");
        static readonly int RealmSide=Shader.PropertyToID("_HouseSide");
        static readonly int Clock=Shader.PropertyToID("_CueClock");
        static readonly int Arrival=Shader.PropertyToID("_Arrival");

        public static float Radius(Vector2 size)=>Mathf.Min(size.x,size.y)*.275f;
        public GhostHouseMouth(Kit kit,Transform frame,bool inside,bool outside)
        {
            // The PC title is composited after grading on layer 8. These two
            // materials sort after its illustrated plate but before visitors.
            int layer=inside?GlassComposite.Layer:Realm.RoomLayer;
            root=Kit.Node(frame,"Lantern house threshold",Vector3.zero,layer);
            sleeve=GhostPortal.MakeRim();
            if(inside)
            {
                well=kit.Own(new Material(kit.Shader("BlackGate/Vortex")));
                well.SetFloat(House,1); well.renderQueue=2983;
                wellPanel=kit.Panel(root,"Recessed lantern well",new Vector3(0,0,.009f),Quaternion.identity,
                    Vector2.one*2.8f,well,layer,Realm.ScreenLight);
                screenRim=AddRim(kit,GlassComposite.Layer,1,out screenLip);
                // An open-ended funnel recedes into the real court. Leaning across
                // the aperture uncovers its far wall and occludes the near wall.
                recess=CreateRecess();
                innerWall=AddRim(kit,GlassComposite.Layer,2,out throat,recess);
                innerWall.renderQueue=2982;
            }
            if(outside) roomRim=AddRim(kit,Realm.RoomLayer,-1,out _);
            root.gameObject.SetActive(false);
        }

        Material AddRim(Kit kit,int layer,int side,out Transform lip,Mesh shell=null)
        {
            var rim=kit.Own(new Material(kit.Shader("BlackGate/PortalRim")));
            rim.SetFloat(House,1); rim.SetFloat(RealmSide,side);
            rim.renderQueue=2985;
            lip=Kit.Node(root,shell?"Depth of courtyard gateway":side<0?"Room half of threshold":"Display half of threshold",Vector3.zero,layer);
            lip.gameObject.AddComponent<MeshFilter>().sharedMesh=shell?shell:sleeve;
            var face=lip.gameObject.AddComponent<MeshRenderer>();
            face.sharedMaterial=rim;
            face.shadowCastingMode=ShadowCastingMode.Off; face.receiveShadows=false;
            return rim;
        }

        static Mesh CreateRecess()
        {
            const int arc=96, rings=8;
            var vertices=new Vector3[(arc+1)*(rings+1)];
            var uvs=new Vector2[vertices.Length];
            var faces=new int[arc*rings*6];
            int index=0;
            for(int i=0;i<=arc;i++)
            {
                float a=Mathf.PI*2*i/arc;
                var direction=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                for(int j=0;j<=rings;j++)
                {
                    float depth=(float)j/rings;
                    int n=i*(rings+1)+j;
                    vertices[n]=direction*Mathf.Lerp(.98f,.83f,Mathf.Sqrt(depth))+Vector3.forward*(depth*.75f+.008f);
                    uvs[n]=new Vector2((float)i/arc,depth);
                    if(i==arc || j==rings)continue;
                    int next=n+rings+1;
                    faces[index++]=n; faces[index++]=next; faces[index++]=n+1;
                    faces[index++]=n+1; faces[index++]=next; faces[index++]=next+1;
                }
            }
            var mesh=new Mesh{name="Open lantern gateway inner lip",vertices=vertices,uv=uvs,triangles=faces};
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Apply(GateWire w,bool coverVisible)
        {
            var run=w.rogue;
            bool live=run!=null && run.titleStarted && run.phase==RoguePhase.Opening && run.openingReady;
            float age=live?w.cueTime-run.phaseAt:0f;
            float close=Mathf.InverseLerp(GhostHouseFlight.PortalClosed-.64f,GhostHouseFlight.PortalClosed,age);
            float scale=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.62f))*(1-Mathf.SmoothStep(0,1,close));
            bool visible=live && scale>.002f;
            if(root.gameObject.activeSelf!=visible) root.gameObject.SetActive(visible);
            if(!visible) return;
            if(wellPanel)
            {
                // Only the illustrated cover needs the post-grading overlay.
                // Hand its mouth back to the arena camera with the creatures.
                int layer=coverVisible?GlassComposite.Layer:Realm.ScreenLayer;
                if(wellPanel.gameObject.layer!=layer)
                {
                    wellPanel.gameObject.layer=layer;
                    screenLip.gameObject.layer=layer;
                    throat.gameObject.layer=layer;
                }
            }
            root.localPosition=GhostHouseFlight.PortalCentre(w.size);
            float energy=0;
            for(int i=0;i<GhostHouseFlight.Count;i++)
            {
                float since=age-GhostHouseFlight.CrossAge(i);
                if(since<0 || since>.28f) continue;
                float t=since/.28f;
                energy=Mathf.Max(energy,Mathf.SmoothStep(0,1,t*5f)*(1-Mathf.SmoothStep(0,1,t)));
            }
            root.localScale=Vector3.one*(Radius(w.size)*scale*(1+.024f*energy));
            Animate(screenRim,age,energy); Animate(roomRim,age,energy); Animate(well,age,energy); Animate(innerWall,age,energy);
        }
        static void Animate(Material ink,float age,float energy)
        {
            if(!ink) return;
            ink.SetFloat(Clock,age); ink.SetFloat(Arrival,energy);
        }
        public void Dispose()
        {
            if(root) Object.Destroy(root.gameObject);
            if(sleeve) Object.Destroy(sleeve);
            if(recess) Object.Destroy(recess);
        }
    }
}
