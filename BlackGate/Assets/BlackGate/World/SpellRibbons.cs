using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    sealed partial class SpellRibbons
    {
        const float Tau=2*Mathf.PI;
        static readonly Color Pearl=new Color(1f,.95f,.81f);
        static readonly Color Teal=new Color(.18f,1f,.78f), Amber=new Color(1,.35f,.075f),
            Ice=new Color(.26f,.77f,1), Lilac=new Color(.81f,.32f,1), Gold=new Color(1f,.72f,.22f);
        readonly Mesh mesh=new Mesh{name="Calibrated spell trajectories"};
        readonly List<Vector3> vertices=new List<Vector3>(8192);
        readonly List<Vector2> uv=new List<Vector2>(8192);
        readonly List<Color32> colors=new List<Color32>(8192);
        readonly List<int> tris=new List<int>(12288);
        readonly Material material;
        readonly Vector3[] corePath=new Vector3[18], helixPath=new Vector3[18];
        Vector3 eye;
        Vector2 screen;
        static readonly int Clock=Shader.PropertyToID("_CueClock");

        public SpellRibbons(Kit kit,Transform root,bool inside,bool outside)
        {
            material=kit.Own(new Material(kit.Shader("BlackGate/Apparition")));
            material.SetFloat("_Stream",1); material.SetFloat("_Cull",0); material.renderQueue=3050;
            material.SetFloat("_SpellAperture",1);
            mesh.MarkDynamic();
            if(inside) RogueStage.MeshPart(root,"Spell ribbons / Monitor",Realm.ScreenLayer,mesh,material);
            if(outside) RogueStage.MeshPart(root,"Spell ribbons / Room",Realm.RoomLayer,mesh,material);
        }

        public void Begin(GateWire w)
        {
            vertices.Clear();colors.Clear();uv.Clear();tris.Clear();
            eye=w.eye; screen=w.size;
        }

        internal static Color Ink(SpellKind spell)
        {
            switch(spell)
            {
                case SpellKind.Ember:return Amber;
                case SpellKind.Frost:return Ice;
                case SpellKind.Chain:return Lilac;
                case SpellKind.Recall:return Gold;
                case SpellKind.Lance:return new Color(.46f,1f,.79f);
                case SpellKind.Fan:return new Color(1f,.53f,.18f);
                case SpellKind.Nova:return new Color(1f,.40f,.74f);
                case SpellKind.Echo:return new Color(.67f,.53f,1f);
                case SpellKind.Mine:return new Color(1f,.78f,.23f);
                case SpellKind.Leech:return new Color(.99f,.23f,.39f);
                case SpellKind.Aegis:return new Color(.46f,.83f,1f);
                case SpellKind.Glaive:return new Color(.55f,1f,.89f);
                default:return Teal;
            }
        }
        static Color Alpha(Color c,float a){c.a=Mathf.Clamp01(a);return c;}
        static float Hash(float n)=>Mathf.Repeat(Mathf.Sin(n*78.233f+13.17f)*4371.41f,1);
        static void Basis(Vector3 normal,out Vector3 u,out Vector3 v)
        {
            u=Vector3.Cross(normal,Mathf.Abs(normal.y)>.91f?Vector3.forward:Vector3.up).normalized;
            v=Vector3.Cross(normal,u).normalized;
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,bool dot)
        {
            int start=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            var col=(Color32)color;
            colors.Add(col);colors.Add(col);colors.Add(col);colors.Add(col);
            uv.Add(dot?Vector2.zero:new Vector2(0,2));uv.Add(dot?Vector2.right:new Vector2(1,2));
            uv.Add(dot?Vector2.one:new Vector2(1,2));uv.Add(dot?Vector2.up:new Vector2(0,2));
            tris.Add(start);tris.Add(start+1);tris.Add(start+2);
            tris.Add(start);tris.Add(start+2);tris.Add(start+3);
        }
        void Line(Vector3 a,Vector3 b,float width,Color color)
        {
            var segment=b-a;
            if(segment.sqrMagnitude<.000000002f || width<.00005f || color.a<.006f)return;
            var axis=Vector3.Cross(segment,eye-(a+b)*.5f);
            if(axis.sqrMagnitude<.00000001f)axis=Vector3.Cross(segment,Vector3.up);
            if(axis.sqrMagnitude<.00000001f)axis=Vector3.right;
            var side=axis.normalized*width;
            Quad(a-side,a+side,b+side,b-side,color,false);
        }
        void Glow(Vector3 p,float width,Color color)
        {
            if(width<.0001f || color.a<.005f)return;
            var v=eye-p;
            if(v.sqrMagnitude<.00001f)return;
            Basis(v.normalized,out var right,out var up);right*=width;up*=width;
            Quad(p-right-up,p+right-up,p+right+up,p-right+up,color,true);
        }
        // Share the edge between consecutive ribbon sections. Separate facing quads
        // leave dark triangular cracks under magnification close to the hand.
        void Strip(Vector3[] path,float width,Color color,float alpha)
        {
            int first=vertices.Count;
            for(int i=0;i<path.Length;i++)
            {
                float u=i/(float)(path.Length-1);
                var tangent=path[Mathf.Min(path.Length-1,i+1)]-path[Mathf.Max(0,i-1)];
                var cross=Vector3.Cross(tangent,eye-path[i]);
                if(cross.sqrMagnitude<.000000001f)cross=Vector3.Cross(tangent,Vector3.up);
                var edge=cross.normalized*width*Mathf.Lerp(.07f,1,u);
                vertices.Add(path[i]-edge);vertices.Add(path[i]+edge);
                uv.Add(new Vector2(0,2));uv.Add(new Vector2(1,2));
                var colour=(Color32)Alpha(color,alpha*Mathf.Lerp(.14f,1,u));
                colors.Add(colour);colors.Add(colour);
                if(i==0)continue;
                int n=first+i*2-2;
                tris.Add(n);tris.Add(n+1);tris.Add(n+3);tris.Add(n);tris.Add(n+3);tris.Add(n+2);
            }
        }
        void Arc(Vector3 c,Vector3 x,Vector3 y,float r,float start,float span,int n,float width,Color color)
        {
            var prev=c+r*(x*Mathf.Cos(start)+y*Mathf.Sin(start));
            for(int i=1;i<=n;i++)
            {
                float a=start+span*i/n;
                var next=c+r*(x*Mathf.Cos(a)+y*Mathf.Sin(a));
                Line(prev,next,width,color);prev=next;
            }
        }
        void Seal(Vector3 c,Vector3 normal,float radius,float t,Color color,float opacity,int petals)
        {
            Basis(normal,out var x,out var y);
            for(int i=0;i<petals;i++)
            {
                float a=t+i*Tau/petals;
                Arc(c,x,y,radius,a,Tau/petals*.73f,5,radius*.049f,Alpha(color,opacity));
                var axis=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                var sideways=x*-Mathf.Sin(a)+y*Mathf.Cos(a);
                var point=c+axis*radius;
                Line(point+sideways*radius*.07f,point+axis*radius*.16f,radius*.028f,Alpha(Pearl,opacity));
                Line(point-sideways*radius*.07f,point+axis*radius*.16f,radius*.028f,Alpha(Pearl,opacity));
            }
            Arc(c,x,y,radius*.72f,-t*1.2f,Tau*.92f,22,radius*.023f,Alpha(color,opacity*.75f));
        }
        bool Glass(Vector3 a,Vector3 b,out float along,out Vector3 p)
        {
            along=0;p=Vector3.zero;
            float dz=b.z-a.z;
            if(Mathf.Abs(dz)<.00001f)return false;
            along=-a.z/dz;
            p=Vector3.LerpUnclamped(a,b,along);
            return along>=0&&along<=1&&Mathf.Abs(p.x)<screen.x*.5f&&Mathf.Abs(p.y)<screen.y*.5f;
        }
        public void Draw(GateWire w)
        {
            var run=w.rogue;
            if (run.phase==RoguePhase.Opening && run.openingReady)
                DrawOpeningWisps(w,w.cueTime-run.phaseAt);
            DrawAttunement(w);
            bool combat=run.phase==RoguePhase.Wave || run.phase==RoguePhase.Boss;
            if(combat && !run.SoulBombsActive && w.palmValid && w.palmForward.sqrMagnitude>.3f)
            {
                var direction=w.palmForward.normalized;
                var hand=w.palm+direction*.006f;
                var ink=Ink(run.spell);
                // The sight at the panel remains easy to aim. At the palm only a
                // faint glint remains between releases so the hand reads through it.
                Seal(hand,direction,.009f,w.cueTime*.37f,ink,.27f,5);
                Glow(hand,.005f,Alpha(ink,.17f));
                if(Glass(w.palm,w.palm+direction*4,out _,out var contact))
                {
                    contact.z=.003f;
                    for(int i=0;i<4;i++)Arc(contact,Vector3.right,Vector3.up,.0055f,i*Mathf.PI*.5f+.25f,.86f,4,.0009f,Alpha(ink,.85f));
                }
            }
            if(run.casts!=null)foreach(var cast in run.casts)
                if(cast!=null && cast.id>0 && cast.spell!=SpellKind.Echo)
                {
                    Cast(w,cast);
                    Threshold(w,cast);
                }
            Threshold(w,run.seamWard);
            Threshold(w,run.seamMine);
            if(combat) Sustained(w);
            DrawSoulBombs(w,combat);
            if(combat) DrawMoonGlaive(w);
            material.SetFloat(Clock,w.cueTime);
            mesh.Clear(); mesh.SetVertices(vertices);mesh.SetColors(colors);
            mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0,true);
        }
        void Cast(GateWire w,RogueCast cast)
        {
            float age=w.cueTime-cast.at, travel=Mathf.Max(.055f,cast.travel);
            if(age<0 || age>travel+.57f)return;
            var col=Ink(cast.spell);
            var d=cast.to-cast.from; float length=d.magnitude;
            if(length<.001f)return;
            var f=d/length;
            Basis(f,out var side,out var up);
            if(age<.32f)Seal(cast.from,f,.023f+.03f*age/.32f,age*6,col,1-age/.32f,6);
            if(cast.spell==SpellKind.Recall)return;
            if((int)cast.spell>=(int)SpellKind.Lance)
            {
                if(cast.spell==SpellKind.Aegis && !cast.wardShot)return;
                Missile(cast,cast.to,age,travel,col);
                if(cast.spell==SpellKind.Fan)
                {
                    if(cast.branches>0) Missile(cast,cast.branchA,age,travel,col);
                    if(cast.branches>1) Missile(cast,cast.branchB,age,travel,col);
                    if((cast.fanHits&1)!=0)Burst(cast.to,age-travel,cast.id,col,.64f);
                    if((cast.fanHits&2)!=0)Burst(cast.branchA,age-travel,cast.id+1,col,.64f);
                    if((cast.fanHits&4)!=0)Burst(cast.branchB,age-travel,cast.id+2,col,.64f);
                    return;
                }
                float arrived=age-travel;
                if(arrived>=0 && (cast.from.z*cast.to.z>=0 || Glass(cast.from,cast.to,out _,out _)))
                {
                    if(cast.spell==SpellKind.Nova)
                    {
                        if(cast.realmBodyCount==0)Shockwave(cast.to,arrived,RogueRun.NovaRadius,col,cast.id);
                    }
                    else if(cast.hit && cast.spell!=SpellKind.Mine)
                    {
                        if(cast.spell!=SpellKind.Lance)Burst(cast.to,arrived,cast.id,col,1);
                    }
                }
                return;
            }
            bool cross=Glass(cast.from,cast.to,out float crossAt,out var seam);
            float limit=1;
            if(cast.from.z<0 && cast.to.z>0 && !cross)
                limit=Mathf.Clamp01((-cast.from.z-.001f)/d.z);
            float head=Mathf.Clamp(age/travel,0,limit);
            float tail=Mathf.Clamp((age-.14f)/travel,0,limit);
            float span=head-tail;
            if(span>.001f)
            {
                const int steps=17;
                bool chain=cast.spell==SpellKind.Chain;
                corePath[0]=helixPath[0]=Vector3.Lerp(cast.from,cast.to,tail);
                for(int j=1;j<=steps;j++)
                {
                    float k=j/(float)steps, along=tail+span*k;
                    var p=cast.from+d*along;
                    float angle=along*(chain?41:29)+cast.id;
                    float envelope=Mathf.Sin(k*Mathf.PI)*Mathf.Sin(along*Mathf.PI);
                    float wiggle=chain?.021f:.004f;
                    var drift=(side*Mathf.Sin(angle)+up*Mathf.Cos(angle*1.6f))*envelope*wiggle;
                    // Both sides meet the exact same point on the physical plane.
                    float seamWeight=Mathf.Clamp01(Mathf.Abs(p.z)/.035f);
                    drift*=seamWeight;
                    var centre=p+drift;
                    var spiral=centre+(side*Mathf.Cos(angle*1.53f)+up*Mathf.Sin(angle*1.53f))*.011f*envelope*seamWeight;
                    corePath[j]=centre; helixPath[j]=spiral;
                    if(cast.spell==SpellKind.Frost && j%4==1)
                        Line(centre,centre+up*.013f*envelope-side*.007f,.0021f,Alpha(Pearl,.85f));
                }
                float width=cast.spell==SpellKind.Ember?.015f:cast.spell==SpellKind.Frost?.009f:.0075f;
                Strip(corePath,width*1.55f,col,.63f);Strip(corePath,width*.33f,Pearl,.98f);
                Strip(helixPath,.0026f,col,.82f);
                var headPoint=corePath[steps];
                Glow(headPoint,.021f,col); Glow(headPoint,.009f,Pearl);
                for(int j=0;j<5;j++)
                {
                    float a=cast.id+j*2.4f+age*8;
                    var off=(side*Mathf.Cos(a)+up*Mathf.Sin(a))*.013f-f*(j*.003f);
                    Glow(headPoint+off,.0044f,Alpha(col,.8f));
                }
            }
            if(cross)
            {
                float ringAge=age-crossAt*travel;
                if(ringAge>=0 && ringAge<.27f)
                {
                    float k=ringAge/.27f;
                    // A millimetre either side is enough to be stable in both depth buffers.
                    seam.z=.001f;
                    Seal(seam,Vector3.forward,.008f+.030f*k,k*2,col,1-k,6);
                    seam.z=-.001f;Arc(seam,Vector3.right,Vector3.up,.008f+.030f*k,k,Tau,22,.002f*(1-k),Alpha(col,.68f*(1-k)));
                }
            }
            float impact=age-travel;
            if(!cast.hit || impact<0 || limit<1)return;
            Burst(cast.to,impact,cast.id,col,cast.spell==SpellKind.Ember?1.35f:1);
            if(cast.branches>0)Branch(cast.to,cast.branchA,impact,cast.id,col);
            if(cast.branches>1 && impact>.045f)Branch(cast.branchA,cast.branchB,impact-.045f,cast.id+37,col);
        }
        // Ribbons follow the authoritative ray. Lateral details narrow at the physical glass,
        // so the leading tip and the wake meet the same place on both renderers.
        void Missile(RogueCast cast,Vector3 end,float age,float travel,Color color)
        {
            if(age<0 || age>travel+.19f)return;
            var ray=end-cast.from;
            if(ray.sqrMagnitude<.000004f)return;
            bool crosses=Glass(cast.from,end,out float crossing,out var seam);
            float stop=1;
            if(cast.from.z*end.z<0 && !crosses)
                stop=Mathf.Clamp01((-Mathf.Sign(ray.z)*.0015f-cast.from.z)/ray.z);
            float head=Mathf.Min(age/travel,stop),tail=Mathf.Clamp((age-.13f)/travel,0,stop);
            var axis=ray.normalized;
            Basis(axis,out var x,out var y);
            var tip=cast.from+ray*head;
            float fade=Mathf.Clamp01((travel+.13f-age)/.13f);
            float clearance=Mathf.Clamp01(Mathf.Abs(tip.z)/.035f);
            float breadth=.013f*clearance*fade;
            const int last=17;
            for(int i=0;i<=last;i++)
            {
                float k=i/(float)last;
                var pos=cast.from+ray*Mathf.Lerp(tail,head,k);
                float envelope=Mathf.Sin(Mathf.PI*k)*Mathf.Clamp01(Mathf.Abs(pos.z)/.035f);
                float angle=k*7+age*16+cast.id;
                var spiral=(x*Mathf.Cos(angle)+y*Mathf.Sin(angle))*envelope;
                corePath[i]=pos;
                helixPath[i]=pos+spiral*.013f;
                if(cast.spell==SpellKind.Leech)
                    corePath[i]-=spiral*.013f;
            }
            if(head>tail && fade>0)
            {
                Strip(corePath,(cast.spell==SpellKind.Lance?.008f:.005f)*fade,color,.91f);
                Strip(corePath,.0017f*fade,Pearl,.96f);
                switch(cast.spell)
                {
                    case SpellKind.Lance:
                        for(int j=0;j<3;j++)
                        {
                            float a=j*Tau/3+cast.id;
                            var fin=tip-axis*breadth*3+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*breadth*.8f;
                            Line(tip,fin,.0029f,Alpha(color,fade));
                            Line(fin,tip-axis*breadth*4.8f,.0016f,Alpha(Pearl,fade));
                        }
                        break;
                    case SpellKind.Fan:
                        for(int j=0;j<3;j++)
                        {
                            var p=corePath[5+j*4];
                            Glow(p,.009f*fade,Alpha(color,.8f));
                        }
                        break;
                    case SpellKind.Nova:
                        Arc(tip,x,y,breadth*1.28f,age*7,Tau,16,.002f,Alpha(color,fade));
                        break;
                    case SpellKind.Mine:
                        Seal(tip,axis,breadth,age*6,color,fade,4);
                        break;
                    case SpellKind.Leech:
                        Strip(helixPath,.0035f*fade,color,.9f);
                        break;
                    case SpellKind.Aegis:
                        Arc(tip,x,y,breadth*2.5f,age*6,Tau,6,.004f,Alpha(color,fade));
                        break;
                }
                Glow(tip,.015f*fade,Alpha(color,.95f));
                Glow(tip,.006f*fade,Pearl);
            }
            float seamAge=age-crossing*travel;
            if(crosses && seamAge>=0 && seamAge<.22f)
            {
                float k=seamAge/.22f;
                float radius=Mathf.Min(.006f+.022f*k,Mathf.Min(screen.x*.5f-Mathf.Abs(seam.x),
                    screen.y*.5f-Mathf.Abs(seam.y))*.90f);
                if(radius>.001f)
                {
                    Arc(seam+Vector3.back*.001f,Vector3.right,Vector3.up,radius,0,Tau,18,.0015f,Alpha(color,1-k));
                    Arc(seam+Vector3.forward*.001f,Vector3.right,Vector3.up,radius,0,Tau,18,.0015f,Alpha(color,1-k));
                }
            }
        }
        void Shockwave(Vector3 center,float age,float radius,Color color,int seed)
        {
            if(age<0 || age>.47f)return;
            float k=age/.47f,fade=1-k;
            float r=radius*(1-fade*fade*fade);
            // Keep the expanding effect in its target realm if the impact lies beside glass.
            var depth=Vector3.forward*Mathf.Min(1,Mathf.Abs(center.z)/Mathf.Max(.001f,r));
            Arc(center,Vector3.right,Vector3.up,r,0,Tau,42,.006f*fade,Alpha(color,fade));
            Arc(center,Vector3.right,Vector3.up,r*.91f,0,Tau,39,.002f*fade,Alpha(Pearl,.86f*fade));
            Arc(center,Vector3.right,Vector3.up*.45f+depth*.80f,r,0,Tau,38,.003f*fade,Alpha(color,fade*.85f));
            for(int i=0;i<8;i++)
            {
                float a=seed+i*Tau/8;
                var radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Line(center+radial*(r*.91f),center+radial*r,.0027f*fade,Alpha(Pearl,fade));
            }
            Glow(center,.053f*fade,Alpha(color,fade));
        }
        void Sustained(GateWire w)
        {
            var run=w.rogue; float t=w.cueTime;
            if(run.MineActive(t))
            {
                var p=run.minePoint;
                float age=t-run.mineSetAt, pulse=.5f+.5f*Mathf.Sin(age*7);
                var ink=Ink(SpellKind.Mine);
                Seal(p,Vector3.forward,.029f,pulse*.13f,ink,.83f,4);
                TripLantern(p,age,pulse,ink);
                Vector3 top=p+Vector3.up*.025f,bottom=p+Vector3.down*.025f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var corner=p+Vector3.right*(sign*.016f);
                    Line(top,corner,.0024f,ink);Line(corner,bottom,.0024f,ink);
                }
                Glow(p,.016f+pulse*.007f,ink);Glow(p,.0064f,Pearl);
            }
            Shockwave(run.minePoint,t-run.mineBurstAt,RogueRun.MineBurstRadius,Ink(SpellKind.Mine),3);
            if(w.palmValid && w.palmForward.sqrMagnitude>.3f)
            {
                float age=t-run.leechAt;
                if(age>=0 && age<.5f)
                {
                    var palm=w.palm;var from=run.leechFrom;
                    if(palm.z*from.z>=0 || Glass(from,palm,out _,out _))
                    {
                        for(int j=0;j<4;j++)
                        {
                            float k=(age-j*.037f)/.34f;
                            if(k<0 || k>1)continue;
                            var pos=Vector3.Lerp(from,palm,k);
                            pos.y+=Mathf.Sin(Mathf.PI*k)*.023f*Mathf.Clamp01(Mathf.Abs(pos.z)/.035f);
                            Glow(pos,.015f,Ink(SpellKind.Leech));Glow(pos,.006f,Pearl);
                        }
                    }
                }
                float block=t-run.aegisBlockAt;
                if(run.AegisActive(t) || (block>=0 && block<.25f))
                {
                    var dir=w.palmForward.normalized;var p=w.palm+dir*.043f;
                    p.z=Mathf.Min(-.018f,p.z);
                    Basis(dir,out var x,out var y);
                    float radius=Mathf.Min(.075f,Mathf.Abs(p.z)*.82f);
                    var ink=Ink(SpellKind.Aegis);
                    float fade=run.AegisActive(t)?1:1-block/.25f;
                    ShieldPlates(p,dir,x,y,radius,fade,ink);
                    Arc(p,x,y,radius,Mathf.PI/6,Tau,6,.004f,Alpha(ink,fade));
                    Arc(p,x,y,radius*.86f,Mathf.PI/6,Tau,6,.0015f,Alpha(Pearl,fade*.82f));
                    for(int j=0;j<6;j++)
                    {
                        float a=Mathf.PI/6+j*Tau/6;
                        Glow(p+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*radius,.008f*fade,ink);
                    }
                    if(block>=0 && block<.25f) Shockwave(p,block,radius*1.2f,ink,0);
                }
            }
        }
        void Branch(Vector3 a,Vector3 b,float age,int seed,Color color)
        {
            if(age>.38f)return;
            var tangent=b-a; if(tangent.sqrMagnitude<.0001f)return;
            Basis(tangent.normalized,out var x,out var y);
            Vector3 last=a;float k=Mathf.Clamp01(age/.09f),fade=1-age/.38f;
            for(int j=1;j<=12;j++)
            {
                float u=k*j/12f;
                var next=a+tangent*u+(x*Mathf.Sin(u*63+seed)+y*Mathf.Cos(u*67-seed))*Mathf.Sin(Mathf.PI*u)*.012f;
                Line(last,next,.005f*fade,Alpha(color,fade));Line(last,next,.0017f*fade,Alpha(Pearl,fade));last=next;
            }
            if(age>.09f)Burst(b,age-.09f,seed+3,color,.61f);
        }
        void Burst(Vector3 p,float age,int seed,Color color,float scale)
        {
            if(age<0 || age>.47f)return;
            float k=age/.47f, fade=1-k;
            Glow(p,.067f*scale*(.32f+Mathf.Sin(Mathf.PI*k)),Alpha(color,fade*.9f));
            for(int i=0;i<17;i++)
            {
                float a=i*2.39996f+seed;
                Vector3 dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),.67f*Mathf.Sin(i*9f+seed)).normalized;
                float reach=(.03f+.09f*Hash(i+seed*.23f))*scale;
                var tip=p+dir*(.007f+reach*(1-Mathf.Pow(fade,2)))+Vector3.down*.033f*k*k;
                Line(tip-dir*(.017f*scale*fade),tip,.0036f*scale*fade,Alpha(i%3==0?Pearl:color,fade));
                if(i%3==1)Glow(tip,.006f*scale*fade,Alpha(Pearl,fade));
            }
        }
        public void Wake(GateWire w,RogueEnemy e,float t)
        {
            var p=e.Position(t);
            Color color=e.kind==RogueKind.Wraith?Lilac:e.kind==RogueKind.Pumpkin?Amber:Teal;
            for(int j=1;j<=13;j++)
            {
                float u=j/13f;
                var q=e.Position(Mathf.Max(e.at,t-u*.23f));
                Line(p,q,e.radius*.38f*(1-u),Alpha(color,.54f*(1-u)));
                Line(p,q,e.radius*.09f*(1-u),Alpha(Pearl,.8f*(1-u)));p=q;
            }
        }
        public void Hurt(GateWire w,float age)
        {
            if(age<0 || age>.42f)return;
            float k=age/.42f;
            var f=w.forward.sqrMagnitude>.1f?w.forward.normalized:Vector3.forward;
            Basis(f,out var x,out var y);
            var centre=w.eye+f*.27f;
            for(int i=0;i<6;i++)
            {
                float a=i*Tau/6, b=a+.55f;
                var tip=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                var end=x*Mathf.Cos(b)+y*Mathf.Sin(b);
                var drift=tip*(.078f+.07f*k)+Vector3.down*.025f*k*k;
                Line(centre+drift+tip*.022f,centre+drift+end*.031f,.0035f*(1-k),Alpha(Amber,.78f*(1-k)));
            }
        }
        public void Infall(GateWire w,float t,float strength)
        {
            float radius=GhostPortal.Radius(w.size)*strength;
            for(int i=0;i<62;i++)
            {
                float cycle=Mathf.Repeat(t*(.65f+.18f*(i%3))+Hash(i),1);
                float a=i*2.39996f+cycle*2.7f-t*.9f;
                float r=radius*Mathf.Lerp(1.7f,.81f,cycle);
                Vector3 p=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,Mathf.Lerp(-.10f,.025f,cycle));
                float b=a-.026f-.016f*Hash(i+8);
                Vector3 q=new Vector3(Mathf.Cos(b)*(r+.002f),Mathf.Sin(b)*(r+.002f),p.z-.003f);
                float fade=Mathf.Sin(cycle*Mathf.PI)*strength;
                Line(q,p,.0010f*fade,Alpha(i%4==1?Pearl:Gold,.52f*fade));
                Glow(p,(.0025f+.004f*Hash(i+81))*fade,Alpha(i%3==0?Pearl:Gold,.81f*fade));
            }
        }

        public void Dispose()=>Object.Destroy(mesh);
    }
}
