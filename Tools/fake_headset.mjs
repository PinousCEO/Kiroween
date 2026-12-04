import dgram from "node:dgram";
import { randomUUID } from "node:crypto";
import { inflateRawSync } from "node:zlib";
import { parseArgs } from "node:util";

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: { discover: {type:"boolean"}, marker: {type:"boolean"}, pair: {type:"boolean"},
             help: {type:"boolean"}, port: {type:"string", default:"47610"} },
});
if (values.help) {
  console.log("python Tools/fake_headset.py [PC-IP | --discover] [--pair] [--marker] [--port 47610]");
  console.log("Default: USB/local WebSocket and a tracked pose. --discover listens for the PC beacon.");
  console.log("--pair prompts for the code shown by the PC. --marker briefly displays the actual red calibration levels on that PC.");
  process.exit(0);
}
if (positionals.length > 1 || (values.discover && positionals.length)) throw Error("Choose one PC address or --discover.");
if (typeof WebSocket !== "function") throw Error("Node.js 22 or later is required.");
const product = "KIROWEEN/1";
function discover() {
  return new Promise((resolve, reject) => {
    const udp = dgram.createSocket({type:"udp4", reuseAddr:true});
    const timer = setTimeout(() => { udp.close(); reject(Error("No Kiroween PC beacon in eight seconds.")); }, 8000);
    udp.on("error", error => {clearTimeout(timer); udp.close(); reject(error);});
    udp.on("message", (data, sender) => {
      const [magic, port, name, app] = data.toString().trim().split(/\s+/);
      if (magic !== "LIVING-AI-PARTNER/1" || app !== product || !name || !/^\d+$/.test(port) || +port < 1 || +port > 65535) return;
      clearTimeout(timer); udp.close(); resolve({host:sender.address, port:Number(port)});
    });
    udp.bind(47611);
  });
}
function pose(id, seq, sent, scanLevel) {
  const v = (x,y,z) => ({x,y,z});
  const sample = {
    eye:v(.05,.08,-.62), forward:v(0,0,1), hand:v(.24,-.14,-.5), handForward:v(0,0,1),
    desk:v(.2,-.245,-.25), seat:v(0,.07,-.66), behind:v(.45,-.985,-2.05), watch:v(-1.25,-.985,-.55),
    ceiling:v(.05,1.42,-.75), landing:v(.62,-.985,-1.25), size:{x:.598,y:.336}, handValid:!scanLevel,
    tracked:!scanLevel, scanLevel, sent,
  };
  return Buffer.from(JSON.stringify({v:1,type:"gate.pose",id,seq,t:sent,body:{json:JSON.stringify(sample)}}));
}
function sampleGame(host, port) {
  if (!Number.isInteger(port) || port<1 || port>65535) throw Error("Invalid game port.");
  return new Promise((resolve,reject) => {
    const socket = new WebSocket(`ws://${host}:${port}/ws`);
    socket.binaryType = "arraybuffer";
    const id=randomUUID(), start=performance.now(), levels=values.marker?[150,255,90,0]:[0];
    let timer, completed=false, connected=false, paired=false, seq=0, latest=-1, snapshots=0, step=0, matches=0;
    let deadline, compressed=false, lastState, markerWidth=0, markerHeight=0;
    const stop = (error,result) => {
      if(completed) return;
      completed=true; clearInterval(timer); clearTimeout(deadline);
      try {socket.close();} catch {}
      if(error) reject(error); else resolve(result);
    };
    const timeout = () => stop(Error("Timed out waiting for the game or the next rendered marker."));
    deadline=setTimeout(timeout,20000);
    const control=(type,body)=>socket.send(JSON.stringify({v:1,type,body:{app:product,...body}}));
    const hello=token=>control("hello",{role:"quest", protocol:1, token});
    const send=()=>socket.send(pose(id,++seq,(performance.now()-start)/1000,levels[step]));
    socket.onopen=()=>hello("");
    socket.onerror=()=>stop(Error("Could not reach the Kiroween WebSocket server."));
    socket.onclose=()=>stop(Error("The host closed the session before the check finished."));
    socket.onmessage=event=>{
      try {
        if (typeof event.data==="string") {
          const {v,type,body} = JSON.parse(event.data);
          if(v!==1 || body?.app!==product) throw Error("Unexpected Yonder product or protocol version.");
          if (type==="reject" && body.reason==="pairing-required") {
            const code=process.env.KIROWEEN_QA_PAIR_CODE;
            if(!values.pair || !/^\d{6}$/.test(code??"")) throw Error("Wi-Fi needs a code. Run with --pair and enter the six digits from the PC.");
            control("pair.request",{code}); return;
          }
          if (type==="pair.result") {
            if(!body.ok || typeof body.token!=="string" || !body.token.length) throw Error("The host rejected the pairing code.");
            paired=true; hello(body.token); return;
          }
          if(type!=="welcome" || connected) throw Error("Unexpected control reply.");
          connected=true; send(); timer=setInterval(send,50); return;
        }
        if(!connected) throw Error("Unexpected binary packet before welcome.");
        const bytes=Buffer.from(event.data);
        const isPacked=bytes[0]===0x47 && bytes[1]===0x52;
        const unpacked=isPacked?inflateRawSync(bytes.subarray(2),{maxOutputLength:32768}):bytes;
        const packet=JSON.parse(unpacked);
        if(packet.v!==1 || packet.type!=="gate.state" || packet.seq<=latest) throw Error("Unexpected snapshot type or sequence.");
        latest=packet.seq; compressed||=isPacked;
        lastState=JSON.parse(packet.body.json); snapshots++;
        if(!(lastState.echo>0) || lastState.echo>(performance.now()-start)/1000+.1) throw Error("PC sent an invalid pose echo.");
        if((lastState.scanLevel??0)!==levels[step]) return;
        if(lastState.scanDismissed===true) throw Error("The PC cancelled monitor finding.");
        if(lastState.scanWidthM>0 && lastState.scanHeightM>0) {
          markerWidth=lastState.scanWidthM; markerHeight=lastState.scanHeightM;
          const measuredAspect = markerWidth / markerHeight;
          if (values.marker && !(Math.abs(measuredAspect / lastState.scanAspect - 1) <= .05)) {
            throw Error("PC physical display size disagrees with the rendered marker aspect.");
          }
        }
        if(++matches<2) return;
        matches=0; step++;
        if(step===levels.length) {
          stop(null,{transport:"Yonder WebSocket",paired,received:snapshots,compressed,trackedPoseEcho:true,
                     monitorLevels:values.marker?levels:[],reportedMetres:[markerWidth,markerHeight],
                     scanAspect:lastState.scanAspect,rogue:Array.isArray(lastState.rogueRuns) &&
                         lastState.rogueRuns.length===1 && !!lastState.rogueRuns[0]});
        } else { clearTimeout(deadline); deadline=setTimeout(timeout,12000); send(); }
      } catch(error) {stop(error);}
    };
  });
}
try {
  const endpoint=values.discover?await discover():{host:positionals[0]??"127.0.0.1",port:Number(values.port)};
  const result=await sampleGame(endpoint.host,endpoint.port);
  console.log(JSON.stringify(result));
} catch(error) { console.error(error.message); process.exitCode=1; }
