using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // These two renderers share one draw mesh in calibrated metres. The shader
    // clips one half at the glass on the PC and the complementary half on Quest.
    sealed class HuntEffects
    {
        readonly Mesh mesh=new Mesh{name="Hand magic, glass chips and shield"};
        readonly Transform[] roots=new Transform[2];
        readonly List<Vector3> points=new List<Vector3>(1500);
        readonly List<Color> colours=new List<Color>(1500);
        readonly List<int> indices=new List<int>(1500);
        static readonly Color Mint=new Color(.50f,1,.86f), Ice=new Color(.67f,.89f,1),
            White=new Color(1,.98f,.76f), Gold=new Color(1,.54f,.14f), Rose=new Color(1,.27f,.20f);
        static readonly Vector2[] ChipRoots={
            new Vector2(-.006f,-.003f),new Vector2(.004f,.006f),
            new Vector2(.009f,.003f),new Vector2(-.003f,-.007f)
        };
        static readonly Vector3 PanelLight=new Vector3(-.42f,.81f,-.40f).normalized;
        const float Tau=Mathf.PI*2;
        Vector3 eye;

        public HuntEffects(Kit kit,Transform parent,bool inside,bool outside)
        {
            mesh.MarkDynamic();
            var mat=kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            for(int side=0;side<2;side++)
            {
                if(side==0 ? !inside : !outside)continue;
                var root=Kit.Node(parent,"Hunt impacts",Vector3.zero,side==0 ? Realm.ScreenLayer : Realm.RoomLayer);
                roots[side]=root; root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=root.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
            }
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            int n=points.Count;
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),eye-a)<0) {var tmp=b;b=c;c=tmp;}
            points.Add(a);points.Add(b);points.Add(c);
            colours.Add(color);colours.Add(color);colours.Add(color);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        }
        void Slash(Vector3 a,Vector3 b,float width,Color c)
        {
            Vector3 side=Vector3.Cross(b-a,eye-a).normalized*width;
            Vector3 mid=Vector3.Lerp(a,b,.48f);
            Tri(a,mid+side,b,c); Tri(a,b,mid-side,c);
        }
        public void Apply(GateWire w) => Apply(w,w.hunt,true);

        // A laminated panel mostly stays in its frame. Only its broken surface
        // edge sheds material. Positions and free-fall are in calibrated metres.
        void PanelFlakes(Vector2 contact,Vector2 size,float age,float flash)
        {
            for(int i=0;i<ChipRoots.Length;i++)
            {
                float flight=age-(.026f+i*.018f);
                if(flight<0)continue;
                Vector2 root=ChipRoots[i];
                Vector3 p=new Vector3(contact.x+root.x*(1+4*flight),
                    contact.y+root.y+(.025f-.015f*i)*flight-4.905f*flight*flight,
                    -.0018f-(.025f+.013f*(i%3))*flight);
                float visible=Mathf.SmoothStep(0,1,(p.y+size.y*.5f)/.014f);
                if(visible<=0)continue;
                var rotation=Quaternion.Euler(12+i*17+flight*(126-23*i),i*14-flight*84,34-i*24+flight*(42+i*13));
                float length=(.0052f+.0012f*((i+1)%3))*visible;
                Vector3 spine=rotation*Vector3.up*length;
                Vector3 width=rotation*Vector3.right*(length*(.20f+.031f*i));
                Vector3 facetNormal=rotation*Vector3.back;
                Vector3 halfLight=((eye-p).normalized+PanelLight).normalized;
                float glint=Mathf.Pow(Mathf.Abs(Vector3.Dot(halfLight,facetNormal)),32)*Mathf.Clamp01(flash);
                var tint=Color.Lerp(new Color(.19f,.24f,.26f),new Color(.66f,.76f,.80f),glint);
                Vector3 top=p+spine*.55f, bottom=p-spine*.45f;
                Tri(top,p+width*.68f-spine*.09f,bottom,tint);
                Tri(bottom,p-width*.28f+spine*.23f,top,tint*.70f);
            }
        }

        void ClawWake(HuntRound h,Vector2 size,float age)
        {
            if(h.CastingStorm || age<HuntRound.SwipeDraw || age>HuntRound.SwipeRelease+.035f)return;
            const int segments=9;
            var previous=h.SwipeHand(size,age);
            var previousEdge=previous;
            for(int i=1;i<=segments;i++)
            {
                float u=i/(float)segments;
                var p=h.SwipeHand(size,age-u*.048f);
                var tangent=previous-p;
                if(tangent.sqrMagnitude<.0000001f)continue;
                float taper=Mathf.Sin(u*Mathf.PI);
                var edge=p+Vector3.Cross(tangent,eye-p).normalized*(HuntRound.RoyalHeight(size)*.0105f*taper);
                var ink=Color.Lerp(Gold,Ice,u*.65f);
                Tri(previous,previousEdge,edge,ink);
                Tri(previous,edge,p,ink);
                previous=p;previousEdge=edge;
            }
        }

        void FingerWard(HuntRound h,Vector2 size,float t)
        {
            float hurt=t-h.hurtAt, age=t-h.phaseAt;
            bool hit=hurt>=0&&hurt<.30f;
            bool threatened=!h.CastingStorm && h.phase==HuntPhase.Charge && age>=HuntRound.BurstDuration && age<HuntRound.SwipeContact;
            if(!hit && !threatened)return;
            float u=hit?hurt/.30f:Mathf.InverseLerp(HuntRound.BurstDuration,HuntRound.SwipeContact,age);
            var p=h.SwipeGuard(size)+Vector3.back*(hit?.012f*Mathf.Sin(u*Mathf.PI):0);
            float height=HuntRound.RoyalHeight(size);
            float radius=(hit?Mathf.Lerp(.048f,.105f,u):Mathf.Lerp(.11f,.050f,u))*height;
            float width=height*(hit?.0033f*(1-u):.0028f);
            Color ink=hit?Color.Lerp(Rose,Gold,u):Color.Lerp(Gold,White,u*.6f);
            for(int i=0;i<5;i++)
            {
                float a=i*Tau/5+.18f;
                var radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                var tangent=new Vector3(-radial.y,radial.x,0);
                var tick=p+radial*radius;
                if(hit)Slash(tick,tick+radial*(.008f*(1-u)),width,ink);
                else Slash(tick-tangent*.0031f,tick+tangent*.0031f,width,ink);
            }
        }

        internal void Apply(GateWire w,HuntRound h,bool drawCast)
        {
            foreach(var root in roots) if(root && !root.gameObject.activeSelf)root.gameObject.SetActive(true);
            points.Clear();colours.Clear();indices.Clear();eye=w.eye;
            float t=w.cueTime, cast=t-h.castAt, impact=t-h.glassAt, hurt=t-h.hurtAt;
            if(drawCast && cast>=0 && cast<.34f)
            {
                float k=Mathf.Clamp01(cast/.15f);
                Vector3 start=h.castFrom;
                if(Vector3.Distance(start,eye)<.10f) start+=Vector3.down*.10f+Vector3.right*.05f;
                var tip=Vector3.Lerp(start,h.castTo,k);
                Slash(Vector3.Lerp(start,h.castTo,Mathf.Clamp01((cast-.09f)/.15f)),tip,.009f,Mint);
                if(h.castHit && cast>.09f)
                {
                    float f=(cast-.09f)/.25f;
                    for(int i=0;i<10;i++)
                    {
                        float angle=i*Tau/10;
                        var ray=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),Mathf.Sin(i*1.7f)*.6f);
                        Slash(h.castTo+ray*f*.13f,h.castTo+ray*(.042f+f*.11f),.006f*(1-f),White);
                    }
                }
            }
            if(h.guidedBreach && h.phase==HuntPhase.Charge)ClawWake(h,w.size,t-h.phaseAt);
            if(h.guidedBreach)
            {
                if(h.glassAt>=0 && impact>=0 && impact<.48f)
                    PanelFlakes(h.glassPoint,w.size,impact,w.flash);
            }
            else if(h.glassAt>=0 && impact>=0 && impact<.78f)
            {
                float k=impact/.78f, size=Mathf.Min(w.size.x,w.size.y);
                for(int i=0;i<30;i++)
                {
                    float a=i*2.39996f; var radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    var tangent=new Vector3(-radial.y,radial.x,0);
                    var p=(Vector3)h.glassPoint+radial*size*(.05f+(i%5)*.025f+k*(.27f+(i%4)*.12f))
                        + Vector3.back*(.004f+k*(.12f+(i%6)*.034f))+Vector3.down*(.23f*k*k);
                    float length=size*(.019f+.009f*(i%4))*(1-k);
                    float spin=i*.93f+k*(3.2f+(i%5)*.65f);
                    Vector3 longAxis=radial*Mathf.Cos(spin)+Vector3.forward*Mathf.Sin(spin);
                    Vector3 shortAxis=tangent*length*(.18f+.06f*(i%3));
                    Vector3 tip=p+longAxis*length,heel=p-longAxis*(length*.65f);
                    var glint=Mathf.Pow(Mathf.Abs(Mathf.Cos(spin-.6f)),10);
                    Tri(tip,p+shortAxis,heel,Color.Lerp(new Color(.15f,.23f,.27f),Ice,glint));
                    Tri(tip,heel,p-shortAxis*.48f,Color.Lerp(new Color(.088f,.14f,.18f),White,glint*.75f));
                }
            }
            if(h.guidedBreach)FingerWard(h,w.size,t);
            else if(h.phase==HuntPhase.Windup || hurt>=0 && hurt<.68f)
            {
                bool broken=hurt>=0 && hurt<.68f;
                float k=broken ? hurt/.68f : Mathf.Clamp01((t-h.phaseAt)/1.32f);
                // A six-piece ward is fixed to the committed strike lane. On a hit
                // it dents towards the player, breaks at the seams and falls away.
                var centre=h.target+Vector3.forward*(broken ? .25f-.08f*Mathf.Sin(k*Mathf.PI) : .27f);
                float radius=broken ? .105f+.105f*k : Mathf.Lerp(.118f,.074f,k);
                for(int i=0;i<6;i++)
                {
                    float a=i*Tau/6+Mathf.PI/6, b=a+Tau/6;
                    var l=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    var r=new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);
                    var shift=broken ? (l+r)*.031f*k+Vector3.down*(k*k*.075f) : Vector3.zero;
                    Vector3 left=centre+shift+Vector3.Lerp(l,r,.10f)*radius, right=centre+shift+Vector3.Lerp(l,r,.90f)*radius;
                    Color ink=broken?Color.Lerp(Rose,Gold,k):Color.Lerp(Gold,Rose,k);
                    Slash(left,right,broken?.005f*(1-k):.0024f,ink);
                    if(broken)
                    {
                        Vector3 dent=centre+shift+(l+r)*(.24f*radius)+Vector3.back*.024f;
                        Slash(left,dent,.0032f*(1-k),White);
                    }
                }
            }
            if(h.phase==HuntPhase.Won)
            {
                float age=t-h.phaseAt, k=Mathf.SmoothStep(0,1,(age-.20f)/.75f);
                float radius=GhostPortal.Radius(w.size)*(.64f-.40f*k);
                var hub=new Vector3(0,w.size.y*Mathf.Lerp(0,.075f,k),.009f);
                for(int i=0;i<8;i++)
                {
                    float a=i*Tau/8+(1-k)*.72f, b=a+Tau/8;
                    var l=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    var r=new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);
                    Slash(hub+radius*l,hub+radius*r,.0028f*k,White);
                    float inner=i%2==0?.59f:.22f;
                    float next=i%2==0?.22f:.59f;
                    Tri(hub,hub+radius*inner*l,hub+radius*next*r,Gold*k);
                }
            }
            mesh.Clear();mesh.SetVertices(points);mesh.SetColors(colours);mesh.SetTriangles(indices,0);
            if(points.Count>0){mesh.RecalculateNormals();mesh.RecalculateBounds();}
        }
        public void Hide(){foreach(var root in roots)if(root && root.gameObject.activeSelf)root.gameObject.SetActive(false);}
        public void Dispose(){Object.Destroy(mesh);}
    }
}
