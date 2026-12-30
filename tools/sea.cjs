// Native 220 x 120 menu backgrounds. Run node tools/sea.cjs with pngjs.
const {PNG}=require('pngjs'),fs=require('fs');
const out=new PNG({width:220,height:600});
const colors=s=>s.split(' ').map(h=>[0,2,4].map(i=>parseInt(h.slice(i,i+2),16)));
const mix=(a,b,t)=>a.map((v,i)=>Math.round(v+(b[i]-v)*Math.max(0,Math.min(1,t))));
const motifs={
 fan:[
 '  e       e     ',
 '  d  e    c  e  ',
 ' ed  d  e dc d  ',
 '  cd d  d  cdc e',
 '   bdc  cd cb dc',
 ' e  cb   cdcbcb ',
 ' d  dc    bcbb  ',
 ' cd  cd e dc    ',
 '  cd bc d cb  e ',
 '   bcdc ddc e d ',
 '    bdc bcb cdc ',
 '  e  cdcc  dcb  ',
 '  cdc bdcdcb    ',
 '   bbccdcba     ',
 '      bccba     ',
 '     abbcbaa    '],
 cup:[
 '    deeeed    ',
 '   ebaaaace   ',
 '   decccedb   ',
 '   cddccbb  de',
 'eed cdcbb  eab',
 'bad cdcbb cddc',
 'edc cdcbb ccbc',
 'dcb cdcbb ccb ',
 'ccb bcdbbccb  ',
 ' bccbcdbbcb   ',
 ' abbbccbbba   '],
 kelp:[
 '    d     ',
 '   ed     ',
 '   dc   d ',
 ' d cb  ec ',
 ' e dc  db ',
 ' d  c dc  ',
 ' cd d cb e',
 '  cdc c dc',
 'e bcbdc db',
 'dc bccb c ',
 ' cdcbdcdc ',
 '  bcdccba ',
 '    bccb  ',
 '    abba  '],
 shelf:[
 '       eeded   ',
 '     edcccbce  ',
 '     bbbbbba   ',
 '  deeed ba     ',
 ' edcccdce deee ',
 ' bbbbbbb edcccd',
 '    ba  cbbbbb ',
 '    bbdcba     ',
 '   abbba       '],
 rock:[
 '    ddddecc    ',
 '  cddcccbbbc   ',
 ' cccdcbbbbabb  ',
 ' bcccbbaaaabbc ',
 'cbbcbbbaaaaaab ',
 'bbbabaaaaaaaaaa'],
 star:['  e  ','ccdcd',' bdc ',' c c '],
 vent:['   ed   ','  cabd  ','  dcbb  ','  cbba  ','  cbba e',' dcba db',' cbbaaab','dcbbabb ','cbaabaa ']
};
// Surface, midwater, deep, stone, three local colonies.
const areas=[
 ['23c5dd 107d9c 092343','103253 195070 277490 3c9299 77bec0','0c3c52 106060 168476 4cac80 90c885','193756 475b86 88799a c5918c f1bf92','163965 226681 33999c 67bbb3 b2dbbb'],
 ['29dcca 107c89 0b2446','14294d 283b60 425374 707896 9b98aa','502750 953858 d25262 f08072 ffb596','543552 984650 c16a4b e9a059 ffdd92','113553 15626f 219294 52bab0 99e4c6'],
 ['3098df 145590 081c3c','0a1937 132e53 214670 39648b 5486ac','122954 194579 1a6291 258fa9 69c9cd','172b56 314771 456997 6195ac 96ced0','102847 1c4263 21647a 2a8397 67b4b4'],
 ['4b58b2 243671 0c0d30','121032 24204a 413468 635189 9274a4','331d54 572f83 8653a7 b883cf f0c3ee','1d1b4c 343480 485eaa 5998ce 8ef4ed','251341 622f74 924580 c9679a ffadbb'],
 ['452c76 1f194c 070b24','0a0b25 171638 292456 423665 685282','180f32 32214f 56356a 99557b ffa68d','101038 1a2456 26487b 2e85a6 89eee5','1a163e 3e245b 6a418c a05699 e897b3']
];
for(let a=0;a<5;a++){
 let seed=18917+a;
 const rand=n=>Math.floor(((seed=seed*16807%2147483647)/2147483647)*n);
 const [water,...pal]=areas[a].map(colors);
 function put(x,y,c){
  if(x>=0&&x<220&&y>=0&&y<120)out.data.set([...c,255],4*((a*120+y)*220+x));
 }
 for(let y=0;y<120;y++)for(let x=0;x<220;x++){
  const v=x+y*.61+2*Math.sin(y*.23);
  const ray=[11,53,62,148,190].reduce((s,k)=>s+Math.max(0,1-Math.abs(v-k)/11),0);
  const t=(y+Math.floor(Math.sin(x*.06+y*.4)*1.4))/119;
  let c=t<.45?mix(water[0],water[1],t/.45):mix(water[1],water[2],(t-.45)/.55);
  c=mix(c,[145,237,255],(.09*ray+.01*Math.sin(y))*(1-t));
  put(x,y,c);
 }
 for(let i=0;i<144;i++){
  let x=rand(220),y=rand(102)+4;
  let c=mix(Array.from(out.data.subarray(4*((a*120+y)*220+x),4*((a*120+y)*220+x)+3)),[165,249,255],(.15+rand(32)/100)*(1-y/190));
  put(x,y,c);if(i%6===0)put(x+1,y,c);
 }
 for(let i=0;i<42;i++){
  let x=rand(220),y=rand(4),w=2+rand(9);
  for(let j=0;j<w;j++)put(x+j,y+(j===0?1:0),mix(water[0],[223,255,244],j<w/2?.55:.25));
 }
 function sprite(type,x,y,p,flip=false,fade=0){
  const rows=motifs[type];
  rows.forEach((row,j)=>[...row].forEach((s,i)=>{
   if(s!=' ')put(x+(flip?row.length-1-i:i),y+j+1-rows.length,mix(pal[p][s.charCodeAt(0)-97],water[2],fade));
  }));
 }
 for(let x=-5;x<220;x+=10+rand(9)){
  const y=117+rand(4);
  sprite('rock',x,y,0,false,.55);
  if(Math.abs(x-103)>21&&rand(3))sprite(a===4?'vent':a===1?'fan':'kelp',x,y+4,0,!!rand(2),.63);
 }
 for(let x=0;x<220;x++){
  const y=116+Math.round(1.3*Math.sin(x*.105)+Math.sin(x*.32)*.6);
  for(let j=y;j<120;j++)put(x,j,pal[0][j==y?2:j==y+1?1:0]);
  if(rand(4)==0)put(x,y+rand(3),pal[0][rand(4)]);
 }
 const layouts=[
 'kelp1:1 rock0:8 kelp3:21 kelp1:28 star2:36 rock0:51 kelp1:57 kelp3:69 rock0:77 star2:89 kelp3:132 rock0:139 kelp1:153 kelp3:160 rock0:165 star2:172 kelp1:190 kelp3:199 kelp1:208',
 'fan1:0 cup2:10 kelp3:24 fan1:32 shelf2:46 rock0:52 kelp3:67 cup2:75 fan1:81 star2:99 rock0:125 shelf2:130 kelp3:143 fan1:150 cup2:161 rock0:168 star1:178 kelp3:188 shelf2:191 fan1:201 cup3:211',
 'rock0:0 kelp1:16 shelf2:20 rock0:32 kelp3:47 rock0:65 shelf1:77 rock0:88 rock0:126 kelp3:138 rock0:144 shelf2:162 rock0:174 kelp1:196 rock0:203',
 'cup2:0 fan1:15 rock0:26 shelf3:38 cup2:59 rock0:65 fan1:76 shelf2:84 rock0:120 cup2:141 fan3:154 rock0:162 shelf1:179 cup2:192 fan1:205',
 'vent1:1 rock0:6 vent1:23 vent1:30 cup2:35 rock0:47 rock0:62 vent3:69 vent1:76 rock0:85 rock0:126 vent1:143 vent1:149 rock0:151 cup2:177 rock0:186 vent3:201 vent1:209'
 ];
 for(const token of layouts[a].split(' ')){
  const [,type,p,x]=token.match(/([a-z]+)(\d):(\d+)/);
  sprite(type,+x,116+rand(4),+p,!!rand(2));
 }
 for(let x=0;x<220;x+=3+rand(7)){
  const y=118+rand(2);
  for(let j=0;j<4;j++)put(x+j,y,pal[0][[2,3,2,1][j]]);
 }
}
fs.writeFileSync('assets/sea.png',PNG.sync.write(out));
