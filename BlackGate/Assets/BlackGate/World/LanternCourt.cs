using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using F = BlackGate.CourtGeometry.Finish;

namespace BlackGate
{
    // A layered, walk-in lantern district inside the physical display.
    sealed class LanternCourt
    {
        internal const string PathMeshName="Buttonstone walk", HouseMeshName="Twilight guesthouse";
        const float Floor=-.229f;
        static Color32 C(uint rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static readonly Color32 Iris=C(0x676a97), Thistle=C(0x9994b1);
        static readonly Color32 Night=C(0x30344e), Teal=C(0x416479), Sea=C(0x588c94), Mint=C(0x83b5ae);
        static readonly Color32 Fig=C(0x665379), Aubergine=C(0x513d57), Honey=C(0xc99a67), Brass=C(0xaa794f);
        static readonly Color32 Ember=C(0xf4ac71), Window=C(0xffce82), Cream=C(0xffecb4);
        static readonly Color32 Furze=C(0x596980), Blueleaf=C(0x547887), Leaf=C(0x76948b), Pumpkin=C(0xdf895a);
        static readonly Color32[] paving={C(0x67728a),C(0x677790),C(0x707b92),C(0x6b728d)};
        static readonly Color32[] canopies={C(0x4d647d),C(0x505975),C(0x5e6a86)};
        static readonly Quaternion AlongGround=Quaternion.Euler(90,0,0);
        static readonly Vector2[] crown={new Vector2(0,0),new Vector2(.85f,0),new Vector2(.97f,.04f),
            new Vector2(1,.10f),new Vector2(.98f,.15f),new Vector2(.79f,.24f),new Vector2(.53f,.42f),
            new Vector2(.38f,.61f),new Vector2(.34f,.76f),new Vector2(.26f,.90f),new Vector2(.09f,.99f),new Vector2(0,1)};
        static readonly Vector2[] lip={new Vector2(0,0),new Vector2(.87f,0),new Vector2(.98f,.14f),
            new Vector2(1,.43f),new Vector2(.97f,.78f),new Vector2(.87f,1),new Vector2(0,1)};
        static readonly Vector2[] shutter={new Vector2(0,0),new Vector2(.63f,0),new Vector2(.83f,.1f),
            new Vector2(.98f,.42f),new Vector2(1,.60f),new Vector2(.85f,.88f),new Vector2(.63f,1),new Vector2(0,1)};
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

        readonly Transform root;
        readonly Material surface,sky;
        readonly RenderTexture moonShadows;
        readonly List<Mesh> meshes=new List<Mesh>();
        static readonly int Clock=Shader.PropertyToID("_CueClock"),Royal=Shader.PropertyToID("_Royal");

        public LanternCourt(Kit kit,Transform parent)
        {
            root=Kit.Node(parent,"Lantern Court",Vector3.zero,Realm.ScreenLayer);
            surface=kit.Own(new Material(kit.Shader("BlackGate/CourtSurface")));
            sky=kit.Own(new Material(kit.Shader("BlackGate/MoonFair")));
            kit.Panel(root,"Twilight above the eaves",P(0,0,4.56f),Quaternion.identity,
                new Vector2(20,12),sky,Realm.ScreenLayer,Realm.ScreenLight);
            var path=new CourtGeometry();var houses=new CourtGeometry();var lights=new CourtGeometry();
            Build(path,houses,lights);
            Install(path,PathMeshName);Install(houses,HouseMeshName);Install(lights,"Lantern garden");
            moonShadows=BakeMoonShadows();
        }

        internal static void Build(CourtGeometry path,CourtGeometry houses,CourtGeometry lanterns)
        {
            Walk(path);
            House(houses,P(.42f,Floor,2.58f),.73f,0);
            Market(houses,P(-.82f,Floor,2.23f),11);
            Conservatory(houses,P(1.04f,Floor,2.18f),-14);
            // The rear orchard is open in the middle; distant vegetation alternates
            // with rooflines so a head lean reveals several distinct planes.
            for(int i=0;i<7;i++)
            {
                float x=-2.58f+i*.91f;
                Tree(houses,P(x,Floor,3.59f+(i%2)*.31f),.39f+.065f*(i%3),i);
            }
            // A low privet hedge closes the garden behind the shops. The little
            // wrought-iron gate follows a separate, deeper plane than the foreground walk.
            for(int j=0;j<17;j++)
            {
                float x=(j-8)*.258f;
                if(x>.12f && x<.65f)continue;
                float z=3.38f+.14f*Mathf.Sin(j*.83f),h=.085f+.035f*Mathf.Sin(j*1.83f);
                houses.Egg(P(x,Floor+h*.45f,z),P(.196f,h,.13f),j%3==0?Teal:Furze,F.Foliage,20,6,.10f);
                if(j%3==1)
                    houses.Egg(P(x+.072f,Floor+h*.98f,z-.022f),P(.082f,h*.56f,.082f),Blueleaf,F.Foliage,16,4,.08f);
            }
            for(int j=0;j<3;j++)
            {
                float x=-1.03f+j*.48f, z=3.52f+.06f*j;
                houses.Turn(P(x,Floor,z),P(.015f,.159f,.015f),shutter,Teal,F.Slate,16);
                houses.Egg(P(x,Floor+.177f,z),P(.025f,.029f,.023f),Ember,F.Lit,20);
                houses.Turn(P(x,Floor+.20f,z),P(.035f,.025f,.031f),crown,Sea,F.Slate,20);
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<3;j++)
                {
                    float z=.165f+j*.606f;
                    Lamp(lanterns,side*.38f,z);
                    Garden(path,side,z+.17f,j);
                }
                Tree(houses,P(side*(side<0?.94f:1.14f),Floor,1.48f+(side+1)*.11f),side<0?.48f:.54f,side+2);
            }
        }

        static void Walk(CourtGeometry g)
        {
            const float far=4.18f;
            g.Tile(P(0,Floor-.013f,(far+.012f)*.5f),P(4.32f,far-.012f,.058f),.03f,.006f,AlongGround,C(0x465b66),F.Masonry);
            // Alternating fans follow the gently winding walk to the front door.
            // Dark moss shows at the edges; the physical screen opens directly onto the path.
            for(int j=0;j<26;j++)
            {
                float z=.086f+j*.158f;
                float centre=.014f+.043f*Mathf.Sin(z*2.23f)+.31f*Mathf.SmoothStep(0,1,(z-1.36f)/1.09f);
                float half=.22f+.05f*Mathf.Sin(z*2.1f+.4f)+.12f*Mathf.SmoothStep(0,1,(z-.50f)/1.01f);
                int count=j%2==0?3:4;
                float step=2*half/count;
                for(int k=0;k<count;k++)
                {
                    float u=(k+.5f)/count*2-1;
                    float x=centre+u*half;
                    float arch=.033f*(1-u*u);
                    var angle=Quaternion.Euler(90,-u*8+.8f*Mathf.Sin(k+j),0);
                    g.Tile(P(x,Floor+.002f,z+arch),P(step-.006f,j==0?.125f:.149f,.016f),.026f,.005f,angle,
                        paving[(j*3+k*7)%paving.Length],F.Paving);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    var p=P(centre+side*(half+.016f),Floor+.002f,z+.003f);
                    g.Tile(p,P(.032f,.149f,.018f),.012f,.005f,AlongGround,j%5==1?Thistle:Teal,F.Paving);
                }
            }
            // Layered banks beyond each rail catch the lamps. Bunches are clustered
            // around the margins rather than distributed evenly across the play lane.
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<9;j++)
                {
                    float z=.28f+j*.374f;
                    float x=side*(.68f+.08f*Mathf.Sin(z*2.87f+side));
                    var p=P(x,Floor+.008f,z);
                    g.Egg(p,P(.23f,.051f,.25f),j%3==1?C(0x4d7275):C(0x526d76),F.Foliage,20,6,.075f);
                    for(int k=0;k<3;k++)
                    {
                        float a=(j*.83f+k*2.0f);
                        var bud=p+P(.19f*Mathf.Cos(a),.028f,.17f*Mathf.Sin(a));
                        g.Egg(bud,P(.047f,.032f,.061f),k==1?C(0x848f93):Leaf,F.Foliage,15,4,.10f);
                    }
                }
            }
            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<5;j++)
            {
                float z=.16f+.302f*j, x=side*.39f;
                // Little lacquered turned posts, a fine upper rail and an open space below.
                g.Turn(P(x,Floor,z),P(.027f,.047f,.027f),lip,Teal,F.Slate,16);
                g.Turn(P(x,Floor+.034f,z),P(.014f,.051f,.014f),shutter,Sea,F.Stone,16);
                g.Egg(P(x,Floor+.084f,z),P(.020f,.015f,.020f),Honey,F.Brass,20);
                g.Curve(P(x,Floor+.062f,z),P(x,Floor+.053f,z+.15f),P(x,Floor+.062f,z+.302f),.0065f,Sea,F.Slate,8);
            }
        }

        // Each bent hat has a rolled hem, pinched felt crown, finial and stitched ribs.
        static void Hat(CourtGeometry g,Vector3 foot,float width,float height,float depth,float tilt,Color32 colour)
        {
            var extent=P(width,height,depth);
            g.Turn(foot,extent,crown,colour,F.Slate,48,tilt,12,.018f,-.038f);
            g.Turn(foot+Vector3.up*(height*.034f),P(width,height*.065f,depth),lip,
                Color32.Lerp(colour,Mint,.35f),F.Slate,48,0,12,.018f);
            // A second raised welt divides the crown into two tailored courses.
            var seam=new Vector3[49];
            for(int j=0;j<seam.Length;j++)
            {
                float a=j*Mathf.PI/24f;
                seam[j]=foot+P(width*(.535f*Mathf.Cos(a)+tilt*.42f*.42f),
                    height*(.421f-.027f*(1+Mathf.Cos(a*12))*.5f),depth*.535f*Mathf.Sin(a));
            }
            g.Tube(seam,width*.010f,Color32.Lerp(colour,Mint,.25f),F.Slate,6);
            for(int k=0;k<10;k++)
            {
                float a=k*2*Mathf.PI/10,ca=Mathf.Cos(a),sa=Mathf.Sin(a);
                var pts=new Vector3[crown.Length-4];
                for(int j=0;j<pts.Length;j++)
                {
                    var r=crown[j+3];
                    float pleat=Mathf.Cos(a*12);
                    float radius=r.x*(1+.018f*pleat)+.006f;
                    float elevation=r.y-.038f*(1+pleat)*.5f*r.x*r.x;
                    pts[j]=foot+P(width*(ca*radius+tilt*r.y*r.y),height*(elevation+.012f),depth*sa*radius);
                }
                g.Tube(pts,width*.009f,Color32.Lerp(colour,Mint,.23f),F.Slate,6);
            }
            g.Egg(foot+P(width*tilt,height,0),P(width*.047f,height*.051f,width*.047f),Honey,F.Brass,16);
        }

        static void OvalWindow(CourtGeometry g,Vector3 p,float rx,float ry,bool eyes)
        {
            g.Egg(p,P(rx*1.12f,ry*1.12f,rx*.25f),Aubergine,F.Slate,32);
            var front=p+Vector3.back*rx*.20f;
            g.Egg(front,P(rx,ry,rx*.12f),Window,F.Lit,32);
            g.Hoop(front,rx*1.045f,ry*1.05f,rx*.075f,Honey,F.Brass);
            float face=front.z-rx*.13f;
            if(eyes)
            {
                foreach(float side in new[]{-1f,1f})
                    g.Egg(P(p.x+side*rx*.32f,p.y-ry*.015f,face),P(rx*.10f,ry*.23f,rx*.034f),Night,F.Slate,16);
            }
            else
            {
                g.Tube(new[]{P(p.x,p.y-ry,face),P(p.x,p.y+ry,face)},rx*.065f,Aubergine,F.Slate);
                g.Tube(new[]{P(p.x-rx,p.y-ry*.11f,face),P(p.x+rx,p.y-ry*.11f,face)},rx*.065f,Aubergine,F.Slate);
            }
        }
        static void House(CourtGeometry g,Vector3 origin,float s,float yaw)
        {
            g.Frame(origin,yaw);
            Vector3 at(float x,float y,float z)=>P(x*s,y*s,z*s);
            void Block(float x,float y,float z,float w,float h,float d,float r,Color32 c,F f)=>
                g.Tile(at(x,y,z),at(w,h,d),r*s,.011f*s,Quaternion.identity,c,f);

            var plaster=C(0x8494ab);
            Block(0,.247f,-.11f,.91f,.49f,.45f,.118f,plaster,F.Masonry);
            Block(0,.046f,-.123f,.94f,.085f,.47f,.028f,Teal,F.Slate);
            Block(0,.393f,-.125f,.925f,.038f,.46f,.014f,Fig,F.Slate);
            for(int k=-1;k<=1;k+=2)
            {
                float x=k*.404f;
                g.Curve(at(x*.96f,.054f,-.126f),at(x*1.04f,.25f,-.129f),at(x,.428f,-.123f),.013f*s,Sea,F.Slate);
                // A round attic in each return is visible past the front face on lean.
                g.Egg(at(k*.442f,.278f,.07f),at(.024f,.065f,.083f),Honey,F.Brass);
                g.Egg(at(k*.463f,.278f,.07f),at(.009f,.053f,.068f),Ember,F.Lit);
            }
            Hat(g,at(0,.44f,.095f),s*.55f,s*.40f,s*.40f,.45f,Teal);
            // Off-centre bell turret crowns the roof, and leans away from the chimney.
            {
                g.Turn(at(-.27f,.23f,.11f),at(.134f,.43f,.15f),shutter,Thistle,F.Masonry,32);
                g.Turn(at(-.27f,.59f,.11f),at(.156f,.049f,.167f),lip,Honey,F.Brass,32);
                OvalWindow(g,at(-.27f,.556f,-.035f),s*.033f,s*.059f,false);
                Hat(g,at(-.27f,.628f,.11f),s*.18f,s*.285f,s*.177f,-.55f,Fig);
            }

            // Project the enclosed sunporch out from the facade and give its
            // canopy three real hems. The aperture and shutters have visible depth.
            Block(.02f,.202f,-.193f,.34f,.36f,.113f,.09f,Iris,F.Masonry);
            Hat(g,at(.017f,.34f,-.104f),s*.235f,s*.13f,s*.190f,-.12f,Sea);
            g.Egg(at(.02f,.19f,-.199f),at(.111f,.156f,.021f),Aubergine,F.Slate,32);
            g.Egg(at(.02f,.177f,-.217f),at(.084f,.145f,.012f),Teal,F.Slate,32);
            g.Hoop(at(.02f,.18f,-.219f),s*.087f,s*.143f,s*.006f,Honey,F.Brass);
            g.Egg(at(.072f,.16f,-.232f),at(.008f,.010f,.006f),Window,F.Brass,16);
            OvalWindow(g,at(.019f,.238f,-.23f),s*.042f,s*.037f,true);
            for(int k=-1;k<=1;k+=2)
            {
                float x=k*.279f;
                OvalWindow(g,at(x,.25f,-.13f),s*.073f,s*.086f,false);
                Block(x,.148f,-.152f,.176f,.026f,.069f,.011f,Honey,F.Brass);
                for(int edge=-1;edge<=1;edge+=2)
                {
                    float sx=x+edge*.092f;
                    Block(sx,.244f,-.143f,.031f,.123f,.024f,.011f,Sea,F.Slate);
                    for(int slat=0;slat<3;slat++)
                        g.Tube(new[]{at(sx-.011f,.217f+slat*.024f,-.145f),at(sx+.011f,.223f+slat*.024f,-.145f)},.0021f*s,Mint,F.Slate,6);
                }

            }
            for(int j=0;j<3;j++)
                Block(.019f,.007f+j*.009f,-.36f+j*.048f,.35f-j*.041f,.027f,.095f,.013f,Thistle,F.Stone);
            {
                // A pocket-shaped dormer with a pair of ink eyes echoes the visiting spirits.
                Block(0,.515f,-.19f,.232f,.171f,.137f,.065f,Fig,F.Slate);
                OvalWindow(g,at(0,.53f,-.202f),s*.074f,s*.068f,true);
                Hat(g,at(0,.59f,-.115f),s*.151f,s*.099f,s*.128f,.28f,Teal);
            }
            // Inn sign hangs from a real curved bracket at the entrance; its star
            // punch and two chain links are legible in near and three-quarter views.
            g.Curve(at(-.379f,.37f,-.146f),at(-.507f,.424f,-.186f),at(-.525f,.344f,-.193f),s*.0075f,Honey,F.Brass);
            g.Hoop(at(-.526f,.334f,-.194f),s*.011f,s*.014f,s*.003f,Brass,F.Brass);
            g.Egg(at(-.524f,.280f,-.194f),at(.049f,.048f,.011f),Honey,F.Brass);
            g.Egg(at(-.524f,.280f,-.209f),at(.039f,.037f,.006f),Fig,F.Slate);
            Star(g,at(-.524f,.280f,-.216f),s*.025f,Cream);
            g.Frame(Vector3.zero,0);
        }

        static void Star(CourtGeometry g,Vector3 p,float r,Color32 pigment)
        {
            var pts=new Vector2[8];
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f, l=(i%2==0?1:.31f)*r;
                pts[i]=new Vector2(l*.73f*Mathf.Cos(a),l*Mathf.Sin(a));
            }
            g.Cast(p,Quaternion.identity,pts,r*.15f,r*.04f,pigment,F.Brass);
        }

        // A gourd merchant has pulled a painted canvas awning over the counter.
        // The lobed roof, curved hem, hanging tassels and moulded side hatch
        // distinguish the stall from the blue-tiled guesthouse.
        static void Market(CourtGeometry g,Vector3 origin,float yaw)
        {
            g.Frame(origin,yaw);
            var persimmon=C(0xbd785e);var damson=C(0x835777);
            g.Turn(P(0,.015f,.06f),P(.247f,.054f,.224f),lip,Teal,F.Slate,32);
            g.Egg(P(0,.206f,.065f),P(.296f,.206f,.229f),C(0xb68274),F.Stone,56,10,.043f);
            g.Turn(P(0,.322f,.07f),P(.28f,.16f,.226f),crown,damson,F.Slate,48,-.24f,9,.035f);
            g.Curve(P(-.064f,.465f,.07f),P(-.097f,.55f,.07f),P(-.041f,.562f,.07f),.012f,Leaf,F.Foliage);
            g.Egg(P(0,.196f,-.161f),P(.172f,.130f,.019f),Night,F.Slate,32);
            g.Hoop(P(0,.199f,-.168f),.168f,.123f,.011f,Honey,F.Brass);
            for(int side=-1;side<=1;side+=2)
            {
                g.Curve(P(side*.228f,.046f,-.206f),P(side*.237f,.196f,-.208f),P(side*.218f,.294f,-.216f),.009f,Brass,F.Brass);
                g.Egg(P(side*.219f,.293f,-.217f),P(.014f,.014f,.014f),Honey,F.Brass,16);
            }
            for(int i=0;i<7;i++)
            {
                float x=(i-3)*.061f, y=.289f+.011f*(1-Mathf.Abs(i-3)/3f);
                Color32 dye=i%2==0?persimmon:C(0xdfb594);
                g.Tile(P(x,y,-.238f),P(.070f,.037f,.169f),.015f,.008f,Quaternion.Euler(-12,0,0),dye,F.Foliage);
                g.Egg(P(x,y-.009f,-.237f),P(.035f,.029f,.014f),dye,F.Foliage,20);
            }
            g.Tile(P(0,.102f,-.245f),P(.483f,.043f,.125f),.018f,.008f,Quaternion.identity,Honey,F.Brass);
            for(int i=0;i<5;i++)
            {
                float r=.022f+(i%2)*.008f;
                var p=P((i-2)*.069f,.122f+r,-.202f+(i%2)*.013f);
                g.Egg(p,P(r,r*.82f,r),i%2==0?Pumpkin:Ember,F.Stone,24,8,.084f);
                g.Tube(new[]{p+Vector3.up*r*.71f,p+P(-r*.13f,r*1.04f,0)},r*.09f,Leaf,F.Foliage,6);
            }
            g.Frame(Vector3.zero,0);
        }

        static void Conservatory(CourtGeometry g,Vector3 origin,float yaw)
        {
            g.Frame(origin,yaw);
            var verdigris=C(0x6d9d9a);var amber=C(0xd0a787);
            // Cabinet-like painted plinth and a ribbed, satin-glass domed lantern.
            g.Turn(P(0,.012f,0),P(.229f,.065f,.20f),lip,Teal,F.Slate,32);
            g.Turn(P(0,.059f,0),P(.203f,.273f,.172f),shutter,amber,F.Stone,36,0,8,.024f);
            for(int j=0;j<9;j++)
            {
                float a=(j+.5f)*2*Mathf.PI/9;
                var dir=P(Mathf.Cos(a),0,Mathf.Sin(a)*.84f);
                g.Curve(P(0,.066f,0)+dir*.139f,P(0,.213f,0)+dir*.263f,P(0,.332f,0)+dir*.135f,.008f,Teal,F.Slate,12);
            }
            g.Turn(P(0,.302f,0),P(.221f,.039f,.189f),lip,verdigris,F.Slate);
            Hat(g,P(0,.334f,0),.211f,.202f,.183f,-.36f,Sea);
            OvalWindow(g,P(-.009f,.17f,-.177f),.056f,.070f,false);
            g.Egg(P(-.082f,.042f,-.166f),P(.063f,.05f,.055f),Blueleaf,F.Foliage,16,5,.071f);
            g.Frame(Vector3.zero,0);
        }

        static void Lamp(CourtGeometry g,float x,float z)
        {
            Vector3 p(float h)=>P(x,Floor+h,z);
            g.Turn(p(0),P(.042f,.034f,.042f),lip,Teal,F.Slate,24);
            g.Turn(p(.027f),P(.021f,.071f,.021f),shutter,Sea,F.Slate,24);
            g.Turn(p(.083f),P(.033f,.018f,.033f),lip,Honey,F.Brass,24);
            g.Turn(p(.098f),P(.037f,.071f,.037f),shutter,Window,F.Lit,32,0,8,.026f);
            g.Egg(p(.136f)+Vector3.back*.031f,P(.017f,.022f,.009f),Cream,F.Lit,16);
            for(int i=0;i<6;i++)
            {
                float a=(i+.5f)*Mathf.PI/3;
                var dir=P(Mathf.Cos(a),0,Mathf.Sin(a));
                g.Curve(p(.100f)+dir*.025f,p(.129f)+dir*.05f,p(.166f)+dir*.026f,.0026f,Brass,F.Brass,9);
            }
            g.Turn(p(.164f),P(.043f,.028f,.043f),crown,Teal,F.Slate,32);
            g.Hoop(p(.199f),.009f,.012f,.0022f,Honey,F.Brass);
        }

        static void Garden(CourtGeometry g,int side,float z,int index)
        {
            float x=side*(.49f+.021f*(index%2));
            var soil=P(x,Floor+.003f,z);
            g.Egg(soil,P(.11f,.031f,.112f),Furze,F.Foliage);
            for(int i=0;i<5;i++)
            {
                float a=i*Mathf.PI*2/5;
                var p=soil+P(Mathf.Cos(a)*.084f,.011f,Mathf.Sin(a)*.084f);
                g.Egg(p,P(.042f,.027f,.045f),i%2==0?Blueleaf:Leaf,F.Foliage,16);
            }
            for(int i=0;i<2;i++)
            {
                float r=(i==0?.054f:.031f)*(1+index*.08f);
                var p=soil+P(side*(i==0?-.021f:.052f),r*.76f,-.028f-i*.020f);
                g.Egg(p,P(r,r*.78f,r*.89f),i==0?Pumpkin:Honey,F.Stone,48,8,.084f);
                g.Curve(p+Vector3.up*r*.67f,p+P(-r*.12f,r*1.14f,0),p+P(r*.17f,r*1.17f,0),r*.077f,Leaf,F.Foliage,8);
            }
        }

        static void Tree(CourtGeometry g,Vector3 p,float height,int seed)
        {
            Vector3 point(float x,float y,float z)=>p+P(x,y,z)*height;
            float turn=(seed%2==0?.17f:-.14f);
            g.Curve(point(0,0,0),point(turn,.26f,-.015f),point(-turn*.49f,.74f,0),height*.047f,Aubergine,F.Slate);
            for(int j=0;j<5;j++)
            {
                float a=(seed*.97f+j*2.39f);
                var end=point(j==4?turn:Mathf.Cos(a)*.24f,.62f+j*.089f,j==4?0:Mathf.Sin(a)*.155f);
                g.Curve(point(turn*.28f,.36f,j*.005f),
                    point(Mathf.Cos(a)*.24f,.48f+j*.064f,Mathf.Sin(a)*.14f),end,height*.020f,Aubergine,F.Slate);
                float size=j%2==0?.22f:.17f;
                g.Egg(end,P(size*1.2f,size*(j==4?.79f:.69f),size)*height,canopies[(seed+j)%3],F.Foliage,24,5,.072f);
            }
        }

        void Install(CourtGeometry g,string name)
        {
            var mesh=g.FinishMesh(name); meshes.Add(mesh);
            RogueStage.MeshPart(root,name,Realm.ScreenLayer,mesh,surface).renderingLayerMask=Realm.ScreenLight;
        }

        RenderTexture BakeMoonShadows()
        {
            var map=new RenderTexture(1024,1024,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear)
                {name="Moonlight in the lantern garden",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            map.Create();
            using(var commands=new CommandBuffer{name="Lantern garden shadow bake"})
            {
                commands.SetRenderTarget(map);commands.ClearRenderTarget(false,true,Color.white);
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

        public void Apply(GateWire w)
        {
            float t=w.cueTime;
            float royal=w.rogue.phase==RoguePhase.Boss?Mathf.SmoothStep(0,1,(t-w.rogue.phaseAt)/.30f):0;
            root.localScale=P(Mathf.Max(.30f,w.size.x/.598f),Mathf.Max(.30f,w.size.y/.336f),1);
            surface.SetVector("_CourtScale",root.localScale);
            surface.SetFloat(Clock,t);surface.SetFloat(Royal,royal);
            sky.SetFloat(Clock,t);sky.SetFloat(Royal,royal);
        }
        public void Dispose()
        {
            if(moonShadows){moonShadows.Release();Object.Destroy(moonShadows);}
            foreach(var mesh in meshes)if(mesh)Object.Destroy(mesh);
        }
    }
}
