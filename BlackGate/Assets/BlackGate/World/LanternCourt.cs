using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using F = BlackGate.CourtGeometry.Finish;

namespace BlackGate
{
    // A physical miniature beyond the calibrated screen. The headset does not
    // instantiate any part of the set; the monitor supplies the entire view.
    sealed partial class LanternCourt
    {
        internal const string PathMeshName="Front causeway", HouseMeshName="Clock sanctuary";
        static Color32 C(uint rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static readonly Color32 Mortar=C(0x3b414b), Basalt=C(0x5d626b), Stone=C(0xaca9a1), Edge=C(0xcfc9b7);
        static readonly Color32 Marble=C(0x92969a), Roof=C(0x4b5769), Iron=C(0x4c4947), Bronze=C(0xa07449);
        static readonly Color32 Glass=C(0xe4aa68);
        static readonly Color32[] pavers={C(0xa8a7a2),C(0xaaa9a4),C(0x989d9e),C(0xb3b2aa),C(0x9d9d99)};
        const float Floor=-.229f, RoseX=.40f, RoseY=.412f, RoseZ=2.035f;
        const float ApseScale=.77f;
        static readonly Vector3 ApseOffset=new Vector3(RoseX*(1-ApseScale),Floor*(1-ApseScale),2.37f-RoseZ*ApseScale);
        readonly Transform root,armillary,heart;
        readonly Material surface,sky,wickLight;
        readonly RenderTexture moonShadows;
        readonly List<Mesh> meshes=new List<Mesh>();
        static readonly int Clock=Shader.PropertyToID("_CueClock"), Royal=Shader.PropertyToID("_Royal");

        public LanternCourt(Kit kit,Transform parent)
        {
            root=Kit.Node(parent,"Lantern Court",Vector3.zero,Realm.ScreenLayer);
            surface=kit.Own(new Material(kit.Shader("BlackGate/CourtSurface")));
            sky=kit.Own(new Material(kit.Shader("BlackGate/MoonFair")));
            foreach (var map in new[] { "Floor", "FloorRelief", "Wall", "WallRelief", "Carving", "CarvingRelief" })
                surface.SetTexture("_"+map,kit.catalog.Get<Texture2D>("court/"+map));
            sky.SetTexture("_Sky",kit.catalog.Get<Texture2D>("court/Sky"));
            sky.SetTexture("_Lunar",kit.catalog.Get<Texture2D>("court/Lunar"));
            kit.Panel(root,"Distant harvest sky",new Vector3(0,0,4.56f),Quaternion.identity,
                new Vector2(20,12),sky,Realm.ScreenLayer,Realm.ScreenLight);

            var path=new CourtGeometry();
            Causeway(path);Windfall(path);
            Install(path,PathMeshName,root);

            var wards=new CourtGeometry();
            for(int side=-1;side<=1;side+=2)
            {
                wards.Frame(new Vector3(side*.65f,0,1.43f),side*90);
                Gallery(wards);
            }
            wards.Frame(Vector3.zero,0);
            var gallery=Install(wards,"Lantern ward towers",root);
            gallery.localScale=new Vector3(1,.81f,1);
            gallery.localPosition=Vector3.up*(Floor*.19f);

            var rear=new CourtGeometry();
            Sanctuary(rear);
            var apse=Install(rear,HouseMeshName,root);
            apse.localScale=Vector3.one*ApseScale;apse.localPosition=ApseOffset;

            var clock=new CourtGeometry();
            const float rr=.154f;
            clock.Hoop(Vector3.zero,Quaternion.identity,rr*.88f,.0037f,Bronze,F.Brass);
            clock.Hoop(Vector3.zero,Quaternion.identity,rr*.58f,.0028f,Bronze,F.Brass);
            for(int i=0;i<36;i++)
            {
                var q=Quaternion.Euler(0,0,i*10);
                clock.Beam(q*Vector3.up*rr*.90f,q*Vector3.up*rr*(i%3==0?.79f:.85f),
                    .0028f,.004f,Bronze,F.Brass);
            }
            armillary=Install(clock,"Sidereal dial",root);
            armillary.localPosition=ApseOffset+new Vector3(RoseX,RoseY,RoseZ-.023f)*ApseScale;
            armillary.localScale=Vector3.one*ApseScale;
            var core=new CourtGeometry();
            for(int k=0;k<2;k++)
            {
                var q=Quaternion.Euler(0,0,k==0?24:-55);
                var petals=new[]{new Vector2(0,-.029f),new Vector2(.006f,.006f),
                    new Vector2(.0038f,.055f),new Vector2(0,k==0?.107f:.081f),new Vector2(-.005f,.055f),new Vector2(-.007f,.005f)};
                for(int j=0;j<petals.Length;j++)petals[j]=(Vector2)(q*(Vector3)petals[j]);
                core.Extrude(petals,Vector2.zero,-.002f,.007f,Bronze,F.Brass);
            }
            core.Hoop(Vector3.zero,Quaternion.identity,.012f,.004f,Bronze,F.Brass,24,6);
            heart=Install(core,"Turning astrolabe",root);heart.localPosition=armillary.localPosition+Vector3.back*.008f*ApseScale;
            heart.localScale=Vector3.one*ApseScale;
            wickLight=kit.Own(new Material(kit.Shader("BlackGate/CourtWicks")));
            var halos=new CourtGeometry();
            for(int side=-1;side<=1;side+=2)
                for(int post=0;post<3;post++)
                {
                    // Each small volume moves with its actual lantern in binocular parallax.
                    var seed=new Color32((byte)(38+post*34+(side+1)*52),(byte)(post==1?255:0),0,255);
                    halos.Halo(new Vector3(side*.38f,Floor+.222f,.135f+post*.606f),.086f,.111f,seed);
                }
            Install(halos,"Witchlights above the lanterns",root,wickLight);
            moonShadows=BakeMoonShadows();
        }

        // Static architecture can cast across the entire aisle in one pass at startup.
        // Bake in court metres so recalibrating the screen does not detach the shadows.
        RenderTexture BakeMoonShadows()
        {
            var map=new RenderTexture(2048,2048,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear)
            {name="Moonlight across the cloister",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            map.Create();
            using(var commands=new CommandBuffer{name="Court moon shadow bake"})
            {
                commands.SetRenderTarget(map);
                commands.ClearRenderTarget(false,true,Color.white);
                foreach(var part in root.GetComponentsInChildren<MeshFilter>())
                {
                    if(part.GetComponent<MeshRenderer>().sharedMaterial!=surface)continue;
                    commands.DrawMesh(part.sharedMesh,root.worldToLocalMatrix*part.transform.localToWorldMatrix,surface,0,1);
                }
                Graphics.ExecuteCommandBuffer(commands);
            }
            surface.SetTexture("_MoonDepth",map);
            return map;
        }

        Transform Install(CourtGeometry g,string name,Transform parent,Material material=null)
        {
            var mesh=g.FinishMesh(name);
            meshes.Add(mesh);
            var renderer=RogueStage.MeshPart(parent,name,Realm.ScreenLayer,mesh,material?material:surface);
            renderer.renderingLayerMask=Realm.ScreenLight;
            return renderer.transform;
        }

        static void Causeway(CourtGeometry g)
        {
            g.Box(new Vector3(0,Floor-.025f,1.734f),new Vector3(3.7f,.048f,3.44f),Mortar,F.Masonry);
            var rng=new System.Random(714);
            for(float z=.012f;z<3.33f;)
            {
                float length=.055f+(float)rng.NextDouble()*.047f;
                for(float x=-1.68f;x<1.67f;)
                {
                    float width=.075f+(float)rng.NextDouble()*.112f;
                    int stone=rng.Next(1,2048);
                    g.Flag(new Vector3(x+width*.5f,Floor+(stone%4)*.00032f,z+length*.5f),
                        width-.0017f,length-.0014f,.00135f,stone,pavers[stone%pavers.Length]);
                    x+=width;
                }
                z+=length;
            }
            for(int side=-1;side<=1;side+=2)
            {
                float rail=side*.38f;
                for(int i=0;i<12;i++)
                {
                    float z=.0135f+i*.1515f;
                    g.Box(new Vector3(rail,Floor+.009f,z+.075f),new Vector3(.070f,.021f,.15f),Stone);
                    g.Box(new Vector3(rail,Floor+.023f,z+.075f),new Vector3(.050f,.010f,.151f),Edge);
                    g.Box(new Vector3(rail,Floor+.080f,z+.075f),new Vector3(.038f,.016f,.151f),Marble);
                    g.Box(new Vector3(rail,Floor+.092f,z+.075f),new Vector3(.058f,.009f,.150f),Stone);
                    for(int j=0;j<2;j++)
                    {
                        float fz=z+.044f+j*.071f;
                        Vector3 p(float y)=>new Vector3(rail,Floor+y,fz);
                        g.Course(p(.025f),p(.035f),.014f,.008f,10,Stone);
                        g.Course(p(.035f),p(.052f),.006f,.013f,10,Stone);
                        g.Course(p(.052f),p(.069f),.013f,.006f,10,Stone);
                        g.Course(p(.069f),p(.076f),.008f,.012f,10,Stone);
                    }
                }
                for(int k=0;k<6;k++)
                {
                    float z=.165f+k*.303f;
                    g.Box(new Vector3(rail,Floor+.049f,z),new Vector3(.062f,.098f,.062f),Stone,F.Masonry);
                    g.Box(new Vector3(rail,Floor+.103f,z),new Vector3(.076f,.015f,.076f),Edge);
                    if(k%2==0)CabinetLamp(g,rail,Floor+.11f,z);
                }
            }
        }

        static void Windfall(CourtGeometry g)
        {
            var rng=new System.Random(103);
            var colours=new[]{C(0x98683c),C(0xb47737),C(0xb68554),C(0x794331),C(0x967d57)};
            float unit()=>(float)rng.NextDouble();
            for(int side=-1;side<=1;side+=2)
            for(int pile=0;pile<6;pile++)
            {
                float centreZ=.12f+pile*.267f+unit()*.075f;
                for(int j=0;j<18;j++)
                {
                    float x=side*(.331f-.116f*Mathf.Pow(unit(),2.3f));
                    float z=centreZ+(unit()-.5f)*.19f;
                    g.AutumnLeaf(new Vector3(x,Floor+.0032f+j*.00003f,z),.0054f+.007f*unit(),360*unit(),.14f+.44f*unit(),colours[rng.Next(colours.Length)]);
                }
            }
            for(int j=0;j<22;j++)
            {
                float z=.18f+unit()*1.85f,x=(unit()-.5f)*.50f;
                g.AutumnLeaf(new Vector3(x,Floor+.0033f,z),.005f+.004f*unit(),360*unit(),.19f+.40f*unit(),colours[rng.Next(colours.Length)]);
            }
        }

        static void CabinetLamp(CourtGeometry g,float x,float baseY,float z)
        {
            Vector3 p(float h)=>new Vector3(x,baseY+h,z);
            g.Course(p(0),p(.008f),.023f,.017f,12,Iron,F.Brass);
            g.Course(p(.008f),p(.020f),.015f,.026f,8,Bronze,F.Brass);
            g.LanternGlass(p(.020f),.022f,.052f);
            g.Course(p(.072f),p(.076f),.032f,.034f,8,Bronze,F.Brass);
            g.Course(p(.076f),p(.095f),.034f,.009f,8,Iron,F.Brass);
            g.Course(p(.095f),p(.110f),.007f,.0013f,12,Bronze,F.Brass);
            for(int i=0;i<8;i++)
            {
                float a=(i+.5f)*Mathf.PI*.25f;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var lo=p(.019f)+dir*.0228f;var hi=p(.073f)+dir*.0268f;
                g.Beam(lo,hi,.0035f,.0035f,Iron,F.Brass);
            }
            g.Beam(p(.024f)+Vector3.back*.024f,p(.068f)+Vector3.back*.029f,.003f,.002f,Bronze,F.Brass);
        }

        // The pillars carry the vault through a capital, clustered shafts and
        // spreading bases. Each moulding has its own projected silhouette.
        static void Pier(CourtGeometry g,float x,float z,float low,float high,float radius)
        {
            Vector3 p(float y)=>new Vector3(x,y,z);
            float height=high-low;
            g.Box(p(low+.018f),new Vector3(radius*2.8f,.036f,radius*2.8f),Marble,F.Masonry);
            g.Course(p(low+.035f),p(low+.052f),radius*1.44f,radius*1.18f,8,Stone);
            g.Course(p(low+.052f),p(low+.067f),radius*1.20f,radius,12,Edge);
            g.Course(p(low+.067f),p(high-height*.11f),radius,radius*.88f,20,Basalt,F.Masonry);
            for(int k=0;k<8;k++)
            {
                float a=k*Mathf.PI*.25f;
                var off=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius*.82f;
                g.Course(p(low+.060f)+off,p(low+.073f)+off,radius*.32f,radius*.22f,12,Edge);
                g.Course(p(low+.073f)+off,p(high-.029f)+off,radius*.22f,radius*.19f,14,Stone);
                g.Course(p(high-.029f)+off,p(high-.014f)+off,radius*.20f,radius*.37f,12,Edge);
            }
            g.Course(p(high-.042f),p(high-.021f),radius*.95f,radius*1.12f,12,Stone);
            g.Course(p(high-.021f),p(high-.006f),radius*1.12f,radius*1.45f,8,Marble);
            g.Course(p(high-.006f),p(high+.005f),radius*1.48f,radius*1.48f,8,Edge);
        }

        static void Gallery(CourtGeometry g)
        {
            const float half=.245f, spring=.086f, top=.56f;
            for(int i=0;i<4;i++)
            {
                float x=(i-1.5f)*.54f;
                g.Spandrel(x,spring,.012f,half+.007f,top,.075f,Stone);
                g.Arch(x,spring,-.011f,half,.018f,.092f,Stone,Marble);
                g.Arch(x,spring,-.019f,half+.016f,.007f,.051f,Edge,Stone);
                g.Arch(x,spring+.002f,.065f,half-.010f,.012f,.035f,Marble,Stone);
                // Tall recessed lights through the far wall behind the cloister.
                Lancet(g,x-.085f,Floor+.074f,.299f,.055f,.170f);
                Lancet(g,x+.085f,Floor+.074f,.299f,.055f,.170f);
                g.Box(new Vector3(x,top+.019f,.044f),new Vector3(.54f,.036f,.135f),Marble);
                g.Box(new Vector3(x,top+.043f,.044f),new Vector3(.54f,.014f,.155f),Edge);
                if(i<3)
                    g.Box(new Vector3(x+.270f,.34f,.053f),new Vector3(.060f,.44f,.098f),Stone,F.Masonry);
            }
            g.Box(new Vector3(0,.184f,.357f),new Vector3(2.25f,.855f,.105f),Basalt,F.Masonry);
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.54f;
                Pier(g,x,.054f,Floor,spring,.043f);
                g.Box(new Vector3(x,.524f,.034f),new Vector3(.062f,.187f,.14f),Stone,F.Masonry);
                g.Course(new Vector3(x,.615f,.034f),new Vector3(x,.742f,.034f),.044f,.002f,4,Marble);
            }
        }

        static void Lancet(CourtGeometry g,float x,float y,float z,float r,float shaft)
        {
            float spring=y+shaft;
            var pts=new List<Vector2>{new Vector2(x-r,y),new Vector2(x+r,y)};
            for(int k=0;k<=8;k++)pts.Add(CourtGeometry.Ogive(x,spring,r,1,k/8f));
            for(int k=7;k>=0;k--)pts.Add(CourtGeometry.Ogive(x,spring,r,-1,k/8f));
            g.Extrude(pts.ToArray(),new Vector2(x,y+shaft*.65f),z,.008f,Glass,F.Window);
            g.Arch(x,spring,z-.013f,r,.009f,.023f,Marble,Stone,7);
            for(int k=-1;k<=1;k++)
                g.Box(new Vector3(x+k*r,y+shaft*.50f,z-.010f),new Vector3(k==0?.005f:.010f,shaft,.017f),k==0?Iron:Stone,k==0?F.Brass:F.Stone);
            for(int j=1;j<=4;j++)
            {
                float height=shaft*j/4f;
                g.Box(new Vector3(x,y+height,z-.008f),new Vector3(2*r,.0027f,.004f),Iron,F.Brass);
                if(j<4)
                for(int k=-1;k<=0;k++)
                {
                    g.Beam(new Vector3(x+r*k,y+height,z-.008f),new Vector3(x+r*(k+1),y+height+shaft*.25f,z-.008f),.002f,.002f,Iron,F.Brass);
                }
            }
            g.Box(new Vector3(x,y-.007f,z),new Vector3(r*2.5f,.018f,.045f),Edge);
        }

        static void Sanctuary(CourtGeometry g)
        {
            const float x=RoseX,z=2.08f,r=.195f,spring=-.068f, top=.675f;
            for(int i=0;i<7;i++)
                g.Box(new Vector3(x,Floor+i*.014f,1.82f+i*.046f),new Vector3(.72f-i*.025f,.020f,.050f),i%2==0?Marble:Stone);
            // A sequence of reveals exposes the inside of the portal on a head lean.
            for(int j=0;j<3;j++)
            {
                float radius=r-j*.017f,depth=z+j*.051f;
                g.Arch(x,spring,depth,radius,.020f,.067f,Edge,Stone);
                g.Arch(x,spring,depth-.005f,radius+.018f,.009f,.028f,Marble,Stone);
                for(int side=-1;side<=1;side+=2)
                    Pier(g,x+side*(radius+.009f),depth+.018f,Floor+.061f,spring,.016f);
            }
            g.Spandrel(x,spring,z+.042f,r+.02f,top,.171f,Stone);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float px=x+sign*.315f;
                g.Box(new Vector3(px,.217f,z+.117f),new Vector3(.207f,.906f,.170f),Stone,F.Masonry);
                g.Box(new Vector3(px+sign*.025f,.05f,z+.012f),new Vector3(.092f,.57f,.150f),Marble,F.Masonry);
                g.Course(new Vector3(px+sign*.025f,.335f,z+.012f),new Vector3(px+sign*.025f,.421f,z+.012f),.067f,.026f,4,Stone);
                g.Box(new Vector3(px,.464f,z+.042f),new Vector3(.079f,.394f,.094f),Stone,F.Masonry);
                g.Course(new Vector3(px,.660f,z+.042f),new Vector3(px,.725f,z+.042f),.064f,.055f,4,Edge);
                g.Course(new Vector3(px,.725f,z+.042f),new Vector3(px,.917f,z+.042f),.054f,.003f,4,Marble);
                for(int j=0;j<2;j++)
                    Lancet(g,px+(j-.5f)*.065f,.412f,z+.024f,.020f,.105f);
            }
            // Gable, hood moulds and their shadow line stand proud of the facade.
            g.Extrude(new[]{new Vector2(x-.422f,top),new Vector2(x+.422f,top),new Vector2(x,top+.213f)},
                new Vector2(x,top+.060f),z+.042f,.178f,Stone,F.Masonry);
            for(int s=-1;s<=1;s+=2)
                g.Beam(new Vector3(x+s*.433f,top-.004f,z+.035f),new Vector3(x,top+.219f,z+.035f),.017f,.045f,Edge,F.Stone);
            Rose(g);
            // Real depth in the doorway is legible against the illuminated grille.
            g.Box(new Vector3(x,-.011f,z+.365f),new Vector3(.425f,.42f,.058f),Mortar,F.Masonry);
            for(int j=-1;j<=1;j++)Lancet(g,x+j*.096f,-.132f,z+.321f,.031f,.129f);
            for(int side=-1;side<=1;side+=2)
            {
                float tx=side<0?-1.03f:1.41f;
                Belfry(g,tx,3.02f,side<0?1.01f:.79f);
            }
            for(int i=-3;i<=3;i++)
            {
                float px=i*.52f;
                g.Spandrel(px,.028f,3.47f,.222f,.46f,.081f,Marble);
                g.Arch(px,.028f,3.437f,.218f,.023f,.082f,Stone,Marble);
                float pierX=px-.260f;
                Pier(g,pierX,3.503f,Floor,.028f,.039f);
                g.Box(new Vector3(pierX,.244f,3.505f),new Vector3(.080f,.432f,.086f),Marble,F.Masonry);
                g.Box(new Vector3(px,.468f,3.504f),new Vector3(.52f,.016f,.119f),Stone);
                g.Box(new Vector3(px,.480f,3.504f),new Vector3(.52f,.008f,.136f),Edge);
            }
        }

        static void Rose(CourtGeometry g)
        {
            const float r=.154f;
            var p=new Vector3(RoseX,RoseY,RoseZ);
            var pts=new Vector2[64];
            for(int j=0;j<64;j++)
            {
                float a=j*Mathf.PI/32;
                pts[j]=new Vector2(p.x+Mathf.Cos(a)*r,p.y+Mathf.Sin(a)*r);
            }
            g.Extrude(pts,(Vector2)p,p.z+.016f,.022f,Mortar,F.Slate);
            // Individual pieces of coloured glass sit behind the moving brass dial.
            // The narrow gaps expose its dark setting, much like the lead in the lancets.
            var panes=new[]{C(0x886fba),C(0x4f9c9a),C(0xe49e48),C(0x628ca7),C(0xae788f)};
            Vector2 panePoint(float angle,float radius) =>
                (Vector2)p+radius*r*new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
            for(int petal=0;petal<10;petal++)
            {
                float a=petal*Mathf.PI/5;
                var glass=new[]{panePoint(a,.23f),panePoint(a-.228f,.52f),panePoint(a-.192f,.75f),
                    panePoint(a,.95f),panePoint(a+.192f,.75f),panePoint(a+.228f,.52f)};
                g.Extrude(glass,panePoint(a,.58f),p.z+.011f,.001f,panes[petal%panes.Length],F.Glass);
                var amber=new[]{panePoint(a+.314f,.38f),panePoint(a+.205f,.86f),
                    panePoint(a+.314f,.98f),panePoint(a+.423f,.86f)};
                g.Extrude(amber,panePoint(a+.314f,.78f),p.z+.011f,.001f,panes[(petal+2)%panes.Length],F.Glass);
            }
            g.Hoop(p,Quaternion.identity,r*1.10f,.0115f,Stone,F.Stone,80,10);
            g.Hoop(p+Vector3.forward*.008f,Quaternion.identity,r*1.02f,.007f,Marble,F.Stone,80,8);
            for(int i=0;i<10;i++)
            {
                var q=Quaternion.Euler(0,0,i*36);
                var dir=q*Vector3.up;
                var pt=p+dir*r*.705f;
                // The lancet tips repeat the vault profile in genuinely raised tracery.
                g.Hoop(pt,Quaternion.identity,r*.19f,.0028f,Bronze,F.Brass,24,6);
                g.Beam(p+dir*.038f,pt-dir*.027f,.0038f,.007f,Bronze,F.Brass);
            }
        }

        static void Belfry(CourtGeometry g,float x,float z,float cap)
        {
            const float w=.25f;
            g.Box(new Vector3(x,Floor+.43f,z),new Vector3(w,.86f,w),Marble,F.Masonry);
            g.Box(new Vector3(x,cap-.162f,z),new Vector3(w,.35f,w),Stone,F.Masonry);
            float shaftTop=Floor+.86f,windowBase=cap-.337f;
            if(windowBase>shaftTop)
                g.Box(new Vector3(x,(shaftTop+windowBase)*.5f,z),
                    new Vector3(w,windowBase-shaftTop+.001f,w),Marble,F.Masonry);
            for(int side=-1;side<=1;side+=2)
            {
                g.Box(new Vector3(x+side*.126f,cap-.197f,z-.108f),new Vector3(.049f,.48f,.060f),Stone,F.Masonry);
                Lancet(g,x+side*.047f,cap-.303f,z-.133f,.027f,.155f);
                g.Course(new Vector3(x+side*.126f,cap+.041f,z-.108f),new Vector3(x+side*.126f,cap+.18f,z-.108f),
                    .037f,.002f,4,Marble);
            }
            g.Box(new Vector3(x,cap,z),new Vector3(w+.039f,.026f,w+.039f),Edge);
            var a=new Vector3(x,cap+.014f,z);var apex=new Vector3(x,cap+.43f,z);
            g.Course(a,apex,.185f,.002f,4,Roof,F.Slate);
            for(int j=0;j<4;j++)
            {
                float angle=(j+.5f)*Mathf.PI/2;
                g.Beam(a+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.186f,apex,.007f,.008f,Marble,F.Slate);
            }
        }
        public void Apply(GateWire w)
        {
            float t=w.cueTime;
            float royal=w.rogue.phase==RoguePhase.Boss?Mathf.SmoothStep(0,1,(t-w.rogue.phaseAt)/.30f):0;
            root.localScale=new Vector3(Mathf.Max(.30f,w.size.x/.598f),Mathf.Max(.30f,w.size.y/.336f),1);
            // Shake only the arena scenery; keep the measured pane and both eye projections registered.
            float age=t-(w.rogue.boss?.hurtAt??-100);
            float impulse=age>=0 && age<.32f?Mathf.Pow(1-age/.32f,2)*w.intensity:0;
            root.localPosition=new Vector3(Mathf.Sin(age*71),Mathf.Sin(age*55+.3f)*.6f,0)*(w.size.y*.04f*impulse);
            surface.SetVector("_CourtScale",root.localScale);
            heart.localRotation=Quaternion.Euler(0,0,-t*1.4f);
            surface.SetFloat(Clock,t);surface.SetFloat(Royal,royal);
            sky.SetFloat(Clock,t);sky.SetFloat(Royal,royal);
            wickLight.SetFloat(Clock,t);wickLight.SetFloat(Royal,royal);
            UpdateSpellLight(w);
        }
        public void Dispose()
        {
            if(moonShadows){moonShadows.Release();Object.Destroy(moonShadows);}
            foreach(var mesh in meshes)if(mesh)Object.Destroy(mesh);
        }
    }
}
