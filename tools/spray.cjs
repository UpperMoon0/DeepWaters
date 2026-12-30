// Run with Node and pngjs 7. Each plume follows a fan of ballistic spray.
const {PNG}=require('pngjs')
const sheet=new PNG({width:96*5,height:64*4})
let seed=812
const rand=()=> (seed=seed*16807%2147483647)/2147483647
const colors=[0x105b9990,0x168dbbcc,0x50c9dbef,0x8be2e7ff,0xd0fff7ff]
function drop(f,x,y,r,c){
 for(let dy=-r;dy<=r;dy++)for(let dx=-r;dx<=r;dx++){
  let i=Math.round(x)+dx,j=Math.round(y)+dy
  if(dx*dx+dy*dy>r*r||i<0||i>=96||j<0||j>=64)continue
  sheet.data.writeUInt32BE(colors[Math.min(4,c+(dy<0?1:0))],4*(96*(f%5)+i+sheet.width*(64*(Math.floor(f/5))+j)))
 }
}
for(let n=0;n<85;n++){
 let u=rand(),x=39+rand()*12,vx=1.3*(u-.42)+rand()*.4,vy=1.65+rand()*2.65,start=rand()*4
 for(let k=0;k<10;k++){
  let speed=.32+rand()*.8,dx=rand()*6-3
  for(let f=0;f<20;f++){
   let t=f-start
   if(t<0)continue
   let y=46-t*vy*speed+.164*t*t
   if(y>47)continue
   drop(f,x+dx+t*vx*speed*2,y,Math.max(0,Math.floor(3.3-.14*t-speed)),Math.min(4,Math.floor(3*speed)+Number(y<27)))
  }
 }
}
for(let n=0;n<180;n++){
 let x=rand()*2-1,y=rand()*6,v=rand()
 for(let f=1;f<20;f++){
  let life=f/20
  let r=Math.floor((1-life)*3+v-Math.abs(x))
  if(r>=0)drop(f,42+x*(10+35*life),45+y-2*Math.sin(x*8+f*.7),r,Math.floor(v*3)+1)
 }
}
require('fs').writeFileSync(require('path').join(__dirname,'../assets/spray.png'),PNG.sync.write(sheet))
