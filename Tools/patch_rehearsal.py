p = 'BlackGate/Assets/BlackGate/Game/Rehearsal.cs'
s = open(p, encoding='utf-8').read()


def rep(a, b):
    global s
    assert a in s, a[:80]
    s = s.replace(a, b)


rep('''            Require(s.AllVerified && s.cells[0].entityLocation == Place.Room && s.cells[1].entityLocation == Place.Room && s.cells[2].entityLocation == Place.Room, "all three out");
            roomView = false; SimCentre();
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25-network-all-inverted");
''', '''            Require(s.cells[0].entityLocation == Place.Room && s.cells[1].entityLocation == Place.Room && s.cells[2].entityLocation == Place.Room, "first three out");
            roomView = false; SimCentre();
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            OpenReverse(); Require(transition <= 0, "reverse stays locked until all five records are in");

            // ---- MIRROR_1F: it copies the real head, so each mark is recorded by turning your own head away
            Open(3);
            yield return Until(() => s.page == Page.Cell && s.active == 3, "enter MIRROR_1F");
            yield return new WaitForSeconds(1.6f);
            yield return Capture("25a-imitator");
            for (int mark = 0; mark < 3; mark++)
            {
                int wanted = mark + 1;
                Vector3 d = (ImitatorActor.Mark(mark) - ImitatorActor.HeadPoint).normalized;
                SimLook(sim.eye + new Vector3(d.x, d.y, -d.z) * 2f);
                yield return new WaitForSeconds(0.45f);
                if (mark == 0) yield return Capture("25b-imitator-turned");
                yield return Until(() => C.puzzleState >= wanted, "mark " + wanted + " recorded by making it look");
            }
            Require(C.Verified && s.cue == Cue.Mirror && C.entityLocation == Place.Crossing, "the copy steps out after the third mark");
            SimCentre();
            yield return Until(() => s.cueTime > 0.9f, "it stands"); yield return Capture("25c-imitator-stands");
            yield return Until(() => s.cue == Cue.None, "mirror cue ends");
            Require(C.entityLocation == Place.Room, "it is in the room");
            roomView = true; SimLook(ImitatorActor.Focus(Snapshot()));
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25d-room-imitator");
            roomView = false; SimCentre();
            yield return new WaitForSeconds(0.5f);
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");

            // ---- VOID_C4: the only light is the controller, shining through the glass
            Open(4);
            yield return Until(() => s.page == Page.Cell && s.active == 4, "enter VOID_C4");
            simAimSet = true; simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(1.6f);
            yield return Capture("25e-unlit-torch");
            simAim = UnlitActor.Mark(0);
            yield return Until(() => C.puzzleState >= 1, "first painted mark lit and recorded");
            yield return Capture("25f-unlit-mark");
            yield return Until(() => C.pose >= 1, "it walks while the light is elsewhere", 12f);
            Require(C.learned, "rule learned");
            simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("25g-unlit-closer");
            int heldPose = C.pose;
            yield return new WaitForSeconds(3.6f);
            Require(C.pose == heldPose, "light holds it where it stands");
            simAim = UnlitActor.Mark(1);
            yield return Until(() => C.puzzleState >= 2, "second mark");
            simAim = UnlitActor.Mark(2);
            yield return Until(() => C.puzzleState >= 3, "third mark");
            Require(C.Verified && s.cue == Cue.Blackout, "the light fails after the third mark");
            yield return Until(() => s.cueTime > 1.7f, "dark"); yield return Capture("25h-blackout-pc");
            yield return Until(() => s.cue == Cue.None, "blackout ends");
            Require(C.entityLocation == Place.Room && C.threat == Threat.Active && RoomDark > 0.9f && !s.AllInRoom == false, "it is loose in a dark room");
            roomView = true; SimLook(UnlitActor.Focus(Snapshot()));
            simAim = new Vector3(0, 0, 0.5f);
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25i-room-dark");
            simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(0.9f);
            yield return Capture("25j-room-unlit-found");
            yield return Until(() => C.threat == Threat.Dormant, "held in the light until it stops");
            Require(s.AllVerified && s.AllInRoom && s.narrativePhase >= 5 && RoomDark < 0.1f, "all five out, the room has its light back");
            simAimSet = false; roomView = false; SimCentre();
            yield return new WaitForSeconds(0.6f);
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25-network-all-inverted");
''')
rep('''            yield return Until(() => s.cueTime > 2.4f, "returning"); yield return Capture("29-reverse-crawler");
            yield return Until(() => s.page == Page.Result, "ending");''',
    '''            yield return Until(() => s.cueTime > 2.4f, "returning"); yield return Capture("29-reverse-crawler");
            yield return Until(() => s.cue == Cue.None && s.cells[2].containmentState == Seal.Restored, "the crawler is sealed");
            // the Imitator does what you do: lean into the glass
            SimCentre(); sim.eye = sim.seat + new Vector3(0, 0, 0.11f);
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 3, "the copy follows the lean");
            sim.eye = sim.seat;
            yield return Until(() => s.cueTime > 3.4f, "returning"); yield return Capture("29a-reverse-imitator");
            yield return Until(() => s.cue == Cue.None && s.cells[3].containmentState == Seal.Restored, "the copy is sealed");
            // the Unlit cannot stand in light
            Require(RoomDark > 0.5f && TorchLit, "the room dims and the torch is lit for the last route");
            simAimSet = true; simAim = UnlitActor.Focus(Snapshot()); SimLook(simAim);
            yield return new WaitForSeconds(1.0f); yield return Capture("29b-reverse-unlit");
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 4, "it runs from the light");
            yield return Until(() => s.page == Page.Result, "ending");
            simAimSet = false;''')
rep('''            Require(s.page == Page.Cipher && s.cue == Cue.None && s.history.Count <= 2 && !s.AnyInRoom, "restart is clean");''',
    '''            Require(s.page == Page.Cipher && s.cue == Cue.None && s.history.Count <= 2 && !s.AnyInRoom && s.cells.Length == Subject.Count, "restart is clean");''')
open(p, 'w', encoding='utf-8').write(s)
print('rehearsal ok')
