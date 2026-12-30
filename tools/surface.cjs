// Run with Node and pngjs 7. Generates the seamless 5 x 8 offshore animation.
const fs=require('fs'),P=require('pngjs').PNG
const W=576,H=336,F=40,TAU=2*Math.PI,out=new P({width:W*5,height:H*8})
let seed=238,rand=()=>(seed=seed*16807%2147483647)/2147483647
const data=Array.from({length:65536},()=>rand()*2-1)
function noise(x,y,w,h){
 const X=Math.floor(x),Y=Math.floor(y),i=(X+w*5)%w,j=(Y+h*5)%h,k=(i+1)%w,m=(j+1)%h
 let a=x-X,b=y-Y;a=a*a*(3-2*a);b=b*b*(3-2*b)
 return (data[i+256*j]*(1-a)+data[k+256*j]*a)*(1-b)+(data[i+256*m]*(1-a)+data[k+256*m]*a)*b
}
const pal='0c3868 0c437c 0b4f8c 0c5a99 0a65a5 0a70af 0b7cb7 1188bb 1897bf 2ba9c7 50c0d1 83dedf b3f0df'.split(' ').map(s=>parseInt(s+'ff',16))
for(let f=0;f<F;f++){
 let t=f/F,a=t*TAU,c=Math.cos(a),s=Math.sin(a),u=f%5*W,v=Math.floor(f/5)*H
 function put(x,y,i){out.data.writeUInt32BE(pal[i],4*((v+(y+H)%H)*out.width+u+(x+W)%W))}
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
 let X=x/W,Y=y/H
 let deep=noise(X*8+c*.23,Y*8+s*.17,8,8)
 let current=noise(X*21+s*.45,Y*33+c*.42,21,33)
 let wave=noise(X*30+c*.45,Y*88+current*.53+s*.61,30,88)
 let chop=noise(X*69-s*.50,Y*134+c*.68,69,134)
 let ripple=noise(X*104+c*.6,Y*168-s*.6,104,168)
 let ridge=Math.sin(TAU*(X*34+Y*29-t)+1.8*chop+1.65*wave+.95*ripple)
 let fleck=noise(X*220+s*.17,Y*203+c*.21,220,203)
 let lobe=Math.cos(TAU*(X*62+Y*49+t)+1.4*wave+1.3*chop)
 let base=4.68+deep*1.45+current*.77+wave*.81+chop*.65+ripple*.62+ridge*1.13+lobe*.44+fleck*1.13
 let crest=wave+chop*.4+ripple*.15

 // The sun catches a thin lip of the moving swell. Break up the reflection
 // along its length and shade the slope below it with the same wave field.
 let face=Y*88+current*.53+s*.61+.14*chop+.09*ripple
 let slope=Math.abs(face-Math.round(face))
 let light=noise(X*45+s*.25,Y*47-c*.38,45,47)
 let strength=Math.max(0,Math.min(1,(wave+.24*chop+.33*light-.79)*3))
 let lip=Math.max(0,1-slope*2.45)
 let shine=strength*lip
 base+=Math.min(1,Math.max(0,(crest-.74)*3))
 if(shine>0)base=Math.max(base+shine*3,5.8+shine*7+.48*fleck)

 // Oblique travelling swell. One crest reaches the keel at a quarter cycle.
 let q=X+2*Y+t-.25-384/W-4/H+current*.045+wave*.013
 let d=(q-Math.round(q))*W
 let lift=Math.exp(-d*d/4200)
 base+=lift*(1.9+.6*wave)-2.3*Math.exp(-((d+66)**2)/2900)
 let curl=Math.abs(d+9*chop+4*ripple)
 let froth=1.1*wave+.72*ripple+.6*fleck+.6*light
 if(curl<26 && froth>-.35+curl/20)base+=2
 if(curl<16 && froth>-.1+curl/14)base=Math.max(base,10.8+froth*1.7)
 put(x,y,Math.max(0,Math.min(12,Math.floor(base))))
 }
}
fs.writeFileSync(require('path').join(__dirname,'../assets/surface.png'),P.sync.write(out))
