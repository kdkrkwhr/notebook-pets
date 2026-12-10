import * as T from 'three';
import {RoundedBoxGeometry} from 'three/addons/geometries/RoundedBoxGeometry.js';
import {mergeGeometries} from 'three/addons/utils/BufferGeometryUtils.js';

export {T};
export const PI=Math.PI;
export function seeded(seed) {
  return ()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
}
const palette=new Map(),geometries=new Map();
function cached(key,make){if(!geometries.has(key))geometries.set(key,make());return geometries.get(key);}
export function material(color){
  if (typeof color !== 'string') return color;
  if(!palette.has(color))palette.set(color,new T.MeshStandardMaterial({color,roughness:0.88}));
  return palette.get(color);
}
export function group(parent,name,x=0,y=0,z=0){
  const g=new T.Group();g.name=name;g.position.set(x,y,z);parent.add(g);return g;
}
export function mesh(p,geo,col,x=0,y=0,z=0){
  const o=new T.Mesh(geo,material(col));o.position.set(x,y,z);o.castShadow=true;o.receiveShadow=true;p.add(o);return o;
}
export function box(p,x,y,z,w,h,d,c,r=0){
  const geo=r?cached([w,h,d,r].join('/'),()=>new RoundedBoxGeometry(w,h,d,2,Math.min(r,w/2,h/2,d/2))):cached('cube',()=>new T.BoxGeometry(1,1,1));
  const o=mesh(p,geo,c,x,y,z);if(!r)o.scale.set(w,h,d);return o;
}
export function ball(p,x,y,z,w,h,d,c){
  const o=mesh(p,cached('orb',()=>new T.SphereGeometry(1,16,12)),c,x,y,z);o.scale.set(w/2,h/2,d/2);return o;
}
export function cap(p,x,y,z,top,bottom,height,color,n=20){
  return mesh(p,cached(['c',top,bottom,height,n].join('/'),()=>new T.CylinderGeometry(top,bottom,height,n)),color,x,y,z);
}
export function rod(p,a,b,r1,r2,c,n=12){
  const A=new T.Vector3(...a),B=new T.Vector3(...b),v=B.clone().sub(A),mid=A.addScaledVector(v,.5);
  const o=cap(p,mid.x,mid.y,mid.z,r2,r1,v.length(),c,n);
  o.quaternion.setFromUnitVectors(new T.Vector3(0,1,0),v.normalize());return o;
}
export function ring(p,x,y,z,r,t,c){
  return mesh(p,cached(['ring',r,t].join('/'),()=>new T.TorusGeometry(r,t,8,48)),c,x,y,z);
}
export function line(p,coords,width,c){
  const curve=new T.CatmullRomCurve3(coords.map(v=>new T.Vector3(...v)));
  return mesh(p,new T.TubeGeometry(curve,Math.max(8,coords.length*4),width,6,false),c);
}
export function profile(p,points,depth,col,z=0,bevel=0){
  const shape=new T.Shape(points.map(([x,y])=>new T.Vector2(x,y)));
  const geo=new T.ExtrudeGeometry(shape,{depth,bevelEnabled:bevel>0,bevelSegments:2,bevelSize:bevel,bevelThickness:bevel,curveSegments:20});
  return mesh(p,geo,col,0,0,z);
}
export function arch(p,x,y,z,w,h,depth,c){
  const r=w/2, points=[[-r,0],[r,0],[r,h-r]];
  for(let i=0;i<=24;i++)points.push([r*Math.cos(PI*i/24),h-r+r*Math.sin(PI*i/24)]);
  const arch=profile(p,points,depth,c);arch.position.set(x,y,z);return arch;
}
export function disc(p,x,y,z,r,thick,c){
  const o=cap(p,x,y,z,r,r,thick,c,48);o.rotation.x=PI/2;return o;
}
export function rug(p,x,z,r,y,color){
  return cap(p,x,y,z,r,r,.018,color,64);
}
export function pot(p,x,y,z,s,color='#b8694c'){
  const g=group(p,'화분',x,y,z);g.scale.setScalar(s);
  cap(g,0,.24,0,.26,.19,.48,color);
  cap(g,0,.46,0,.285,.285,.10,color);
  cap(g,0,.516,0,.245,.245,.014,'#58433b');
  const greens=['#466e4f','#69915c','#87a969','#326b57'];
  for(let i=0;i<9;i++){
    const a=i*2.4, len=.34+i%3*.09;
    const l=ball(g,Math.sin(a)*.15,.55+len*.35,Math.cos(a)*.15,.18,len,.12,greens[i%4]);
    l.rotation.z=-Math.sin(a)*.72;l.rotation.x=Math.cos(a)*.72;
  }
  return g;
}
// Keep each furniture item or architectural element independently movable. Batch
// opaque colored meshes inside it into a single vertex-colored buffer.
const baked=new T.MeshStandardMaterial({vertexColors:true,roughness:.89});
export function finish(g){
  g.updateWorldMatrix(true,true);
  const inv=g.matrixWorld.clone().invert(),buffers=[],old=[];
  g.traverse(o=>{
    if (!o.isMesh || !o.material.color || o.material.map || o.material.transparent || o.material.emissive?.getHex()) return;
    let geo=o.geometry.index?o.geometry.toNonIndexed():o.geometry.clone();
    geo.computeBoundingBox();
    const pos=geo.attributes.position,colors=new Float32Array(pos.count*3),bc=o.material.color;
    const lo=geo.boundingBox.min.y,span=geo.boundingBox.max.y-lo;
    for(let i=0;i<pos.count;i++){
      const u=span>0?(pos.getY(i)-lo)/span:.5;
      colors[i*3]=bc.r*(.84+.19*u);
      colors[i*3+1]=bc.g*(.86+.16*u);
      colors[i*3+2]=bc.b*(.90+.12*u);
    }
    geo.applyMatrix4(new T.Matrix4().multiplyMatrices(inv,o.matrixWorld));
    geo.setAttribute('color',new T.BufferAttribute(colors,3));geo.deleteAttribute('uv');
    geo.clearGroups();buffers.push(geo);old.push(o);
  });
  if(!buffers.length)return g;
  const geo=mergeGeometries(buffers,false);
  for(const o of old)o.removeFromParent();
  for(const b of buffers)b.dispose();
  if(!geo)throw Error('Cannot assemble '+g.name);
  const o=mesh(g,geo,baked);o.name=g.name+' · geometry';return g;
}
export function printTexture(p,x,y,z,w,h,canvas){
  const tex=new T.CanvasTexture(canvas);tex.colorSpace=T.SRGBColorSpace;tex.anisotropy=4;
  const o=mesh(p,new T.PlaneGeometry(w,h),new T.MeshStandardMaterial({map:tex,roughness:.93}),x,y,z);
  o.castShadow=false;return o;
}
export function label(p,x,y,z,w,h,text,ink='#513e31',paper='#ebcc89'){
  const c=document.createElement('canvas');c.width=512;c.height=144;const ctx=c.getContext('2d');
  ctx.fillStyle=paper;ctx.fillRect(0,0,512,144);
  ctx.fillStyle=ink;ctx.font='bold 68px "Malgun Gothic", sans-serif';ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillText(text,256,73,480);
  return printTexture(p,x,y,z,w,h,c);
}
