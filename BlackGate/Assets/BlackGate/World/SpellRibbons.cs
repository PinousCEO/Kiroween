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
        readonly Color[] learnedInks=new Color[RogueRun.WaveCount];
        int colourCount;

        void ReadSpellColours(RogueRun run)
        {
            colourCount=0;
            for(int id=0;id<RogueRun.CardCount && colourCount<learnedInks.Length;id++)
                if(RogueRun.IsCastCard(id) && run.Rank((RogueAugment)id)>0)
                    learnedInks[colourCount++]=RogueRun.CardInk((RogueAugment)id);
        }

        // Each learned colour has its own arc and its own moving tip, in both rendering layers.
        void Chorus(Vector3 centre,Vector3 normal,float radius,float turn,float opacity)
        {
            if(colourCount<2 || radius<=.001f || normal.sqrMagnitude<.00001f)return;
            Basis(normal.normalized,out var x,out var y);
            float sector=Tau/colourCount;
            for(int i=0;i<colourCount;i++)
            {
                float a=turn+sector*i;
                var tint=Alpha(learnedInks[i],opacity);
                Arc(centre,x,y,radius,a,sector*.84f,10,radius*.125f,tint);
                var tip=centre+radius*(x*Mathf.Cos(a)+y*Mathf.Sin(a));
                Glow(tip,radius*.23f,tint);
            }
        }

        void WovenShot(GateWire w,RogueCast shot)
        {
            if(colourCount<2 || shot.travel<=0)return;
            float age=w.cueTime-shot.at;
            var axis=shot.to-shot.from;
            if(age<0 || age>shot.travel+.32f || axis.sqrMagnitude<.0001f)return;
            if(shot.from.z*shot.to.z<0 && !Glass(shot.from,shot.to,out _,out _))return;
            if(age>=shot.travel)
            {
                float fade=1-(age-shot.travel)/.32f;
                if(shot.hit)Chorus(shot.to,w.eye-shot.to,.018f+(1-fade)*.07f,shot.id+age*5,fade);
                return;
            }
            Basis(axis.normalized,out var x,out var y);
            float head=age/shot.travel, tail=Mathf.Max(0,head-.38f);
            for(int i=0;i<colourCount;i++)
            {
                for(int j=0;j<helixPath.Length;j++)
                {
                    float u=j/(float)(helixPath.Length-1), at=Mathf.Lerp(tail,head,u);
                    var point=shot.from+axis*at;
                    float a=at*15+i*Tau/colourCount+shot.id;
                    helixPath[j]=point+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*.013f*Mathf.SmoothStep(0,1,at*18);
                }
                Strip(helixPath,.0034f,learnedInks[i],.94f);
            }
        }

        public void Draw(GateWire w)
        {
            var run=w.rogue;
            if (run.phase==RoguePhase.Opening && run.openingReady)
                DrawOpeningWisps(w,w.cueTime-run.phaseAt);
            ReadSpellColours(run);
            DrawAttunement(w);
            bool combat=run.phase==RoguePhase.Wave || run.phase==RoguePhase.Boss;
            if(combat && !run.SoulBombsActive && w.palmValid && w.palmForward.sqrMagnitude>.3f)
            {
                var direction=w.palmForward.normalized;
                var hand=w.palm+direction*.006f;
                var ink=Ink(run.spell);
                // The sight at the panel remains easy to aim. At the palm only a
                // faint glint remains between releases so the hand reads through it.
                Chorus(hand,direction,.019f,w.cueTime*1.8f,.85f);
                if(run.LanternTier>0)
                {
                    Basis(direction,out var right,out var up);
                    int lights=2*run.LanternTier+1;
                    for(int i=0;i<lights;i++)
                    {
                        float a=w.cueTime*1.5f+Tau*i/lights;
                        var c=colourCount>0?learnedInks[i%colourCount]:ink;
                        var p=hand+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*.031f-direction*.014f;
                        Glow(p,.007f,Alpha(c,.78f));Glow(p,.0029f,Alpha(Pearl,.84f));
                    }
                }
                Seal(hand,direction,.009f,w.cueTime*.37f,ink,.27f,5);
                Glow(hand,.005f,Alpha(ink,.17f));
                if(Glass(w.palm,w.palm+direction*4,out _,out var contact))
                {
                    contact.z=.003f;
                    Chorus(contact,Vector3.back,.011f,-w.cueTime*1.8f,.78f);
                    for(int i=0;i<4;i++)Arc(contact,Vector3.right,Vector3.up,.0055f,i*Mathf.PI*.5f+.25f,.86f,4,.0009f,Alpha(ink,.85f));
                }
            }
            if(run.casts!=null)foreach(var cast in run.casts)
                if(cast!=null && cast.id>0 && cast.spell!=SpellKind.Echo)
                {
                    Cast(w,cast);
                    WovenShot(w,cast);
                    if(run.LanternTier>0 && w.cueTime>=cast.at && w.cueTime-cast.at<cast.travel+.48f &&
                        Glass(cast.from,cast.to,out float along,out var seam))
                        LanternBloom(w,seam,w.cueTime-cast.at-along*cast.travel,cast.id,Ink(cast.spell));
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
        // Each shoot-through opens one rosette on the real pane. Its filaments
        // start in the room and curl into the court under the same clock.
        void LanternBloom(GateWire w,Vector3 seam,float age,int seed,Color baseInk)
        {
            int tier=w.rogue.LanternTier;
            if(tier==0 || age<0 || age>=.48f)return;
            float u=age/.48f,fade=(1-u)*Mathf.Clamp01(w.intensity);
            float reach=Mathf.Min(w.size.x,w.size.y)*(.10f+.03f*tier);
            int petals=3+tier*2;
            for(int i=0;i<petals;i++)
            {
                float a=i*Tau/petals+seed*.72f;
                var c=colourCount==0?baseInk:learnedInks[i%colourCount];
                Vector3 last=seam;
                for(int k=0;k<=5;k++)
                {
                    float s=Mathf.Max(0,u-.38f*(1-k/5f));
                    float r=reach*(1-(1-s)*(1-s));
                    float turn=a+s*(.65f+.12f*tier);
                    var tip=seam+new Vector3(r*Mathf.Cos(turn),r*Mathf.Sin(turn),reach*(s*1.10f-.29f));
                    if(k>0)Line(last,tip,.0021f,Alpha(c,fade));
                    if(k==5){Glow(tip,.007f,Alpha(c,fade));Glow(tip,.0024f,Alpha(Pearl,fade));}
                    last=tip;
                }
            }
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
        // Stage the coronation behind the actor, then carry its fire across the
        // physical pane at the first fracture. Both views sample the host clock.
        public void RoyalEntrance(GateWire w,HuntRound king)
        {
            float age=w.cueTime-king.phaseAt;
            float height=HuntRound.RoyalHeight(w.size);
            float brightness=Mathf.Clamp01(w.intensity)*Mathf.Lerp(.52f,1,Mathf.Clamp01(w.flash));
            if(height<=0 || age<0 || brightness<=0)return;
            bool firstWarning=king.phase==HuntPhase.Windup && king.attacks==1;
            if(king.phase==HuntPhase.Summon || firstWarning)
            {
                float t=firstWarning?HuntRound.RoyalSummonHold+age:age;
                float fade=firstWarning?1-Mathf.SmoothStep(0,1,age/HuntRound.RoyalWindupHold):1;
                CoronationLights(w.size,height,t,brightness*fade);
            }
            if(king.glassAt<0)return;
            float flight=w.cueTime-king.glassAt;
            if(flight<0 || flight>.88f)return;
            // Each ember begins in the court, crosses the measured fracture and
            // fans around the face into passthrough. Never pin particles to the eye.
            var origin=new Vector3(king.glassPoint.x,king.glassPoint.y,0);
            for(int i=0;i<6;i++)
            {
                float u=(flight-.015f*i)/.72f;
                if(u<=0 || u>=1)continue;
                float side=i%2==0?-1:1;
                float fade=Mathf.Sin(Mathf.PI*u)*(1-u)*brightness;
                for(int k=0;k<corePath.Length;k++)
                {
                    float p=Mathf.Max(0,u-.30f*(1-k/(float)(corePath.Length-1)));
                    float curl=Mathf.Sin(p*(4.3f+i*.14f));
                    corePath[k]=origin+height*new Vector3(
                        side*(.46f+.095f*(i/2))*(1-Mathf.Pow(1-p,3)),
                        curl*(.18f+.043f*i)-p*p*(.21f+.04f*i),
                        .045f-p*(.34f+.06f*i));
                }
                Strip(corePath,height*.017f,Amber,fade*.75f);
                Strip(corePath,height*.005f,Gold,fade);
            }
            for(int i=0;i<34;i++)
            {
                float life=(flight-.115f*Hash(i+6)) / (.49f+.22f*Hash(i+13));
                if(life<=0 || life>=1)continue;
                float angle=i*2.39996f;
                var ray=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var direction=new Vector3(ray.x*(.48f+.55f*Hash(i+19)),ray.y*.58f,-.36f-.50f*Hash(i+41));
                float tail=Mathf.Max(0,life-.095f);
                Vector3 tip=origin+height*(Vector3.forward*.035f+direction*(life*(2-life))-Vector3.up*.42f*life*life);
                Vector3 end=origin+height*(Vector3.forward*.035f+direction*(tail*(2-tail))-Vector3.up*.42f*tail*tail);
                var tint=i%5==0?Lilac:Color.Lerp(Amber,Gold,Hash(i+21));
                float light=brightness*(1-life)*(1-life);
                float grain=.42f+.58f*Hash(i+81);
                Line(end,tip,height*.008f*grain,Alpha(tint,light));
                Glow(tip,height*.018f*grain,Alpha(tint,light*.76f));
                Glow(tip,height*.005f*grain,Alpha(Pearl,light));
            }
        }

        void CoronationLights(Vector2 size,float h,float t,float opacity)
        {
            if(opacity<=.004f)return;
            var halo=new Vector3(0,.035f*h,.88f*h);
            float width=Mathf.Min(.43f*size.x,.71f*h);
            for(int side=-1;side<=1;side+=2)
            {
                // A pair of cold spectral flames climbs the sides of the aisle.
                // Their gold cores curl inward towards the king's warm backlight.
                for(int plume=0;plume<3;plume++)
                {
                    float lift=Mathf.SmoothStep(0,1,(t-.085f*plume)/.88f);
                    if(lift<=0)continue;
                    for(int k=0;k<corePath.Length;k++)
                    {
                        float u=k/(float)(corePath.Length-1)*lift;
                        float turn=u*5.3f-t*1.9f+plume*1.7f;
                        float sway=Mathf.Sin(turn)*Mathf.Sin(Mathf.PI*u);
                        corePath[k]=halo+new Vector3(
                            side*(width*(.92f-.31f*u*u)+h*(.093f*sway+.033f*(plume-1))),
                            h*(-.55f+(.97f+.05f*plume)*u),
                            h*(.45f-.34f*u+.072f*Mathf.Cos(turn)));
                    }
                    Color ink=plume==1?Gold:Color.Lerp(Lilac,Amber,.25f);
                    Strip(corePath,h*.046f,ink,opacity*lift*.38f);
                    Strip(corePath,h*.010f,ink,opacity*lift*.74f);
                }
            }
            for(int i=0;i<9;i++)
            {
                // Lights kindle in symmetric pairs up the arch. Once the king
                // reaches his mark the flames settle into points of a coronet.
                float angle=.12f*Mathf.PI+i*.76f*Mathf.PI/8;
                float age=t-.11f*(4-Mathf.Abs(i-4));
                float ignite=Mathf.SmoothStep(0,1,age/.32f);
                if(ignite<=0)continue;
                float draw=Mathf.SmoothStep(0,1,(age-.05f)/.72f);
                Vector3 ray=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                Vector3 seat=halo+new Vector3(ray.x*width,ray.y*.47f*h,0);
                var spark=seat+new Vector3(ray.x*.18f*h*(1-draw),-.62f*h*(1-draw),.97f*h*(1-draw));
                float fire=opacity*ignite;
                float flutter=.88f+.12f*Mathf.Sin(9*t+1.9f*i);
                var crownTip=spark+ray*h*(i%2==0?.125f:.074f)*flutter;
                var flank=new Vector3(-ray.y,ray.x,0)*.035f*h;
                Glow(spark,h*.105f*flutter,Alpha(Amber,.78f*fire));
                Line(spark-flank,crownTip,h*.014f,Alpha(Gold,fire));
                Line(crownTip,spark+flank,h*.011f,Alpha(Pearl,.86f*fire));
                Glow(crownTip,h*.027f,Alpha(Pearl,.91f*fire));
                if(i<8 && draw>.02f)
                    Arc(halo,Vector3.right*width,Vector3.up*.47f*h,1,angle,.76f*Mathf.PI/8*draw,6,h*.008f,Alpha(Gold,.84f*fire*draw));
                for(int k=0;k<3;k++)
                {
                    float u=Mathf.Repeat(age*.90f+k/3f+Hash(i),1);
                    var mote=spark+new Vector3(Mathf.Sin(5*u+i)*.034f,.25f*u,-.11f*u)*h;
                    Glow(mote,h*.016f*(1-u),Alpha(Gold,fire*(1-u)));
                }
            }
        }

        // The crown feeds the storm through the glass. Each warning ring and its
        // descending bolt share the host's committed room-space impact point.
        public void CrownStorm(GateWire w,HuntRound king)
        {
            if(!king.CastingStorm || king.phase!=HuntPhase.Charge)return;
            float age=w.cueTime-king.phaseAt;
            float h=HuntRound.RoyalHeight(w.size);
            float flash=Mathf.Clamp01(w.flash);
            var arch=new Vector3(-.27f*h,.34f*h,.14f*h);
            for(int i=0;i<HuntRound.ThunderCount;i++)
            {
                float elapsed=age-HuntRound.StrikeTime(i);
                if(elapsed<-.8f || elapsed>.42f)continue;
                var mark=king.ThunderMark(w.size,i);
                float side=i%2==0?-1:1;
                var cloud=mark+new Vector3(side*(.12f+.024f*i),.58f+h*.48f,.035f);
                if(elapsed<0)
                {
                    float u=1+elapsed/.8f;
                    Seal(mark,Vector3.up,HuntRound.ThunderRadius*(1.3f-.3f*u),i+.3f*u,Gold,.25f+.66f*u,5);
                    var lip=new Vector3(arch.x*1.1f,arch.y+.015f,-.006f);
                    Line(arch,lip,.002f,Alpha(Lilac,u*.73f));
                    for(int k=0;k<6;k++)
                    {
                        float phase=Mathf.Repeat(u*1.6f+k/6f,1);
                        var spark=Vector3.Lerp(lip,cloud,phase)+Vector3.up*Mathf.Sin(Mathf.PI*phase)*.14f;
                        Glow(spark,.009f*u,Alpha(Lilac,.7f*u));
                    }
                    continue;
                }
                float life=1-elapsed/.42f;
                float energy=life*life*(.46f+.54f*flash);
                Vector3 last=cloud;
                float seed=i*31f+king.attacks*7f;
                for(int j=1;j<=14;j++)
                {
                    float u=j/14f, envelope=Mathf.Sin(Mathf.PI*u);
                    Vector3 tip=Vector3.Lerp(cloud,mark,u)+envelope*new Vector3(
                        (Hash(seed+j)-.5f)*.14f,0,(Hash(seed+j*3)-.5f)*.054f);
                    Line(last,tip,.013f*life,Alpha(Lilac,.55f*energy));
                    Line(last,tip,.0042f*life,Alpha(Ice,energy));Line(last,tip,.0019f*life,Alpha(Pearl,energy));
                    if(j==4 || j==8 || j==11)
                    {
                        var joint=tip+new Vector3(side*.047f,-.019f,-.012f);
                        Line(tip,joint,.0025f*life,Alpha(Ice,energy));
                        Line(joint,joint+new Vector3(side*.023f,-.080f,0),.0014f*life,Alpha(Lilac,energy));
                    }
                    last=tip;
                }
                Arc(mark,Vector3.right,Vector3.forward,.023f+(1-life)*.15f,0,Tau,28,.004f*life,Alpha(Gold,energy));
                Burst(mark,elapsed,i*11,Lilac,.78f+flash*.35f);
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
            // A translucent peripheral hit pulse in the passthrough view. The centre stays clear.
            float strength=(1-k)*(1-k)*Mathf.Clamp01(w.flash)*.82f;
            for(int i=0;i<40;i++)
            {
                float a=i*Tau/40, b=(i+1)*Tau/40;
                var left=x*Mathf.Cos(a)*1.18f+y*Mathf.Sin(a);
                var right=x*Mathf.Cos(b)*1.18f+y*Mathf.Sin(b);
                for(int ring=0;ring<4;ring++)
                {
                    float inner=.11f+ring*.038f+k*.015f, outer=inner+.038f;
                    Quad(centre+left*inner,centre+right*inner,centre+right*outer,centre+left*outer,
                        new Color(.96f,.024f,.085f,strength*(ring+1)*.24f),false);
                }
            }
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
