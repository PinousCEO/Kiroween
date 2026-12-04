// Unity value operations and device boundary used by the production scanner and hand pointer.
// Frames are generated in memory. A fresh QuestLens instance belongs to each test.
using Engine = UnityEngine;
using N = System.Numerics;

namespace UnityEngine
{
    internal struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x=x; this.y=y; this.z=z; }
        public static implicit operator N.Vector3(Vector3 v) => new(v.x,v.y,v.z);
        public static implicit operator Vector3(N.Vector3 v) => new(v.X,v.Y,v.Z);
        public float magnitude => ((N.Vector3)this).Length();
        public float sqrMagnitude => ((N.Vector3)this).LengthSquared();
        public Vector3 normalized => magnitude>0 ? N.Vector3.Normalize(this) : default;
        public static Vector3 operator +(Vector3 a,Vector3 b) => (N.Vector3)a+(N.Vector3)b;
        public static Vector3 operator -(Vector3 a,Vector3 b) => (N.Vector3)a-(N.Vector3)b;
        public static Vector3 operator *(Vector3 a,float n) => (N.Vector3)a*n;
        public static Vector3 operator /(Vector3 a,float n) => (N.Vector3)a/n;
        public static float Distance(Vector3 a,Vector3 b) => N.Vector3.Distance(a,b);
        public static float Angle(Vector3 a,Vector3 b) =>
            MathF.Acos(Math.Clamp(N.Vector3.Dot(a.normalized,b.normalized),-1f,1f))*180f/MathF.PI;
        public static Vector3 ProjectOnPlane(Vector3 a,Vector3 normal) => a-normal*N.Vector3.Dot(a,normal);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t) => N.Vector3.Lerp(a,b,t);
        public static Vector3 down => -N.Vector3.UnitY;
        public static Vector3 forward => N.Vector3.UnitZ;
    }

    internal readonly record struct Vector2(float x,float y);
    internal readonly record struct Quaternion(N.Quaternion value)
    {
        public static float Dot(Quaternion a,Quaternion b)=>N.Quaternion.Dot(a.value,b.value);
        public static Vector3 operator *(Quaternion q,Vector3 v) => N.Vector3.Transform(v,q.value);
    }
    internal struct Pose { public Vector3 position; }
    internal class Transform
    {
        public Vector3 position;
        public Vector3 forward = N.Vector3.UnitZ, right = N.Vector3.UnitX, up = N.Vector3.UnitY;
        public Vector3 TransformDirection(Vector3 v)=>v;
        public Vector3 TransformPoint(Vector3 v) => v+position;
        public Vector3 InverseTransformPoint(Vector3 v) => v-position;
    }
    internal sealed class Camera { public readonly Transform transform=new(); }
    internal static class Time { public static float unscaledTime; public const float unscaledDeltaTime=1/60f; }
    internal static class Debug { public static void Log(string value) { } }
    internal static class Mathf
    {
        public static float Min(float a,float b) => MathF.Min(a,b);
        public static float Max(float a,float b) => MathF.Max(a,b);
        public static float Abs(float a) => MathF.Abs(a);
    }
}

namespace BlackGate
{
    internal sealed class GateWire
    {
        public float scanWidthM=.56f, scanHeightM=.315f, scanAspect=16f/9;
        public int scanLevel;
        public bool scanDismissed;
    }

    // Records what the scanner commits. GateBoundary projection is exercised in Unity's GateBuild.Checks().
    internal sealed class GateBoundary
    {
        public readonly Engine.Transform frame=new();
        public Engine.Vector2 size;
        public int Commits;
        public bool Calibrate(Engine.Vector3 tl,Engine.Vector3 tr,Engine.Vector3 bl,Engine.Vector3 br,Engine.Vector3 eye)
        {
            frame.position=(tl+tr+bl+br)*.25f;
            size=new(Engine.Vector3.Distance(tl,tr),Engine.Vector3.Distance(tl,bl));
            Commits++;
            return true;
        }
    }

    internal sealed class QuestLens : IDisposable
    {
        internal struct Frame
        {
            public int width,height;
            public float fx,fy,cx,cy;
            public double timestamp;
            public Engine.Vector3 position;
            public Engine.Quaternion rotation;
        }
        const int Width=640, Height=480;
        const float Focal=430, Distance=.76f;
        internal static QuestLens Current { get; private set; }
        internal bool Allowed=true, CameraDialogOpen, FramesAvailable=true, DepthAvailable=true, RepeatTimestamp, JitterPose;
        public int ReadCount { get; private set; }
        public bool DepthRequested { get; private set; }
        public byte[] Rgba { get; private set; }
        public bool CameraDenied => !CameraDialogOpen && !Allowed;
        public bool DepthDenied => !DepthAvailable;
        public QuestLens(Engine.Camera _) { Current=this; }
        public bool RequestCamera() => Allowed && !CameraDialogOpen;
        public bool RequestDepth(bool promptIfMissing=false)
        {
            if(promptIfMissing && !DepthAvailable)DepthRequested=true;
            return DepthAvailable;
        }
        public void Dispose() => ReleaseFrames();
        public void ReleaseFrames() { Rgba=null; }

        public bool Read(out Frame frame)
        {
            frame=new Frame { width=Width,height=Height,fx=Focal,fy=Focal,cx=Width/2,cy=Height/2,
                timestamp=RepeatTimestamp?1:Engine.Time.unscaledTime, rotation=new(N.Quaternion.Identity),
                position=new Engine.Vector3(JitterPose ? .057f*(ReadCount%2) : 0,0,0) };
            ReadCount++;
            if(!FramesAvailable) return false;
            if(Rgba!=null) return true;
            Rgba=new byte[Width*Height*4];
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++)
            {
                float px=(x+.5f-Width/2)*Distance/Focal, py=(y+.5f-Height/2)*Distance/Focal;
                bool marker=MathF.Abs(px)<.28f && MathF.Abs(py)<.1575f;
                int i=4*(y*Width+x);
                Rgba[i]=(byte)(marker?150:32);
                Rgba[i+1]=Rgba[i+2]=(byte)(marker?3:32);
                Rgba[i+3]=255;
            }
            return true;
        }

        public bool Depth(Engine.Vector3 origin,Engine.Vector3 direction,float maxDistance,out Engine.Vector3 point)
        {
            var d=direction.normalized;
            float meters=d.z>.1f ? (Distance-origin.z)/d.z : d.y<-.1f ? (-.23f-origin.y)/d.y : float.PositiveInfinity;
            point=origin+d*meters;
            return DepthAvailable && meters>=0 && meters<=maxDistance;
        }
    }
}
