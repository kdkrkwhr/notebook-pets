const locations={
  yard:{bounds:[-7.05,7.05,-4.40,4.55],blocks:[
    [-4.96,.97,-3.65,.74],[-6.51,-5.65,-3.45,-2.25],[-5.26,-4.35,-4.4,-3.47],
    [1.47,2.2,-4.15,-3.12],[5.60,6.38,-2.13,-1.22],[6.01,6.73,-3.85,-3.07],
    [-.93,-.29,.99,1.65],[-5.05,-4.28,.80,1.46],[-4.29,-3.58,.40,1.09],[-5.40,-3.02,2.04,3.47]],
    door:[-2.53,1.06],spawn:[-.88,2.46]},
  room:{bounds:[-4.03,4.02,-2.85,3.02],blocks:[
    [-4.03,-1.64,-2.85,.50],[-1.65,.30,-2.85,-2.13],
    [-1.76,-1.06,-2.68,-1.95],[.52,3.85,-2.85,-1.63],[1.59,2.76,-1.95,-.82],
    [2.45,4.02,.05,1.45],[3.11,4.02,-1.07,-.1]],door:[-.25,2.81],spawn:[-.25,2.12]}
};
export const locationData=locations;
const step=.24;
const edges=[[-5,4.46,6.05],[-3.6,4.25,5.85],[-2,3.9,5.6],[-.6,3.47,5.12],[1.1,3.48,5.05],[2.1,3.68,5.31],[3.4,4.05,5.82],[5,4.15,6.0]];
function river(z){
  const i=edges.findIndex(p=>p[0]>=z),a=edges[i-1],b=edges[i],t=(z-a[0])/(b[0]-a[0]);
  return [a[1]+(b[1]-a[1])*t-.17,a[2]+(b[2]-a[2])*t+.17];
}
export function walkable(place,x,z){
  const {bounds:[l,r,b,f],blocks}=locations[place];if(x<l||x>r||z<b||z>f)return false;
  if(blocks.some(([l,r,b,f])=>x>=l&&x<=r&&z>=b&&z<=f))return false;
  if(place==='yard' && (z<.97||z>1.57)){const [lo,hi]=river(z);if(x>=lo&&x<=hi)return false;}
  return true;
}
function visible(place,a,b){
  // Split at every scenery boundary; within each interval the bank edges
  // are straight lines. This also catches arbitrarily narrow corner cuts.
  const cuts=[0,1],dx=b[0]-a[0],dz=b[1]-a[1];
  const split=(start,delta,edge)=>{if(delta){const t=(edge-start)/delta;if(t>0&&t<1)cuts.push(t);}};
  for(const [l,r,n,s] of locations[place].blocks){
    split(a[0],dx,l);split(a[0],dx,r);split(a[1],dz,n);split(a[1],dz,s);
  }
  if(place==='yard'){
    split(a[1],dz,.97);split(a[1],dz,1.57);
    for(let i=1;i<edges.length;i++){
      const prev=edges[i-1],next=edges[i];split(a[1],dz,next[0]);
      for(const j of [1,2]){
        const slope=(next[j]-prev[j])/(next[0]-prev[0]);
        split(a[0]-slope*a[1],dx-slope*dz,prev[j]-slope*prev[0]+(j===1?-.17:.17));
      }
    }
  }
  cuts.sort((u,v)=>u-v);
  for(let i=1;i<cuts.length;i++){const t=(cuts[i-1]+cuts[i])/2;
    if(!walkable(place,a[0]+dx*t,a[1]+dz*t))return false;}
  return true;
}
export function route(place,start,end){
  if(!walkable(place,...end))return [];
  if(visible(place,start,end))return [end];
  const key=(x,z)=>x+','+z, point=([x,z])=>[x*step,z*step];
  const first=start.map(v=>Math.round(v/step));
  let seed=first;
  if(!walkable(place,...point(seed))||!visible(place,start,point(seed))){
    seed=null;
    for(const [dx,dz] of [[0,1],[1,0],[0,-1],[-1,0],[1,1],[-1,-1],[1,-1],[-1,1]]){
      const c=[first[0]+dx,first[1]+dz];if(walkable(place,...point(c))&&visible(place,start,point(c))){seed=c;break;}}
    if(!seed)return [];
  }
  const pending=[seed],prev=new Map([[key(...seed),null]]);
  let last;
  for(let i=0;i<pending.length;i++){
    const cur=pending[i],pos=point(cur);
    if(Math.hypot(pos[0]-end[0],pos[1]-end[1])<step*1.65 && visible(place,pos,end)){last=cur;break;}
    for(const [dx,dz] of [[1,0],[0,1],[-1,0],[0,-1],[1,1],[-1,1],[-1,-1],[1,-1]]){
      const c=[cur[0]+dx,cur[1]+dz],k=key(...c);
      if(prev.has(k)||!walkable(place,...point(c))||!visible(place,pos,point(c)))continue;
      prev.set(k,cur);pending.push(c);}
  }
  if(!last)return [];
  const nodes=[end];while(last){nodes.push(point(last));last=prev.get(key(...last));}nodes.reverse();
  const result=[];let from=start;
  for(let i=0;i<nodes.length;){let j=i;while(j+1<nodes.length&&visible(place,from,nodes[j+1]))j++;
    result.push(nodes[j]);from=nodes[j];i=j+1;}
  return result;
}
export function height(place,x,z){
  if(place==='yard' && z>=.69 && z<=1.85){
    if(x>=2.88&&x<3.24)return .17*(x-2.88)/.36;
    if(x>=3.24&&x<=5.49)return .17+.13*Math.sin(Math.PI*(x-3.24)/2.25);
    if(x>5.49&&x<=5.87)return .17*(5.87-x)/.38;
  }
  return 0;
}
