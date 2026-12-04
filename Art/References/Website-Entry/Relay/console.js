const $=s=>document.querySelector(s);
const rooms=[
 ['7A','Interview room',245,345],['3C','Stone chamber',530,175],['9D','Acoustic ward',1020,155],
 ['1B','Service void',555,580],['5E','Dark ward',1050,525]
];
const volumes=[
 ['Access registry','policy','grant','identity'],['Route exchange','bridge','port','peer'],
 ['Observation','camera','sensor','capture'],['Record index','index','shard','cache'],
 ['Cold storage','volume','mirror','vault'],['Clock services','clock','epoch','sync']
];
const ids=(v,i)=>volumes[v][1+i%3]+'.'+String(i+1).padStart(2,'0');
let active=0,pending='',awaiting=false,replies=0;
const dlg=$('dialog'),chat=$('#chat'),video=$('video');
function size(){$('#app').style.transform='translate(-50%,-50%) scale('+Math.min(innerWidth/1560,innerHeight/875)+')'}
window.addEventListener('resize',size);size();
function select(i){
 active=i;$('#volume').hidden=true;
 document.querySelectorAll('.node').forEach((node,j)=>{
  node.classList.toggle('active',i===j);
  node.querySelector('.pick').setAttribute('aria-expanded',String(i===j));
  node.querySelector('.enter').hidden=i!==j||j===4
 });
 document.querySelectorAll('#rooms button').forEach((b,j)=>b.classList.toggle('active',i===j));
 $('#route').textContent='OBS / BLOCK_'+rooms[i][0]+' / '+(i===4?'OFFLINE':'CONNECTED');
}
rooms.forEach(([id,name,x,y],i)=>{
 const node=document.createElement('article');node.className='node';node.style.left=x+'px';node.style.top=y+'px';
 node.innerHTML='<button class="pick"><span class="id">BLOCK_'+id+'<i>'+(i===4?'○':'◉')+'</i></span>'+(i===4?'<span class="noFeed">Carrier lost</span>':'<img alt="" src="feed-'+i+'.jpg">')+'<span class="caption">'+name+'</span></button><button class="enter">Open feed ↗</button>';
 node.querySelector('.pick').onclick=()=>select(i);node.querySelector('.enter').onclick=()=>openFeed(i);$('#nodes').append(node);
 const b=document.createElement('button');b.textContent=id+'　'+name;b.onclick=()=>select(i);$('#rooms').append(b)
});
function openFeed(i){
 chat.hidden=true;$('#feedTitle').textContent='BLOCK_'+rooms[i][0]+'　 /　'+rooms[i][1];$('#still').hidden=!i;video.hidden=!!i;
 if(i)$('#still').src='feed-'+i+'.jpg';dlg.showModal();if(!i){video.currentTime=0;video.play().catch(()=>{})}
}
$('#back').onclick=()=>dlg.close();dlg.onclose=()=>{video.pause();if(awaiting)chat.hidden=false;receive()};
volumes.forEach(([name],v)=>{
 const button=document.createElement('button');button.innerHTML='▸　'+name+'<span>12</span>';$('#systems').append(button);
 button.onclick=()=>{const panel=$('#volume');panel.hidden=false;panel.querySelector('h2').textContent=name;$('#objects').replaceChildren();
  for(let i=0;i<12;i++){const b=document.createElement('button');b.textContent=ids(v,i);$('#objects').append(b);b.onclick=()=>{document.querySelectorAll('#objects button').forEach(o=>o.classList.toggle('active',o===b));$('#objectDetail').textContent=ids(v,i)+'　→　'+volumes[(v+1)%6][0]+' / '+ids((v+1)%6,i)+'　·　'+(i%4?'Read only':'Access restricted')}}
  $('#objects button').click()
 }
});
$('#closeVolume').onclick=()=>$('#volume').hidden=true;select(0);
function receive(){if(!pending||dlg.open)return;$('#messages').textContent=pending;pending='';awaiting=true;$('form').hidden=false;chat.hidden=false}
function incoming(s){pending=s;receive()}
setTimeout(()=>incoming('I have your signal. Can you see the observation channels?'),6800);
$('form').onsubmit=e=>{e.preventDefault();const input=$('input');if(!awaiting||!input.value.trim())return;
 const reply=document.createElement('div');reply.className='reply';reply.textContent=input.value.trim();$('#messages').append(reply);input.value='';awaiting=false;$('form').hidden=true;
 setTimeout(()=>chat.hidden=true,1300);if(++replies===1)setTimeout(()=>incoming('Start with 7A. Once you open the channel, you will lose this line.'),8000)
};
const ctx=$('#network').getContext('2d'),wave=$('#wave').getContext('2d');
const core=[779,357];const reduce=matchMedia('(prefers-reduced-motion: reduce)').matches;
function frame(ms){const t=reduce?0:ms*.001;ctx.clearRect(0,0,1320,743);
 rooms.forEach(([,,x,y],i)=>{const pts=[[x,y],[x+(core[0]-x)*.38,y],[x+(core[0]-x)*.7,core[1]],[...core]],hot=i===active;
 ctx.beginPath();pts.forEach(([a,b],j)=>j?ctx.lineTo(a,b):ctx.moveTo(a,b));ctx.lineWidth=hot?2:1;ctx.strokeStyle=hot?'#ffae6f':'#d7d0ba99';ctx.stroke();
 const f=(t*.75+i)%3,j=Math.floor(f),k=f-j;ctx.fillStyle=hot?'#fff1ce':'#cac9b7';ctx.fillRect(pts[j][0]*(1-k)+pts[j+1][0]*k-2,pts[j][1]*(1-k)+pts[j+1][1]*k-2,4,4)
 });
 wave.clearRect(0,0,300,32);wave.fillStyle='#d0ab7c';for(let i=0;i<300;i+=4){const h=active===4?1:1+11*Math.abs(Math.sin(i*.043+t)*Math.cos(i*.067-t));wave.fillRect(i,16-h,2,h*2)}
 requestAnimationFrame(frame)
}
function clock(){$('time').textContent=new Date().toLocaleTimeString('en-GB')}
clock();setInterval(clock,1000);requestAnimationFrame(frame);