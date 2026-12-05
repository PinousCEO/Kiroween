using System.Collections.Generic;
using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static void VerifyGhostHouseVisitors()
        {
            VerifyVisitorVeil();
            VerifyVisitorTap();
            Require(GhostHouseFlight.Count==8,"the title must host eight room spirits");
            var size=new Vector2(.598f,.336f);
            var seat=new Vector3(.04f,.08f,-.66f);
            bool behind=false,left=false,right=false,firstAhead=false,secondAhead=false;
            float near=float.MaxValue,far=0;
            var lowFrontRight=new bool[GhostHouseFlight.Count];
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
                    var relative=p-seat;
                    if(relative.x>.11f && relative.z>.13f && relative.y<.23f && relative.magnitude<.70f)
                        lowFrontRight[i]=true;
                    behind |= p.z<seat.z-.45f;left |= p.x<seat.x-.5f;right |= p.x>seat.x+.5f;
                }
            }
            int reachable=0;
            foreach(bool inReach in lowFrontRight)if(inReach)reachable++;
            Require(reachable>=2,"too few small visitors pass within reach ahead of the right shoulder");
            Require(behind && left && right,"tag game did not travel around the seat");
            Require(firstAhead && secondAhead && near<.21f && far>.30f,"tag partners failed to catch and exchange places");
            Require(GhostHouseFlight.EyeVisibility(.23f)==0 && GhostHouseFlight.EyeVisibility(.46f)==1,"visitor proximity guard");
            for(int slot=0;slot<GhostHouseFlight.Count;slot++)
            {
                float resting=GhostHouseFlight.Scale(slot,6);
                Require(resting>=.060f && resting<=.091f,"a visitor exceeds the new small silhouette");
                Require(GhostHouseFlight.Scale(slot,0)==0 && GhostHouseFlight.Scale(slot,6,0)==resting,"title entrance or departure timing");
                Require(GhostHouseFlight.Scale(slot,8,GhostHouseFlight.Departed)==0,"visitor lingers across card selection");
                foreach(float lobbyTime in new[]{1f,4.2f,15.1f,19.04f,23.6f})
                {
                    float cross=GhostHouseFlight.CrossAge(slot);
                    var seam=GhostHouseFlight.Position(slot,lobbyTime+cross,seat,size,cross);
                    var centre=GhostHouseFlight.PortalCentre(size);
                    float ring=GhostHouseMouth.Radius(size);
                    Require(Mathf.Abs(seam.z)<.0001f && Vector3.Distance(seam,centre)<ring*.46f,
                        "visitor missed the shared aperture");
                    Vector3 Sample(float offset) => GhostHouseFlight.Position(slot,lobbyTime+cross+offset,seat,size,cross+offset);
                    float Depth(float offset) => Sample(offset).z;
                    var last=Sample(-1.26f)-centre;
                    float winding=0;
                    for(int tick=1;tick<=126;tick++)
                    {
                        var current=Sample(-1.26f+.01f*tick)-centre;
                        float swept=Vector2.SignedAngle((Vector2)last,(Vector2)current);
                        Require(swept>=-.01f && ((Vector2)current).magnitude<=((Vector2)last).magnitude+.002f,
                            "visitor reversed its winding or escaped the intake funnel");
                        winding+=swept;
                        last=current;
                    }
                    Require(winding>440 && ((Vector2)(Sample(-1.26f)-centre)).magnitude>ring*1.95f,
                        "room-side tornado did not visibly orbit before crossing");
                    float earlyPull=Depth(-.27f)-Depth(-.37f);
                    float latePull=Depth(-.01f)-Depth(-.11f);
                    Require(earlyPull>0 && latePull>1.4f*earlyPull,
                        "the final pull into the glass lost its acceleration");
                    Require(((Sample(.004f)-seam)-(seam-Sample(-.004f))).magnitude < .05f*(seam-Sample(-.004f)).magnitude,
                        "the visitor's speed jumped at the glass seam");
                    float projectedSize=1;
                    for(int tick=0;tick<=20;tick++)
                    {
                        float since=tick*.10f;
                        float age=cross+since;
                        float scale=GhostHouseFlight.Scale(slot,lobbyTime+age,age);
                        float viewScale=scale*(-seat.z)/(Depth(since)-seat.z);
                        Require(viewScale<projectedSize && viewScale/size.y>.019f &&
                            (tick==0 || Depth(since)>Depth(since-.10f)+.036f),
                            "court flight stopped receding or vanished before reaching the far end");
                        if(since>=.7f)
                        {
                            var projected=Vector3.Lerp(seat,Sample(since),-seat.z/(Depth(since)-seat.z));
                            Require(Mathf.Abs(projected.x)+viewScale*.7f<size.x*.5f &&
                                Mathf.Abs(projected.y)+viewScale*.7f<size.y*.5f,
                                "departing visitor left the screen before reaching the far arches");
                        }
                        projectedSize=viewScale;
                    }
                    Require(Depth(2)>2.65f,"visitor failed to reach the far courtyard");
                    float retired=cross+GhostHouseFlight.CourtFlight+.002f;
                    Require(GhostHouseFlight.Scale(slot,lobbyTime+retired,retired)==0,
                        "visitor did not leave after its court flight");
                    var previous=GhostHouseFlight.Position(slot,lobbyTime,seat,size);
                    bool inside=false;
                    Quaternion lastPose=Quaternion.identity;
                    for(int step=1;step<=Mathf.CeilToInt(GhostHouseFlight.Departed*60);step++)
                    {
                        float age=step/60f;
                        var p=GhostHouseFlight.Position(slot,lobbyTime+age,seat,size,age);
                        var tangent=GhostHouseFlight.Tangent(slot,lobbyTime+age,seat,size,age);
                        var pose=GhostHouseFlight.Rotation(slot,lobbyTime+age,seat,size,age,p,tangent);
                        if(step>1 && GhostHouseFlight.Flight(slot,age)>0)
                            Require(Quaternion.Angle(lastPose,pose)<30,
                                $"visitor {slot} rolled abruptly at {age:F3}s");
                        if(GhostHouseFlight.FollowsTangent(slot,age))
                        {
                            var next=Sample(age-cross+1f/60f);
                            Require(Vector3.Dot(pose*Vector3.up,(next-p).normalized)>.985f,
                                $"visitor {slot} crown failed to lead the next arc at {age:F3}s");
                            if(age>=cross+.45f)
                                Require(Vector3.Dot(pose*Vector3.forward,(seat-p).normalized)<.15f,
                                    $"visitor {slot} turned its face back toward the player after crossing");
                        }
                        Require((p-previous).magnitude<.15f && Vector3.Distance(p,seat)>.21f,
                            "visitor popped or travelled through the player on entering the portal");
                        Require(!inside || p.z>=0,"a visitor crossed back out during entry");
                        inside|=p.z>0;
                        previous=p;
                        lastPose=pose;
                    }
                    Require(inside,"visitor disappeared on the room side of the portal");
                }
            }
        }

        static void VerifyVisitorTap()
        {
            const float dt=1f/72f,scale=.08f;
            var centre=new Vector3(.25f,.08f,-.34f);
            Vector3 away=centre+Vector3.left*.19f;
            foreach(bool useLeft in new[]{true,false})
            {
                var tap=new GhostHouseTap();
                void Step(Vector3? tip) => tap.Step(dt,centre,scale,useLeft?tip:null,useLeft?null:tip);
                Step(null);
                Step(centre);
                Require(!tap.Triggered && tap.Offset.sqrMagnitude<.00001f,"acquiring a hand on a visitor produced a phantom tap");
                Step(null);
                Step(away);
                bool contacted=false;
                float peak=0;
                for(int i=1;i<=18;i++)
                {
                    Step(Vector3.Lerp(away,centre,i/18f));
                    if(tap.Triggered)
                    {
                        Require(!contacted,"the same approach produced two taps");
                        contacted=true;
                    }
                    peak=Mathf.Max(peak,tap.Offset.magnitude);
                }
                for(int i=0;i<120;i++)
                {
                    Step(centre);
                    Require(!tap.Triggered,"holding a fingertip in place retriggered the visitor");
                    peak=Mathf.Max(peak,tap.Offset.magnitude);
                }
                Require(contacted && peak>.002f && peak<.21f,"fingertip contact failed to produce a small visible nudge");
                Require(tap.Offset.magnitude<.006f && Mathf.Abs(tap.Squash)<.03f,"visitor failed to settle after contact");
                for(int i=1;i<=18;i++) Step(Vector3.Lerp(centre,away,i/18f));
                for(int i=0;i<80;i++) Step(away);
                contacted=false;
                for(int i=1;i<=18;i++)
                {
                    Step(Vector3.Lerp(away,centre,i/18f));
                    contacted|=tap.Triggered;
                }
                Require(contacted,"withdrawing and touching again never rearmed the visitor");
            }
            var sweep=new GhostHouseTap();
            Vector3 before=centre+Vector3.left*.12f,after=centre+Vector3.right*.12f;
            sweep.Step(dt,centre,scale,before,null);
            sweep.Step(dt,centre,scale,after,null);
            Require(sweep.Triggered,"a visible fingertip crossed the cloak between two samples without touching it");
            sweep.Step(.30f,centre,scale,after,null);
            Require(!sweep.Triggered && sweep.Offset==Vector3.zero && sweep.Squash==0,
                "a stalled tracking clock left the cloak displaced");
            sweep.Step(dt,centre,scale,centre,null);
            Require(!sweep.Triggered,"resuming at an occupied spot produced a phantom touch");
            sweep=default;
            sweep.Step(dt,centre,scale,centre+Vector3.left*.5f,null);
            sweep.Step(dt,centre,scale,centre+Vector3.right*.5f,null);
            Require(!sweep.Triggered,"a discontinuous hand tracking relocation landed a tap");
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
