using System.Collections.Generic;
using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static void VerifyGhostHouseVisitors()
        {
            VerifyVisitorVeil();
            var size=new Vector2(.598f,.336f);
            var seat=new Vector3(.04f,.08f,-.66f);
            bool behind=false,left=false,right=false,firstAhead=false,secondAhead=false;
            float near=float.MaxValue,far=0;
            for(int frame=0;frame<=800;frame++)
            {
                float time=frame*.025f;
                var a=GhostHouseFlight.Position(0,time,seat,size);
                var b=GhostHouseFlight.Position(1,time,seat,size);
                var delta=b-a;
                near=Mathf.Min(near,delta.magnitude);far=Mathf.Max(far,delta.magnitude);
                var course=GhostHouseFlight.Position(0,time+.025f,seat,size)-a;
                float passingOrder=delta.x*course.x+delta.z*course.z;
                firstAhead |= passingOrder<-.0005f;
                secondAhead |= passingOrder>.0005f;
                for(int i=0;i<GhostHouseFlight.Count;i++)
                {
                    var p=GhostHouseFlight.Position(i,time,seat,size);
                    var next=GhostHouseFlight.Position(i,time+.025f,seat,size);
                    Require(p.z<=-.11f && Vector3.Distance(seat,p)>.36f,"visitor intersects pane or surveyed head");
                    Require(Vector3.Distance(next,p)<.055f,"visitor trajectory jumps");
                    Require((p-GhostHouseFlight.Position(i,time,seat,size,0)).sqrMagnitude<1e-9f,"visitor jumps at START");
                    behind |= p.z<seat.z-.45f;left |= p.x<seat.x-.5f;right |= p.x>seat.x+.5f;
                }
            }
            Require(behind && left && right,"tag game did not travel around the seat");
            Require(firstAhead && secondAhead && near<.21f && far>.30f,"tag partners failed to catch and exchange places");
            Require(GhostHouseFlight.EyeVisibility(.23f)==0 && GhostHouseFlight.EyeVisibility(.46f)==1,"visitor proximity guard");
            for(int slot=0;slot<GhostHouseFlight.Count;slot++)
            {
                Require(GhostHouseFlight.Scale(slot,0)==0 && GhostHouseFlight.Scale(slot,6,2.5f)>.036f,"title entrance or departure timing");
                Require(GhostHouseFlight.Scale(slot,8,GhostHouseFlight.Departed)==0,"visitor lingers across card selection");
            }
        }

        static void VerifyVisitorVeil()
        {
            LanternVeil.BuildGeometry(out var p,out var normals,out var uv,out var triangles);
            const int sectors=LanternVeil.Sectors,bands=LanternVeil.Bands,stride=sectors+1;
            // Merge the UV seam and coincident pole vertices when counting shell edges.
            int Weld(int index)
            {
                int band=index/stride;
                if(band==0)return 0;
                if(band==bands)return 1+sectors*(bands-1);
                return 1+(band-1)*sectors+index%stride%sectors;
            }
            var edges=new Dictionary<(int,int),int>();
            void CountEdge(int from,int to)
            {
                int a=Weld(from),b=Weld(to);
                var key=a<b?(a,b):(b,a);
                edges.TryGetValue(key,out int count);
                edges[key]=count+1;
            }
            var bounds=LanternVeil.AnimatedBounds;
            for(int i=0;i<p.Length;i++)
            {
                int band=i/stride;
                Require(Mathf.Abs(normals[i].sqrMagnitude-1)<.002f,"lantern veil contains an invalid normal");
                if(uv[i].x==1 || band==0 || band==bands)
                {
                    int seam=band*stride;
                    Require((p[i]-p[seam]).sqrMagnitude<1e-8f && (normals[i]-normals[seam]).sqrMagnitude<.0001f,
                        "lantern veil has a split seam or pole");
                }
                var d=p[i]-bounds.center; var e=bounds.extents;
                Require(Mathf.Abs(d.x)+.23f<e.x && Mathf.Abs(d.y)+.025f<e.y && Mathf.Abs(d.z)+.21f<e.z,
                    "animated lantern skirt exceeds the renderer bounds");
            }
            float volume=0;
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                var face=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
                Require(Vector3.Dot(face,normals[a]+normals[b]+normals[c])>1e-5f,"lantern veil winding or pole triangle");
                volume+=Vector3.Dot(p[a],face)/6;
                CountEdge(a,b); CountEdge(b,c); CountEdge(c,a);
            }
            foreach(var count in edges.Values)Require(count==2,"open or non-manifold edge in lantern veil");
            Require(volume>.79f && volume<.84f,"lantern veil lost its enclosed volume");
        }
    }
}
