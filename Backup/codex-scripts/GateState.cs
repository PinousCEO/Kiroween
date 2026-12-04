using System;
using System.Collections.Generic;
using UnityEngine;
namespace BlackGate {
public enum Page { Cipher, Network, Cell, Recovery, Result }
public enum Place { Prison, Crossing, Room, Returning }
public enum Seal { Held, Unstable, Breached, Restored }
public enum Threat { Dormant, Warning, Active, Recovering }
public enum Cue { Still, Fracture, Exit, Trail, Drop, Return, Edge, Desk }
[Serializable] public class CellRecord {
    public int puzzleState, breaks, clues;
    public bool visited, learned;
    public Place entityLocation;
    public Seal containmentState;
    public Threat threat;
    public string displayedStatus="UNREAD";
    public bool Verified => puzzleState>=3;
}
[Serializable] public class Dispatch {
    public string sender, body, stamp;
    public float delay, typed;
    public bool read;
}
[Serializable] public class Session {
    public string id=Guid.NewGuid().ToString("N").Substring(0,6).ToUpperInvariant();
    public int version, active=-1, narrativePhase, mode, reverseIndex;
    public int[] rings={0,0,0};
    public Page page;
    public Cue cue;
    public float elapsed;
    public bool cracked, scar;
    public CellRecord[] cells={new CellRecord(),new CellRecord(),new CellRecord()};
    public List<Dispatch> history=new List<Dispatch>();
    public bool Unlocked(int i) => i==0 || (i<=3 && cells[i-1].Verified);
    public void Verify(int i) { var c=cells[i];c.puzzleState=3;c.displayedStatus="VERIFIED";version++; }
    public void Begin(Cue next){cue=next;elapsed=0;version++;}
    public void Cross(int i){
        var c=cells[i];
        if(c.entityLocation!=Place.Prison)return;
        c.entityLocation=Place.Crossing;c.containmentState=Seal.Unstable;c.threat=Threat.Warning;Begin(Cue.Exit);
    }
    public void Arrive(int i){var c=cells[i];c.entityLocation=Place.Room;c.containmentState=Seal.Breached;c.threat=c.Verified?Threat.Dormant:Threat.Active;Begin(Cue.Still);}
    public void Restore(int i){var c=cells[i];c.entityLocation=Place.Prison;c.containmentState=Seal.Restored;c.displayedStatus="SEALED";c.threat=Threat.Dormant;Begin(Cue.Still);}
}
[Serializable] public class CellFile {public string code,name,task,record,prompt,reply; public string[] glyphs;}
[Serializable] public class Story { public string operatorName,mission,reversal,connected,breach,follow,unknown,repair,ending,alternate;public CellFile[] cells;public int[] key;}
public sealed class ObservationLatch {
    public bool seen;float stable;
    public void Reset(){seen=false;stable=0;}
    public bool Step(bool visible,float dt,float enter=.28f,float leave=.48f){
        if(visible==seen){stable=0;return false;}
        stable+=dt;if(stable<(visible?enter:leave))return false;
        seen=visible;stable=0;return true;
    }
}
}