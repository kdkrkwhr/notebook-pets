import {T,PI,seeded,mesh} from './craft.mjs';

function paint(w,h,draw){
  const c=document.createElement('canvas');c.width=w;c.height=h;draw(c.getContext('2d'),w,h);
  const tex=new T.CanvasTexture(c);tex.colorSpace=T.SRGBColorSpace;tex.anisotropy=8;return tex;
}
export function meadow(p){
  const tex=paint(1152,768,(a,w,h)=>{
    const rand=seeded(309);a.fillStyle='#98ad73';a.fillRect(0,0,w,h);
    for(let i=0;i<170;i++){
      const x=rand()*w,y=rand()*h,r=26+rand()*77;
      const grad=a.createRadialGradient(x,y,0,x,y,r);
      grad.addColorStop(0,i%3?'#6f8e644e':'#c4bd8642');grad.addColorStop(1,'#90a57000');
      a.fillStyle=grad;a.fillRect(x-r,y-r,r*2,r*2);
    }
    for(let i=0;i<6500;i++){
      const x=rand()*w,y=rand()*h,l=1+rand()*4;
      a.strokeStyle=i%3===0?'#e4dca64d':'#506f512e';a.lineWidth=1;a.beginPath();
      a.moveTo(x-l,y-l);a.lineTo(x,y);a.lineTo(x+l*.5,y-l*.72);a.stroke();
    }
    for(let i=0;i<950;i++){a.fillStyle=i%3?'#d8c38760':'#6b805749';a.fillRect(rand()*w,rand()*h,1+rand()*2,1+rand()*2);}
    a.globalCompositeOperation='destination-in';a.fillStyle='#fff';a.beginPath();a.roundRect(0,0,w,h,12);a.fill();
  });
  const o=mesh(p,new T.PlaneGeometry(15.13,9.98),new T.MeshStandardMaterial({map:tex,alphaTest:.55,roughness:1}),0,.007,0);
  o.rotation.x=-PI/2;o.castShadow=false;
}
export function wallpaper(wall,width){
  const tex=paint(256,256,(a,w,h)=>{
    a.fillStyle='#ecdbb9';a.fillRect(0,0,w,h);
    const rand=seeded(73);
    for(let i=0;i<2700;i++){a.fillStyle=i%2?'#886b4b13':'#fffae527';a.fillRect(rand()*w,rand()*h,rand()*3+1,1);}
    for(const [x,y,flip] of [[64,64,1],[192,188,-1]]){
      a.save();a.translate(x,y);a.scale(flip,1);a.strokeStyle='#bca67c';a.lineWidth=2;
      a.beginPath();a.moveTo(-6,23);a.bezierCurveTo(4,8,-3,-4,9,-20);a.stroke();
      for(const [xx,yy,sgn] of [[0,9,-1],[1,0,1],[4,-10,-1]]){
        a.fillStyle='#bea982';a.beginPath();a.moveTo(xx,yy);a.quadraticCurveTo(xx+11*sgn,yy-1,xx+13*sgn,yy-11);a.quadraticCurveTo(xx+2*sgn,yy-11,xx,yy);a.fill();}
      a.restore();}
  });
  tex.wrapS=tex.wrapT=T.RepeatWrapping;tex.repeat.set(width/.98,2.1);
  const o=mesh(wall,new T.PlaneGeometry(width-.10,2.08),new T.MeshStandardMaterial({map:tex,roughness:1}),0,2.23,.121);o.castShadow=false;
}
export function floorGrain(p){
  const tex=paint(1024,768,(a,w,h)=>{
    const r=seeded(271);
    for(let row=0;row<13;row++){
      const y=row*h/13;
      for(let j=0;j<23;j++){
        const x=r()*w,dy=r()*h/13,len=12+r()*130,drift=r()*4-2;
        a.beginPath();a.moveTo(x,y+dy);a.bezierCurveTo(x+len*.34,y+dy+drift,x+len*.66,y+dy-drift,x+len,y+dy);
        a.strokeStyle=j%3?'#936c502c':'#fff4cb48';a.lineWidth=.8+r();a.stroke();
      }
      if(row%2===0){const x=r()*w,yy=y+h/25;for(let j=0;j<3;j++){
        a.strokeStyle='#9f795b35';a.beginPath();a.ellipse(x,yy,5+7*j,1+j,0,0,2*PI);a.stroke();}}
    }
  });
  const o=mesh(p,new T.PlaneGeometry(8.94,6.64),new T.MeshStandardMaterial({map:tex,transparent:true,depthWrite:false}),0,.009,0);
  o.rotation.x=-PI/2;o.castShadow=false;
}
export function pressedPrint(parent,x,y,z,w,h,kind){
  const tex=paint(240,280,(a)=>{
    a.fillStyle=kind?'#f5dec4':'#e8dfbd';a.fillRect(0,0,240,280);
    a.strokeStyle='#ad8e63';a.lineWidth=2;a.strokeRect(12,12,216,256);
    a.strokeStyle='#788468';a.lineWidth=4;a.beginPath();a.moveTo(113,225);a.bezierCurveTo(142,169,98,128,136,61);a.stroke();
    for(const [xx,yy,sign] of [[120,186,-1],[124,153,1],[120,118,-1],[129,85,1]]){
      a.fillStyle=kind?'#a77462':'#889367';a.beginPath();a.moveTo(xx,yy);a.quadraticCurveTo(xx+40*sign,yy-9,xx+40*sign,yy-44);a.quadraticCurveTo(xx+3*sign,yy-39,xx,yy);a.fill();}
    a.fillStyle='#aa9573';a.fillRect(92,244,55,2);
  });
  return mesh(parent,new T.PlaneGeometry(w,h),new T.MeshStandardMaterial({map:tex,roughness:1}),x,y,z);
}
