using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // A continuous weighted hand from XR Hands' HandVisualizer sample. The
    // pose drivers use the same anatomical axes on every phalanx while the
    // original bind poses, skin weights, thumb webbing and knuckles stay intact.
    static class CastingGlove
    {
        static readonly string[] Names={"Index","Middle","Ring","Little","Thumb"};
        static readonly string[] Joints={"Proximal","Intermediate","Distal","Tip"};
        static readonly string[] ThumbJoints={"Metacarpal","Proximal","Distal","Tip"};

        static Material Leather(Kit kit,bool sleeve)
        {
            var material=kit.Own(new Material(Resources.Load<Shader>("TailoredGlove")));
            material.name=sleeve?"Woven sleeve":"Oxblood and soot leather";
            material.SetFloat("_Cloth",sleeve?1:0);
            return material;
        }

        public static Mesh Fit(Kit kit,Transform pivot,Transform[,] drivers,Quaternion[,] rest)
        {
            var model=Object.Instantiate(Resources.Load<GameObject>("CastingHand"),pivot,false);
            var parts=new Dictionary<string,Transform>();
            foreach(var t in model.GetComponentsInChildren<Transform>(true)){
                t.gameObject.layer=Realm.RoomLayer;
                parts[t.name]=t;
            }
            var animator=model.GetComponentInChildren<Animator>();
            if(animator)animator.enabled=false;
            Vector3 Local(Transform t)=>pivot.InverseTransformPoint(t.position);
            var wrist=parts["R_Wrist"];
            var middle=parts["R_MiddleProximal"];
            var up=(Local(middle)-Local(wrist)).normalized;
            var across=Local(parts["R_LittleProximal"])-Local(parts["R_IndexProximal"]);
            var forward=Vector3.Cross(across,up).normalized;
            var root=model.transform;
            root.localRotation=Quaternion.Inverse(Quaternion.LookRotation(forward,up))*root.localRotation;
            root.localScale*=.095f/Vector3.Distance(Local(wrist),Local(middle));
            root.localPosition+=new Vector3(0,-.008f,-.012f)-(Local(wrist)+Local(middle))*.5f;

            var joints=new Vector3[5,4];
            for(int digit=0;digit<5;digit++)
            {
                var names=digit==4?ThumbJoints:Joints;
                for(int j=0;j<4;j++)
                    joints[digit,j]=Local(parts["R_"+Names[digit]+names[j]]);
                for(int j=0;j<3;j++)
                {
                    var bone=parts["R_"+Names[digit]+names[j]];
                    var along=(joints[digit,j+1]-joints[digit,j]).normalized;
                    var closing=digit==4?new Vector3(.88f,0,.48f):Vector3.forward;
                    var normal=Vector3.ProjectOnPlane(closing,along).normalized;
                    var driver=Kit.Node(bone.parent,Names[digit]+" flex "+(j+1),Vector3.zero,Realm.RoomLayer);
                    driver.SetPositionAndRotation(bone.position,pivot.rotation*Quaternion.LookRotation(normal,along));
                    bone.SetParent(driver,true);
                    drivers[digit,j]=driver;
                    rest[digit,j]=driver.localRotation;
                }
            }

            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var bound=new Mesh();
            skin.BakeMesh(bound);
            var mesh=Object.Instantiate(skin.sharedMesh);
            mesh.name="Tailored right casting glove";
            var sewing=new List<Vector3>(mesh.vertexCount);
            var fingerDetail=new List<Vector4>(mesh.vertexCount);
            foreach(var point in bound.vertices)
            {
                var p=pivot.InverseTransformPoint(skin.transform.TransformPoint(point));
                sewing.Add(p);
                fingerDetail.Add(FingerDetail(p,joints));
            }
            Object.Destroy(bound);
            mesh.SetUVs(1,sewing);
            mesh.SetUVs(2,fingerDetail);
            skin.sharedMesh=mesh;
            skin.sharedMaterial=Leather(kit,false);
            skin.shadowCastingMode=ShadowCastingMode.Off;
            skin.receiveShadows=false;
            skin.updateWhenOffscreen=true;
            return mesh;
        }

        // Longitudinal finger coordinate, signed width and surface depth are
        // baked once in bind space. Folds and gussets deform with the mesh.
        static Vector4 FingerDetail(Vector3 p,Vector3[,] joints)
        {
            float nearest=float.PositiveInfinity;
            var detail=Vector4.zero;
            for(int digit=0;digit<5;digit++)for(int j=0;j<3;j++)
            {
                Vector3 a=joints[digit,j], axis=joints[digit,j+1]-a;
                float t=Mathf.Clamp01(Vector3.Dot(p-a,axis)/axis.sqrMagnitude);
                Vector3 offset=p-a-t*axis;
                if(offset.sqrMagnitude>=nearest)continue;
                nearest=offset.sqrMagnitude;
                var normal=Vector3.ProjectOnPlane(Vector3.back,axis).normalized;
                var side=Vector3.Cross(axis.normalized,normal);
                float progress=j+t;
                float radius=(digit==3?.0086f:digit==4?.011f:.0098f)*Mathf.Lerp(1,.72f,progress/3);
                detail=new Vector4(digit==4?progress-1:progress,progress,
                    Vector3.Dot(offset,side)/radius,Vector3.Dot(offset,normal)/radius);
            }
            return detail;
        }

        public static Mesh Sleeve(Kit kit,Transform pivot)
        {
            // Narrow wrist opening and a lightly gathered wool sleeve. Continue
            // the forearm past the bottom of the frame, so it ends naturally.
            float[] height={-.262f,-.249f,-.16f,-.116f,-.098f,-.082f,-.074f,-.063f,-.057f,-.056f,-.060f};
            float[] radii={.049f,.047f,.041f,.038f,.0365f,.0345f,.0325f,.032f,.0325f,.032f,.028f};
            const int around=32;
            var points=new List<Vector3>();
            var triangles=new List<int>();
            for(int r=0;r<height.Length;r++)for(int i=0;i<around;i++)
            {
                float a=i*(2*Mathf.PI/around),length=Mathf.Clamp01((-height[r]-.065f)/.19f);
                float fold=(.0019f+.0017f*length)*Mathf.SmoothStep(0,1,(-height[r]-.074f)/.04f);
                float radius=radii[r]+fold*(Mathf.Sin(5*a+length*.95f)+.24f*Mathf.Sin(9*a-.8f));
                float turn=Mathf.SmoothStep(0,1,(height[r]+.088f)/.030f);
                points.Add(new Vector3(-.003f+length*.008f+radius*Mathf.Cos(a),height[r]+turn*.0047f*Mathf.Cos(a-.5f),
                    -.010f-length*.018f+Mathf.Lerp(.74f,.63f,turn)*radius*Mathf.Sin(a)));
                if(r==0)continue;
                int n=(i+1)%around,b=r*around+i,c=r*around+n;
                triangles.Add(b-around);triangles.Add(b);triangles.Add(c);
                triangles.Add(b-around);triangles.Add(c);triangles.Add(c-around);
            }
            var mesh=new Mesh{name="Stitched wool sleeve"};
            mesh.SetVertices(points);mesh.SetUVs(1,points);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            RogueStage.MeshPart(pivot,"Sleeve and bound welt",Realm.RoomLayer,mesh,Leather(kit,true));
            return mesh;
        }
    }
}
