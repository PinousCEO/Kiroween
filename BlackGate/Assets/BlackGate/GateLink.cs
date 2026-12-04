using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using LivingPartner.Shared;
using UnityEngine;

namespace BlackGate {
/// <summary>PC owns the game. Explicit loopback test endpoints and the paired production link share the same packets.</summary>
public sealed class GateLink : IDisposable {
    [Serializable] sealed class Payload { public string json; }
    public const int Port=Proto.DefaultPort;
    const double Timeout=.75;
    const string SavedKey="gate.pc", ManualFile="pc-address.txt", HostTicket="gate.yonder.host", QuestTicket="gate.yonder.quest";
    readonly bool headset;
    readonly string session=Guid.NewGuid().ToString("N");
    readonly YonderSession transport;
    readonly UdpClient udp;
    IPEndPoint peer;
    string otherSession;
    long sequence, accepted=-1;
    int generation;
    double received=-20, next;
    ClockSync clock=new ClockSync();
    public HeadSample head;
    public GateWire wire;
    public bool Fresh => (transport==null || (transport.Connected && transport.Generation==generation)) && Time.realtimeSinceStartupAsDouble-received<Timeout;
    public float Lead => wire==null||!Fresh?0:Mathf.Clamp((float)(clock.ToHost(Time.realtimeSinceStartupAsDouble)-wire.hostTime),0,.15f);
    public int BoundPort => transport!=null ? transport.Port : ((IPEndPoint)udp.Client.LocalEndPoint).Port;
    public int LastPacketSize { get; private set; }
    public string PeerAddress => !Fresh ? null : transport!=null ? transport.Address : peer?.Address.ToString();
    public int RouteCount => transport!=null ? 0 : 1;
    public string PairCode => !headset && transport!=null ? transport.PairCode : "";
    public bool NeedsPairing => transport!=null && transport.NeedsPairing;
    public string TransportStatus => transport?.Status ?? "Local test";
    public void SubmitPairCode(string code) => transport?.SubmitPairCode(code);
    public static string ManualPath => Path.Combine(Application.persistentDataPath,ManualFile);
#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject multicastLock;
    void EnableDiscovery() {
        try {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
            using (var wifi = context.Call<AndroidJavaObject>("getSystemService","wifi")) {
                multicastLock=wifi.Call<AndroidJavaObject>("createMulticastLock","Kiroween discovery");
                multicastLock.Call("setReferenceCounted",false); multicastLock.Call("acquire");
            }
        } catch (AndroidJavaException) { multicastLock?.Dispose(); multicastLock=null; }
    }
#endif
    public GateLink(bool headset,int port=Port,IPAddress address=null) {
        this.headset=headset;
        if(port!=Port || address!=null) {
            if(address!=null && !IPAddress.IsLoopback(address))throw new ArgumentException("Explicit test transport must be loopback.");
            udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,headset?0:port)); udp.Client.Blocking=false;
            if(headset)peer=new IPEndPoint(address??IPAddress.Loopback, port);
            return;
        }
        string ticket=PlayerPrefs.GetString(headset?QuestTicket:HostTicket,"");
        if(!headset && string.IsNullOrEmpty(ticket)) {
            ticket=YonderSession.NewTicket(); PlayerPrefs.SetString(HostTicket,ticket); PlayerPrefs.Save();
        }
        string preferred=PlayerPrefs.GetString(SavedKey,"");
        if(headset)try {
            if(File.Exists(ManualPath))foreach(string line in File.ReadAllLines(ManualPath))
                if(IPAddress.TryParse(line.Trim(),out var ip)){preferred=ip.ToString(); break;}
        }catch(IOException) { }
        transport=new YonderSession(headset,ticket,preferred);
#if UNITY_ANDROID && !UNITY_EDITOR
        if(headset)EnableDiscovery();
#endif
    }

    /// <summary>This machine's IPv4 addresses on networks that are up, for showing to the person who has to type one.</summary>
    public static List<string> LocalAddresses() {
        var list=new List<string>();
        try {
            foreach(var ni in NetworkInterface.GetAllNetworkInterfaces()){
                if(ni.OperationalStatus!=OperationalStatus.Up||ni.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                foreach(var ua in ni.GetIPProperties().UnicastAddresses)
                    if(ua.Address.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(ua.Address)){
                        string a=ua.Address.ToString(); if(!a.StartsWith("169.254.")&&!list.Contains(a))list.Add(a);
                    }
            }
        } catch(Exception){ /* some platforms refuse the query; the caller shows nothing */ }
        return list;
    }

    void Receive(byte[] bytes,IPEndPoint sender,double now) {
        string text=ReadMessage(bytes,headset);
        if(text==null)return;
        var env=Proto.Parse(text);
        if(env==null||env.v!=Proto.Version||env.type!=(headset?"gate.state":"gate.pose"))return;
        if(otherSession!=env.id) {
            if(Fresh)return;
            accepted=-1; clock=new ClockSync();
        }
        if(env.seq<=accepted)return;
        var body=env.Body<Payload>();if(string.IsNullOrEmpty(body?.json))return;
        if(headset) {
            var snapshot=JsonUtility.FromJson<GateWire>(body.json);if(snapshot==null)return;
            wire=snapshot;clock.AddSample(snapshot.echo,snapshot.hostTime,now);
        }else {
            var pose=JsonUtility.FromJson<HeadSample>(body.json);if(pose==null)return;
            head=pose;
        }
        if(!Fresh && transport!=null)Debug.Log("KIROWEEN paired game traffic: "+transport.Status+" ("+transport.Address+")");
        accepted=env.seq;otherSession=env.id;received=now;
        if(sender!=null)peer=sender;
    }

    public void Tick(HeadSample local,GateWire state) {
        double now=Time.realtimeSinceStartupAsDouble;
        try {
            if(transport!=null) {
                if(transport.TakeIdentity(out string ticket,out string address)) {
                    if(ticket!=null)PlayerPrefs.SetString(QuestTicket,ticket);
                    if(address!=null)PlayerPrefs.SetString(SavedKey,address);
                    PlayerPrefs.Save();
                }
                if(!transport.Connected)return;
                int current=transport.Generation;
                if(current!=generation) {
                    generation=current; received=-20; accepted=-1; otherSession=null;
                    head=null; wire=null; clock=new ClockSync();
                }
                var bytes=transport.TakeFrame();if(bytes!=null)Receive(bytes,null,now);
            }else {
                for(int i=0;i<48 && udp.Available>0;i++){
                    var sender=new IPEndPoint(IPAddress.Any,0);
                    var bytes=udp.Receive(ref sender);
                    if(bytes.Length<=8192&&IPAddress.IsLoopback(sender.Address))Receive(bytes,sender,now);
                }
            }
        }catch(SocketException){ }
        catch(ArgumentException){ }
        if(now<next || (headset && local==null) || (!headset && (!Fresh||state==null)))return;
        next=now+1.0/30;
        if(headset)local.sent=now;
        else {state.echo=head.sent;state.hostTime=now;}
        var payload=new Payload{json=JsonUtility.ToJson(headset?(object)local:state)};
        var packet=Encoding.UTF8.GetBytes(Proto.Pack(headset?"gate.pose":"gate.state",payload,session,++sequence,now));
        if(!headset && state.rogue!=null)packet=CompressSnapshot(packet);
        LastPacketSize=packet.Length;
        if(transport!=null)transport.Send(packet);else Send(packet,peer);
    }

    // Wave snapshots repeat many field names, even when only one monster has moved.
    // Compress the whole snapshot independently so the next datagram can recover from loss.
    static byte[] CompressSnapshot(byte[] bytes) {
        using (var output = new MemoryStream()) {
            output.WriteByte(0x47); output.WriteByte(0x52);
            using (var deflate = new DeflateStream(output, System.IO.Compression.CompressionLevel.Fastest, true))
                deflate.Write(bytes, 0, bytes.Length);
            return output.ToArray();
        }
    }
    static string ReadMessage(byte[] bytes, bool acceptsSnapshot) {
        if (bytes.Length < 2 || bytes[0] != 0x47 || bytes[1] != 0x52) return Encoding.UTF8.GetString(bytes);
        if (!acceptsSnapshot) return null;
        try {
            using (var input = new MemoryStream(bytes, 2, bytes.Length - 2))
            using (var stream = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream()) {
                var buffer = new byte[4096];
                int count;
                while ((count = stream.Read(buffer,0,buffer.Length)) > 0) {
                    if (output.Length + count > 32768) return null;
                    output.Write(buffer,0,count);
                }
                return Encoding.UTF8.GetString(output.GetBuffer(),0,(int)output.Length);
            }
        } catch (IOException) { return null; }
          catch (InvalidDataException) { return null; }
    }
    void Send(byte[] packet,IPEndPoint to){
        if(to==null)return;
        try{ udp.Send(packet,packet.Length,to); }
        catch(SocketException){ /* an unreachable route must not stop the others */ }
        catch(ObjectDisposedException){ }
    }

    public void Dispose(){
        transport?.Dispose();udp?.Close();
#if UNITY_ANDROID && !UNITY_EDITOR
        if(multicastLock!=null){try{multicastLock.Call("release");}catch(AndroidJavaException){} multicastLock.Dispose();multicastLock=null;}
#endif
    }
}
}
