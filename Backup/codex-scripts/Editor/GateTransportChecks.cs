using System;
using System.Net;
using System.Threading;
using UnityEngine;
using UnityEditor;
namespace BlackGate {
public static class GateTransportChecks {
    static void Check(bool value,string error){if(!value)throw new InvalidOperationException(error);}
    [MenuItem("Black Gate/Check snapshot recovery")]
    public static void Run(){
        using(var pc=new GateLink(false,0))
        using(var mr=new GateLink(true,pc.BoundPort,IPAddress.Loopback)){
            var head=new HeadSample{tracked=true,eye=new Vector3(.04f,.1f,-.6f),forward=Vector3.forward,size=new Vector2(.56f,.315f)};
            var w=new GateWire{entity=1,cue=(int)Cue.Exit,elapsed=1.4f,version=8};
            for(int j=0;j<4;j++){mr.Tick(head,null);pc.Tick(null,w);Thread.Sleep(40);}
            Check(pc.Fresh&&mr.Fresh&&pc.head.eye==head.eye&&mr.wire.version==8,"Loopback pose/snapshot failed");
            Thread.Sleep(820);Check(!pc.Fresh&&!mr.Fresh,"Stale input accepted");
            w.cue=(int)Cue.Still;w.version=9;w.roomMask=2;w.glyph=13;
            for(int j=0;j<3;j++){mr.Tick(head,null);pc.Tick(null,w);Thread.Sleep(40);}
            Check(mr.Fresh&&mr.wire.version==9&&mr.wire.roomMask==2&&mr.wire.cue==0,"Reconnect replayed an old crossing");
        }
        var s=new Session();s.Verify(1);Check(s.cells[1].entityLocation==Place.Prison,"Verification escaped");
        s.Cross(1);int revision=s.version;s.Cross(1);Check(s.version==revision,"Duplicate crossing");
        s.Arrive(1);var restored=JsonUtility.FromJson<Session>(JsonUtility.ToJson(s));Check(restored.cells[1].entityLocation==Place.Room && restored.cells[1].displayedStatus=="VERIFIED","Snapshot conflated states");
        Debug.Log("BLACK GATE loopback, stale tracking, recovery, duplicate crossing and state persistence passed");
    }
}
}