using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // Shared opaque mesh, with a finish index in UV0 and authored sRGB pigment in COLOR.
    sealed class CourtGeometry
    {
        internal enum Finish { Stone, Brass, Lit, Slate, Paving, Masonry, Foliage }
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        readonly List<Color32> colours=new List<Color32>();
        readonly List<Vector2> surfaces=new List<Vector2>();
        readonly List<int> triangles=new List<int>();
        Quaternion rotation=Quaternion.identity;
        Vector3 origin;
        const float Tau=Mathf.PI*2;

        public void Frame(Vector3 position,float yaw)
        {
            origin=position;
            rotation=Quaternion.Euler(0,yaw,0);
        }

        int Vertex(Vector3 p, Vector3 n, Color32 tint, Finish finish,float height=0)
        {
            int i=vertices.Count;
            vertices.Add(origin+rotation*p);
            normals.Add(rotation*n);
            colours.Add(tint);
            surfaces.Add(new Vector2((int)finish,height));
            return i;
        }

        void Triangle(int a,int b,int c)
        {
            var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
            if(n.sqrMagnitude<1e-20f)return;
            bool reverse=Vector3.Dot(n,normals[a]+normals[b]+normals[c])<0;
            triangles.Add(a);triangles.Add(reverse?c:b);triangles.Add(reverse?b:c);
        }

        void Join(int left,int right,int count)
        {
            for(int j=0;j<count;j++)
            {
                int k=(j+1)%count;
                Triangle(left+j,left+k,right+j);
                Triangle(left+k,right+k,right+j);
            }
        }

        // Successive radius/height pairs are turned around a curved axis. Radius is a
        // multiplier on each horizontal extent, height on the vertical extent.
        public void Turn(Vector3 p,Vector3 extent,Vector2[] profile,Color32 tint,Finish finish,
                         int slices=32,float lean=0,int lobes=0,float groove=0,float drip=0)
        {
            Vector3 At(Vector2 ring,float a)
            {
                float wave=Mathf.Cos(lobes*a);
                float radius=ring.x*(1+groove*wave);
                return p+new Vector3(extent.x*(Mathf.Cos(a)*radius+lean*ring.y*ring.y),
                    extent.y*(ring.y+drip*(1+wave)*.5f*ring.x*ring.x),extent.z*Mathf.Sin(a)*radius);
            }
            int previous=vertices.Count;
            for(int i=0;i<profile.Length;i++)
            {
                Vector2 ring=profile[i];
                Vector2 low=profile[Mathf.Max(0,i-1)],high=profile[Mathf.Min(i+1,profile.Length-1)];
                int start=vertices.Count;
                for(int j=0;j<slices;j++)
                {
                    float a=j*Tau/slices;
                    var meridian=At(high,a)-At(low,a);
                    var radial=At(ring,a+.018f)-At(ring,a-.018f);
                    var normal=Vector3.Cross(meridian,radial);
                    // Unity's normalized discards millimetre-sized details near the
                    // glass. Compute this cross product's unit direction explicitly.
                    var n=normal/Mathf.Max(normal.magnitude,1e-15f);
                    if(ring.x<.001f)n=i==0?Vector3.down:Vector3.up;
                    float height=(ring.y-profile[0].y)/Mathf.Max(.0001f,profile[profile.Length-1].y-profile[0].y);
                    Vertex(At(ring,a),n,tint,finish,height);
                }
                if(i>0)Join(previous,start,slices);
                previous=start;
            }
        }

        static readonly Vector2[] fineSphere=SphereProfile(16),midSphere=SphereProfile(12),smallSphere=SphereProfile(8);
        static Vector2[] SphereProfile(int rows)
        {
            var points=new Vector2[rows+1];
            for(int i=0;i<points.Length;i++)
            {
                float a=(i/(float)rows-.5f)*Mathf.PI;
                points[i]=new Vector2(Mathf.Max(0,Mathf.Cos(a)),Mathf.Sin(a));
            }
            return points;
        }
        public void Egg(Vector3 p,Vector3 radii,Color32 tint,Finish finish,int slices=24,int lobes=0,float grooves=0)
            =>Turn(p,radii,slices>=32?fineSphere:slices>=24?midSphere:smallSphere,tint,finish,slices,0,lobes,grooves);

        public void Tube(Vector3[] points,float radius,Color32 tint,Finish finish,int sides=8)
        {
            int last=0;
            for(int i=0;i<points.Length;i++)
            {
                var t=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                var x=Vector3.Cross(t,Mathf.Abs(t.z)<.84f?Vector3.forward:Vector3.up).normalized;
                var y=Vector3.Cross(t,x).normalized;
                int row=vertices.Count;
                for(int j=0;j<sides;j++)
                {
                    float a=j*Tau/sides;
                    Vector3 n=Mathf.Cos(a)*x+Mathf.Sin(a)*y;
                    Vertex(points[i]+radius*n,n,tint,finish);
                }
                if(i>0)Join(last,row,sides);
                last=row;
            }
        }
        public void Curve(Vector3 a,Vector3 control,Vector3 b,float radius,Color32 tint,Finish finish,int steps=12)
        {
            var points=new Vector3[steps+1];
            for(int i=0;i<=steps;i++)
            {
                float u=i/(float)steps, v=1-u;
                points[i]=v*v*a+2*u*v*control+u*u*b;
            }
            Tube(points,radius,tint,finish);
        }
        public void Hoop(Vector3 p,float rx,float ry,float thickness,Color32 tint,Finish finish)
        {
            var pts=new Vector3[41];
            for(int j=0;j<pts.Length;j++){float a=j*Tau/40;pts[j]=p+new Vector3(rx*Mathf.Cos(a),ry*Mathf.Sin(a),0);}
            Tube(pts,thickness,tint,finish);
        }

        // Cast, bevel and cap a front-facing ornamental silhouette, rounded at both
        // ends. Contours wind counter-clockwise and are star-shaped about zero.
        public void Cast(Vector3 p,Quaternion q,Vector2[] contour,float depth,float bevel,Color32 tint,Finish finish)
        {
            int count=contour.Length;
            var outer=new Vector2[count];
            for(int i=0;i<count;i++)
            {
                var t=(contour[(i+1)%count]-contour[(i+count-1)%count]).normalized;
                outer[i]=new Vector2(t.y,-t.x);
            }
            var offset=new[]{bevel,bevel*.30f,0,0,bevel*.30f,bevel};
            var z=new[]{0,bevel*.28f,bevel,depth-bevel,depth-bevel*.28f,depth};
            var sideNormal=new[]{0,.70f,1,1,.70f,0};
            var capNormal=new[]{-1,-.71f,0,0,.71f,1};
            int first=vertices.Count;
            for(int r=0;r<6;r++)
            {
                int row=vertices.Count;
                for(int i=0;i<count;i++)
                {
                    Vector2 v=contour[i]-outer[i]*offset[r];
                    var n=new Vector3(outer[i].x*sideNormal[r],outer[i].y*sideNormal[r],capNormal[r]);
                    Vertex(p+q*new Vector3(v.x,v.y,z[r]),q*n,tint,finish);
                }
                if(r>0)Join(row-count,row,count);
            }
            int front=Vertex(p,q*Vector3.back,tint,finish),back=Vertex(p+q*Vector3.forward*depth,q*Vector3.forward,tint,finish);
            for(int i=0;i<count;i++)
            {
                int j=(i+1)%count;
                Triangle(front,first+i,first+j);
                Triangle(back,first+5*count+i,first+5*count+j);
            }
        }
        public void Tile(Vector3 p,Vector3 size,float radius,float bevel,Quaternion q,Color32 tint,Finish finish)
        {
            var points=new Vector2[20];
            for(int k=0;k<4;k++)
            {
                float cx=(k==0||k==3?1:-1)*(size.x*.5f-radius);
                float cy=(k<2?1:-1)*(size.y*.5f-radius);
                for(int j=0;j<5;j++)
                {
                    float a=(k+j*.25f)*Mathf.PI*.5f;
                    points[k*5+j]=new Vector2(cx+radius*Mathf.Cos(a),cy+radius*Mathf.Sin(a));
                }
            }
            Cast(p,q,points,size.z,bevel,tint,finish);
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
