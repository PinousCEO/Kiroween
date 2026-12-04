using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // All positions are metres in the measured monitor frame. Sampling a past time
    // also gives us the tail of a ghost without a second simulation on the headset.
    public sealed class GhostPortal
    {
        public const float Opens = 4.8f, Duration = 13.4f;
        public static float Length(bool visitor) => visitor ? 16.25f : Duration;
        public const int Count = 12;
        const int Tail = 14, Drifters = 112, WheelSparks = 320, WakeSize = 9, BurstSize = 16;
        const int Sparks = Drifters + WheelSparks + Count * (WakeSize + BurstSize), Filaments = 14, Knots = 27;
        const int FilamentBase = Count * Tail * 2 + Sparks * 4;
        readonly Transform root, aperture, mouth;
        readonly Transform[,] figures = new Transform[2, Count];
        readonly MeshRenderer[,] skins = new MeshRenderer[2, Count];
        readonly MaterialPropertyBlock shape = new MaterialPropertyBlock();
        static readonly int Pull = Shader.PropertyToID("_Pull"), Bend = Shader.PropertyToID("_Bend");
        readonly Material[] cloth = new Material[3];
        readonly Material vortex, rimLight, dust;
        readonly Mesh body, streams, rim;
        readonly Kit kit;
        readonly bool inside, outside;
        PortalSkeleton visitor;
        HuntEffects combatFx;
        readonly Vector3[] vertices = new Vector3[FilamentBase + Filaments * Knots * 3];
        readonly Color32[] colours = new Color32[FilamentBase + Filaments * Knots * 3];
        static readonly int Clock = Shader.PropertyToID("_CueClock");
        static readonly Color Mist = new Color(.28f, 1f, .83f), Lilac = new Color(.91f, .46f, 1f), Ember = new Color(1f, .76f, .26f);
        static readonly Color Honey = new Color(1f,.68f,.26f), Copper = new Color(1f,.36f,.09f), WhiteGold = new Color(1f,.91f,.69f);
        const float Tau = Mathf.PI * 2;

        public GhostPortal(Kit kit, Transform frame, bool inside, bool outside)
        {
            this.kit = kit; this.inside = inside; this.outside = outside;
            root = Kit.Node(frame, "Spectral intake", Vector3.zero, Realm.ScreenLayer);
            mouth = Kit.Node(root,"Measured portal mouth",Vector3.zero,Realm.ScreenLayer);
            rim = MakeRim();
            rimLight = kit.Own(new Material(kit.Shader("BlackGate/PortalRim")));
            body = MakeShroud();
            streams = MakeStreams();
            for (int i=0;i<cloth.Length;i++)
            {
                cloth[i] = kit.Own(new Material(kit.Shader("BlackGate/Apparition")));
                cloth[i].SetColor("_Accent", i==0 ? new Color(.28f,.92f,.80f) : i==1 ? new Color(.77f,.55f,.96f) : new Color(1,.68f,.39f));
            }
            dust = kit.Own(new Material(cloth[0]));
            dust.SetFloat("_Stream", 1);
            dust.SetFloat("_Cull", 0);
            if (inside)
            {
                vortex = kit.Own(new Material(kit.Shader("BlackGate/Vortex")));
                aperture = kit.Panel(mouth, "Aperture inside the glass", new Vector3(0, 0, .012f),
                    Quaternion.identity, Vector2.one*2.8f, vortex, Realm.ScreenLayer, Realm.ScreenLight);
            }
            for (int side = 0; side < 2; side++)
            {
                if (side == 0 ? !inside : !outside) continue;
                int layer = side == 0 ? Realm.ScreenLayer : Realm.RoomLayer;
                for (int i = 0; i < Count; i++)
                {
                    figures[side, i] = Part("Wisp " + (i + 1), layer, body, cloth[i%cloth.Length]);
                    skins[side,i] = figures[side,i].GetComponent<MeshRenderer>();
                }
                Part("Portal rim",layer,rim,rimLight,mouth);
                Part("Infall trails and cinders", layer, streams, dust);
            }
        }

        Transform Part(string label, int layer, Mesh mesh, Material mat, Transform parent = null)
        {
            var t = Kit.Node(parent ? parent : root, label, Vector3.zero, layer);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.allowOcclusionWhenDynamic = false;
            return t;
        }

        static float Smooth(float lo, float hi, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, x));
        static float CaptureStart(int i) => Opens + .64f + (i * 7 % Count) * .34f;
        static float CaptureStart(GateWire w, int i) => w.hunt == null ? CaptureStart(i) : w.hunt.CaptureTime(i);
        static float Flight(int i) => 2.15f + .12f * (i % 4);
        static Vector3 Idle(GateWire w, int i, float time)
        {
            float seed = i * 2.39996f;
            Vector3 p;
            switch (i % 6)
            {
                case 0: p = new Vector3(-w.size.x * .60f, w.size.y * .55f, -.16f); break;
                case 1: p = new Vector3(w.size.x * .67f, w.desk.y + .20f, -.22f); break;
                case 2: p = Vector3.Lerp(w.watch, w.seat, .22f); p.y = w.seat.y + .18f; break;
                case 3: p = Vector3.Lerp(w.behind, w.seat, .18f); p.y = w.seat.y + .30f; break;
                case 4: p = Vector3.Lerp(w.landing, w.Beside, .44f); p.y = w.seat.y + .12f; break;
                default: p = Vector3.Lerp(w.ceiling, w.watch + Vector3.up, .30f); break;
            }
            float phase = time * (.80f + .05f * (i % 5)) + seed;
            p += new Vector3(.13f * Mathf.Cos(phase), .095f * Mathf.Sin(phase * 1.43f + seed), .085f * Mathf.Sin(phase));
            if (i >= 6) p += new Vector3(.09f * Mathf.Cos(seed), .12f, -.12f);
            p.z = Mathf.Min(p.z, -.09f);
            return p;
        }

        public static Vector3 Position(GateWire w, int i, float time, out float progress)
        {
            float start = CaptureStart(w,i);
            progress = Mathf.Clamp01((time - start) / Flight(i));
            if (progress <= 0) return Idle(w, i, time);
            float seed = i * 2.39996f;
            Vector3 mouth = Throat(w, i);
            // A cubic with a forward tangent at the mouth. The second arc carries the
            // same velocity through the glass before accelerating into the display.
            const float join = .73f;
            if (progress < join)
            {
                float u = progress / join * Smooth(0, .20f, progress), v = 1 - u;
                Vector3 startPoint = Idle(w, i, start);
                Vector3 bend = new Vector3(Mathf.Cos(seed)*.18f, .10f + .06f*Mathf.Sin(seed), 0);
                // Spectres starting behind the seated player arc around a shoulder.
                float rear = Smooth(.05f,.55f,w.seat.z-startPoint.z);
                float shoulder = startPoint.x >= w.seat.x ? 1 : -1;
                bend.x += shoulder * .67f * rear;
                Vector3 control = Vector3.Lerp(startPoint, mouth, .40f) + bend;
                return v*v*v*Idle(w,i,time) + 3*v*v*u*control
                    + 3*v*u*u*(mouth - Vector3.forward*.11f) + u*u*u*mouth;
            }
            float k = (progress - join) / (1 - join);
            return mouth + Vector3.forward * (3*.11f*(1-join)/join*k + .67f*k*k);
        }

        internal static float Radius(Vector2 screen) => Mathf.Min(screen.x,screen.y)*.415f;

        static Vector3 Throat(GateWire w, int i)
        {
            float a = i*2.39996f;
            float radius=Radius(w.size);
            return new Vector3(Mathf.Cos(a)*radius*.27f, Mathf.Sin(a)*radius*.22f, -.065f);
        }

        public static Quaternion Heading(GateWire w, int i, float t, Vector3 p, float u)
        {
            Vector3 gaze = w.eye - p;
            gaze.y = 0;
            Quaternion idle = Quaternion.LookRotation(gaze.sqrMagnitude > .00001f ? gaze : Vector3.back);
            idle *= Quaternion.Euler(5*Mathf.Sin(t*2+i), 9*Mathf.Sin(t+i), 8*Mathf.Sin(t*1.6f+i));
            if (u <= 0) return idle;
            Vector3 velocity = Position(w,i,t+.014f,out _) - Position(w,i,t-.014f,out _);
            Vector3 direction = Throat(w,i) - p;
            Vector3 axis = Vector3.Slerp(direction.normalized, velocity.normalized, Smooth(.09f,.26f,u));
            if (axis.sqrMagnitude < .0001f) axis=Vector3.forward;
            // Carry the crown (+Y) into the stream. Use a fixed twist reference after
            // launch so that a headset moving past a ghost cannot roll its body.
            Vector3 from = w.seat - Idle(w,i,CaptureStart(w,i)); from.y=0;
            Quaternion twist = Quaternion.LookRotation(from.sqrMagnitude > .00001f ? from : Vector3.back);
            Quaternion flying = Quaternion.FromToRotation(Vector3.up,axis.normalized)*twist;
            return Quaternion.Slerp(idle,flying,Smooth(0,.19f,u));
        }

        public static float BodySize(GateWire w, int i, float t, float u) =>
            Mathf.Min(.083f + .012f*(i%3), w.size.y*.32f) * Smooth(i%4*.14f,.85f+i%4*.14f,t) * (1-Smooth(.89f,1,u));

        public void Apply(GateWire w)
        {
            bool visible = w.rogue == null && (w.Is(Cue.GhostPortal) || w.Is(Cue.GhostHunt));
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;
            float t = w.cueTime;
            dust.SetFloat(Clock,t);
            foreach (var material in cloth) material.SetFloat(Clock, t);
            float envelope = Smooth(Opens, Opens + .60f, t) * (1 - Smooth(11.8f, 12.95f, t));
            if (w.hunt != null)
            {
                var h=w.hunt;
                envelope=h.PortalScale(t);
                if (visitor == null) visitor = new PortalSkeleton(kit,root,inside,outside);
                visitor.ApplyHunt(w);
                if (combatFx == null) combatFx = new HuntEffects(kit,root,inside,outside);
                combatFx.Apply(w);
            }
            else if (w.portalVisitor)
            {
                // The lip almost closes. Something on the far side pushes it back open.
                float reopen = Smooth(12.45f,13.30f,t) * (1-Smooth(15.10f,15.96f,t));
                envelope = Mathf.Max(envelope,reopen*.86f);
                if (visitor == null) visitor = new PortalSkeleton(kit,root,inside,outside);
                visitor.Apply(w);
            }
            else if (visitor != null) visitor.Hide();
            if (w.hunt == null) combatFx?.Hide();
            float arrival = 0;
            for (int i=0; i<Count; i++)
            {
                float pass=(t-CaptureStart(w,i))/Flight(i)-.79f;
                arrival=Mathf.Max(arrival,Mathf.Exp(-pass*pass*780));
            }
            mouth.gameObject.SetActive(envelope>.002f);
            mouth.localScale=Vector3.one*(Radius(w.size)*Mathf.Max(.001f,envelope));
            SetLight(rimLight,w,arrival);
            if (aperture) SetLight(vortex,w,arrival);
            for (int i = 0; i < Count; i++)
            {
                Vector3 p = Position(w, i, t, out float u);
                float scale = BodySize(w,i,t,u);
                Quaternion facing = Heading(w,i,t,p,u);
                float pull = Smooth(.07f,.58f,u);
                Vector3 past = Quaternion.Inverse(facing)*(Position(w,i,t-.20f,out _) - p);
                Vector3 bend = Vector3.ClampMagnitude(new Vector3(past.x,0,past.z)/Mathf.Max(.015f,scale),.47f) * pull;
                shape.SetFloat(Pull,pull); shape.SetVector(Bend,bend);
                for (int side = 0; side < 2; side++)
                {
                    var f = figures[side, i]; if (!f) continue;
                    bool on = scale > .0001f && (side == 0 ? p.z > -scale * 2.3f : p.z < scale * 2.3f);
                    if (f.gameObject.activeSelf != on) f.gameObject.SetActive(on);
                    if (!on) continue;
                    f.localPosition = p; f.localRotation = facing;
                    f.localScale = Vector3.one * scale;
                    skins[side,i].SetPropertyBlock(shape);
                }
                Vector3 hem = p + facing*(bend*.78f - Vector3.up*(.58f+.42f*pull))*scale;
                Vector3 last = p;
                for (int j = 0; j < Tail; j++)
                {
                    float a = j / (Tail - 1f);
                    Vector3 history = Position(w, i, t - .48f * a, out _);
                    Vector3 next = history + (hem-p)*(1-a);
                    Vector3 width = Vector3.Cross(w.eye-next,last-next).normalized
                        * Mathf.Min(.026f, w.size.y*.06f)*(1-a)*pull;
                    int n = (i * Tail + j) * 2;
                    vertices[n] = next - width; vertices[n + 1] = next + width;
                    Color col = i%3==0 ? Lilac : i%3==1 ? Mist : Ember;
                    col.a = .76f*(1-a)*pull*(1-Smooth(.95f,1,u));
                    colours[n] = colours[n + 1] = col;
                    last = next;
                }
            }
            for (int i = 0; i < Sparks; i++) Spark(w, i, t, envelope);
            for (int i = 0; i < Filaments; i++) Filament(w, i, t, envelope);
            streams.vertices = vertices; streams.colors32 = colours;
        }

        static void SetLight(Material material, GateWire w, float arrival)
        {
            material.SetFloat(Clock,w.cueTime-Opens);
            material.SetFloat("_Arrival",arrival);
            material.SetFloat("_Intensity",w.intensity);
            material.SetFloat("_Flash",w.flash);
        }

        // A flared sleeve passes through the glass. Both eyes see the depth of the
        // forward lip; only samples behind the calibrated plane reach the PC.
        internal static Mesh MakeRim()
        {
            const int steps=128, rows=12;
            var points=new Vector3[(steps+1)*(rows+1)];
            var uv=new Vector2[points.Length];
            var triangles=new List<int>(steps*rows*6);
            for (int i=0;i<=steps;i++)
            {
                float u=i/(float)steps, angle=u*Tau;
                var radial=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                for (int j=0;j<=rows;j++)
                {
                    float v=j/(float)rows;
                    float r=Mathf.Lerp(.82f,1.20f,v);
                    int n=i*(rows+1)+j;
                    points[n]=new Vector3(radial.x*r,radial.y*r,.22f-.50f*v);
                    uv[n]=new Vector2(u,v);
                    if(i==steps || j==rows)continue;
                    int other=n+rows+1;
                    triangles.AddRange(new[]{n,other,n+1,n+1,other,other+1});
                }
            }
            var mesh=new Mesh{name="Portal lip across glass",vertices=points,uv=uv};
            mesh.SetTriangles(triangles,0);
            return mesh;
        }

        // Short packets of vapour move towards the glass at increasing speed.
        // Their depth is in metres, hence a sideways step reveals parallax.
        void Filament(GateWire w,int id,float time,float envelope)
        {
            float clock=time-Opens;
            float length=.14f+.021f*(id%5);
            float lead=Mathf.Repeat(clock*(.40f+.021f*(id%7))+id*.618034f,1)*(1+length);
            float radius=Radius(w.size);
            float reach=Mathf.Clamp(-w.seat.z*.77f,.16f,.90f);
            Color hue=id%5==0 ? WhiteGold : id%3==0 ? Copper : Honey;
            for(int j=0;j<Knots;j++)
            {
                float u=j/(Knots-1f), phase=lead-length*(1-u);
                float f=Mathf.Clamp01(phase), k=f*(.28f+.72f*f);
                float a=id*2.39996f+3.1f*k+.35f*k*k;
                float rho=radius*(.18f+(2.3f+.21f*(id%4))*(1-k));
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 tangent=new Vector3(-radial.y,radial.x,0);
                float z=Mathf.Lerp(-reach*(.48f+.10f*(id%6)),radius*.43f,k);
                Vector3 point=radial*rho+Vector3.forward*z;
                Vector3 velocity=tangent*(rho*(3.1f+.7f*k))-radial*(radius*(2.3f+.21f*(id%4)))+
                    Vector3.forward*(radius*.43f+reach*(.48f+.10f*(id%6)));
                float taper=Mathf.Sin(u*Mathf.PI);
                float fade=Smooth(0,.14f,phase)*(1-Smooth(.86f,1,phase))*envelope;
                float eyeDistance=(w.eye-point).sqrMagnitude;
                fade*=Smooth(.0144f,.0625f,eyeDistance);
                Vector3 width=Vector3.Cross(velocity,w.eye-point).normalized*(radius*(.014f+.004f*(id%4))*taper);
                int n=FilamentBase+(id*Knots+j)*3;
                vertices[n]=point-width; vertices[n+1]=point; vertices[n+2]=point+width;
                hue.a=0; colours[n]=colours[n+2]=hue;
                hue.a=fade*taper*(.23f+.33f*Mathf.Clamp01(w.intensity)); colours[n+1]=hue;
            }
        }

        void Spark(GateWire w,int i,float time,float envelope)
        {
            int n=Count*Tail*2+i*4;
            if(envelope<=.001f) { HideSpark(n); return; }
            float radius=Radius(w.size), clock=time-Opens;
            float seed=i*2.39996f;
            Vector3 point,velocity;
            float alpha, width, streak;
            Color color;
            if (i<Drifters)
            {
                float age=Mathf.Repeat(clock*(.38f+.017f*(i%13))+i*.618034f,1);
                float k=age*(.20f+.80f*age), a=seed+2.1f*k;
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 tangent=new Vector3(-radial.y,radial.x,0);
                float reach=Mathf.Clamp(-w.seat.z*(.42f+.045f*(i%7)),.14f,.87f);
                float outer=radius*(2.2f+.17f*(i%7)), rho=Mathf.Lerp(outer,.08f*radius,k);
                point=radial*rho+Vector3.forward*Mathf.Lerp(-reach,radius*.54f,k);
                velocity=2.1f*rho*tangent-(outer-.08f*radius)*radial+Vector3.forward*(reach+.54f*radius);
                if(i%4==0)
                {
                    // Dust skims the measured desk, lifts, and converges with the
                    // other currents. No desk or surface is drawn on passthrough.
                    Vector3 source=w.desk+new Vector3(.067f*Mathf.Cos(seed),.012f,.053f*Mathf.Sin(seed));
                    Vector3 lift=source+Vector3.up*.13f;
                    Vector3 lip=radius*(.65f*radial+Vector3.back*.74f);
                    Vector3 end=Vector3.forward*(radius*.45f);
                    float q=1-k;
                    point=q*q*q*source+3*q*q*k*lift+3*q*k*k*lip+k*k*k*end;
                    velocity=q*q*(lift-source)+2*q*k*(lip-lift)+k*k*(end-lip);
                }
                width=radius*(.007f+.002f*(i%4));
                streak=width*(2+5*k);
                alpha=Mathf.Sin(age*Mathf.PI)*.83f;
                color=i%3==0 ? WhiteGold : Honey;
            }
            else if(i<Drifters+WheelSparks)
            {
                // Birth on the circumference, a short tangent flight, then falloff.
                float frequency=1.05f+.081f*(i%11);
                float cycle=clock*frequency+i*.618034f;
                float age=Mathf.Repeat(cycle,1);
                float angle=seed+.89f*Mathf.Floor(cycle)/frequency;
                Vector3 radial=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                Vector3 tangent=new Vector3(-radial.y,radial.x,0);
                float kick=(.12f+.027f*(i%13)), spin=(.22f+.063f*(i%12));
                Vector3 impulse=radial*kick+tangent*spin+Vector3.back*(.15f+.062f*(i%9));
                Vector3 fall=Vector3.down*(.12f+.035f*(i%8));
                point=radius*envelope*(radial+age*impulse+age*age*fall);
                velocity=impulse+2*age*fall;
                width=radius*(.006f+.0022f*(i%4))*(1-.55f*age);
                streak=width*(2.4f+4.3f*(1-age));
                alpha=Smooth(0,.07f,age)*(1-Smooth(.40f,1,age));
                color=Color.Lerp(WhiteGold,Copper,age);
            }
            else if(i<Drifters+WheelSparks+Count*WakeSize)
            {
                // Each ghost sheds a short wake where its own hem passed.
                int slot=i-Drifters-WheelSparks, ghost=slot/WakeSize;
                float age=Mathf.Repeat(time*1.8f+slot*.618034f,1);
                float trailTime=time-.085f-age*.43f;
                Vector3 past=Position(w,ghost,trailTime,out float u);
                if(u<.04f || u>.98f) { HideSpark(n); return; }
                Vector3 ahead=Position(w,ghost,trailTime+.023f,out _);
                velocity=(ahead-past).normalized;
                Vector3 cross=Vector3.Cross(velocity,Vector3.up);
                if(cross.sqrMagnitude<.0001f) cross=Vector3.Cross(velocity,Vector3.right);
                cross.Normalize();
                Vector3 normal=Vector3.Cross(cross,velocity);
                float angle=seed+age*2.6f, scale=BodySize(w,ghost,trailTime,u);
                point=past-velocity*(scale*.69f)+(Mathf.Cos(angle)*cross+Mathf.Sin(angle)*normal)*scale*(.21f+.31f*age);
                width=radius*(.009f+.002f*(slot%3)); streak=width*(2+2*u);
                alpha=Mathf.Sin(age*Mathf.PI)*Smooth(.04f,.22f,u)*(1-Smooth(.90f,.98f,u));
                color=Color.Lerp(WhiteGold,Honey,age);
            }
            else
            {
                int slot=i-Drifters-WheelSparks-Count*WakeSize, ghost=slot/BurstSize, ember=slot%BurstSize;
                float age=(time-CaptureStart(w,ghost)-Flight(ghost)*.79f)/.50f;
                if(age<0 || age>=1) { HideSpark(n); return; }
                float a=ember*Tau/BurstSize+ghost*2.4f+.55f*age;
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 tangent=new Vector3(-radial.y,radial.x,0);
                float fan=Mathf.Sin(age*Mathf.PI), sweep=Mathf.Cos(age*Mathf.PI)*Mathf.PI;
                Vector3 hub=Throat(w,ghost); hub.z=0;
                point=hub+radius*(radial*(.35f+.85f*fan)+Vector3.forward*(-.63f*fan+.20f*age));
                velocity=.55f*tangent*(.35f+.85f*fan)+radial*(.85f*sweep)+Vector3.forward*(-.63f*sweep+.2f);
                width=radius*(.009f+.003f*(ember%3)); streak=width*(3+2*fan);
                alpha=fan*(.57f+.29f*Mathf.Clamp01(w.flash));
                color=Color.Lerp(WhiteGold,Honey,age);
            }
            Vector3 sight=w.eye-point;
            Vector3 side=Vector3.Cross(velocity,sight).normalized;
            Vector3 along=Vector3.Cross(sight,side).normalized*streak;
            side*=width;
            vertices[n]=point-along-side; vertices[n+1]=point+along-side;
            vertices[n+2]=point+along+side; vertices[n+3]=point-along+side;
            color.a=alpha*envelope*Smooth(.0064f,.0324f,sight.sqrMagnitude)*Mathf.Lerp(.56f,1,Mathf.Clamp01(w.intensity));
            for(int j=0;j<4;j++) colours[n+j]=color;
        }

        void HideSpark(int n)
        {
            for(int j=0;j<4;j++) colours[n+j]=new Color32(0,0,0,0);
        }

        Mesh MakeStreams()
        {
            var indices = new List<int>();
            void Quad(int a, int b, int c, int d) { indices.AddRange(new[] { a, b, c, a, c, d }); }
            for (int i = 0; i < Count; i++)
                for (int j = 0; j < Tail - 1; j++)
                { int n = (i * Tail + j) * 2; Quad(n, n + 1, n + 3, n + 2); }
            for (int i = 0; i < Sparks; i++)
            { int n = Count * Tail * 2 + i * 4; Quad(n, n + 1, n + 2, n + 3); }
            for (int i = 0; i < Filaments; i++)
                for (int j = 0; j < Knots - 1; j++)
                { int n = FilamentBase + (i * Knots + j) * 3; Quad(n,n+1,n+4,n+3); Quad(n+1,n+2,n+5,n+4); }
            var mesh = new Mesh { name = "Spectral ribbons and cinders" };
            var uv = new Vector2[vertices.Length];
            for(int i=0;i<Count*Tail;i++) { uv[2*i]=new Vector2(0,2); uv[2*i+1]=new Vector2(1,2); }
            for(int i=0;i<Sparks;i++)
            {
                int n=Count*Tail*2+i*4;
                uv[n]=Vector2.zero; uv[n+1]=Vector2.right; uv[n+2]=Vector2.one; uv[n+3]=Vector2.up;
            }
            for(int i=0;i<Filaments;i++) for(int j=0;j<Knots;j++)
            {
                int n=FilamentBase+(i*Knots+j)*3;
                float u=j/(Knots-1f)+i*1.37f;
                uv[n]=new Vector2(u,4); uv[n+1]=new Vector2(u,4.5f); uv[n+2]=new Vector2(u,5);
            }
            mesh.MarkDynamic(); mesh.vertices = vertices; mesh.uv=uv; mesh.colors32 = colours; mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 24);
            return mesh;
        }

        // A round porcelain-like head flows into a fluted, scalloped veil. UV 0.5
        // faces local +Z; a closed crown keeps the silhouette from any angle.
        internal static Mesh MakeShroud()
        {
            const int slices = 36, rows = 17;
            var points = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= rows; j++)
            {
                float h = j / (float)rows;
                float cap = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Max(0, (h - .53f) / .47f), 2)));
                float hem = Mathf.Pow(1 - h, 2.3f);
                for (int i = 0; i <= slices; i++)
                {
                    float x = i / (float)slices, a = (x - .5f) * Tau;
                    float fold = 1 + hem * (.25f * Mathf.Cos(5 * a + .4f) + .13f * Mathf.Sin(3 * a));
                    float radius = (.48f + .20f * hem) * cap * fold;
                    points.Add(new Vector3(Mathf.Sin(a) * radius + hem * .15f,
                        h * 1.45f - .65f + .20f * hem * Mathf.Cos(5 * a + .4f), Mathf.Cos(a) * radius * .83f - .28f * hem));
                    uv.Add(new Vector2(x, h));
                    if (i == slices || j == rows) continue;
                    int n = j * (slices + 1) + i;
                    tris.AddRange(new[] { n, n + 1, n + slices + 1, n + 1, n + slices + 2, n + slices + 1 });
                }
            }
            var mesh = new Mesh { name = "Apparition shroud" };
            mesh.SetVertices(points); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            if (body) Object.Destroy(body);
            if (streams) Object.Destroy(streams);
            if (rim) Object.Destroy(rim);
            visitor?.Dispose(); combatFx?.Dispose();
        }
    }
}
