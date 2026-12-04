// From the repository root: dotnet run --project Tools/MonitorChecks -c Release
// Compiles ScreenFinder, QuestMonitorScan and QuestHandPointer with synthetic device inputs.
namespace BlackGate;

internal static class Checks
{
    static int passed, failed;
    public static void Expect(bool ok,string reason="condition failed")
    {
        if(!ok) throw new InvalidOperationException(reason);
    }
    public static void Reject(bool value) => Expect(!value,"unexpected acceptance");

    static void Run(string name,Action test)
    {
        try { test(); passed++; Console.WriteLine($"PASS {name}"); }
        catch(Exception e) { failed++; Console.Error.WriteLine($"FAIL {name} — {e.Message}"); }
    }

    sealed class Rig : IDisposable
    {
        public readonly GateWire pc=new();
        public readonly GateBoundary boundary=new();
        public readonly QuestMonitorScan scanner;
        public QuestLens lens => QuestLens.Current;
        public Rig()
        {
            UnityEngine.Time.unscaledTime=0;
            scanner=new QuestMonitorScan(boundary,new UnityEngine.Camera());
        }
        public bool Advance(float seconds,bool connected=true,bool ack=true,bool tracked=true)
        {
            float until=UnityEngine.Time.unscaledTime+seconds;
            while(UnityEngine.Time.unscaledTime<until)
            {
                if(ack) pc.scanLevel=scanner.Level;
                bool committed=scanner.Tick(tracked,connected?pc:null);
                UnityEngine.Time.unscaledTime+=UnityEngine.Time.unscaledDeltaTime;
                if(committed) return true;
            }
            return false;
        }
        public void CheckFallback(float seconds)
        {
            Reject(Advance(seconds));
            Expect(scanner.Manual && scanner.Level==0 && boundary.Commits==0,"expected manual fallback with marker off");
        }
        public void Dispose()=>scanner.Dispose();
    }

    static void RunScan(string label,Action<Rig> test) =>
        Run("scan / "+label,()=>{ using var rig=new Rig(); test(rig); });

    static int Main()
    {
        var geometry=new ScreenFinderTests();
        var cases=new (string name,float x,float y,float z,float yaw,float pitch,float roll)[] {
            ("front",0,.02f,.74f,0,0,0), ("tilt",-.10f,.05f,.80f,28,-8,0),
            ("side",.12f,-.03f,.95f,-35,5,6), ("distance",0,0,1.60f,15,0,-9) };
        foreach(var p in cases)
            Run("image / "+p.name,()=>geometry.A_landscape_display_is_located_to_a_few_millimetres(p.x,p.y,p.z,p.yaw,p.pitch,p.roll));
        Run("image / separate portrait and landscape signals",geometry.A_portrait_display_next_to_others_in_other_colours_is_the_one_asked_for);
        Run("image / occluded edge and reflection",geometry.A_cursor_a_reflection_and_a_hand_over_an_edge_do_not_move_the_corners);
        Run("image / cropped marker",geometry.A_display_that_runs_out_of_the_picture_is_not_guessed_at);
        Run("image / washed out and dark patches",geometry.Washed_out_or_dark_pixels_are_not_taken_for_a_colour);

        RunScan("disconnected",r=>{
            Reject(r.Advance(.4f,connected:false)); Expect(r.scanner.Level==0 && r.lens.ReadCount==0);
        });
        RunScan("head tracking lost",r=>{
            Reject(r.Advance(.5f,tracked:false)); Expect(r.scanner.Level==0 && r.lens.ReadCount==0);
        });
        RunScan("physical marker acknowledgment required",r=>{
            Reject(r.Advance(2,ack:false)); Expect(r.scanner.Level>0 && r.lens.ReadCount==0);
        });
        RunScan("three camera frames recover the measured window",r=>{
            Expect(r.Advance(3)); Expect(r.lens.ReadCount==3 && r.boundary.Commits==1 && r.scanner.Level==0);
            Expect(MathF.Abs(r.boundary.frame.position.z-.76f)<.006f,"incorrect optical distance");
            Expect(MathF.Abs(r.boundary.size.x-.56f)<.001f && MathF.Abs(r.boundary.size.y-.315f)<.001f,"incorrect aperture");
        });
        RunScan("repeated camera timestamp",r=>{
            r.lens.RepeatTimestamp=true; Reject(r.Advance(3)); Expect(r.lens.ReadCount>3 && r.boundary.Commits==0);
        });
        RunScan("inconsistent corner positions",r=>{
            r.lens.JitterPose=true; Reject(r.Advance(3)); Expect(r.lens.ReadCount>3 && r.boundary.Commits==0);
        });
        RunScan("missing EDID uses spatial depth",r=>{
            r.pc.scanWidthM=r.pc.scanHeightM=0;
            Expect(r.Advance(3)); Expect(MathF.Abs(r.boundary.frame.position.z-.76f)<.01f);
        });
        RunScan("no dimensions and no spatial depth",r=>{
            r.pc.scanWidthM=r.pc.scanHeightM=0; r.lens.DepthAvailable=false; r.CheckFallback(23);
        });
        RunScan("PC cancellation",r=>{ r.Advance(.1f); r.pc.scanDismissed=true; r.CheckFallback(.2f); });
        RunScan("camera permission denied",r=>{ r.lens.Allowed=false; r.CheckFallback(.2f); });
        RunScan("Horizon camera dialog can remain open before granting",r=>{
            r.lens.CameraDialogOpen=true;
            Reject(r.Advance(35)); Expect(r.scanner.Level==0 && r.lens.ReadCount==0 && !r.scanner.Manual);
            r.lens.CameraDialogOpen=false;
            Expect(r.Advance(3) && r.boundary.Commits==1);
        });
        RunScan("known screen dimensions work without spatial permission",r=>{
            r.lens.DepthAvailable=false;
            Expect(r.Advance(3) && r.boundary.Commits==1 && !r.lens.DepthRequested);
            Reject(r.scanner.DeskPoint(out _));
            Expect(r.lens.DepthRequested && !r.scanner.Manual);
        });
        RunScan("camera returns no images",r=>{ r.lens.FramesAvailable=false; r.CheckFallback(9); });

        HandPointerChecks.Run(Run);
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed==0 ? 0 : 1;
    }
}
