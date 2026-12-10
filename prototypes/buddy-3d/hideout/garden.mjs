import {T,PI,seeded,group,mesh,box,ball,cap,rod,ring,line,profile,arch,disc,pot,finish,label} from './craft.mjs';
import {meadow} from './surfaces.mjs';

function bookCloth(){
  const c=document.createElement('canvas');c.width=640;c.height=896;
  const a=c.getContext('2d'),random=seeded(42);
  a.fillStyle='#306969';a.fillRect(0,0,640,896);
  for(let i=0;i<16000;i++){a.fillStyle=random()>.5?'#ffffff0c':'#122c3716';a.fillRect(random()*640,random()*896,1+random()*3,1);}
  a.strokeStyle='#d5b877';a.lineWidth=4;a.strokeRect(24,28,592,840);
  a.lineWidth=1.4;a.strokeRect(32,36,576,824);
  for(const [x,y,fx,fy] of [[36,40,1,1],[604,40,-1,1],[36,856,1,-1],[604,856,-1,-1]]){
    a.save();a.translate(x,y);a.scale(fx,fy);a.beginPath();a.moveTo(0,98);a.bezierCurveTo(6,52,30,29,80,10);a.quadraticCurveTo(23,12,0,68);a.stroke();
    for(let j=0;j<4;j++){a.save();a.translate(9+j*11,49-j*8);a.rotate(-.48);a.beginPath();a.ellipse(0,0,3,8,0,0,PI*2);a.fillStyle='#d5b877';a.fill();a.restore();}a.restore();
  }
  a.save();a.translate(320,448);a.strokeStyle='#d8b97b';a.fillStyle='#d8b97b';
  a.lineWidth=3;a.beginPath();a.ellipse(0,0,96,136,0,0,PI*2);a.stroke();
  a.lineWidth=1;a.beginPath();a.ellipse(0,0,88,126,0,0,PI*2);a.stroke();
  a.lineWidth=5;a.beginPath();a.moveTo(0,64);a.bezierCurveTo(15,22,-15,-29,18,-62);a.stroke();
  for(const [x,y,k] of [[0,30,-1],[3,8,1],[0,-13,-1],[7,-36,1]]){
    a.beginPath();a.moveTo(x,y);a.quadraticCurveTo(x+45*k,y-1,x+50*k,y-40);a.quadraticCurveTo(x+9*k,y-33,x,y);a.fill();
  }
  for(const [x,y] of [[-53,-68],[48,65],[-46,58],[46,-73]]){
    a.beginPath();a.moveTo(x,y-7);a.lineTo(x+3,y-2);a.lineTo(x+8,y);a.lineTo(x+2,y+2);a.lineTo(x,y+8);a.lineTo(x-2,y+2);a.lineTo(x-7,y);a.lineTo(x-2,y-2);a.fill();
  }
  a.restore();const t=new T.CanvasTexture(c);t.colorSpace=T.SRGBColorSpace;t.anisotropy=8;return t;
}
function roundWindow(p,x,y,z,r){
  disc(p,x,y,z,r+.13,.12,'#795340');disc(p,x,y,z+.08,r,.09,'#f5cc83');
  for(const k of [-1,0,1]){
    const offset=r*k*.48,half=Math.sqrt(r*r-offset*offset);
    box(p,x+offset,y,z+.14,.045,2*half,.05,'#926344');
  }
  box(p,x,y,z+.15,2*r,.055,.05,'#926344');ring(p,x,y,z+.17,r,.052,'#f8df9e');
}
function cottage(p){
  const house=group(p,'책등 오두막',-2,0,-1.45);
  const body=group(house,'회벽과 목재 골조');
  box(body,0,1.33,0,5.35,2.64,3.64,'#efd5a0',.12);
  profile(body,[[-2.66,2.56],[2.66,2.56],[0,4.68]],3.62,'#e2bd88',-1.81,.035);
  for(const x of [-2.58,2.58])for(const z of [-1.75,1.76])box(body,x,1.36,z,.18,2.62,.20,'#966e4e',.03);
  box(body,0,2.59,1.84,5.28,.14,.13,'#8e6348',.02);
  box(body,0,.32,0,5.45,.60,3.76,'#a79279',.10);
  const rng=seeded(72);
  for(let row=0;row<2;row++)for(let i=0;i<10;i++){
    const x=-2.42+i*.54+(row%2)*.12;
    box(body,x,.13+row*.24,1.89,.49,.20,.11,['#c8b397','#b9a58c','#d4bea2'][Math.floor(rng()*3)],.055);
  }
  for(const x of [-1.96,1.93])rod(body,[x,2.61,1.91],[x*.56,3.40,1.91],.056,.055,'#997453');
  roundWindow(body,.1,3.32,1.85,.39);
  const side=group(body,'측창',2.70,1.58,-.06);side.rotation.y=PI/2;roundWindow(side,0,0,0,.51);
  finish(body);
  const roof=group(house,'금박 천 표지 지붕',0,4.83,0),cloth=bookCloth();
  const width=3.29,drop=2.18,section=Math.hypot(width,drop),pitch=Math.atan2(drop,width);
  for(const side of [-1,1]){
    const cover=group(roof,'제본 표지');cover.rotation.z=-side*pitch;
    const x=side*section/2;
    box(cover,x,-.09,0,section,.32,4.42,'#dabd87',.06);
    for(let i=0;i<5;i++)box(cover,x,-.20+i*.057,0,section+.02,.023,4.46-(i%2)*.035,i%2?'#fae5ad':'#e6cc95',.008);
    box(cover,x,.125,0,section+.15,.17,4.62,'#235550',.06);
    box(cover,x,-.27,0,section+.09,.09,4.55,'#537963',.032);
    const surface=mesh(cover,new T.PlaneGeometry(section-.02,4.50),new T.MeshStandardMaterial({map:cloth,roughness:.96}),x,.214,0);
    surface.rotation.x=-PI/2;
    for(const z of [-2.23,2.23])box(cover,side*(section-.10),.21,z,.32,.035,.15,'#c6a15c',.018);
  }
  rod(roof,[0,.13,-2.33],[0,.13,2.33],.18,.18,'#284f4d',20);
  for(const z of [-2.17,-1.88,1.85,2.14])rod(roof,[0,.13,z-.055],[0,.13,z+.055],.191,.191,'#c29c59',20);
  const ribbon=profile(roof,[[-.19,.04],[.17,.04],[.23,-.74],[.06,-.62],[-.12,-.82]],.055,'#a95349',2.29);
  ribbon.rotation.z=-.10;finish(roof);
  const chimney=group(house,'벽돌 굴뚝',-1.24,3.98,-.8);
  box(chimney,0,.54,0,.64,1.3,.64,'#bd846c',.055);
  for(let i=0;i<5;i++)box(chimney,0,i*.24,0,.67,.034,.67,'#d7a282');
  box(chimney,0,1.22,0,.82,.17,.82,'#886b63',.04);
  box(chimney,0,1.32,0,.49,.04,.48,'#564a4b');finish(chimney);
  const door=group(house,'현관',-.53,0,1.89);
  arch(door,0,.10,0,1.65,2.31,.13,'#735441');arch(door,0,.12,.12,1.45,2.13,.08,'#ad6048');
  for(let i=-3;i<=3;i++){const x=i*.183,h=1.34+Math.sqrt(Math.max(0,.69*.69-x*x));
    box(door,x,.15+h/2,.215,.015,h,.012,'#98583f');}
  disc(door,0,1.7,.225,.234,.04,'#eac781');ring(door,0,1.7,.26,.245,.044,'#785440');
  box(door,0,1.7,.27,.44,.036,.045,'#855d41');box(door,0,1.7,.28,.035,.45,.04,'#855d41');
  ball(door,.47,1.0,.31,.13,.13,.12,'#f6c568');
  box(door,0,.057,.28,1.76,.12,.76,'#c5b08b',.05);finish(door);
  const window=group(house,'꽃이 핀 창가',1.47,1.55,1.91);
  box(window,0,0,0,1.31,1.17,.12,'#805d44',.095);
  box(window,0,0,.075,1.12,.96,.06,'#ffd995',.065);
  box(window,0,0,.13,.065,.96,.07,'#9b7956');box(window,0,0,.13,1.12,.065,.07,'#9b7956');
  for(const x of [-.87,.87]){box(window,x,0,.035,.37,1.17,.12,'#5a8b7b',.035);
    for(let j=0;j<6;j++)box(window,x,-.41+j*.16,.115,.29,.045,.035,'#396c61');}
  box(window,0,-.67,.17,1.58,.23,.46,'#a7714f',.045);
  for(let i=0;i<12;i++){const x=-.65+i*.12;ball(window,x,-.48,.21,.23,.20,.17,i%2?'#749b61':'#597d51');
    if(i%2===0)ball(window,x,-.39,.24,.13,.12,.12,i%4?'#e59b85':'#f6dc99');}
  finish(window);
  const lamp=group(house,'현관등',-1.66,1.67,2);
  rod(lamp,[0,.42,-.1],[0,.42,.22],.035,.035,'#534e42');
  rod(lamp,[0,.42,.19],[0,.26,.19],.025,.025,'#534e42');
  cap(lamp,0,.18,.19,0,.23,.2,'#49635a',6);cap(lamp,0,-.02,.19,.16,.11,.28,'#ffda87',6);
  cap(lamp,0,-.18,.19,.14,.08,.08,'#59645b',6);finish(lamp);
  pot(house,-1.93,0,2.14,1.02);return {door,house};
}

function pine(p,x,z,h,seed){
  const g=group(p,'침엽수',x,0,z),r=seeded(seed);
  cap(g,0,h*.23,0,h*.044,h*.07,h*.47,'#816b51',9);
  for(let i=0;i<5;i++){
    const rad=h*(.245-i*.039),len=h*(.34-i*.025);
    const geo=new T.ConeGeometry(rad,len,24,3),pts=geo.attributes.position;
    const twist=r()*PI;
    for(let k=0;k<pts.count;k++){
      const x=pts.getX(k),z=pts.getZ(k),a=Math.atan2(x,z),u=.5-pts.getY(k)/len;
      const lobe=Math.cos(6*a+twist),fine=Math.cos(12*a+twist*2);
      const scale=1+(.12*lobe+.045*fine)*u;
      pts.setXYZ(k,x*scale,pts.getY(k)-len*u*u*(.11*lobe+.045*fine),z*scale);
    }
    geo.computeVertexNormals();
    const o=mesh(g,geo,['#426d60','#4c7964','#59866a','#6f9471','#80a17a'][i],0,h*(.35+i*.128),0);
    o.rotation.y=twist;
  }
  finish(g);
}
function appleTree(p,x,z,h,seed){
  const g=group(p,'열매나무',x,0,z),r=seeded(seed);
  rod(g,[0,0,0],[.08,h*.70,.02],h*.084,h*.048,'#927450',9);
  for(const side of [-1,1])rod(g,[0,h*.35,0],[side*h*.24,h*.66,.05],h*.045,h*.024,'#9a7850',8);
  const colors=['#739258','#88a464','#678a55','#96ad70','#7f9e60'];
  const clusters=[[0,.75,0,.86],[-.22,.63,0,.58],[.22,.67,0,.60],[-.04,.62,.17,.54],[.13,.84,-.08,.45]];
  for(const [cx,cy,cz,size] of clusters){
    const o=mesh(g,new T.IcosahedronGeometry(1,1),colors[Math.floor(r()*colors.length)],cx*h,cy*h,cz*h);
    o.scale.set(h*size*.5,h*size*.46,h*size*.48);o.rotation.y=r()*PI;
  }
  const foliage=['#87a463','#789955','#94ae72','#799756'];
  for(let i=0;i<19;i++){const a=i*2.4,rad=h*(.29+.055*r()),yy=h*(.67+.16*r());
    const s=.42+r()*.39,o=mesh(g,new T.IcosahedronGeometry(1,0),foliage[i%4],Math.cos(a)*rad,yy,Math.sin(a)*rad);
    o.scale.set(s,s*.65,s*.76);o.rotation.y=a;}
  for(let i=0;i<16;i++){const a=r()*PI*2,rad=h*(.36+.04*r()),yy=h*(.56+.16*r());
    const x=Math.cos(a)*rad,z=Math.sin(a)*rad;
    ball(g,x,yy,z,.22,.24,.22,i%3?'#ce8153':'#ba684a');rod(g,[x,yy+.10,z],[x+.035,yy+.19,z],.012,.012,'#795e42',6);}
  finish(g);
}
function flower(p,x,z,s,col,angle){
  const g=group(p,'들꽃',x,0,z);g.rotation.y=angle;g.scale.setScalar(s);
  rod(g,[0,.02,0],[.04,.36,.01],.016,.012,'#577652',7);
  for(let j=0;j<5;j++){const a=j*PI*.4;ball(g,.042+Math.cos(a)*.075,.35+Math.sin(a)*.047,.014+Math.sin(a)*.05,.105,.065,.105,col);}
  ball(g,.04,.378,.05,.080,.056,.07,'#c49242');
}
function parcel(p){
  const island=group(p,'잔디와 흙 단면');
  box(island,0,-.52,0,15.2,.79,10.0,'#aa8b67',.39);
  box(island,0,-.22,0,15.25,.34,10.08,'#baab79',.14);
  box(island,0,-.108,0,15.33,.22,10.15,'#9cb375',.10);
  finish(island);meadow(p);
  const creek=group(p,'물가와 돌다리');
  const edges=[[-4.93,4.46,6.05],[-3.6,4.25,5.85],[-2.0,3.9,5.6],[-.6,3.47,5.12],[1.1,3.48,5.05],[2.1,3.68,5.31],[3.4,4.05,5.82],[4.94,4.15,6.0]];
  const water=(expand,y,col)=>{
    const coords=[],indices=[];
    for(const [z,l,r] of edges)coords.push(l-expand,y,z,r+expand,y,z);
    for(let i=0;i<edges.length-1;i++){const k=i*2;indices.push(k,k+2,k+1,k+1,k+2,k+3);}
    const geo=new T.BufferGeometry();geo.setAttribute('position',new T.Float32BufferAttribute(coords,3));geo.setIndex(indices);geo.computeVertexNormals();mesh(creek,geo,col);
  };
  water(.22,.012,'#b8b38b');water(.10,.021,'#78aaa3');water(0,.028,'#71b6b0');
  const rnd=seeded(149);
  for(let i=0;i<28;i++){const z=-4.6+rnd()*9.2;const k=edges.findIndex(e=>e[0]>=z);
    const a=edges[k-1],b=edges[k],t=(z-a[0])/(b[0]-a[0]),l=a[1]+(b[1]-a[1])*t;
    if(i%3===0)ball(creek,l+.13,.076,z,.38,.16,.28,'#93a18a');
    else ball(creek,l+.35+rnd()*.82,.039,z,.13+rnd()*.34,.012,.035,'#afd6c7');}
  for(let i=0;i<11;i++){const t=i/10;box(creek,3.24+t*2.25,.10+.13*Math.sin(t*PI),1.27,.203,.14,1.14,i%3?'#bf9466':'#a77f5a',.025);}
  for(const [x,tilt] of [[3.075,.42],[5.66,-.42]]){
    const ramp=box(creek,x,.068,1.27,.41,.065,1.1,'#b58d62',.02);ramp.rotation.z=tilt;}
  for(const z of [.66,1.88]){
    for(const x of [3.25,4.35,5.52])cap(creek,x,.38,z,.068,.078,.65,'#997351',10);
    line(creek,[[3.25,.59,z],[3.81,.48,z],[4.35,.63,z],[4.91,.48,z],[5.52,.59,z]],.032,'#d9bd83');
  }
  finish(creek);
  const path=group(p,'디딤돌');const stones=[[-2.52,1.11,.85],[-2.35,1.86,.73],[-1.98,2.45,.79],[-1.35,2.84,.69],[-.60,2.96,.74],[.23,2.75,.66],[.9,2.44,.73],[1.65,2.07,.77],[2.35,1.69,.64],[2.96,1.35,.62]];
  for(const [x,z,s] of stones){const o=cap(path,x,.037,z,s*.52,s*.54,.073,['#d4c5a1','#c8b996','#ded0aa'][Math.floor(rnd()*3)],8);o.scale.z=.65;o.rotation.y=rnd();}
  finish(path);
}

export function garden(root){
  parcel(root);const {door}=cottage(root);
  pine(root,-6.1,-2.85,4.9,4);pine(root,-4.8,-3.90,3.8,6);pine(root,1.83,-3.67,3.8,1);
  pine(root,6.37,-3.46,4.15,9);appleTree(root,5.97,-1.65,3.8,47);
  const fence=group(root,'울타리');
  for(let i=0;i<13;i++){const x=-6.6+i*.98;box(fence,x,.49,-4.16,.14,.98,.15,'#a68d66',.04);
    cap(fence,x,1.02,-4.16,0,.113,.13,'#c8ad7c',4);}
  for(const y of [.34,.72])box(fence,-.7,y,-4.15,12.0,.105,.12,'#c1a77c',.018);finish(fence);
  const sign=group(root,'우체통',-.62,0,1.31);
  box(sign,0,.48,0,.14,.96,.14,'#9a7554',.03);
  box(sign,0,.96,0,.47,.46,.62,'#68846e',.10);
  box(sign,0,.94,.315,.40,.34,.04,'#bec9a4',.06);
  box(sign,0,1.0,.343,.25,.025,.018,'#586852');
  rod(sign,[.245,1.0,-.03],[.245,1.43,-.03],.024,.024,'#a1644a');
  box(sign,.247,1.37,.07,.04,.15,.23,'#c6775a');finish(sign);
  const board=group(root,'나무 문패',-4.68,0,1.13);board.rotation.y=.16;
  box(board,0,.65,0,.14,1.3,.15,'#866a4d');box(board,0,1.14,0,1.22,.47,.13,'#a77d52',.06);
  label(board,0,1.15,.09,1.09,.30,'책갈피 집');finish(board);
  const thicket=group(root,'꽃과 이끼');const rnd=seeded(89);
  const patches=[[-5.5,1.5,1.1],[-5.8,3.13,.84],[-3.86,.77,.60],[.70,.47,.79],[2.1,-2.48,.94],[5.92,2.95,.95],[2.7,3.82,.82],[-3.9,-3.8,.73]];
  for(const [cx,cz,s] of patches){
    for(let i=0;i<12;i++){const a=rnd()*PI*2,r=rnd()*s;const x=cx+Math.cos(a)*r,z=cz+Math.sin(a)*r;
      ball(thicket,x,.13,z,.33+rnd()*.45,.26+rnd()*.42,.36+rnd()*.38,['#739457','#88a761','#759b68','#a2b87b'][i%4]);
      if(i%3===0)flower(thicket,x,z,.8+rnd()*.7,['#ffedc3','#efb3a2','#c7adc9'][i%3===0?Math.floor(rnd()*3):0],a);}
  }
  for(let i=0;i<38;i++){const x=-6.85+rnd()*13.6,z=-4.4+rnd()*8.8;
    if((x>3.2&&x<6.0)||(x>-5&&x<1&&z<1.1))continue;
    for(let j=-1;j<=1;j++){const t=cap(thicket,x+j*.045,.085,z,.004,.037,.18+j*.024,'#819f63',4);t.rotation.z=-j*.42;}}
  for(const [x,z,s] of [[-6.7,2,.7],[6.45,3.8,.65],[2.9,-.8,.48],[-4.8,3.7,.52]])ball(thicket,x,.17,z,s,.38,s*.77,'#a6a994');
  finish(thicket);
  const bench=group(root,'마당의 독서 벤치',-4.20,0,2.80);bench.rotation.y=.34;
  for(const x of [-.73,.73])for(const z of [-.20,.20])box(bench,x,.24,z,.105,.49,.105,'#826b50',.025);
  for(let i=0;i<3;i++)box(bench,0,.53,-.21+i*.21,1.86,.12,.185,'#ab865d',.032);
  for(const x of [-.75,.75])rod(bench,[x,.42,-.24],[x,.99,-.38],.044,.050,'#81694e');
  const rest=box(bench,0,.89,-.34,1.81,.22,.093,'#af8e66',.045);rest.rotation.x=-.16;
  const book=group(bench,'나들이 공책',-.36,.63,0);book.rotation.y=-.22;
  box(book,0,0,0,.48,.060,.34,'#e1cda1',.018);box(book,0,.038,0,.51,.025,.37,'#617f74',.012);
  box(book,-.16,.051,0,.022,.009,.34,'#c7ae74');
  cap(bench,.49,.67,0,.085,.069,.15,'#c28469');cap(bench,.49,.748,0,.066,.066,.008,'#76503c');
  ring(bench,.576,.682,.002,.047,.013,'#c28469');finish(bench);
  return {door};
}
