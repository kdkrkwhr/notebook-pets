import * as T from 'three';
import {makeBuddy} from '../buddy.mjs';
import {garden} from './garden.mjs';
import {room} from './room.mjs';
import {locationData,route,walkable,height} from './paths.mjs';

const $=s=>document.querySelector(s);
const shots=JSON.parse($('#drawings').textContent);
const main=$('main'),canvas=$('canvas'),select=$('#buddy'),message=$('#message');
for(const s of shots)select.add(new Option(s.label,s.id));

function start(){
  const renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:true,preserveDrawingBuffer:true});
  renderer.setPixelRatio(Math.min(devicePixelRatio,1.6));renderer.setClearColor(0,0);
  renderer.shadowMap.enabled=true;renderer.shadowMap.type=T.PCFSoftShadowMap;
  renderer.toneMapping=T.ACESFilmicToneMapping;renderer.toneMappingExposure=1.08;
  const scene=new T.Scene(),camera=new T.OrthographicCamera(-10,10,7,-7,.1,100);
  const hemi=new T.HemisphereLight('#fff4da','#a5abad',1.48);scene.add(hemi);
  const sun=new T.DirectionalLight('#fff0cb',2.55);sun.position.set(-8,15,9);sun.castShadow=true;
  Object.assign(sun.shadow.camera,{left:-12,right:12,top:11,bottom:-9,near:.1,far:48});
  sun.shadow.mapSize.set(2048,2048);sun.shadow.normalBias=.024;sun.shadow.bias=-.00024;
  scene.add(sun);
  const fill=new T.DirectionalLight('#c7dbda',.47);fill.position.set(8,7,-6);scene.add(fill);
  const stage=new T.Mesh(new T.PlaneGeometry(90,90),new T.ShadowMaterial({opacity:.135}));
  stage.rotation.x=-Math.PI/2;stage.position.y=-.94;stage.receiveShadow=true;scene.add(stage);
  const worlds={yard:new T.Group(),room:new T.Group()};worlds.yard.name='개울가 마당';worlds.room.name='책갈피 방';
  scene.add(worlds.yard,worlds.room);
  const outside=garden(worlds.yard),inside=room(worlds.room);
  worlds.room.visible=false;
  // Contact shadows anchor the props even beneath overhanging roofs and shelves.
  const c=document.createElement('canvas');c.width=c.height=64;
  const ctx=c.getContext('2d'),fade=ctx.createRadialGradient(32,32,1,32,32,32);
  fade.addColorStop(0,'rgba(60,45,28,.40)');fade.addColorStop(.56,'rgba(60,45,28,.20)');fade.addColorStop(1,'rgba(60,45,28,0)');
  ctx.fillStyle=fade;ctx.fillRect(0,0,64,64);const texture=new T.CanvasTexture(c);
  const shade=new T.MeshBasicMaterial({map:texture,transparent:true,depthWrite:false,opacity:.72,toneMapped:false});
  const shadow=(p,x,z,w,d,y=.016)=>{
    const o=new T.Mesh(new T.PlaneGeometry(w,d),shade);o.rotation.x=-Math.PI/2;o.position.set(x,y,z);p.add(o);return o;
  };
  for(const [x,z,w,d] of [[-2,-1.5,7.9,5.4],[-6.1,-2.8,2.8,2],[5.97,-1.65,3.6,2.7],[-4.6,1.14,1,.49]])shadow(worlds.yard,x,z,w,d);
  for(const [x,z,w,d] of [[-2.8,-1.25,3.1,4.0],[2.12,-2.2,3.6,1.7],[-.6,-2.65,2.1,1.55],[3.4,.76,1.9,1.3]])shadow(worlds.room,x,z,w,d);
  const actor=new T.Group(),petShadow=shadow(scene,0,0,1.35,1.11,.035);scene.add(actor);
  const mark=new T.Mesh(new T.RingGeometry(.13,.155,36),new T.MeshBasicMaterial({color:'#fbebbf',transparent:true,opacity:.85,side:T.DoubleSide}));
  mark.rotation.x=-Math.PI/2;mark.visible=false;scene.add(mark);
  const motes=new T.BufferGeometry();
  const dust=[];for(let i=0;i<35;i++)dust.push(Math.sin(i*61)*7,.40+(i%9)*.36,Math.cos(i*13.3)*4);
  motes.setAttribute('position',new T.Float32BufferAttribute(dust,3));
  const specks=new T.Points(motes,new T.PointsMaterial({color:'#fff4bc',size:.046,transparent:true,opacity:.65,depthWrite:false}));
  worlds.yard.add(specks);
  const puffCanvas=document.createElement('canvas');puffCanvas.width=puffCanvas.height=64;
  const brush=puffCanvas.getContext('2d'),puff=brush.createRadialGradient(32,32,1,32,32,31);
  puff.addColorStop(0,'rgba(255,249,222,.92)');puff.addColorStop(.55,'rgba(255,249,222,.68)');puff.addColorStop(1,'rgba(255,249,222,0)');
  brush.fillStyle=puff;brush.fillRect(0,0,64,64);const puffMap=new T.CanvasTexture(puffCanvas);
  const smoke=Array.from({length:5},()=>{const s=new T.Sprite(new T.SpriteMaterial({map:puffMap,transparent:true,depthWrite:false,toneMapped:false}));worlds.yard.add(s);return s;});
  const settings={yard:{yaw:.39,el:.48,size:6.65,width:8.9,focus:[0,1.23,0]},room:{yaw:.42,el:.53,size:4.75,width:5.96,focus:[-.1,1.36,-.12]}};
  let place='yard',yaw,el,zoom=1,clock=0,current,asset,mixer,idle,move,walking=false;
  let path=[],arrival=null,photoReady=false,selectedRevision=0,messageTimer;
  function say(text){message.textContent=text;clearTimeout(messageTimer);if(text)messageTimer=setTimeout(()=>{message.textContent='';},3000);}
  function positionCamera(){
    const s=settings[place],k=canvas.clientWidth/Math.max(1,canvas.clientHeight);
    const mobileWidth=canvas.clientWidth<600?s.width*.90:s.width;
    const size=Math.max(s.size,mobileWidth/k)/zoom;
    camera.left=-size*k;camera.right=size*k;camera.top=size;camera.bottom=-size;camera.updateProjectionMatrix();
    const f=new T.Vector3(...s.focus);camera.position.set(Math.sin(yaw)*Math.cos(el),Math.sin(el),Math.cos(yaw)*Math.cos(el)).multiplyScalar(27).add(f);
    camera.lookAt(f);camera.updateMatrixWorld();
  }
  function resetCamera(){yaw=settings[place].yaw;el=settings[place].el;zoom=1;positionCamera();}
  new ResizeObserver(()=>{renderer.setSize(canvas.clientWidth,canvas.clientHeight,false);positionCamera();}).observe(canvas);
  function animateMove(on){
    if(walking===on||!idle)return;walking=on;
    const next=on?move:idle,prev=on?idle:move;next.reset().play().crossFadeFrom(prev,.17,false);
  }
  function cancel(){path=[];arrival=null;mark.visible=false;animateMove(false);}
  function choose(id){
    const next=shots.find(s=>s.id===id);if(!next)return;cancel();
    if(asset){
      mixer.stopAllAction();mixer.uncacheRoot(asset.root);actor.remove(asset.root);
      const gs=new Set(),ms=new Set();asset.root.traverse(o=>{if(o.isMesh){gs.add(o.geometry);ms.add(o.material);}});
      gs.forEach(g=>g.dispose());ms.forEach(m=>m.dispose());
    }
    current=next;asset=makeBuddy(next.recipe);const bb=new T.Box3().setFromObject(asset.root,true);
    actor.scale.setScalar(1.36/(bb.max.y-Math.min(0,bb.min.y)));actor.add(asset.root);
    mixer=new T.AnimationMixer(asset.root);[idle,move]=asset.clips.map(c=>mixer.clipAction(c));idle.play();
    select.value=id;$('#thumb').src=next.image;$('#original').src=next.image;
    const revision=++selectedRevision;photoReady=false;
    inside.setPortrait(next.image).then(()=>{if(revision===selectedRevision)photoReady=true;}).catch(()=>say('액자 그림을 불러오지 못했습니다.'));
  }
  function enter(next,fromDoor=false){
    cancel();place=next;main.dataset.place=next;worlds.yard.visible=next==='yard';worlds.room.visible=next==='room';
    const at=next==='yard'&&fromDoor?[-2.53,1.26]:locationData[next].spawn;
    actor.position.set(at[0],0,at[1]);actor.rotation.y=next==='yard'?.24:.63;
    $('#place-label').textContent=next==='yard'?'개울가 마당':'버디의 방';$('#door').textContent=next==='yard'?'현관으로 가기':'마당으로 나가기';
    $('#art').hidden=next!=='room';stage.position.y=next==='yard'?-.94:-.63;
    sun.position.set(...(next==='yard'?[-8,15,9]:[3,10,7]));sun.intensity=next==='yard'?2.55:2.22;
    say('');resetCamera();
  }
  function go(end,action=null){
    const start=[actor.position.x,actor.position.z];
    const next=route(place,start,end);if(!next.length){say('비어 있는 바닥을 눌러 주세요.');return false;}
    path=next;arrival=action;mark.visible=true;mark.position.set(end[0],height(place,...end)+.08,end[1]);animateMove(true);return true;
  }
  function door(){go(locationData[place].door,'door');}
  function art(){go([1.26,-1.40],'art');}
  $('#door').onclick=door;$('#homeview').onclick=resetCamera;$('#art').onclick=art;
  function resizeView(value){zoom=T.MathUtils.clamp(value,.78,1.75);positionCamera();}
  $('#closer').onclick=()=>resizeView(zoom*1.18);$('#wider').onclick=()=>resizeView(zoom/1.18);
  select.onchange=()=>choose(select.value);
  const ray=new T.Raycaster(),pointer=new T.Vector2(),plane=new T.Plane(new T.Vector3(0,1,0),0);
  const hit=new T.Vector3();let drag=null;
  function aim(x,y){const rect=canvas.getBoundingClientRect();pointer.set(2*(x-rect.left)/rect.width-1,1-2*(y-rect.top)/rect.height);ray.setFromCamera(pointer,camera);}
  function pick(x,y){
    aim(x,y);
    const hotspot=place==='yard'?outside.door:inside.exit;
    if(ray.intersectObject(hotspot,true).length){door();return;}
    if(place==='room'&&ray.intersectObject(worlds.room.getObjectByName('나의 첫 그림'),true).length){art();return;}
    if(!ray.ray.intersectPlane(plane,hit))return;
    if(place==='room'&&Math.hypot(hit.x+.25,hit.z-2.91)<.58){door();return;}
    if(walkable(place,hit.x,hit.z))go([hit.x,hit.z]);else say('비어 있는 바닥을 눌러 주세요.');
  }
  canvas.addEventListener('pointerdown',e=>{if(e.button!==0)return;canvas.setPointerCapture(e.pointerId);drag={x:e.clientX,y:e.clientY,id:e.pointerId,yaw,el,moved:false};});
  canvas.addEventListener('pointermove',e=>{
    if(!drag||e.pointerId!==drag.id)return;const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
    if(!drag.moved&&Math.hypot(dx,dy)<5)return;drag.moved=true;
    yaw=T.MathUtils.clamp(drag.yaw-dx*.006,place==='room'?-.08:-1.3,place==='room'?1.12:1.45);
    el=T.MathUtils.clamp(drag.el+dy*.004,.22,.95);positionCamera();
  });
  canvas.addEventListener('pointerup',e=>{if(!drag||drag.id!==e.pointerId)return;const click=!drag.moved;drag=null;if(click)pick(e.clientX,e.clientY);});
  canvas.addEventListener('pointercancel',()=>{drag=null;});
  canvas.addEventListener('wheel',e=>{e.preventDefault();resizeView(zoom*Math.exp(-e.deltaY*.0013));},{passive:false});
  canvas.addEventListener('keydown',e=>{const dirs={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]};
    if(!dirs[e.key])return;e.preventDefault();const [dx,dz]=dirs[e.key];
    go([actor.position.x+.7*(dx*Math.cos(yaw)+dz*Math.sin(yaw)),actor.position.z+.7*(dz*Math.cos(yaw)-dx*Math.sin(yaw))]);});
  choose(shots[0].id);enter('yard');
  let last=performance.now();
  renderer.setAnimationLoop(now=>{
    const dt=Math.min(.15,Math.max(0,(now-last)/1000));last=now;clock+=dt;
    if(path.length){
      const [x,z]=path[0],dx=x-actor.position.x,dz=z-actor.position.z,dist=Math.hypot(dx,dz);
      const turn=T.MathUtils.euclideanModulo(Math.atan2(dx,dz)-actor.rotation.y+Math.PI,2*Math.PI)-Math.PI;
      actor.rotation.y+=T.MathUtils.clamp(turn,-dt*9,dt*9);
      const pace=current.recipe.gait==='hover'?1.6:2.35;move.timeScale=pace*Math.max(.12,Math.cos(turn));
      const step=asset.speed*actor.scale.x*move.timeScale*dt;
      if(dist<=Math.max(.004,step)){
        actor.position.x=x;actor.position.z=z;path.shift();
        if(!path.length){const intent=arrival;cancel();
          if(intent==='door')enter(place==='yard'?'room':'yard',true);
          if(intent==='art'&&!$('#portrait').open)$('#portrait').showModal();}
      }else{actor.position.x+=dx/dist*step;actor.position.z+=dz/dist*step;}
    }
    actor.position.y=height(place,actor.position.x,actor.position.z);petShadow.position.set(actor.position.x,actor.position.y+.045,actor.position.z);
    if(place==='yard'){
      for(let i=0;i<smoke.length;i++){const t=(clock*.19+i/smoke.length)%1,s=smoke[i];
        s.position.set(-3.24-.55*t+.045*Math.sin(7*t),5.34+1.18*t,-2.25-.14*t);
        s.scale.setScalar(.23+t*.59);s.material.opacity=.47*Math.sin(Math.PI*t);}
      specks.position.y=.06*Math.sin(clock*.43);specks.rotation.y=.018*Math.sin(clock*.20);
    }
    mixer.update(dt);
    renderer.render(scene,camera);
  });
  window.hideoutStudy=()=>({place,pet:current.id,walking,photoReady,position:[actor.position.x,actor.position.z],draws:renderer.info.render.calls,
    project:(x,y,z)=>{const v=new T.Vector3(x,y,z).project(camera);return [(v.x+1)*canvas.clientWidth/2,(1-v.y)*canvas.clientHeight/2];}});
}
try{start();}catch(err){console.error(err);message.textContent='3D 화면을 열지 못했습니다. WebGL을 지원하는 브라우저에서 열어 주세요.';}
