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
/// <summary>
/// The LAN link between the PC (authority) and the headset. The headset looks for the PC; the PC only ever answers
/// the address a headset report came from, so it also works when the headset sits behind a Wi-Fi router's NAT.
/// The headset tries, in parallel, every route it has: the limited broadcast, the directed broadcast of each of its
/// own networks, the PC it last linked with, and an address written by hand into pc-address.txt.
/// </summary>
public sealed class GateLink : IDisposable {
    [Serializable] sealed class Payload { public string json; }
    public const int Port=47631;
    const double Timeout=.75;
    const string SavedKey="gate.pc", ManualFile="pc-address.txt";
    readonly bool headset, rememberPeer;
    readonly int port;
    readonly List<IPEndPoint> routes=new List<IPEndPoint>();
    readonly string session=Guid.NewGuid().ToString("N");
    readonly UdpClient udp;
    IPEndPoint peer;
    string otherSession;
    long sequence, accepted=-1;
    double received=-20, next, nextSearch, nextRoutes;
    ClockSync clock=new ClockSync();
    public HeadSample head;
    public GateWire wire;
    public bool Fresh => Time.realtimeSinceStartupAsDouble-received<Timeout;
    /// <summary>Seconds the newest snapshot is behind the PC clock right now, from the NTP-style offset estimate.</summary>
    public float Lead => wire==null||!Fresh?0:Mathf.Clamp((float)(clock.ToHost(Time.realtimeSinceStartupAsDouble)-wire.hostTime),0,.15f);
    public int BoundPort=>((IPEndPoint)udp.Client.LocalEndPoint).Port;
    public int LastPacketSize { get; private set; }
    public string PeerAddress => peer!=null&&Fresh?peer.Address.ToString():null;
    public int RouteCount => routes.Count;
    public static string ManualPath => Path.Combine(Application.persistentDataPath,ManualFile);

    public GateLink(bool headset,int port=Port,IPAddress address=null) {
        this.headset=headset; this.port=port; rememberPeer=headset && address==null;
        if(address!=null)routes.Add(new IPEndPoint(address,port));
        else if(headset)FindRoutes();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try { udp=new UdpClient(headset?0:port); }
        catch(SocketException e) when(!headset && port==Port && e.SocketErrorCode==SocketError.AddressAlreadyInUse) {
            // Windows can retain a quitting player's wildcard endpoint after its game
            // thread has gone. The headset can still discover a NIC on the same port.
            foreach(string ip in LocalAddresses()){
                try { udp=new UdpClient(new IPEndPoint(IPAddress.Parse(ip),port)); }
                catch(SocketException busy) when(busy.SocketErrorCode==SocketError.AddressAlreadyInUse ||
                    busy.SocketErrorCode==SocketError.AccessDenied || busy.SocketErrorCode==SocketError.AddressNotAvailable){continue;}
                Debug.Log("BLACK GATE: listening on "+udp.Client.LocalEndPoint);
                break;
            }
            if(udp==null)throw;
        }
#else
        udp=new UdpClient(headset?0:port);
#endif
        udp.EnableBroadcast=true;
        udp.Client.Blocking=false;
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

    void Add(IPAddress a){ if(a==null)return; foreach(var r in routes)if(r.Address.Equals(a))return; routes.Add(new IPEndPoint(a,port)); }

    void FindRoutes() {
        routes.Clear();
        Add(IPAddress.Broadcast);
        try {
            foreach(var ni in NetworkInterface.GetAllNetworkInterfaces()){
                if(ni.OperationalStatus!=OperationalStatus.Up||ni.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                foreach(var ua in ni.GetIPProperties().UnicastAddresses){
                    if(ua.Address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(ua.Address))continue;
                    byte[] ip=ua.Address.GetAddressBytes(), mask=null;
                    try{ mask=ua.IPv4Mask?.GetAddressBytes(); }catch(Exception){ }
                    if(mask==null||mask.Length!=4||(mask[0]|mask[1]|mask[2]|mask[3])==0)mask=new byte[]{255,255,255,0};   // not reported on every device: assume a home /24
                    var b=new byte[4]; for(int i=0;i<4;i++)b[i]=(byte)(ip[i]|~mask[i]);
                    Add(new IPAddress(b));
                }
            }
        } catch(Exception){ /* the limited broadcast and the saved address remain */ }
        if(IPAddress.TryParse(PlayerPrefs.GetString(SavedKey,""),out var saved))Add(saved);
        try {
            if(File.Exists(ManualPath))
                foreach(string line in File.ReadAllLines(ManualPath)) if(IPAddress.TryParse(line.Trim(),out var manual))Add(manual);
        } catch(Exception){ }
    }

    public void Tick(HeadSample local, GateWire state) {
        double now=Time.realtimeSinceStartupAsDouble;
        try {
            for(int i=0;i<48 && udp.Available>0;i++){
                var sender=new IPEndPoint(IPAddress.Any,0);
                var bytes=udp.Receive(ref sender);
                if(bytes.Length>8192)continue;
                string text = ReadMessage(bytes, headset);
                if (text == null) continue;
                var env=Proto.Parse(text);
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
                    // remember the PC that answered: next time it is asked directly as well
                    string a=sender.Address.ToString();
                    if(rememberPeer && PlayerPrefs.GetString(SavedKey,"")!=a){ PlayerPrefs.SetString(SavedKey,a); PlayerPrefs.Save(); }
                }else{
                    var h=JsonUtility.FromJson<HeadSample>(body.json); if(h==null)continue;
                    head=h;
                }
                accepted=env.seq;otherSession=env.id;received=now;peer=sender;
            }
        }catch(SocketException){ /* Keep the last snapshot until a fresh peer report. */ }
        catch(ArgumentException){ /* Discard malformed JSON without advancing the sequence. */ }
        if(now<next)return;
        next=now+1.0/30;
        if(!headset && (!Fresh||state==null))return;
        if(headset)local.sent=now;
        else {state.echo=head.sent;state.hostTime=now;}
        var payload=new Payload{json=JsonUtility.ToJson(headset?(object)local:state)};
        var packet=Encoding.UTF8.GetBytes(Proto.Pack(headset?"gate.pose":"gate.state",payload,session,++sequence,now));
        if (!headset && state.rogue != null) packet = CompressSnapshot(packet);
        LastPacketSize = packet.Length;
        if(!headset||Fresh){ Send(packet,peer); return; }
        // searching: every route, five times a second; networks come and go, so the list is rebuilt now and then
        if(now<nextSearch)return;
        nextSearch=now+0.2;
        if(now>nextRoutes){ nextRoutes=now+5; FindRoutes(); }
        foreach(var r in routes)Send(packet,r);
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

    public void Dispose(){udp.Close();}
}
}
