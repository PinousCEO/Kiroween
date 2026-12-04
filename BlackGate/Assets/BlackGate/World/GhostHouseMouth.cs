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
        readonly Transform wellPanel,screenLip;
        readonly Mesh sleeve;
        readonly Material screenRim, roomRim, well;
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
            }
            if(outside) roomRim=AddRim(kit,Realm.RoomLayer,-1,out _);
            root.gameObject.SetActive(false);
        }

        Material AddRim(Kit kit,int layer,int side,out Transform lip)
        {
            var rim=kit.Own(new Material(kit.Shader("BlackGate/PortalRim")));
            rim.SetFloat(House,1); rim.SetFloat(RealmSide,side);
            rim.renderQueue=2985;
            lip=Kit.Node(root,side<0?"Room half of threshold":"Display half of threshold",Vector3.zero,layer);
            lip.gameObject.AddComponent<MeshFilter>().sharedMesh=sleeve;
            var face=lip.gameObject.AddComponent<MeshRenderer>();
            face.sharedMaterial=rim;
            face.shadowCastingMode=ShadowCastingMode.Off; face.receiveShadows=false;
            return rim;
        }

        public void Apply(GateWire w,bool coverVisible)
        {
            var run=w.rogue;
            bool live=run!=null && run.titleStarted && run.phase==RoguePhase.Opening && run.openingReady;
            float age=live?w.cueTime-run.phaseAt:0f;
            float close=Mathf.InverseLerp(GhostHouseFlight.Departed-.64f,GhostHouseFlight.Departed,age);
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
            Animate(screenRim,age,energy); Animate(roomRim,age,energy); Animate(well,age,energy);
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
        }
    }
}
