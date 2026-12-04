using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static void VerifyGhostHouseVisitors()
        {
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
    }
}
