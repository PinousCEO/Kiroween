using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // Opaque pieces share one draw per architectural group. Surface type in UV0
    // distinguishes painted slate, brass, window glass and polished paving.
    sealed class CourtGeometry
    {
        internal enum Finish { Stone, Brass, Lit, Slate, Paving, Masonry, Foliage, Glass, Window }
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        readonly List<Color32> colours=new List<Color32>();
        readonly List<Vector2> surfaces=new List<Vector2>();
        readonly List<int> triangles=new List<int>();

        Quaternion rotation=Quaternion.identity;
        Vector3 origin;
        bool localFrame;
        public void Frame(Vector3 position,float yaw)
        {
            origin=position;rotation=Quaternion.Euler(0,yaw,0);
            localFrame=position!=Vector3.zero || yaw!=0;
        }

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool quad,Vector3 outside,Color32 tint,Finish surface)
        {
            if(localFrame)
            {
                a=origin+rotation*a;b=origin+rotation*b;c=origin+rotation*c;d=origin+rotation*d;
                outside=rotation*outside;
            }
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            bool invert=Vector3.Dot(n,outside)<0;
            if(invert)n=-n;
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            if(quad)vertices.Add(d);
            for(int j=0;j<(quad?4:3);j++)
            {
                normals.Add(n); colours.Add(tint); surfaces.Add(new Vector2((int)surface,0));
            }
            triangles.Add(i);triangles.Add(i+(invert?2:1));triangles.Add(i+(invert?1:2));
            if(!quad)return;
            triangles.Add(i);triangles.Add(i+(invert?3:2));triangles.Add(i+(invert?2:3));
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Color32 tint,Finish finish)
            =>Face(a,b,c,d,true,normal,tint,finish);
        void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 normal,Color32 tint,Finish finish)
            =>Face(a,b,c,c,false,normal,tint,finish);

        public void Box(Vector3 centre, Vector3 size, Color32 colour,Finish surface=Finish.Stone)
            => Box(centre,size,Quaternion.identity,colour,surface);
        public void Box(Vector3 centre,Vector3 size,Quaternion rotation,Color32 colour,Finish surface)
        {
            Vector3 x=rotation*Vector3.right*size.x*.5f,y=rotation*Vector3.up*size.y*.5f,z=rotation*Vector3.forward*size.z*.5f;
            Quad(centre-x-y-z,centre-x+y-z,centre+x+y-z,centre+x-y-z,-z,colour,surface);
            Quad(centre-x-y+z,centre-x+y+z,centre+x+y+z,centre+x-y+z,z,colour,surface);
            Quad(centre-x-y-z,centre-x-y+z,centre-x+y+z,centre-x+y-z,-x,colour,surface);
            Quad(centre+x-y-z,centre+x-y+z,centre+x+y+z,centre+x+y-z,x,colour,surface);
            Quad(centre-x+y-z,centre-x+y+z,centre+x+y+z,centre+x+y-z,y,colour,surface);
            Quad(centre-x-y-z,centre-x-y+z,centre+x-y+z,centre+x-y-z,-y,colour,surface);
        }

        // Sections are defined between two centres, so roof spires can lean.
        public void Course(Vector3 bottom,Vector3 top,float bottomRadius,float topRadius,int sides,Color32 colour,Finish surface=Finish.Stone)
        {
            for(int j=0;j<sides;j++)
            {
                float a=(j+.5f)*2*Mathf.PI/sides,b=(j+1.5f)*2*Mathf.PI/sides;
                Vector3 u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                Vector3 p=bottom+u*bottomRadius,q=bottom+v*bottomRadius,s=top+u*topRadius,r=top+v*topRadius;
                if(topRadius<.0001f)Tri(p,q,top,u+v,colour,surface);
                else
                {
                    Quad(p,q,r,s,u+v,colour,surface);
                    Tri(top,s,r,Vector3.up,colour,surface);
                }
                if(bottomRadius>.0001f)Tri(bottom,p,q,Vector3.down,colour,surface);
            }
        }
        public void Beam(Vector3 start,Vector3 end,float width,float thickness,Color32 tint,Finish surface)
        {
            Vector3 d=end-start;
            Box((start+end)*.5f,new Vector3(width,d.magnitude,thickness),Quaternion.FromToRotation(Vector3.up,d),tint,surface);
        }

        public void Halo(Vector3 p,float width,float height,Color32 colour)
        {
            var x=Vector3.right*width;var y=Vector3.up*height;
            int first=vertices.Count;
            Quad(p-x-y,p+x-y,p+x+y,p-x+y,Vector3.back,colour,Finish.Lit);
            surfaces[first]=Vector2.zero;surfaces[first+1]=Vector2.right;
            surfaces[first+2]=Vector2.one;surfaces[first+3]=Vector2.up;
        }

        // Irregular clipped corners, a genuine bevel and a raised face distinguish
        // worn flagstones at the near lip even when seen at a grazing angle.
        public void Flag(Vector3 p,float width,float length,float bevel,int seed,Color32 tint)
        {
            float x=width*.5f,z=length*.5f;
            float chip(int i)=>bevel*(1.2f+((seed*(13+i*2)+i*43)&7)*.36f);
            var corners=new[]{
                new Vector2(-x+chip(0),-z),new Vector2(x-chip(1),-z),
                new Vector2(x,-z+chip(1)),new Vector2(x,z-chip(2)),
                new Vector2(x-chip(2),z),new Vector2(-x+chip(3),z),
                new Vector2(-x,z-chip(3)),new Vector2(-x,-z+chip(0))};
            Vector3 point(int i,bool top)
            {
                var v=corners[i];return p+new Vector3(v.x*(top?1-bevel/x:1),top?bevel:0,v.y*(top?1-bevel/z:1));
            }
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                var a=point(i,false);var b=point(j,false);var c=point(j,true);var d=point(i,true);
                Quad(a,b,c,d,Vector3.up+(a+b-2*p).normalized,tint,Finish.Paving);
                Tri(p+Vector3.up*bevel,d,c,Vector3.up,tint,Finish.Paving);
            }
        }
        // The folded shoulders of a fallen leaf stand clear of the paving.
        static readonly Vector2[] leafRim={
            new Vector2(0,-.64f),new Vector2(.20f,-.42f),new Vector2(.43f,-.51f),new Vector2(.40f,-.31f),
            new Vector2(.69f,-.29f),new Vector2(.56f,-.10f),new Vector2(.91f,.05f),new Vector2(.65f,.13f),
            new Vector2(.76f,.39f),new Vector2(.39f,.30f),new Vector2(.37f,.52f),new Vector2(.22f,.42f),
            new Vector2(.13f,.75f),new Vector2(0,1.03f)};
        public void AutumnLeaf(Vector3 basePoint,float scale,float turn,float curl,Color32 tint)
        {
            Quaternion q=Quaternion.Euler(0,turn,0);
            Vector3 at(float x,float z)
            {
                float height=(.08f+x*x*curl+z*z*.09f+x*z*.14f)*scale;
                return basePoint+q*new Vector3(x*scale,height,z*scale);
            }
            var dark=Color32.Lerp(tint,new Color32(70,38,25,255),.23f);
            for(int side=-1;side<=1;side+=2)
            for(int k=1;k<leafRim.Length;k++)
            {
                var a=leafRim[k-1];var b=leafRim[k];
                var ridge=at(0,-.26f);
                Tri(ridge,at(side*a.x,a.y),at(side*b.x,b.y),Vector3.up,k%3==0||side<0?dark:tint,Finish.Foliage);
            }
            Beam(at(0,-.26f)+Vector3.up*.00016f,at(.045f,-.97f),scale*.050f,.00055f,dark,Finish.Foliage);
        }

        public void LanternGlass(Vector3 centre,float radius,float height)
        {
            var hot=new Color32(255,225,157,255);var malt=new Color32(222,148,66,255);var smoke=new Color32(104,77,50,255);
            const int n=8, columns=4, rows=6;
            for(int i=0;i<n;i++)
            {
                float a=(i+.5f)*Mathf.PI/4,b=(i+1.5f)*Mathf.PI/4;
                var l=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var r=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                Vector3 point(float u,float v)=>centre+Vector3.Lerp(l,r,u)*radius*(1+v*.16f)+Vector3.up*(height*v);
                Color32 color(float u,float v)
                {
                    float wick=Mathf.Exp(-((u-.48f)*(u-.48f)*4+(v-.41f)*(v-.41f)*17));
                    float soot=Mathf.SmoothStep(0,1,v*.88f)*.76f;
                    return Color32.Lerp(Color32.Lerp(malt,smoke,soot),hot,wick*.94f);
                }
                for(int y=0;y<rows;y++)
                for(int x=0;x<columns;x++)
                {
                    float u=(float)x/columns,v=(float)y/rows,x1=(x+1f)/columns,y1=(y+1f)/rows;
                    int first=vertices.Count;
                    Quad(point(u,v),point(x1,v),point(x1,y1),point(u,y1),l+r,malt,Finish.Lit);
                    colours[first]=color(u,v);colours[first+1]=color(x1,v);
                    colours[first+2]=color(x1,y1);colours[first+3]=color(u,y1);
                }
            }
        }
        public void Extrude(Vector2[] polygon,Vector2 centre,float z,float thickness,Color32 colour,Finish surface)
        {
            Vector3 front=new Vector3(centre.x,centre.y,z),back=front+Vector3.forward*thickness;
            for(int j=0;j<polygon.Length;j++)
            {
                Vector2 a=polygon[j],b=polygon[(j+1)%polygon.Length];
                Vector3 p=new Vector3(a.x,a.y,z),q=new Vector3(b.x,b.y,z),s=p+Vector3.forward*thickness,r=q+Vector3.forward*thickness;
                Tri(front,p,q,Vector3.back,colour,surface); Tri(back,s,r,Vector3.forward,colour,surface);
                Quad(p,q,r,s,(p+q)*.5f-front,colour,surface);
            }
        }

        // Both sides of a pointed arch come from a circular arc with its
        // centre on the spring line opposite the first voussoir.
        public static Vector2 Ogive(float x,float y,float width,int sign,float u)
        {
            float a=u*Mathf.PI/3;
            return new Vector2(x+sign*width*(2*Mathf.Cos(a)-1),y+width*2*Mathf.Sin(a));
        }
        public void Arch(float x,float y,float z,float radius,float width,float depth,Color32 stone,Color32 pale,int cuts=11)
        {
            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<cuts;j++)
            {
                float a=(j+.012f)/cuts,b=(j+.988f)/cuts;
                var pts=new[]{Ogive(x,y,radius,side,a),Ogive(x,y,radius+width,side,a),
                              Ogive(x,y,radius+width,side,b),Ogive(x,y,radius,side,b)};
                Extrude(pts,(pts[0]+pts[1]+pts[2]+pts[3])*.25f,z,depth,j%5==1?pale:stone,Finish.Stone);
            }
        }
        public void Spandrel(float x,float spring,float z,float radius,float top,float depth,Color32 tint)
        {
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<10;i++)
            {
                var a=Ogive(x,spring,radius,side,i/10f);var b=Ogive(x,spring,radius,side,(i+1)/10f);
                var pts=new[]{a,b,new Vector2(b.x,top),new Vector2(a.x,top)};
                Extrude(pts,(pts[0]+pts[1]+pts[2]+pts[3])*.25f,z,depth,tint,Finish.Masonry);
            }
        }
        public void Hoop(Vector3 centre,Quaternion tilt,float radius,float tube,Color32 tint,Finish surface,int slices=48,int cross=8)
        {
            Vector3 ringPoint(int i,int k)
            {
                float a=2*Mathf.PI*i/slices,b=2*Mathf.PI*k/cross;
                float r=radius+tube*Mathf.Cos(b);
                return centre+tilt*new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),tube*Mathf.Sin(b));
            }
            for(int i=0;i<slices;i++)
            for(int k=0;k<cross;k++)
            {
                float mid=(i+.5f)*2*Mathf.PI/slices;
                Vector3 axis=centre+tilt*new Vector3(radius*Mathf.Cos(mid),radius*Mathf.Sin(mid),0);
                Vector3 a=ringPoint(i,k),b=ringPoint(i+1,k),c=ringPoint(i+1,k+1),d=ringPoint(i,k+1);
                Quad(a,b,c,d,(a+b+c+d)*.25f-axis,tint,surface);
            }
        }

        public Mesh FinishMesh(string name)
        {
            var mesh=new Mesh{name=name};
            if(vertices.Count>ushort.MaxValue)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colours);
            mesh.SetUVs(0,surfaces);mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
