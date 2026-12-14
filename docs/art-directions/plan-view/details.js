// Alternate floor modules and directional relief in the illustrated and shaded studies.
function paving(x,y){
  if(real){
    for(let i=0;i<2;i++){
      const blocks=rnd()<.42?2:1;
      for(let j=0;j<blocks;j++)slab(x+j*80/blocks,y+i*40,80/blocks,40,pick(floor));
    }
  }else{
    const corner=12;
    const points=[[corner,0],[80-corner,0],[80,corner],[80,80-corner],[80-corner,80],[corner,80],[0,80-corner],[0,corner]];
    local(x,y,0,()=>{
      poly(points,pick(floor),ink,2);
      poly([[0,corner],[corner,0],[70,0],[58,4],[corner,4],[0,24]],'#52b4a3');
      poly([[0,68],[16,74],[64,72],[80,55],[80,68],[68,80],[12,80]],'#165061');
      if(rnd()<.23)poly([[3,20],[23,31],[16,33],[36,50],[8,32],[17,30]],ink);
      if(rnd()<.5)poly([[47,62],[62,56],[57,63]],'#54a698')
    })
  }
}
function silhouette(x,y,dx,dy,w,h){
  c.save();
  c.shadowBlur=real?15:0;c.shadowColor='#08031088';
  poly([[x-w,y-h],[x+w,y-h],[x+w+dx,y+dy-h],[x+w+dx,y+dy+h],[x-w+dx,y+dy+h],[x-w,y+h]],real?'#0906148c':'#081737b0');
  c.restore()
}
function shadowPass(){
  if(!comic&&!real)return;
  for(let [x,y] of [[320,160],[960,160],[320,560],[960,560]]){
    const dx=x<600?-98:98,dy=y<300?-60:62;
    c.save();c.translate(x,y);c.scale(Math.sign(dx),Math.sign(dy));
    silhouette(0,0,Math.abs(dx),Math.abs(dy),32,32);c.restore()
  }
  silhouette(640,198,45,24,53,32);
  if(comic){
    poly([[320,320],[880,320],[880,240],[960,240],[1040,177],[1040,346],[960,400],[960,320],[365,320],[236,243]],'#0513328f');
    for(let x of [180,1080])local(x,360,0,()=>{
      for(let i=0;i<4;i++){
        const d=i%2?1:-1;
        poly([[d*(65-i*14),-10],[d*(75-i*15),44],[d*(50-i*15),18]],'#071833')
      }
    })
  }
}
function lightPass(lx,ly){
  if(!real)return;
  const top=north?400:320,edge=north?320:400;
  const endY=north?720:0;
  const extend=x=>x+(x-lx)*(endY-edge)/(edge-ly);
  c.save();
  c.beginPath();c.rect(0,0,1280,720);
  const pts=[[320,360],[960,360],[extend(960),endY],[extend(320),endY]];
  c.moveTo(...pts[0]);for(const pt of pts.slice(1))c.lineTo(...pt);c.closePath();
  c.clip('evenodd');
  box(0,0,1280,720,glow(lx,ly,355,'#ffb642a6','#f8820c00'));
  c.restore();
  box(0,0,1280,720,glow(lx,ly,835,'#0b071100','#030311ce'));
  for(const [x,y] of [[455,194],[861,292],[1106,600]]){
    c.save();c.beginPath();c.rect(0,y<360?0:360,1280,360);c.clip();
    box(x-180,y-180,360,360,glow(x,y,180,'#ff96365e'));
    oval(x,y,5,5,'#fff6b8');c.restore()
  }
}
function staff(grip,reach,s){
  const px=north?435:620,py=north?202:540;
  const dist=Math.hypot(14,83);
  let u=14/dist,v=-83/dist;
  function blocked(t){
    const x=(grip+u*t)*s,y=(reach+v*t)*s;
    const X=px+x*Math.cos(angle)-y*Math.sin(angle);
    const Y=py+x*Math.sin(angle)+y*Math.cos(angle);
    return solid(Math.floor(X/80),Math.floor(Y/80))
  }
  let t=0;
  while(t<dist&&!blocked(t+5))t++;
  const endX=grip+u*t,endY=reach+v*t;
  line(grip,reach+13,endX,endY,ink,9);
  line(grip,reach+13,endX,endY,print?white:'#b57039',5);
  line(endX-u*6,endY-v*6,endX,endY,gold,5)
}
