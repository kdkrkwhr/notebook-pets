import * as THREE from 'three';
import {GLTFExporter} from 'three/addons/exporters/GLTFExporter.js';
import {makeBuddy} from './buddy.mjs';

const samples = JSON.parse(document.querySelector('#drawings').textContent);
const canvas = document.querySelector('canvas');
const status = document.querySelector('#status');
const select = document.querySelector('#buddy');
for (const sample of samples) select.add(new Option(sample.label,sample.id));
const labels = {biped:'두 발로 걷기', quadruped:'네 발로 걷기', hover:'공중에 떠다니기'};

function launch() {
  const renderer = new THREE.WebGLRenderer({canvas,antialias:true,alpha:false,preserveDrawingBuffer:true});
  renderer.setPixelRatio(Math.min(devicePixelRatio,2));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#dce5d9');
  scene.fog = new THREE.FogExp2('#dce5d9',0.042);
  const camera = new THREE.PerspectiveCamera(34,1,0.05,90);
  let yaw = 0.22, elevation = 0.34, distance = 7.1;
  const focus = new THREE.Vector3(0,1.02,0);
  function placeCamera() {
    camera.position.set(focus.x + distance*Math.sin(yaw)*Math.cos(elevation),
      focus.y + distance*Math.sin(elevation),focus.z + distance*Math.cos(yaw)*Math.cos(elevation));
    camera.lookAt(focus);
    camera.updateMatrixWorld();
  }
  scene.add(new THREE.HemisphereLight(0xfffbf0,0xc2d1bf,2.1));
  const sun = new THREE.DirectionalLight(0xfff2d9,2.0);
  sun.position.set(-3,7,5);
  sun.castShadow = true;
  Object.assign(sun.shadow.camera,{left:-8,right:8,top:8,bottom:-8,near:0.2,far:25});
  sun.shadow.mapSize.set(1024,1024);
  sun.shadow.normalBias = 0.018;
  scene.add(sun);
  const world = new THREE.Mesh(new THREE.PlaneGeometry(150,150),new THREE.MeshStandardMaterial({color:'#b2c5af',roughness:1}));
  world.rotation.x = -Math.PI/2;
  world.receiveShadow = true;
  scene.add(world);
  const lawn = new THREE.Mesh(new THREE.BoxGeometry(8,0.28,6), new THREE.MeshStandardMaterial({color:'#baceac',roughness:1}));
  lawn.position.y = -0.14;
  lawn.receiveShadow = true;
  world.position.y = -0.3;
  scene.add(lawn);
  // Sparse inlaid ground marks make heading, scale and foot sliding easier to judge.
  const marks = new THREE.Group();
  const mat = new THREE.MeshStandardMaterial({color:'#9ab192',roughness:1});
  const spot = new THREE.CircleGeometry(0.027,12);
  for (let x=-3; x<=3; x++) for (let z=-2;z<=2;z++) {
    const dot = new THREE.Mesh(spot,mat);
    dot.rotation.x = -Math.PI/2;
    dot.position.set(x,0.002,z);
    marks.add(dot);
  }
  scene.add(marks);
  const marker = new THREE.Mesh(new THREE.RingGeometry(0.12,0.155,40),new THREE.MeshBasicMaterial({color:'#375d51',side:THREE.DoubleSide}));
  marker.rotation.x = -Math.PI/2;
  marker.visible = false;
  scene.add(marker);
  const actor = new THREE.Group();
  scene.add(actor);
  let current, asset, mixer, idle, moving, target = null, walking = false, modelHeight = 2;
  const ray = new THREE.Raycaster();
  const pointer = new THREE.Vector2();
  const direction = new THREE.Vector3();
  const clock = new THREE.Clock();
  let resizing = true;
  new ResizeObserver(()=>{resizing=true;}).observe(canvas);
  function changeGait(walk) {
    if (walk === walking) return;
    walking = walk;
    const previous = walk ? idle : moving, next = walk ? moving : idle;
    next.reset().play().crossFadeFrom(previous,0.17,false);
  }
  function choose(id) {
    current = samples.find(s=>s.id === id);
    if (!current) return;
    if (asset) {
      mixer.stopAllAction();
      mixer.uncacheRoot(asset.root);
      actor.remove(asset.root);
      const geometries = new Set(), materials = new Set();
      asset.root.traverse(obj=>{if(obj.isMesh){geometries.add(obj.geometry);materials.add(obj.material);}});
      for (const geometry of geometries) geometry.dispose();
      for (const material of materials) material.dispose();
    }
    asset = makeBuddy(current.recipe);
    const bounds = new THREE.Box3().setFromObject(asset.root,true);
    modelHeight = bounds.max.y - Math.min(0,bounds.min.y);
    actor.add(asset.root);
    actor.position.set(0,0,0);
    actor.rotation.set(0,0,0);
    target = null;
    marker.visible = false;
    walking = false;
    mixer = new THREE.AnimationMixer(asset.root);
    [idle,moving] = asset.clips.map(clip=>mixer.clipAction(clip));
    idle.play();
    document.querySelector('#reference').src=current.image;
    document.querySelector('#details').textContent=labels[current.recipe.gait]+' · '+current.recipe.parts.length+'개 입체 부품';
    status.textContent='';
    select.value=id;
    focus.set(0,modelHeight*0.48,0);
    yaw=0.22; elevation=0.34; distance=Math.max(7.1,modelHeight*2.55);
    placeCamera();
  }
  function go(point) {
    target = new THREE.Vector3(THREE.MathUtils.clamp(point.x,-3.6,3.6),0,THREE.MathUtils.clamp(point.z,-2.6,2.6));
    if (target.distanceTo(actor.position)<0.015) {target=null;marker.visible=false;changeGait(false);return;}
    marker.position.set(target.x,0.012,target.z);
    marker.visible = true;
    changeGait(true);
  }
  let drag = null;
  canvas.addEventListener('pointerdown',e=>{
    if (e.button!==0) return;
    canvas.setPointerCapture(e.pointerId);
    drag={id:e.pointerId,x:e.clientX,y:e.clientY,yaw,elevation,moved:false};
  });
  canvas.addEventListener('pointermove',e=>{
    if (!drag || e.pointerId!==drag.id) return;
    const dx=e.clientX-drag.x, dy=e.clientY-drag.y;
    if(!drag.moved && Math.hypot(dx,dy)<4) return;
    drag.moved=true;
    yaw=drag.yaw-dx*0.009;
    elevation=THREE.MathUtils.clamp(drag.elevation+dy*0.005,0.08,1.1);
    placeCamera();
  });
  canvas.addEventListener('pointercancel',()=>{drag=null;});
  canvas.addEventListener('pointerup',e=>{
    if(!drag || e.pointerId!==drag.id) return;
    const wasClick=!drag.moved;
    drag=null;
    if(!wasClick) return;
    const r=canvas.getBoundingClientRect();
    pointer.set(2*(e.clientX-r.left)/r.width-1,1-2*(e.clientY-r.top)/r.height);
    ray.setFromCamera(pointer,camera);
    const hit=ray.intersectObject(lawn)[0];
    if(hit) go(hit.point);
  });
  canvas.addEventListener('wheel',e=>{
    e.preventDefault();
    distance=THREE.MathUtils.clamp(distance*Math.exp(e.deltaY*0.0015),3.4,12);
    placeCamera();
  },{passive:false});
  canvas.addEventListener('keydown',e=>{
    const dirs={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]};
    if(!(e.key in dirs)) return;
    e.preventDefault();
    const [dx,dz]=dirs[e.key];
    go({x:actor.position.x+dx*Math.cos(yaw)+dz*Math.sin(yaw),z:actor.position.z-dx*Math.sin(yaw)+dz*Math.cos(yaw)});
  });
  select.addEventListener('change',()=>choose(select.value));
  document.querySelector('#center').addEventListener('click',()=>{
    yaw=actor.rotation.y;elevation=0.18;distance=Math.max(4.8,modelHeight*2.38);
    focus.set(actor.position.x,modelHeight*0.5,actor.position.z);placeCamera();
  });
  document.querySelector('#export').addEventListener('click',async e=>{
    const button=e.currentTarget;
    button.disabled=true;
    try{
      const selected=current;
      const clean=makeBuddy(selected.recipe);
      let result;
      try {
        result=await new GLTFExporter().parseAsync(clean.root,{binary:true,animations:clean.clips});
      } finally {
        const geos=new Set(),mats=new Set();
        clean.root.traverse(obj=>{if(obj.isMesh){geos.add(obj.geometry);mats.add(obj.material);}});
        for(const geo of geos) geo.dispose();
        for(const material of mats) material.dispose();
      }
      const link=document.createElement('a');
      link.href=URL.createObjectURL(new Blob([result],{type:'model/gltf-binary'}));
      link.download=selected.id+'.glb';link.click();
      setTimeout(()=>URL.revokeObjectURL(link.href),5000);
      status.textContent='대기·이동 애니메이션이 든 GLB를 저장했습니다.';
    } catch(error){status.textContent='내보내기 실패 · '+error.message;}
    finally{button.disabled=false;}
  });
  choose(samples[0].id);
  renderer.setAnimationLoop(()=>{
    if(resizing) {
      const w=canvas.clientWidth,h=canvas.clientHeight;
      renderer.setSize(w,h,false);camera.aspect=w/h;camera.updateProjectionMatrix();
      resizing=false;
    }
    const dt=Math.min(clock.getDelta(),0.10);
    if(target){
      direction.subVectors(target,actor.position);
      const remaining=direction.length();
      const desired=Math.atan2(direction.x,direction.z);
      const turn=THREE.MathUtils.euclideanModulo(desired-actor.rotation.y+Math.PI,2*Math.PI)-Math.PI;
      actor.rotation.y+=THREE.MathUtils.clamp(turn,-8*dt,8*dt);
      moving.timeScale=Math.max(0.05,Math.cos(turn));
      const step=asset.speed*dt*Math.max(0,Math.cos(turn));
      if(remaining<=Math.max(0.005,step)){
        actor.position.copy(target);target=null;marker.visible=false;changeGait(false);
      } else actor.position.addScaledVector(direction,step/remaining);
    }
    mixer.update(dt);
    renderer.render(scene,camera);
  });
  // Read-only instrumentation for the offline smoke test.
  window.buddyStudy=()=>({id:current.id,gait:current.recipe.gait,walking,position:actor.position.toArray(),
    yaw,heading:actor.rotation.y,phase:mixer.time,speed:asset.speed,joints:Object.fromEntries(asset.root.getObjectByName('Motion').children.map(g=>[g.name,g.quaternion.toArray()])),
    webgl:renderer.capabilities.isWebGL2,draws:renderer.info.render.calls});
}
try { launch(); } catch(error) {
  status.textContent='3D 화면을 열지 못했습니다. WebGL을 지원하는 브라우저에서 열어 주세요.';
  console.error(error);
}
