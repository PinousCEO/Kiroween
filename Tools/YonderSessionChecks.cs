using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using BlackGate;
using LivingPartner.Shared;

// Runs outside Unity against the exact transport and protocol that ship in both players.
internal static class YonderSessionChecks
{
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Until(Func<bool> condition, string message)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Require(clock.ElapsedMilliseconds < 8000, message);
            Thread.Sleep(12);
        }
    }

    static void Exchange(YonderSession host, YonderSession headset)
    {
        Until(() => host.Connected && headset.Connected, "hello/welcome timed out");
        var pose = Encoding.UTF8.GetBytes("gate.pose/test");
        var snapshot = new byte[22000];
        for (int i = 0; i < snapshot.Length; i++) snapshot[i] = (byte)(i % 251);
        byte[] frame = null;
        headset.Send(pose);
        Until(() => (frame = host.TakeFrame()) != null, "host received no pose");
        Require(frame.SequenceEqual(pose), "pose bytes changed");
        host.Send(snapshot);
        Until(() => (frame = headset.TakeFrame()) != null, "headset received no snapshot");
        Require(frame.SequenceEqual(snapshot), "snapshot fragmentation changed the bytes");
    }

    static void Authentication(bool usb)
    {
        var ticket = YonderSession.NewTicket();
        using (var host = new YonderSession(false, ticket, "", 0, 0, usb, "127.0.0.1"))
        {
            string saved = null;
            using (var headset = new YonderSession(true, "", "", host.Port, 0))
            {
                if (!usb)
                {
                    Until(() => headset.NeedsPairing, "missing Wi-Fi challenge");
                    headset.Send(new byte[] { 42 });
                    Require(!host.Connected && !headset.Connected && host.TakeFrame() == null, "unpaired pose was accepted");
                    headset.SubmitPairCode(host.PairCode == "987654" ? "111111" : "987654");
                    Until(() => headset.Status.Contains("did not match"), "incorrect PIN was accepted");
                    headset.SubmitPairCode(host.PairCode);
                }
                Exchange(host, headset);
                if (!usb)
                {
                    headset.TakeIdentity(out saved, out string address);
                    Require(saved == ticket, "no paired headset ticket");
                }
            }
            Until(() => !host.Connected, "host retained disconnected headset");
            if (!usb)
            {
                using (var resumed = new YonderSession(true, saved, "", host.Port, 0))
                {
                    Exchange(host, resumed);
                    Require(!resumed.NeedsPairing, "known headset asked to pair again");
                }
            }
        }
    }

    static void Discovery()
    {
        int discoveryPort;
        using (var endpoint = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            discoveryPort = ((IPEndPoint)endpoint.Client.LocalEndPoint).Port;
        var second = IPAddress.Parse("127.0.0.2");
        using (var host = new YonderSession(false, YonderSession.NewTicket(), "", 0, 0, true, second.ToString()))
        using (var headset = new YonderSession(true, "", "", host.Port, discoveryPort))
        using (var announcer = new UdpClient(new IPEndPoint(second, 0)))
        {
            var target = new IPEndPoint(IPAddress.Loopback, discoveryPort);
            var otherApp = Encoding.ASCII.GetBytes(Proto.BeaconMagic + " " + host.Port + " LAB");
            announcer.Send(otherApp, otherApp.Length, target);
            Thread.Sleep(1000);
            Require(!headset.Connected, "unrelated Yonder beacon was used");
            var valid = Encoding.ASCII.GetBytes(Proto.BeaconMagic + " " + host.Port + " LAB KIROWEEN/1");
            announcer.Send(valid, valid.Length, target);
            Exchange(host, headset);
        }
    }

    static int Main()
    {
        try
        {
            Authentication(true);
            Console.WriteLine("PASS USB tunnel route, exact duplex binary data and disconnect");
            Authentication(false);
            Console.WriteLine("PASS no unpaired pose, wrong code, pairing, persistent session and reconnect");
            Discovery();
            Console.WriteLine("PASS isolated LAN beacon discovery and rejection of unrelated app");
            // A disposed Mono socket finishes its IO cancellation on the worker pool.
            Thread.Sleep(600);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }
}
