'use strict';
const camera = document.querySelector('.camera');
const layer = byId('outside'), glass = byId('glass');
const response = byId('answers'), subtitle = byId('subtitle');
let phase = 'standby', step = 0;
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const clamp = x => Math.max(0, Math.min(1,x));
const smooth = x => { x=clamp(x); return x*x*(3-2*x); };
const decoded = [];
function status(value){ byId('state').textContent=value; }
async function question(){
  phase='speaking'; response.hidden=true; status('Incoming voice');
  const current=questions[step]; subtitle.textContent=current.line;
  try {
    await audioContext();
    decoded[step] ||= await context.decodeAudioData(Uint8Array.from(atob(current.clip),c=>c.charCodeAt(0)).buffer);
    const voice=context.createBufferSource(); voice.buffer=decoded[step]; roomSource=voice; roomMeter=meter(voice);
    voice.connect(context.destination);
    await new Promise(done=>{voice.onended=done;voice.start()});
    voice.disconnect();roomSource=roomMeter=null;
  } catch {await sleep(900)}
  status('Awaiting reply'); phase='listening'; response.hidden=false; listenForReply();
}
byId('open').onclick=()=>{
  if(phase!=='standby')return;
  byId('open').hidden=true;byId('relay').textContent='Offline inside room';question();
};
function sound(freq,duration,gain,noise=false){
  if(!context || context.state!=='running')return;
  const start=context.currentTime,amp=context.createGain();let source;
  if(noise){const buf=context.createBuffer(1,Math.ceil(context.sampleRate*duration),context.sampleRate);
    const a=buf.getChannelData(0);for(let i=0;i<a.length;i++)a[i]=Math.random()*2-1;
    source=context.createBufferSource();source.buffer=buf;
  }else{source=context.createOscillator();source.frequency.setValueAtTime(freq,start);
    source.frequency.exponentialRampToValueAtTime(freq*.38,start+duration);}
  amp.gain.setValueAtTime(.001,start);amp.gain.linearRampToValueAtTime(gain,start+.012);
  amp.gain.exponentialRampToValueAtTime(.001,start+duration);source.connect(amp);amp.connect(context.destination);
  source.onended=()=>{source.disconnect();amp.disconnect()};source.start();source.stop(start+duration);
}
function fracture(r,growth){
  const ctx=glass.getContext('2d');
  if(glass.width!==innerWidth || glass.height!==innerHeight){glass.width=innerWidth;glass.height=innerHeight;}
  ctx.clearRect(0,0,glass.width,glass.height);ctx.save();ctx.beginPath();ctx.rect(r.x,r.y,r.width,r.height);ctx.clip();
  for(let j=0;j<2;j++)for(let k=0;k<11;k++){
    let x=r.x+r.width*(j?.88:.12),y=r.y+r.height*.49;
    const angle=k*.571+j*.19,len=r.width*(.025+.015*Math.sin(k*12));
    ctx.beginPath();ctx.moveTo(x,y);
    for(let n=0;n<5;n++){
      const d=clamp(growth*5-n)*len, a=angle+.19*Math.sin(19*k+n*7+j);
      x+=Math.cos(a)*d;y+=Math.sin(a)*d;ctx.lineTo(x,y);
      if(n===2){ctx.lineTo(x+Math.cos(a+.6)*d*.9,y+Math.sin(a+.6)*d*.9);ctx.moveTo(x,y)}
    }
    ctx.strokeStyle='rgba(205,225,230,.66)';ctx.lineWidth=k%3===0?1.6:.85;ctx.stroke();
  }ctx.restore();
}
function place(id,r,width,y,opacity,clip){
  const e=byId(id);e.style.left=(r.left+r.width*.5)+'px';e.style.top=y+'px';
  e.style.width=width+'px';e.style.opacity=opacity;e.style.clipPath=clip||'none';
}
function finish(failed){
  phase='ended';status(failed?'Signal lost':'Interlock severed');
  byId('outcome').textContent=failed?'Observer lost':'Room disconnected';
  byId('detail').textContent=failed?'A second presence was detected on your side of the glass.':'The chair is empty. RM-01 has dropped from the network.';
  byId('end').hidden=false;byId('again').focus();
}
function breach(){
  phase='crossing';status('Return signal');const begin=performance.now();
  let hit=false,lunge=false;const grip=byId('grip');
  function frame(now){
    const t=(now-begin)/1000,r=camera.getBoundingClientRect(),cy=r.top+r.height*.52;
    if(t<1.65){
      camera.style.backgroundSize=t<.55?'cover':t<1.13?'128% auto':'170% auto';
      camera.style.filter=(t>.48&&t<.60)||(t>1.04&&t<1.17)||t>1.54?'brightness(.025)':'brightness(.86)';
    }else{
      if(!hit){hit=true;camera.classList.add('empty');camera.style.backgroundSize='cover';sound(110,.7,.24);sound(0,.34,.11,true)}
      camera.style.filter='brightness(.76)';
      const pull=smooth((t-1.65)/1.52),w=r.width*(.22+.55*smooth((t-1.65)/.52)+.56*pull);
      // The wrists arrive at the picture edges before the body crosses the application chrome.
      const spill=smooth((t-2.16)/.85);
      place('grip',r,w,cy+r.height*.08*pull,1-smooth((t-3.19)/.16),
        'inset('+((1-spill)*7)+'% '+((1-spill)*8)+'% '+((1-spill)*13)+'%)');
      fracture(r,clamp((t-1.65)*4));glass.style.opacity=1-.64*pull;
      if(t>3.17){
        if(!lunge){lunge=true;sound(65,.95,.26);sound(0,.22,.07,true)}
        const leap=smooth((t-3.17)/.91);
        place('reach',r,r.width*(.7+1.05*leap),cy+r.height*.04 + (r.width*(.7+1.05*leap))*.23,smooth((t-3.17)/.16));
      }
    }
    if(t<4.45)requestAnimationFrame(frame);else{grip.style.opacity=byId('reach').style.opacity=0;finish(true)}
  }requestAnimationFrame(frame);
}
let listener;
async function listenForReply(){
  if (!micStream || phase!=='listening' || listener) return;
  const captured=step;
  const Engine=window.SpeechRecognition || window.webkitSpeechRecognition;
  const fallback='Input meter active ? Reply with Y / N or the buttons.';
  byId('hint').textContent=fallback;
  if (!Engine || !Engine.available) return;
  try {
    const available=await Engine.available({langs:['en-US'],processLocally:true});
    if (available!=='available' || captured!==step || phase!=='listening' || !micStream || listener) return;
    const engine=new Engine(); engine.lang='en-US'; engine.processLocally=true;
    engine.onresult=event=>{
      const reply=event.results[0][0].transcript.toLowerCase().replace(/[^a-z]/g,'');
      if(micStream && phase==='listening' && captured===step && (reply==='yes'||reply==='no'))answer(reply==='yes');
    };
    engine.onend=()=>{if(listener===engine){listener=null;byId('hint').textContent=micStream?fallback:'Microphone off.';}};
    engine.onerror=()=>{byId('hint').textContent=fallback;};
    engine.start(); listener=engine;byId('hint').textContent='Listening locally ? Say Yes or No.';
  } catch {byId('hint').textContent=fallback;}
}
async function answer(yes){
  if(phase!=='listening')return;phase='reply';listener?.abort();response.hidden=true;subtitle.textContent='';
  if(step<questions.length-1){
    status(yes?'Reply received · Yes':'Reply received · No');
    await sleep(420);step++;question();return;
  }
  if(yes){breach();return;}
  status('Carrier fading');sound(90,.8,.14);
  camera.style.transition='filter .5s';camera.style.filter='brightness(.04)';
  await sleep(580);camera.classList.add('empty');camera.style.filter='brightness(.85)';
  await sleep(900);finish(false);
}
byId('yes').onclick=()=>answer(true);byId('no').onclick=()=>answer(false);
window.addEventListener('keydown',e=>{if(e.repeat||e.ctrlKey||e.metaKey||e.altKey)return;
  const key=e.key.toLowerCase();if(phase==='listening'&&(key==='y'||key==='n')){e.preventDefault();answer(key==='y')}});
byId('again').onclick=()=>{
  step=0;phase='standby';byId('end').hidden=true;camera.classList.remove('empty');camera.removeAttribute('style');
  glass.getContext('2d').clearRect(0,0,glass.width,glass.height);glass.style.opacity=1;
  byId('open').hidden=false;byId('open').focus();status('Standby');
  byId('relay').textContent='Last dispatch · Never confirm that you see him.';
};
