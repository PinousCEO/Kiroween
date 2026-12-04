using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using LivingPartner.Shared;
using UnityEngine;

namespace BlackGate {
[Serializable] public class HeadSample {
    public Vector3 eye, forward, desk, behind, ceiling, landing, seat;
    public Vector2 size;
    public bool tracked;
    public double sent;
}
[Serializable] public class GateWire {
    public double echo, hostTime;
    public float elapsed, intensity, volume;
    public int entity, cue, version, glyph, roomMask, restoredMask;
    public bool paused, cracked, scar, observed;
    public float lean;
    public Vector3 eye, target, behind, desk, landing;
}
public sealed class GateLink : IDisposable {
    [Serializable] sealed class Payload { public string json; }
    const int Port=47631;
    const double Timeout=.75;
    readonly bool headset;
    readonly IPEndPoint discovery;
    readonly string session=Guid.NewGuid().ToString("N");
    readonly UdpClient udp;
    IPEndPoint peer;
    string otherSession;
    long sequence, accepted=-1;
    double received=-20, next;
    ClockSync clock=new ClockSync();
    public HeadSample head;
    public GateWire wire;
    public bool Fresh => Time.realtimeSinceStartupAsDouble-received<Timeout;
    public float DisplayTime => wire==null?0:wire.elapsed+(wire.paused||!Fresh?0:Mathf.Clamp((float)(clock.ToHost(Time.realtimeSinceStartupAsDouble)-wire.hostTime),0,.15f));
    public int BoundPort=>((IPEndPoint)udp.Client.LocalEndPoint).Port;
    public GateLink(bool headset,int port=Port,IPAddress address=null) {
        this.headset=headset;
        discovery=new IPEndPoint(address??IPAddress.Broadcast,port);
        udp=new UdpClient(headset?0:port){EnableBroadcast=true};
        udp.Client.Blocking=false;
    }
    public void Tick(HeadSample local, GateWire state) {
        double now=Time.realtimeSinceStartupAsDouble;
        try {
            for(int i=0;i<48 && udp.Available>0;i++){
                var sender=new IPEndPoint(IPAddress.Any,0);
                var bytes=udp.Receive(ref sender);
                if(bytes.Length>8192)continue;
                var env=Proto.Parse(Encoding.UTF8.GetString(bytes));
                if(env==null||env.v!=Proto.Version||env.type!=(headset?"gate.state":"gate.pose"))continue;
                if(otherSession!=env.id){
                    if(Fresh)continue;
                    accepted=-1; clock=new ClockSync();
                }
                if(env.seq<=accepted)continue;
                var body=env.Body<Payload>();if(string.IsNullOrEmpty(body?.json))continue;
                if(headset){
                    var s=JsonUtility.FromJson<GateWire>(body.json); if(s==null)continue;
                    wire=s;clock.AddSample(s.echo,s.hostTime,now);
                }else{
                    var h=JsonUtility.FromJson<HeadSample>(body.json); if(h==null)continue;
                    head=h;
                }
                accepted=env.seq;otherSession=env.id;received=now;peer=sender;
            }
            if(now<next)return;
            next=now+1.0/30;
            if(!headset && (!Fresh||state==null))return;
            if(headset)local.sent=now;
            else {state.echo=head.sent;state.hostTime=now;}
            var payload=new Payload{json=JsonUtility.ToJson(headset?(object)local:state)};
            var packet=Encoding.UTF8.GetBytes(Proto.Pack(headset?"gate.pose":"gate.state",payload,session,++sequence,now));
            var endpoint=headset&&!Fresh?discovery:peer;
            if(endpoint!=null)udp.Send(packet,packet.Length,endpoint);
        }catch(SocketException){ /* Keep the last snapshot until a fresh peer report. */ }
        catch(ArgumentException){ /* Discard malformed JSON without advancing the sequence. */ }
    }
    public void Dispose(){udp.Close();}
}
}
