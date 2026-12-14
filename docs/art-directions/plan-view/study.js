// Orthographic art sandbox. Coordinates are in a fixed ground plane, 80 units per tile.
const canvas = document.querySelector('canvas'), screen = canvas.getContext('2d');
const layer = document.createElement('canvas'), frame = document.createElement('canvas');
const PI = Math.PI, tau = PI*2;
let c, mode, scale, ink, rock, light, shade, floor, gold, red, cloth, white;
let print, pixel, real, comic, seed, angle=.61, north=false, faces=true, grid=false, fall=0;
function rnd(){ seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296 }
function pick(a){return a[Math.floor(rnd()*a.length)]}
function local(x,y,a,fn){c.save();c.translate(x,y);c.rotate(a);fn();c.restore()}
function paint(f,b,w=2){if(f){c.fillStyle=f;c.fill()} if(b){c.strokeStyle=b;c.lineWidth=w;c.stroke()}}
function box(x,y,w,h,f,b,t=2,r=0){c.beginPath();c.roundRect(x,y,w,h,r);paint(f,b,t)}
function oval(x,y,w,h,f,b,t=2){c.beginPath();c.ellipse(x,y,w,h,0,0,tau);paint(f,b,t)}
function poly(p,f,b,t=2){c.beginPath();c.moveTo(...p[0]);for(const pt of p.slice(1))c.lineTo(...pt);if(f)c.closePath();paint(f,b,t)}
function line(x,y,X,Y,b,w=2){poly([[x,y],[X,Y]],null,b,w)}
function glow(x,y,r,center,end='#0000'){let g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,center);g.addColorStop(1,end);return g}
function star(x,y,r,n,col,inner=.45){poly(Array.from({length:2*n},(_,i)=>[x+Math.sin(PI*i/n)*r*(i%2?inner:1),y+Math.cos(PI*i/n)*r*(i%2?inner:1)]),col)}
function hatch(x,y,w,h,gap=5){
  for(let i=0;i<w;i+=gap)line(x+i,y+h,x+i+h*.48,y+rnd()*h*.4,ink,.9+rnd())
}
function slab(x,y,w,h,color,wall=false){
  const k=print?3:comic?5:1.6;
  const points=[[x+k,y+rnd()*k],[x+w-k,y],[x+w,y+k],[x+w-rnd()*k,y+h-k],[x+w-k,y+h],[x+k,y+h-rnd()*k],[x,y+h-k],[x,y+k]];
  poly(points,color,ink,comic?3:print?1.35:1.8);
  c.save();c.clip();
  if(real){
    box(x,y,w,h,glow(x+w*rnd(),y+h*rnd(),w,'#fff5dc24','#0b060529'));
    for(let i=0;i<w*h/65;i++)oval(x+rnd()*w,y+rnd()*h,rnd()*3,rnd()*2,pick(['#0002','#fff1','#04010024']));
    poly(points,null,'#14101477',6);
    line(x+3,y+3,x+w-5,y+3,'#fff5cd59',1.4);
    line(x+3,y+3,x+3,y+h-5,'#fff8cb36',1.2);
  }
  if(print){
    if(wall||rnd()<.17)hatch(x,y,w,wall?h*.65:7,wall?4:6);
    for(let i=0;i<w*h/250;i++)oval(x+rnd()*w,y+rnd()*h,rnd()*1.25,rnd(),ink);
  }
  if(comic||pixel){
    poly([[x,y],[x+5,y+h-7],[x+w*.64,y+h-4],[x+w,y+h-14],[x+w,y+h],[x,y+h]],wall?shade:'#04102a70');
    if(wall||rnd()<.22)line(x+6,y+3,x+w*(.4+rnd()*.48),y+3,wall?light:'#ffffff25',pixel?4:2);
  }
  if(rnd()<.26&&w>22)poly([[x+w*.4,y],[x+w*.48,y+h*.19],[x+w*.42,y+h*.21],[x+w*.56,y+h*.49]],null,ink,print?1:1.6);
  c.restore()
}
const cells=new Set();
function solid(x,y){return cells.has(x+','+y)}
function wall(x,y){
  const mask=[[0,-1],[1,0],[0,1],[-1,0]].map(([dx,dy])=>!solid(x+dx,y+dy));
  local(x*80+40,y*80+40,0,()=>{
    box(-40,-40,80,80,ink);
    const depth=faces?23:0;
    for(let j=0;j<4;j++) if(mask[j]&&faces)local(0,0,j*PI/2,()=>{
      const a=mask[(j+3)%4]?depth:0,b=mask[(j+1)%4]?depth:0;
      c.save();
      poly([[-40,-40],[40,-40],[40-b,-17],[-40+a,-17]],shade);
      c.clip();
      for(let row=0;row<2;row++)for(let p=-40-row*20;p<40;p+=40){
        box(p,-40+row*11,40,11,print?white:row?rock:shade,ink,1.5);
        if(print)hatch(p,-40+row*11,40,10,3);
        else line(p+3,-32+row*11,p+37,-32+row*11,light,1.5);
      }
      line(-40,-39,40,-39,ink,4);
      line(-40,-40,-40+a,-17,ink,3);line(40,-40,40-b,-17,ink,3);
      c.restore()
    });
    let x0=mask[3]?depth-40:-40,y0=mask[0]?depth-40:-40;
    let w=(mask[1]?40-depth:40)-x0,h=(mask[2]?40-depth:40)-y0;
    slab(x0,y0,w,h,print?ink:rock,true);
    if(print)line(x0+4,y0+3,x0+w-4,y0+3,white,1);
    if(mask.filter(Boolean).length>1)oval(0,0,6,6,gold,ink,2)
  })
}
function ring(x,y,r){
  oval(x,y,r,r,null,ink,7);oval(x,y,r,r,null,light,3)
}
function chain(x,y,count,dx,dy){
  for(let i=0;i<count;i++)local(x+dx*i+Math.sin(i*.65)*8,y+dy*i,Math.atan2(dy,dx),()=>{
    oval(0,0,10,i%2?5:2,null,ink,5);oval(0,0,10,i%2?5:2,null,light,2)
  })
}
function chest(x,y){
  local(x,y,0,()=>{
    box(-59,-39,118,78,'#08050b66',null,0,9);
    box(-54,-34,108,68,ink,ink,4,5);
    for(let i=0;i<5;i++){
      box(-51,-31+13*i,102,12,red,ink,1);
      if(!pixel)line(-46,-29+13*i,46,-29+13*i,print?ink:'#ffdd9444',1.6)
    }
    for(let i of [-44,-25,25,44]){
      box(i-5,-34,10,68,gold,ink,2,2);
      for(let j of [-28,0,28])oval(i,j,2,2,ink)
    }
    box(-11,19,22,18,gold,ink,3,3);oval(0,26,3,3,ink);line(0,26,0,33,ink,3)
  })
}
function bone(x,y,a){
  local(x,y,a,()=>{
    line(-16,0,16,0,ink,9);line(-16,0,16,0,white,4);
    for(let i of [-1,1])for(let j of [-1,1])oval(i*16,j*3,4,4,white,ink,1.6)
  })
}
function skull(x,y,a){
  local(x,y,a,()=>{
    box(-8,5,16,13,white,ink,3,2);
    oval(0,-2,15,14,white,ink,2.4);
    for(let i of [-1,1]){oval(i*6,2,4,4,ink);line(i*3,13,i*3,17,ink,1.4)}
    poly([[-2,10],[0,6],[2,10]],ink)
  })
}
function candles(x,y){
  for(let [a,b,r] of [[-12,5,8],[9,9,6],[2,-9,9]]){
    oval(x+a,y+b,r+2,r+2,white,ink);
    oval(x+a,y+b,r-1,r-1,gold,ink,1);
    if(real||pixel)box(x-95+a,y-95+b,190,190,glow(x+a,y+b,95,'#ff912b70'));
    star(x+a,y+b,r,4,print?ink:'#fff4b1')
  }
}
function seal(x,y,r){
  local(x,y,0,()=>{
    for(let rad of [r,r-6,r*.67])oval(0,0,rad,rad,null,gold,2);
    for(let i=0;i<16;i++)local(0,0,i*PI/8,()=>{
      poly([[-4,-r*.73],[0,-r+9],[4,-r*.73]],gold)
    });
    star(0,0,r*.6,8,gold,.4);oval(0,0,r*.19,r*.19,ink,gold)
  })
}
function room(){
  seed=733;c=layer.getContext('2d');c.setTransform(scale,0,0,scale,0,0);
  box(0,0,1280,720,ink);cells.clear();
  for(let y=0;y<9;y++)for(let x=0;x<16;x++){
    if((y===0&&(x<7||x>8))||y===8||(x===0&&y!==5)||(x===15&&y!==2)||(y===4&&x>=4&&x<=11)||(x===11&&y===3)||(x===1&&y===1)||(x===14&&y===7))cells.add(x+','+y);
    else if(real||comic)paving(x*80,y*80);
    else if(!pixel)slab(x*80,y*80,80,80,pick(floor));
    else{
      box(x*80,y*80,80,80,floor[0]);
      for(let k=0;k<4;k++)box(x*80+4+rnd()*54,y*80+4+rnd()*68,4+rnd()*15,4,floor[1])
    }
  }
  for(let i=0;i<7;i++)box(560,i*11,160,11,rock,ink,3);
  if(!pixel){
    c.save();c.globalAlpha=print?.36:real?.33:.54;seal(242,488,103);c.restore();
    for(let y of [92,628])for(let x=88;x<1200;x+=16)box(x,y,10,3,gold);
  }
  if(real){
    box(504,81,272,236,cloth,ink,3);
    box(515,84,250,222,null,gold,3);
    box(521,84,238,216,null,gold,1);
    for(let x=506;x<778;x+=5)line(x,306,x,308+rnd()*13,gold,2);
    for(let x of [541,739])for(let y of [117,276])star(x,y,15,4,gold);
    seal(640,199,91)
  }
  for(let i=0;i<230;i++){
    let x=rnd()*1280,y=rnd()*720;
    if(Math.abs(y-360)<66||x<170||x>1110||y<130||y>590)
      oval(x,y,1+rnd()*5,1+rnd()*3,shade,ink,1)
  }
  shadowPass();
  for(const key of cells){
    const [x,y]=key.split(',').map(Number);
    box(x*80-10,y*80-10,100,100,print?'#13111326':'#0003',null,0,8)
  }
  for(const key of cells)wall(...key.split(',').map(Number));
  for(let x of [320,960])for(let y of [160,560]){
    local(x,y,0,()=>{
      box(-34,-34,68,68,shade,ink,3,4);
      oval(0,0,29,29,rock,ink,4);oval(0,0,22,22,shade,light,2);
      for(let a=0;a<8;a++)local(0,0,a*PI/4,()=>line(0,-28,0,-21,ink,2));
      if(print)hatch(-14,-14,23,26,4);else star(0,0,14,4,gold)
    })
  }
  for(let x of [400,800]){
    ring(x,390,9);box(x-5,325,10,14,gold,ink,2);
    star(x,330,11,4,print?ink:light)
  }
  chain(400,403,7,-10,11);ring(333,480,14);
  chest(640,198);
  for(let i=0;i<18;i++){
    let x=717+rnd()*60,y=203+rnd()*57;
    oval(x,y,5,5,gold,ink,1.5);line(x-2,y-2,x+2,y-2,white,1)
  }
  for(const [x,y] of [[1042,484],[866,166],[200,260]]){
    for(let i=0;i<5;i++)bone(x+80*rnd()-40,y+80*rnd()-40,rnd()*PI);
    skull(x,y,rnd()*tau)
  }
  box(694,428,58,58,shade,ink,3,3);
  box(700,434,46,46,rock,light,2,1);star(723,457,15,4,ink);
  candles(455,194);candles(1106,600);candles(861,292);
  if(real){
    const im=c.getImageData(0,0,layer.width,layer.height);
    for(let i=0;i<im.data.length;i+=4){
      const noise=(rnd()+rnd()-1)*40;
      for(let j=0;j<3;j++)im.data[i+j]+=noise
    }
    c.putImageData(im,0,0)
  }
}
function delver(){
  const s=(comic?1.12:pixel?.91:1)*(1-.14*fall);
  c.scale(s,s);
  const a=fall;
  oval(0,0,50+16*a,36+46*a,'#0006');
  const leather=print?white:real?'#71452c':comic?'#ac5125':gold;
  const mantle=print?ink:real?'#526044':comic?'#da253a':red;
  function limb(x,y,u,v,r,color){
    c.lineCap='round';line(x,y,u,v,ink,r+5);line(x,y,u,v,color,r);
    if(!pixel)line(x-2,y,u-2,v,print?shade:'#ffe19740',r*.26);
  }
  for(const d of [-1,1]){
    let k=d*17,tip=d*26;
    limb(d*9,13,k,18+a*26,20,shade);
    limb(k,18+a*26,tip,d*14+a*65,16,leather);
    box(tip-9,d*14-11+a*65,18,26,leather,ink,3,7);
    line(tip-7,d*14+a*65,tip+7,d*14+a*65,gold,3)
  }
  if(a>.01)box(-20,5,40,a*36,mantle,ink,3,8);
  box(-34,-14,68,39,mantle,ink,4,12);
  box(-22,12,44,19,leather,ink,3,6);
  for(let d of [-1,1])box(d*13-3,13,6,16,gold,ink,1);
  const grip=41+a*16,reach=-31-a*20;
  for(let d of [-1,1]){
    limb(d*26,1,d*(48+17*a),2-a*23,18,leather);
    limb(d*(48+17*a),2-a*23,d*grip,reach,14,leather);
    oval(d*33,0,13,15,rock,ink,3);oval(d*33,0,8,11,leather,gold,2);
    line(d*grip-6,reach+9,d*grip+7,reach+9,gold,4);
    oval(d*grip,reach,10,10,leather,ink,3)
  }
  staff(grip,reach,s);
  local(-grip,reach-15,0,()=>{
    if(print)star(0,0,32,14,white,.62);
    oval(0,0,15,15,ink,gold,2);oval(0,0,10,10,gold,ink);
    star(0,0,16,6,white);
    if(!print)box(-50,-50,100,100,glow(0,0,50,'#fff6a6b0'))
  });
  local(0,-6-12*a,0,()=>{
    const r=comic?29:24;
    if(comic)poly([[-18,9],[-43,27],[-76,24],[-53,38],[-63,45],[-34,41],[4,21]],mantle,ink,3);
    oval(0,0,r,r,mantle,ink,4);
    if(real)oval(0,0,r,r,glow(-9,-12,38,'#f1cc7d88','#18130fb0'));
    if(comic)poly([[-24,-10],[-5,13],[25,-9],[17,17],[-12,23]],'#6c1635');
    if(print)for(let i=-16;i<18;i+=4)line(i,6,i+5,-12,white,1.3);
    poly([[-17,-10],[-10,-17],[0,-19],[10,-17],[17,-10]],null,print?white:light,2);
    line(0,-18,0,22,ink,2);
    for(let i=-11;i<20;i+=6)line(-2,i,2,i+1,gold,1.6);
  })
}
function draw(){
  c=frame.getContext('2d',{willReadFrequently:true});c.setTransform(1,0,0,1,0,0);c.drawImage(layer,0,0);
  c.setTransform(scale,0,0,scale,0,0);
  const x=north?435:620,y=north?202:540;
  const lx=x-41*Math.cos(angle)+46*Math.sin(angle),ly=y-41*Math.sin(angle)-46*Math.cos(angle);
  lightPass(lx,ly);
  if(pixel)box(0,0,1280,720,glow(lx,ly,195,'#ffa427c0'));
  if(comic){
    local(lx,ly,0,()=>{
      c.globalCompositeOperation='screen';
      star(0,0,148,17,'#ffad2838',.8);star(0,0,96,11,'#ffbf3c68',.87)
    });
  }
  local(x,y,angle,delver);
  if(pixel){
    let im=c.getImageData(0,0,frame.width,frame.height);
    const colors=[[15,10,28],[45,27,64],[91,66,119],[166,140,206],[243,221,168],[250,146,52],[185,61,44],[255,253,218]];
    for(let i=0;i<im.data.length;i+=4){
      let min=Infinity,match;
      for(const col of colors){
        const dist=(im.data[i]-col[0])**2+(im.data[i+1]-col[1])**2+(im.data[i+2]-col[2])**2;
        if(dist<min){min=dist;match=col}
      }
      im.data.set(match,i)
    }
    c.putImageData(im,0,0)
  }
  screen.imageSmoothingEnabled=!pixel;
  screen.drawImage(frame,0,0,1280,720);
  if(grid){
    c=screen;
    for(let x=0;x<=1280;x+=80)line(x,0,x,720,'#45e0eaa0',1.5);
    for(let y=0;y<=720;y+=80)line(0,y,1280,y,'#45e0eaa0',1.5)
  }
  document.querySelector('output').value=Math.round((angle*180/PI%360+360)%360)%360+'°'
}
const buttons=[...document.querySelectorAll('#styles button')];
function select(i){
  mode=i;print=i===0;pixel=i===1;real=i===2;comic=i===3;
  [ink,rock,light,shade,floor,gold,red,cloth,white]=[
    ['#161513','#eae4d7','#fcf8eb','#b6ad98',['#f6f1e4','#faf6eb','#f8f2e7'],'#b8ab8e','#ddd4c0','#f4e9d8','#fffdf1'],
    ['#0f0a1c','#5b4277','#a68cce','#2d1b40',['#0f0a1c','#2d1b40'],'#fa9234','#b93d2c','#2d1b40','#fffdda'],
    ['#171317','#716868','#bdae98','#443e40',['#4d4946','#565051','#615954','#554e49'],'#c29a5b','#6d3021','#5d1e22','#ddc9a1'],
    ['#07152b','#5489a4','#abdbdb','#20395b',['#127c81','#187579','#198585'],'#ffb82c','#b72b39','#192f54','#ffedb2']
  ][i];
  scale=pixel?.25:1.5;
  for(let l of [layer,frame]){l.width=1280*scale;l.height=720*scale}
  buttons.forEach((b,k)=>b.setAttribute('aria-pressed',k===i));room();draw()
}
buttons.forEach((b,i)=>b.onclick=()=>select(i));
canvas.onpointermove=canvas.onpointerdown=e=>{
  const r=canvas.getBoundingClientRect();
  angle=Math.atan2((e.clientX-r.left)*1280/r.width-(north?435:620),(north?202:540)-(e.clientY-r.top)*720/r.height);draw()
};
document.onkeydown=e=>{
  if(e.ctrlKey||e.altKey||e.metaKey)return;
  if(/^[1-4]$/.test(e.key))select(+e.key-1);
  if(['ArrowLeft','ArrowRight'].includes(e.key)){angle+=(e.key==='ArrowRight'?1:-1)*PI/36;draw()}
};
document.querySelector('#side').onclick=()=>{north=!north;angle+=PI;draw()};
document.querySelector('#faces').onclick=e=>{faces=!faces;e.target.setAttribute('aria-pressed',faces);room();draw()};
document.querySelector('#guide').onclick=e=>{grid=!grid;e.target.setAttribute('aria-pressed',grid);draw()};
let down=false,raf;
document.querySelector('#pose').onclick=e=>{
  down=!down;e.target.textContent=down?'Stand up':'Fall';cancelAnimationFrame(raf);
  const start=performance.now(),from=fall,to=+down;
  function step(now){
    const t=Math.min(1,(now-start)/(down?320:600));fall=from+(to-from)*t*t*(3-2*t);draw();
    if(t<1)raf=requestAnimationFrame(step)
  }
  raf=requestAnimationFrame(step)
};
select(0);
