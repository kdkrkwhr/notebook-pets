import {T,PI,seeded,group,mesh,box,ball,cap,rod,ring,disc,pot,finish,printTexture} from './craft.mjs';
import {wallpaper,floorGrain,pressedPrint} from './surfaces.mjs';

const wood='#ad7d51',dark='#765740', linen='#eedeb4';
function cloth(p,x,y,z,w,d,kind){
  const c=document.createElement('canvas');c.width=600;c.height=440;
  const a=c.getContext('2d'),r=seeded(41);
  a.fillStyle=kind==='rug'?'#bc755d':'#56817a';a.fillRect(0,0,600,440);
  for(let i=0;i<32000;i++){
    a.fillStyle=r()>.5?'#fff4d710':'#443c3c16';a.fillRect(r()*600,r()*440,1+r()*3,1);
  }
  if(kind==='rug'){
    a.translate(300,220);
    for(const [rx,ry,lw,color] of [[271,185,22,'#eed5a3'],[251,165,6,'#737f6a'],[205,126,4,'#e5b994'],[114,77,2,'#eed5a3']]){
      a.strokeStyle=color;a.lineWidth=lw;a.beginPath();a.ellipse(0,0,rx,ry,0,0,PI*2);a.stroke();}
    for(let i=0;i<40;i++){const t=i*PI/20;a.save();a.translate(239*Math.cos(t),155*Math.sin(t));a.rotate(t);a.fillStyle='#eed5a3';a.fillRect(-7,-2,14,4);a.restore();}
    for(let i=0;i<8;i++){a.save();a.rotate(i*PI/4);a.beginPath();a.moveTo(0,-10);a.quadraticCurveTo(24,-33,0,-55);a.quadraticCurveTo(-24,-33,0,-10);a.fillStyle=i%2?'#e9bd91':'#8b8d73';a.fill();a.restore();}
    a.globalCompositeOperation='destination-in';a.fillStyle='#fff';a.beginPath();a.ellipse(0,0,298,217,0,0,2*PI);a.fill();
  }else{
    for(let y=5;y<440;y+=47){a.strokeStyle='#d6c49b';a.lineWidth=2;a.beginPath();a.moveTo(0,y);
      for(let x=0;x<=600;x+=18)a.lineTo(x,y+(Math.round(x/18)%2)*8);a.stroke();}
    for(let y=26;y<430;y+=47)for(let x=15;x<600;x+=32){
      a.fillStyle='#bdc6a3';a.beginPath();a.moveTo(x,y-3);a.lineTo(x+4,y);a.lineTo(x,y+3);a.lineTo(x-4,y);a.fill();}
    for(const x of [15,24,575,584]){a.fillStyle='#d6c49b';a.fillRect(x,0,3,440);}
  }
  const tex=new T.CanvasTexture(c);tex.colorSpace=T.SRGBColorSpace;tex.anisotropy=4;
  const o=mesh(p,new T.PlaneGeometry(w,d),new T.MeshStandardMaterial({map:tex,transparent:kind==='rug',alphaTest:kind==='rug'?.2:0,roughness:1}),x,y,z);
  o.rotation.x=-PI/2;o.castShadow=false;return o;
}
function landscape(){
  const c=document.createElement('canvas');c.width=c.height=384;
  const a=c.getContext('2d'),g=a.createLinearGradient(0,0,0,384);g.addColorStop(0,'#a9c6bb');g.addColorStop(.6,'#f1deb0');g.addColorStop(1,'#e7d298');a.fillStyle=g;a.fillRect(0,0,384,384);
  a.fillStyle='#f7e4ab';a.beginPath();a.arc(255,106,33,0,PI*2);a.fill();
  for(let row=0;row<3;row++){a.fillStyle=['#b0c19d','#8eab8a','#738e73'][row];
    a.beginPath();a.moveTo(0,384);for(let x=0;x<=390;x+=8)a.lineTo(x,208+row*39+23*Math.sin(x/75+row*1.5));a.lineTo(384,384);a.fill();
    if(row===1)for(let i=0;i<12;i++){const x=i*39-15,y=244+25*Math.sin(i);a.beginPath();a.moveTo(x,y-39);a.lineTo(x+15,y+3);a.lineTo(x-15,y+3);a.fill();}}
  return c;
}
function shell(root){
  const g=group(root,'나무 마루와 벽');box(g,0,-.32,0,9.13,.58,6.86,'#9a7657',.18);
  const colors=['#d9b488','#dfbc93','#d3ae82','#dfbf97'];
  const r=seeded(76);
  for(let j=0;j<13;j++){
    const z=-3.12+j*.512,off=j%3*.64,ends=[-4.48,-2.6+off,.15+off,2.60+off,4.48];
    for(let i=1;i<ends.length;i++){const w=ends[i]-ends[i-1]-.025,x=(ends[i]+ends[i-1])/2;
      box(g,x,-.04,z,w,.082,.493,colors[Math.floor(r()*4)],.016);}
  }
  const back=group(g,'뒷벽',0,0,-3.34),left=group(g,'옆벽',-4.49,0,0);left.rotation.y=PI/2;
  for(const [wall,w] of [[back,9.04],[left,6.73]]){
    box(wall,0,1.67,0,w,3.34,.18,'#ead8af',.05);box(wall,0,.56,.09,w,1.12,.105,'#9bada0',.02);
    for(let x=-w/2+.23;x<w/2;x+=.43){
      box(wall,x,.57,.158,.022,1.01,.023,'#7f9588');box(wall,x,2.22,.10,.027,2.03,.016,'#e0cba4');}
    box(wall,0,1.13,.14,w+.02,.12,.20,'#ad8861',.026);box(wall,0,.08,.16,w,.14,.18,'#a18161',.023);
    box(wall,0,3.36,0,w+.10,.14,.30,'#b5936c',.035);wallpaper(wall,w);
  }
  finish(g);floorGrain(root);
  const window=group(root,'둥근 풍경창',-4.37,2.13,-.62);window.rotation.y=PI/2;
  disc(window,0,0,0,.95,.12,'#9f7757');
  const pano=landscape(),tex=new T.CanvasTexture(pano);tex.colorSpace=T.SRGBColorSpace;
  mesh(window,new T.CircleGeometry(.815,64),new T.MeshStandardMaterial({map:tex,roughness:1}),0,0,.071);
  ring(window,0,0,.10,.84,.079,'#e4c99a');ring(window,0,0,.12,.94,.031,'#8c694d');
  box(window,0,0,.14,.046,1.62,.04,'#dfc49a');box(window,0,-.10,.14,1.63,.045,.04,'#dfc49a');
  box(window,0,-.94,.13,2.24,.11,.48,'#b79367',.035);
  for(const sign of [-1,1]){const folds=group(window,'리넨 커튼',sign*.93,0,.12);folds.rotation.z=-sign*.10;
    for(let i=0;i<3;i++)ball(folds,sign*(i*.078),-.03,.07,.16,.96-i*.11,.10,i%2?'#e1bd96':'#f0d4b0');}
  finish(window);
}
function bed(root){
  const g=group(root,'버디의 침대',-2.83,0,-1.26);
  for(const x of [-.92,.92])for(const z of [-1.46,1.46]){
    box(g,x,.42,z,.15,.82,.15,dark,.045);ball(g,x,.87,z,.22,.19,.22,wood);}
  box(g,0,.39,0,1.98,.28,3.12,wood,.09);
  box(g,0,.94,-1.48,1.92,1.02,.13,'#ac815a',.12);
  box(g,0,.70,0,1.90,.40,2.95,linen,.15);
  box(g,0,.90,.46,1.90,.24,1.98,'#62847b',.104);
  cloth(g,0,1.026,.47,1.78,1.85,'blanket');
  box(g,0,1.021,-.44,1.89,.07,.19,'#d7caaa',.032);
  box(g,0,.98,-.97,1.36,.30,.73,'#f6e4bf',.14).rotation.x=-.12;
  const pillow=box(g,-.49,1.09,-1.05,.44,.36,.40,'#cb896d',.10);pillow.rotation.z=.15;
  for(let j=0;j<10;j++){const x=-.78+j*.173;
    rod(g,[x,.915,1.47],[x+.02,.79,1.49],.018,.012,'#dfcba6',7);}
  finish(g);
}
function book(p,x,y,z,w,h,d,c,lean=0){
  const b=group(p,'책',x,y,z);b.rotation.z=lean;box(b,0,h/2,0,w,h,d,c,.016);
  box(b,0,h*.19,d/2+.003,w*.82,.018,.015,'#dfc791');
  box(b,0,h*.80,d/2+.003,w*.80,.013,.015,'#dfc791');return b;
}
function shelves(root){
  const g=group(root,'작은 서가',-.66,0,-2.70);
  box(g,0,1.02,-.18,1.58,2.04,.19,'#97734f',.06);
  for(const x of [-.75,.75])box(g,x,1.05,0,.12,2.1,.65,wood,.034);
  for(const y of [.16,.81,1.48,2.08])box(g,0,y,0,1.63,.105,.67,wood,.027);
  const shades=['#818c76','#b97764','#537b75','#d0aa72','#916e71','#b29b69'];
  for(let row=0;row<3;row++)for(let i=0;i<(row===2?3:6);i++){
    const x=-.58+.207*i;
    book(g,x,[.22,.87,1.54][row],.02,.138+(i%2)*.026,.40+((i+row)%3)*.062,.41,shades[(i+row*2)%6],i===5?-.13:0);}
  pot(g,.37,1.55,.02,.49,'#c99074');pot(g,-.39,2.14,0,.78,'#d0b184');
  finish(g);
}
function studio(root){
  const g=group(root,'그림 그리는 책상',2.15,0,-2.32);
  box(g,0,.97,0,2.72,.16,1.01,'#be976e',.064);
  for(const x of [-1.13,1.13])for(const z of [-.33,.33])rod(g,[x*1.03,.02,z*1.15],[x,.93,z],.066,.084,wood);
  box(g,.75,.75,.04,.84,.26,.75,'#a57e5b',.035);ball(g,.75,.75,.44,.095,.095,.085,'#dbb36b');
  const papers=group(g,'스케치북',-.19,1.065,.08);papers.rotation.y=.15;
  box(papers,0,0,0,1.00,.06,.63,'#a06750',.026);
  for(const sign of [-1,1]){const page=box(papers,sign*.241,.047,0,.465,.045,.58,'#f4e3bb',.022);page.rotation.z=-sign*.035;
    for(let i=0;i<3;i++)box(papers,sign*.23,.073,-.13+i*.08,.27,.005,.012,'#c8b594');}
  cap(g,.91,1.22,-.20,.15,.13,.35,'#728d7e');
  for(let i=0;i<5;i++){const x=.82+i*.045;rod(g,[.9,1.2,-.2],[x,1.54+(i%2)*.11,-.17-i*.02],.015,.016,['#ad604d','#cda44f','#657d70'][i%3]);}
  cap(g,-.94,1.085,-.19,.23,.26,.08,dark);
  rod(g,[-.94,1.12,-.19],[-.98,1.74,-.21],.037,.037,'#ad9059');
  rod(g,[-.98,1.74,-.21],[-.69,1.94,-.10],.035,.035,'#ad9059');
  cap(g,-.66,1.83,-.09,.096,.273,.23,'#52786c');cap(g,-.66,1.713,-.09,.247,.247,.014,'#ffe2a2');
  const chair=group(g,'스툴',.03,0,.88);cap(chair,0,.56,0,.37,.34,.12,'#ad835b');
  cap(chair,0,.64,0,.32,.34,.09,'#8a9e83');
  for(const [x,z] of [[-.20,.16],[.20,.16],[0,-.24]])rod(chair,[x*1.35,.02,z*1.35],[x,.54,z],.047,.054,wood);
  finish(g);
  const frame=group(root,'나의 첫 그림',2.16,2.16,-3.19);
  box(frame,0,0,0,1.57,1.42,.13,dark,.06);box(frame,0,0,.071,1.42,1.27,.05,'#dec18a',.027);
  box(frame,0,0,.102,1.33,1.18,.04,'#f5e6c7',.015);
  const c=document.createElement('canvas');c.width=c.height=448;
  const photo=printTexture(frame,0,0,.131,1.02,1.02,c);finish(frame);
  let revision=0;
  function setPortrait(src){
    const token=++revision,img=new Image();
    return new Promise((resolve,reject)=>{img.onload=()=>{
      if(token===revision){const a=c.getContext('2d');a.fillStyle='#fffaf0';a.fillRect(0,0,448,448);
        const ratio=420/Math.max(img.width,img.height);
        a.drawImage(img,(448-img.width*ratio)/2,(448-img.height*ratio)/2,img.width*ratio,img.height*ratio);photo.material.map.needsUpdate=true;}
      resolve();};img.onerror=reject;img.src=src;});
  }
  return setPortrait;
}
export function room(root){
  shell(root);bed(root);shelves(root);const setPortrait=studio(root);
  const gallery=group(root,'압화 표본 액자',-2.80,2.27,-3.16);
  for(const [x,y,s,k] of [[-.48,.13,.78,0],[.44,-.12,.65,1]]){
    box(gallery,x,y,0,s,s*1.16,.09,'#987a57',.026);
    pressedPrint(gallery,x,y,.050,s-.09,s*1.16-.09,k);
  }
  finish(gallery);
  const carpet=group(root,'직조 러그',.12,0,.88);cloth(carpet,0,.026,0,4.22,2.73,'rug');
  const lamp=group(root,'독서등',-1.40,0,-2.32);
  cap(lamp,0,.08,0,.29,.36,.14,'#a1835c');rod(lamp,[0,.1,0],[0,1.82,0],.047,.04,'#a58a55');
  cap(lamp,0,1.95,0,.22,.44,.53,'#e8bd81',12);cap(lamp,0,1.69,0,.42,.40,.035,'#ffdfa2',12);finish(lamp);
  const chest=group(root,'여행 상자',3.40,0,.76);chest.rotation.y=-.12;
  box(chest,0,.37,0,1.33,.67,.91,'#ab8559',.08);box(chest,0,.75,0,1.40,.16,.97,'#b99a69',.06);
  for(const x of [-.43,.43]){box(chest,x,.41,.462,.09,.52,.03,'#7c6753');box(chest,x,.84,0,.091,.024,.93,'#816d57');}
  box(chest,0,.56,.48,.12,.20,.04,'#dcc08b',.02);finish(chest);
  const plant=pot(root,3.60,0,-.57,1.24,'#ba8971');finish(plant);
  const exit=group(root,'현관 매트',-.25,0,2.91);
  box(exit,0,.032,0,1.76,.05,.62,'#a89470',.022);for(let i=-3;i<=3;i++)box(exit,i*.20,.06,0,.052,.01,.47,'#667f72');finish(exit);
  return {exit,setPortrait};
}
