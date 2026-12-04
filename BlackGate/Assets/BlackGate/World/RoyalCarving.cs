using UnityEngine;
using Sculpt=BlackGate.PortalSkeleton.Sculpt;

namespace BlackGate
{
    // The fitted metalwork and burial shroud wrap a segmented anatomical skeleton.
    // Vertex alpha identifies cloth (.1), dry bone (.34), and tarnished metal (.68).
    sealed class RoyalCarving
    {
        readonly Sculpt clay=new Sculpt();
        const float Tau=2*Mathf.PI;
        static Color Finish(int rgb,float material)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,material);
        static readonly Color Iron=Finish(0x41403c,.67f), Edge=Finish(0x827862,.68f);
        static readonly Color Brass=Finish(0x9a7b50,.69f), Copper=Finish(0x695643,.68f), Verdigris=Finish(0x4c5a4f,.65f);
        static readonly Color Soot=Finish(0x492631,.085f), Ash=Finish(0x94594e,.095f), Seam=Finish(0xba986c,.13f);
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        void Face(Vector3 a,Vector3 b,Vector3 c,Color color)=>clay.Facet(a,b,c,color);

        public static readonly Vector3 JawHinge = new Vector3(0, -.038f, -.015f);

        static Mesh Anatomy(string name)
        {
            var asset=Resources.Load<Mesh>("Ossuary/"+name);
            if(!asset)throw new System.InvalidOperationException("Missing Bone King mesh: "+name);
            return Object.Instantiate(asset);
        }
        public Mesh Skull()=>Anatomy("Skull");
        public Mesh Jaw()=>Anatomy("Jaw");
        public Mesh Torso()=>Anatomy("Thorax");
        public Mesh LongBone(float length,bool lower,int side)=>Anatomy((lower?"Forearm":"Humerus")+(side>0?"Left":"Right"));
        public Mesh Palm(int side)=>Anatomy(side>0?"HandLeft":"HandRight");

        // Each nail is driven through the band. Its flared head catches light even from a quarter view.
        void Nail(Vector3 root,Vector3 tip,float width,Color metal)
        {
            var axis=(tip-root).normalized;
            var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            var cross=Vector3.Cross(axis,side);
            var spine=Vector3.Lerp(root,tip,.91f);
            for(int i=0;i<4;i++)
            {
                float a=(i+.5f)*Tau/4,b=a+Tau/4;
                var u=side*Mathf.Cos(a)+cross*Mathf.Sin(a);
                var v=side*Mathf.Cos(b)+cross*Mathf.Sin(b);
                var foot=root+u*width*.74f; var next=root+v*width*.74f;
                var p=spine+u*width*.47f; var q=spine+v*width*.47f;
                Face(foot,next,q,metal);Face(foot,q,p,i==1?Edge:metal);
                Face(p,q,tip+v*width,Iron);Face(p,tip+v*width,tip+u*width,Edge);
                Face(tip+u*width,tip+v*width,tip+axis*width*.25f,metal);
            }
        }

        // A warped band made from overlapped leaves. Its front hangs lower over one temple.
        static Vector3 Band(float a,float h,float relief)
        {
            float sin=Mathf.Sin(a),cos=Mathf.Cos(a);
            float warp=.004f*Mathf.Sin(3*a+.5f)+.002f*Mathf.Cos(7*a);
            return P((.242f+warp+relief)*sin,.186f+.021f*sin-.009f*cos+h,
                     -.068f+(.300f+warp+relief)*cos);
        }
        // Raised ridge and turned edge in a forged strip. Orient the cross-section relative
        // to the changing curvature of the head rather than to a fixed camera.
        void ForgedStrip(Vector3[] path,float width,Color face)
        {
            Vector3[] a=new Vector3[path.Length],b=new Vector3[path.Length],ridge=new Vector3[path.Length];
            for(int i=0;i<path.Length;i++)
            {
                var p=path[i];var tangent=path[Mathf.Min(path.Length-1,i+1)]-path[Mathf.Max(0,i-1)];
                var normal=P(p.x,0,p.z+.068f).normalized;
                var side=Vector3.Cross(normal,tangent).normalized;
                a[i]=p+side*width;b[i]=p-side*width;ridge[i]=p+normal*width*.56f;
                if(i==0)continue;
                Face(a[i-1],ridge[i-1],ridge[i],face);Face(a[i-1],ridge[i],a[i],face);
                Face(ridge[i-1],b[i-1],b[i],Edge);Face(ridge[i-1],b[i],ridge[i],Edge);
                Face(b[i-1],a[i-1],a[i],Iron);Face(b[i-1],a[i],b[i],Iron);
            }
        }
        void Vault(float center,float arc,float height,bool broken)
        {
            const int steps=16;
            var line=new Vector3[broken?12:steps+1];
            for(int k=0;k<line.Length;k++)
            {
                float u=k/(float)steps;
                float crest=1-Mathf.Abs(u*2-1);
                float arch=Mathf.Sin(crest*Mathf.PI*.34f)/.876f*.64f+crest*.36f;
                float tip=height*arch;
                line[k]=Band(center+arc*(u*2-1)-tip*.22f,.022f+tip,.016f-.029f*arch*arch);
            }
            ForgedStrip(line,.010f,Iron);
        }
        void Seal(Vector3 p,float w,float h)
        {
            // The iron votive seal is convex in profile and set with four plain bronze rivets.
            Vector3[] rim={p+P(0,h,0),p+P(w,h*.39f,.003f),p+P(w*.64f,-h*.40f,.003f),
                          p+P(0,-h,0),p+P(-w*.64f,-h*.40f,.003f),p+P(-w,h*.39f,.003f)};
            for(int i=0;i<rim.Length;i++)
            {
                var a=rim[i];var b=rim[(i+1)%rim.Length];var raised=p+P(0,0,.014f);
                var inner=Vector3.Lerp(raised,a,.79f);var next=Vector3.Lerp(raised,b,.79f);
                Face(a,b,next,Edge);Face(a,next,inner,Brass);Face(inner,next,raised,i%2==0?Iron:Copper);
            }
            for(int i=0;i<4;i++)
            {
                float a=i*Tau/4;clay.Oval(p+P(w*.47f*Mathf.Sin(a),h*.50f*Mathf.Cos(a),.011f),P(.004f,.004f,.003f),Brass);
            }
        }
        public Mesh Crown()
        {
            const int leaves=14;
            for(int j=0;j<leaves;j++)
            {
                float start=Tau*(j-.5f)/leaves,end=start+Tau/leaves,overlap=.010f;
                float high=.031f+.005f*Mathf.Sin(j*4.31f);
                var baseColor=Color.Lerp(Copper,Iron,.29f+.21f*Mathf.Sin(8.3f*j));
                const int segments=5;
                for(int i=0;i<segments;i++)
                {
                    float a=Mathf.Lerp(start-overlap,end,i/(float)segments);
                    float b=Mathf.Lerp(start-overlap,end,(i+1)/(float)segments);
                    var p=Band(a,0,.004f);var q=Band(b,.002f,.004f);
                    var r=Band(b,high-.005f,.009f);var s=Band(a,high-.005f,.009f);
                    Face(p,q,r,baseColor);Face(p,r,s,baseColor);
                    Face(s,r,Band(b,high,.003f),Edge);Face(s,Band(b,high,.003f),Band(a,high,.003f),Brass);
                    Face(q,p,Band(a,-.004f,.001f),Edge);Face(q,Band(a,-.004f,.001f),Band(b,-.004f,.001f),Copper);
                }
                var bolt=Band(end-.035f,high*.52f,.009f);
                clay.Oval(bolt,P(.007f,.006f,.006f),j%3==2?Verdigris:Brass);
            }
            // Sparse iron grave-pins of unequal length break the smooth outline on the rear and left flank.
            float[] angles={-2.65f,-2.17f,-1.48f,-.97f,.80f,1.56f,2.33f};
            float[] exposed={.092f,.145f,.162f,.108f,.032f,.082f,.120f};
            for(int i=0;i<angles.Length;i++)
            {
                float a=angles[i];
                Nail(Band(a,.026f,.005f),Band(a+.060f,.052f+exposed[i],.028f+exposed[i]*.15f),.007f+(i%3)*.0012f,i==3?Copper:Iron);
            }
            Vault(-1.82f,.73f,.192f,false);Vault(-.71f,.71f,.257f,false);
            Vault(.60f,.75f,.217f,false);Vault(1.70f,.57f,.153f,true);
            Seal(Band(-.03f,.006f,.016f),.035f,.078f);
            return clay.Finish("King • riveted burial circlet");
        }

        void MailLink(Vector3 center,float tilt,float rotation)
        {
            const int sides=14,tube=6;
            var points=new Vector3[sides*tube];var ink=new Color[points.Length];var tris=new int[points.Length*6];
            var orientation=Quaternion.Euler(0,rotation,tilt);
            for(int i=0;i<sides;i++)
            {
                float a=Tau*i/sides;var normal=P(Mathf.Cos(a),Mathf.Sin(a),0);
                var ring=P(.024f*normal.x,.009f*normal.y,0);
                for(int j=0;j<tube;j++)
                {
                    float r=Tau*j/tube;int k=i*tube+j;
                    points[k]=center+orientation*(ring+.0028f*(normal*Mathf.Cos(r)+Vector3.forward*Mathf.Sin(r)));
                    ink[k]=(i+j)%6==0?Edge:Copper;
                    int e=i*tube+(j+1)%tube,n=((i+1)%sides)*tube+j,en=((i+1)%sides)*tube+(j+1)%tube;
                    int t=k*6;tris[t]=k;tris[t+1]=n;tris[t+2]=e;tris[t+3]=e;tris[t+4]=n;tris[t+5]=en;
                }
            }
            clay.Geometry(points,ink,tris);
        }

        void ShoulderDrape(int side)
        {
            const int across=23,down=14,cols=across+1;
            var vertices=new Vector3[cols*(down+1)];var colors=new Color[vertices.Length];var triangles=new int[down*across*6];
            bool longSide=side>0;
            for(int j=0;j<=down;j++)for(int i=0;i<=across;i++)
            {
                float u=(float)i/across,v=(float)j/down;
                float x=Mathf.Lerp(longSide?.095f:.139f,.344f,u);
                float yTop=.319f+.033f*Mathf.Sin(u*Mathf.PI)-.029f*u;
                float dTop=.018f+.099f*(1-u);
                float tip=1-Mathf.Abs(2*u-1);
                float yEnd=(longSide?.19f:.23f)-.075f*u-(longSide?.24f:.14f)*Mathf.Pow(tip,.85f);
                yEnd+=.010f*Mathf.Sin(26*u)+.007f*Mathf.Cos(38*u+1.1f);
                float front=Mathf.Lerp(longSide?.207f:.173f,.037f,u);
                float pleat=Mathf.Sin(24*u+v*2.1f)*.009f+Mathf.Cos(42*u-v*.9f)*.004f;
                int k=j*cols+i;
                vertices[k]=P(side*(x+v*(.016f+.025f*u)+pleat*.35f),Mathf.Lerp(yTop,yEnd,v),
                    Mathf.Lerp(dTop,front,Mathf.Sin(v*Mathf.PI*.52f))+.035f*Mathf.Sin(v*Mathf.PI)+pleat);
                colors[k]=i==1||i==across-1 ? Seam : Color.Lerp(Soot,Ash,.44f+pleat*15+.12f*v);
                if(i==across||j==down)continue;
                int t=(j*across+i)*6;
                triangles[t]=k;triangles[t+1]=k+cols;triangles[t+2]=k+1;
                triangles[t+3]=k+1;triangles[t+4]=k+cols;triangles[t+5]=k+cols+1;
                if(side<0){int swap=triangles[t];triangles[t]=triangles[t+2];triangles[t+2]=swap;swap=triangles[t+3];triangles[t+3]=triangles[t+5];triangles[t+5]=swap;}
            }
            clay.Geometry(vertices,colors,triangles);
            for(int i=1;i<across;i++)
            {
                var l=vertices[down*cols+i-1];var r=vertices[down*cols+i];
                Face(l,r,r+P(0,-.006f,.004f),i%3==0?Ash:Seam);
                if(i%3==1)Face(l,r,l+P(side*.004f,-.012f*(i%4+1),0),Ash);
            }
        }

        public Mesh Mantle()
        {
            // Two separate strips of frayed pall fall behind the clavicles. The sternum and negative
            // spaces of the ribs stay clear from the front.
            for(int side=-1;side<=1;side+=2)
            {
                ShoulderDrape(side);
                const int w=21,h=12,cols=w+1;
                var pos=new Vector3[cols*(h+1)];var ink=new Color[pos.Length];var tri=new int[w*h*6];
                for(int j=0;j<=h;j++)for(int i=0;i<=w;i++)
                {
                    float u=i/(float)w,v=j/(float)h;
                    float a=Mathf.Lerp(.42f,2.24f,u),sn=Mathf.Sin(a),cs=Mathf.Cos(a);
                    float depth=.012f*Mathf.Sin(16*a-.84f*v)+.010f*Mathf.Sin(25*a+.68f*v);
                    float torn=.030f*Mathf.Sin(u*37+side)*Mathf.Sin(u*13+.31f)+.017f*Mathf.Cos(u*31);
                    float taper=1-Mathf.Abs(2*u-1);
                    float length=.12f+(side>0?.27f:.19f)*taper+.044f*Mathf.Max(cs,0)+torn;
                    var here=P(side*sn*(.324f+.045f*v+depth*v),.333f+.022f*sn-v*length,
                          -.014f-cs*(.121f+.064f*v+depth)+.013f*Mathf.Sin(u*8)*v);
                    int ix=j*cols+i;pos[ix]=here;
                    ink[ix]=Color.Lerp(Soot,Ash,.35f+depth*8+.12f*Mathf.Sin(u*18+v*2))+new Color(.023f,.018f,.015f,0)*Mathf.Pow(v,3);
                    if(j==h||i==w)continue;
                    int k=(j*w+i)*6;tri[k]=ix;tri[k+1]=ix+cols;tri[k+2]=ix+1;tri[k+3]=ix+1;tri[k+4]=ix+cols;tri[k+5]=ix+cols+1;
                    if(side<0){int t=tri[k];tri[k]=tri[k+2];tri[k+2]=t;t=tri[k+3];tri[k+3]=tri[k+5];tri[k+5]=t;}
                }
                clay.Geometry(pos,ink,tri);
                for(int i=1;i<w;i+=3)
                {
                    var hem=pos[h*cols+i];var nxt=pos[h*cols+i+1];
                    var tail=hem+P(side*.003f,-(.014f+.022f*(i%4)),.002f);
                    Face(hem,nxt,tail,i%2==0?Seam:Ash);
                }
            }
            for(int i=-8;i<=8;i++)
            {
                float t=i/8f;float distance=Mathf.Abs(t);
                var link=P(.262f*t,.160f+.143f*distance*distance,.218f-.144f*Mathf.Pow(distance,1.62f));
                MailLink(link,Mathf.Atan(1.07f*t)*Mathf.Rad2Deg,i%2==0?17f:62f);
            }
            Seal(P(0,.123f,.213f),.032f,.042f);
            return clay.Finish("King • split funerary pall");
        }

        public Mesh Pauldron(int side)
        {
            // Slender scale lames follow the shoulder slope. Deliberately small to expose the clavicle.
            for(int row=0;row<(side>0?3:2);row++)
            {
                const int w=12;
                for(int i=0;i<w;i++)
                {
                    Vector3 PlatePoint(int j,float down)
                    {
                        float a=Mathf.Lerp(-1.24f,1.28f,j/(float)w);
                        float span=.073f+.014f*row+.006f*down;
                        return P(side*(Mathf.Cos(a)*span-.019f),.024f-.036f*row-.030f*down-.027f*Mathf.Cos(a),
                              Mathf.Sin(a)*(.077f+.008f*row+.005f*down));
                    }
                    var l=PlatePoint(i,0);var r=PlatePoint(i+1,0);
                    var b=PlatePoint(i,1);var c=PlatePoint(i+1,1);
                    var baseColor=Color.Lerp(Iron,Copper,.14f*row+.12f*Mathf.Cos(i*.7f));
                    Face(l,r,c,baseColor);Face(l,c,b,baseColor);
                    Face(b,c,c+P(-side*.003f,-.003f,0),Edge);Face(b,c+P(-side*.003f,-.003f,0),b+P(-side*.003f,-.003f,0),Edge);
                }
            }
            for(int i=-1;i<=1;i+=2)
                clay.Oval(P(side*.034f,-.010f,i*.060f),P(.007f,.006f,.007f),Copper);
            return clay.Finish("King • articulated iron shoulder cap");
        }
    }
}
