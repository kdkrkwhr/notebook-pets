import assert from 'node:assert/strict';
import * as THREE from 'three';
import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js';

// Re-import the actual deliverable. Track the lowest rest-pose vertex of each
// paw through both half-cycles while the character advances at its playback speed.
export async function checkContact(bytes,gait,speed) {
  const gltf = await new GLTFLoader().parseAsync(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength),'');
  const scene = gltf.scene;
  const clip = THREE.AnimationClip.findByName(gltf.animations,'Move');
  const mixer = new THREE.AnimationMixer(scene);
  const action = mixer.clipAction(clip);
  const legNames = ['legFL','legFR','legBL','legBR'].filter(name=>scene.getObjectByName(name));
  assert.equal(legNames.length,{hover:0,biped:2,quadruped:4}[gait]);
  const points = [];
  scene.updateMatrixWorld(true);
  for(const name of legNames) {
    const leg=scene.getObjectByName(name);
    let y=Infinity, point;
    leg.traverse(obj=>{
      if(!obj.isMesh) return;
      const pos=obj.geometry.attributes.position;
      const world=new THREE.Vector3();
      for(let i=0;i<pos.count;i++){
        world.fromBufferAttribute(pos,i).applyMatrix4(obj.matrixWorld);
        if(world.y<y){y=world.y;point={name,obj,index:i};}
      }
    });
    points.push(point);
  }
  action.play();
  const floor={};
  for(const foot of points) {
    const windows=[0,0.5].map(offset=>{
      const samples=[];
      for(let i=0;i<=32;i++){
        const t=clip.duration*(offset+0.05+0.4*i/32);
        mixer.setTime(t);
        scene.updateMatrixWorld(true);
        const p=new THREE.Vector3().fromBufferAttribute(foot.obj.geometry.attributes.position,foot.index)
          .applyMatrix4(foot.obj.matrixWorld);
        p.z+=speed*t;
        samples.push(p);
      }
      return {contactHeight:Math.max(...samples.map(p=>Math.abs(p.y))),
        horizontalSlip:Math.max(...samples.map(p=>Math.hypot(p.x-samples[0].x,p.z-samples[0].z)))};
    });
    const contact=windows.sort((a,b)=>a.contactHeight-b.contactHeight)[0];
    assert(contact.contactHeight<0.005 && contact.horizontalSlip<0.01,JSON.stringify({foot:foot.name,...contact}));
    floor[foot.name]=Object.fromEntries(Object.entries(contact).map(([k,v])=>[k,+v.toFixed(5)]));
  }
  return floor;
}
