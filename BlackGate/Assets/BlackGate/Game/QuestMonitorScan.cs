using LivingPartner.Shared;
using UnityEngine;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;

namespace BlackGate
{
    // Single game-display adaptation of Yonder MrRoom: colour ID -> fitted image edges -> metric
    // rectangle -> three independently timed observations -> the common monitor frame.
    sealed class QuestMonitorScan : System.IDisposable
    {
        static readonly int[] Levels={150,255,90};
        readonly Camera head;
        readonly GateBoundary gate;
        readonly QuestLens lens;
        readonly ScreenFinder finder=new ScreenFinder();
        readonly Vector3[][] samples={new Vector3[4],new Vector3[4],new Vector3[4]};
        readonly Vector3[] alternate=new Vector3[4],mean=new Vector3[4];
        int level, count, flipVotes;
        double lastImage=-1;
        float started=-1, ackAt=-1, nextTry, steady;
        bool flipped, flipLocked, sawImage;
        Vector3 lastPosition, lastForward;
        public int Level { get; private set; }
        public string Guide { get; private set; }
        public bool Manual { get; private set; }

        public QuestMonitorScan(GateBoundary gate, Camera head)
        { this.gate=gate; this.head=head; lens=new QuestLens(head); Reset(); }

        public void Reset()
        {
            Manual=false; flipped=false; flipLocked=false; flipVotes=0;
            ResetCapture();
        }

        void ResetCapture()
        {
            Level=0; level=0; count=0; started=-1; ackAt=-1; lastImage=-1; nextTry=0; steady=0; sawImage=false;
            lastPosition=head.transform.position; lastForward=head.transform.forward;
            lens.ReleaseFrames();
        }

        public void Fallback(string reason)
        {
            Debug.Log("KIROWEEN monitor scan: "+reason+" Four-corner fallback ready.");
            Manual=true; ResetCapture(); Guide=reason;
        }

        public bool Tick(bool tracked, GateWire pc)
        {
            if (Manual) return false;
            if (pc==null || !tracked)
            {
                if (Level>0) ResetCapture();
                Guide=pc==null?"Connect the PC game to find its display.":"Waiting for headset tracking.";
                return false;
            }
            if (pc.scanDismissed) { Fallback("PC display scan stopped."); return false; }
            if (!lens.RequestCamera())
            {
                Guide="Allow headset camera access to locate the PC display.";
                if (lens.CameraDenied) Fallback("Headset camera access declined.");
                return false;
            }
            bool needsDepth=pc.scanWidthM<=.05f || pc.scanHeightM<=.05f;
            if (!lens.RequestDepth(needsDepth) && needsDepth)
            {
                Guide="This display has no physical size. Allow spatial data to measure its distance.";
                if(lens.DepthDenied) Fallback("Display dimensions and spatial depth unavailable.");
                return false;
            }
            float now=Time.unscaledTime;
            if (started<0) { started=now; Debug.Log("KIROWEEN monitor scan: requesting physical display marker"); }
            if (now-started>22f) { Fallback("Couldn't locate the screen."); return false; }
            Level=Levels[level];
            Guide="Look at the entire PC screen. Hold your head still.";
            if (pc.scanLevel!=Level)
            { ackAt=-1; count=0; return false; }
            if (ackAt<0) ackAt=now;
            float dt=Mathf.Max(.001f,Time.unscaledDeltaTime);
            float speed=(head.transform.position-lastPosition).magnitude/dt;
            float turning=Vector3.Angle(head.transform.forward,lastForward)/dt;
            lastPosition=head.transform.position; lastForward=head.transform.forward;
            steady=speed<.08f && turning<9 ? steady+dt : 0;
            if (steady<.20f || now-ackAt<.70f || now<nextTry) return false;
            nextTry=now+.15f;
            if (!lens.Read(out var frame))
            {
                nextTry=now+.35f;
                if (!sawImage && now-started>8f) Fallback("Headset camera has no frames.");
                return false;
            }
            if (frame.timestamp==lastImage) return false;
            lastImage=frame.timestamp;
            if (!sawImage) Debug.Log($"KIROWEEN monitor scan: on-device camera {frame.width}x{frame.height}, red marker acknowledged.");
            sawImage=true;
            if (finder.FindQuad(lens.Rgba,frame.width,frame.height,ScreenFinder.Red,out var quad,out _) &&
                Locate(frame,quad,pc,samples[count%3]))
            {
                count++;
                if (count>=3 && Commit(pc)) { ResetCapture(); return true; }
            }
            else
            {
                count=0;
                if (now-ackAt>2.2f) { level=(level+1)%Levels.Length; Level=Levels[level]; ackAt=-1; }
            }
            return false;
        }

        static N3 N(Vector3 p)=>new N3(p.x,p.y,p.z);
        static Vector3 U(N3 p)=>new Vector3(p.X,p.Y,p.Z);
        static N3 Ray(QuestLens.Frame f,N2 px)=>N(f.rotation*U(ScreenFinder.PixelRay(px,f.fx,f.fy,f.cx,f.cy)));

        static bool Solve(QuestLens.Frame f,ScreenFinder.Quad q,bool flip,float width,Vector3[] dst,out float height,out float skew)
        {
            var tl=q.tl; var tr=q.tr; var bl=q.bl; var br=q.br;
            if (flip)
            {
                tl=new N2(q.bl.X,f.height-q.bl.Y); tr=new N2(q.br.X,f.height-q.br.Y);
                bl=new N2(q.tl.X,f.height-q.tl.Y); br=new N2(q.tr.X,f.height-q.tr.Y);
            }
            if (!ScreenFinder.SolveRectangle(N(f.position),Ray(f,tl),Ray(f,tr),Ray(f,br),Ray(f,bl),width,
                out var a,out var b,out var c,out var d,out height,out skew)) return false;
            dst[0]=U(a);dst[1]=U(b);dst[2]=U(d);dst[3]=U(c);
            return true;
        }

        static Vector3 Centre(Vector3[] c)=>(c[0]+c[1]+c[2]+c[3])*.25f;
        bool SolidAt(Vector3 from,Vector3 target)
        {
            var ray=target-from;
            return lens.Depth(from,ray,ray.magnitude+1.5f,out var hit) && Vector3.Distance(target,hit)<.10f;
        }

        bool Locate(QuestLens.Frame f,ScreenFinder.Quad quad,GateWire pc,Vector3[] outCorners)
        {
            bool sized=pc.scanWidthM>.05f && pc.scanHeightM>.05f;
            float width=sized?pc.scanWidthM:.5f;
            if (!Solve(f,quad,flipped,width,outCorners,out var height,out var skew) || Mathf.Abs(skew)>4f) return false;
            var centre=Centre(outCorners);
            if (sized)
            {
                if (Mathf.Abs(height/pc.scanHeightM-1)>.07f) return false;
                if (!flipLocked && Solve(f,quad,!flipped,width,alternate,out _,out _) &&
                    Vector3.Angle(centre-f.position,Centre(alternate)-f.position)>8f)
                {
                    bool current=SolidAt(f.position,centre), other=SolidAt(f.position,Centre(alternate));
                    if (current!=other) flipVotes+=current?1:-1;
                    if (flipVotes<=-2) { flipped=!flipped; flipVotes=1; count=0; return false; }
                    if (flipVotes>=3) flipLocked=true;
                }
            }
            else
            {
                if (pc.scanAspect<=0 || Mathf.Abs(width/height/pc.scanAspect-1)>.07f) return false;
                var ray=centre-f.position;
                if (!lens.Depth(f.position,ray,4f,out var hit)) return false;
                float scale=Vector3.Distance(f.position,hit)/ray.magnitude;
                for (int i=0;i<4;i++) outCorners[i]=f.position+(outCorners[i]-f.position)*scale;
                centre=Centre(outCorners);
            }
            float dist=Vector3.Distance(centre,f.position);
            return dist>=.25f && dist<=3.5f;
        }

        bool Commit(GateWire pc)
        {
            float spread=0;
            for (int i=0;i<4;i++)
            {
                mean[i]=(samples[0][i]+samples[1][i]+samples[2][i])/3f;
                for (int s=0;s<3;s++) spread=Mathf.Max(spread,Vector3.Distance(mean[i],samples[s][i]));
            }
            if (spread>.012f) return false;
            var centre=Centre(mean);
            var right=((mean[1]-mean[0])+(mean[3]-mean[2])).normalized;
            var up=Vector3.ProjectOnPlane((mean[0]-mean[2])+(mean[1]-mean[3]),right).normalized;
            bool sized=pc.scanWidthM>.05f && pc.scanHeightM>.05f;
            float w=sized?pc.scanWidthM:(Vector3.Distance(mean[0],mean[1])+Vector3.Distance(mean[2],mean[3]))*.5f;
            float h=sized?pc.scanHeightM:(Vector3.Distance(mean[0],mean[2])+Vector3.Distance(mean[1],mean[3]))*.5f;
            var x=right*(w*.5f);var y=up*(h*.5f);
            if (!gate.Calibrate(centre-x+y,centre+x+y,centre-x-y,centre+x-y,head.transform.position)) return false;
            Debug.Log($"KIROWEEN monitor scan: confirmed {w:F3}x{h:F3} m from {(sized?"display dimensions":"room depth")}; three camera frames agree within {spread*1000:F1} mm.");
            return true;
        }

        // The roguelike plays in the air. A sensed tabletop can anchor contact FX but never blocks entry.
        // Sample the originally measured desk band at five positions directly in front of the monitor.
        public bool DeskPoint(out Vector3 desk)
        {
            desk=default;
            // After the screen lock, the tabletop probe may ask for spatial data once.
            // Dismissing it simply leaves the provisional desk in use.
            if(!lens.RequestDepth(true))return false;
            var eye=head.transform.position;
            var bottom=gate.frame.TransformPoint(new Vector3(0,-gate.size.y*.5f,0));
            var middle=Vector3.Lerp(eye,bottom,.70f);
            int hits=0;
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            for (int i=-2;i<=2;i++)
            {
                var from=middle+gate.frame.right*(i*.04f); from.y=eye.y;
                if (!lens.Depth(from,Vector3.down,1.6f,out var hit) || hit.y>bottom.y+.01f || hit.y<bottom.y-.55f ||
                    eye.y-hit.y<.15f || eye.y-hit.y>1.2f) continue;
                hits++; desk+=hit; min=Mathf.Min(min,hit.y); max=Mathf.Max(max,hit.y);
            }
            if (hits<3 || max-min>.04f) return false;
            desk=gate.frame.InverseTransformPoint(desk/hits);
            return true;
        }

        public void Dispose() => lens.Dispose();
    }
}
