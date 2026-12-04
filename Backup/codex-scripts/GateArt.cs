using System.Collections.Generic;
using UnityEngine;
namespace BlackGate {
// Faceted, articulated silhouettes. Model coordinates are shared by both renderers.
public sealed class GateArt {
    readonly Dictionary<int, Material> palette=new Dictionary<int,Material>();
    readonly Dictionary<string,Material> surfaces=new Dictionary<string,Material>();
    public Material Surface(string name,bool room){
        if(surfaces.TryGetValue(name,out var m))return m;
        m=new Material(Resources.Load<Shader>("GateBody")){name=name};
        var color=Resources.Load<Texture2D>("Surface/"+name);
        if(color)m.SetTexture("_MainTex",color);
        var normal=Resources.Load<Texture2D>("Surface/"+name+"_n");
        if(normal){m.SetTexture("_Relief",normal);m.SetFloat("_Bump",room?.42f:.32f);}
        if(name=="Cornea")m.SetFloat("_Cutout",1.1f);
        if(name.Contains("Hair")||name=="Eyelash"||name=="Eyebrow")m.SetFloat("_Cutout",.43f);
        m.SetFloat("_MapMode",room?1:0);m.SetFloat("_Architecture",room?1:0);
        if(room)m.color=name=="Iron"?new Color(.44f,.47f,.46f):new Color(.56f,.60f,.58f);
        if(name=="Cloth_jacket")m.color=new Color(.23f,.275f,.27f);
        if(name=="Cloth_jeans")m.color=new Color(.19f,.22f,.23f);
        if(name=="Cloth_shirt")m.color=new Color(.52f,.46f,.39f);
        if(name=="Cloth_boots")m.color=new Color(.19f,.16f,.135f);
        if(name=="Skin")m.color=new Color(.87f,.73f,.63f);
        if(name=="Hair_short02"||name=="Eyebrow")m.color=new Color(.16f,.13f,.11f);
        if(name=="Iris")m.color=new Color(.36f,.32f,.23f);
        surfaces.Add(name,m);return m;
    }
    static readonly Dictionary<int,Mesh> shapes=new Dictionary<int,Mesh>();
    public Material Pigment(int rgb){
        if(!palette.TryGetValue(rgb,out var m)){
            m=new Material(Resources.Load<Shader>("GateBody"));
            m.color=new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);
            palette.Add(rgb,m);
        }
        return m;
    }
    static Mesh Shape(int kind){
        if(shapes.TryGetValue(kind,out var mesh))return mesh;
        var v=new List<Vector3>();var tri=new List<int>();
        float[] radii=kind==1?new[]{.63f,1,.65f,.015f}:kind==2?new[]{1f,1f}:new[]{.20f,.82f,1,.78f,.18f};
        int sides=kind==2?4:9;
        for(int j=0;j<radii.Length;j++)for(int k=0;k<sides;k++){
            float a=2*Mathf.PI*(k+(kind==2?.5f:0))/sides;
            v.Add(new Vector3(Mathf.Cos(a)*radii[j],(float)j/(radii.Length-1)-.5f,Mathf.Sin(a)*radii[j]));
            if(j==0)continue;
            int p=(j-1)*sides+k,n=(j-1)*sides+(k+1)%sides;
            tri.AddRange(new[]{p,p+sides,n,n,p+sides,n+sides});
        }
        int last=v.Count-sides;
        for(int i=1;i<sides-1;i++)tri.AddRange(new[]{0,i,i+1,last,last+i+1,last+i});
        if(kind==2){
            var facets=new List<Vector3>(tri.Count);
            for(int i=0;i<tri.Count;i++){facets.Add(v[tri[i]]);tri[i]=i;}
            v=facets;
        }
        mesh=new Mesh{name="Carved section "+kind};
        mesh.SetVertices(v);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();shapes.Add(kind,mesh);return mesh;
    }
    public Transform Part(Transform p,string name,Vector3 pos,Vector3 scale,int color,int kind=0){
        var t=new GameObject(name).transform;t.SetParent(p,false);t.localPosition=pos;t.localScale=scale;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=Shape(kind);
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Pigment(color);
        return t;
    }
    public Transform Beam(Transform p,string name,Vector3 a,Vector3 b,float radius,int col,int shape=0){
        var t=Part(p,name,(a+b)*.5f,new Vector3(radius,(b-a).magnitude,radius),col,shape);
        t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);return t;
    }
    public void Dispose(){foreach(var m in palette.Values)Object.Destroy(m);foreach(var m in surfaces.Values)Object.Destroy(m);}
}
}
