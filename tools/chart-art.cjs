// Original chart sprites. Run with Node and pngjs from the repository root.
const {PNG}=require('pngjs'),fs=require('fs');
let img,seed=103;
const rand=n=>(seed=seed*16807%2147483647)%n;
function start(width,height=width){img=new PNG({width,height})}
function save(name){fs.writeFileSync('assets/map-'+name+'.png',PNG.sync.write(img))}
const palette={k:'293359',b:'924729',d:'673132',w:'fff5ce',o:'e27628',y:'ffd84c',g:'55c409',G:'248709',f:'095833',a:'62dbdd',u:'3483bb',v:'304a89',s:'b99565',r:'ed4831',p:'ff9881',n:'7f8599',l:'adc2bd',t:'0e7971'};
function dot(x,y,c){
 x=Math.round(x);y=Math.round(y);
 if(x>=0&&y>=0&&x<img.width&&y<img.height&&c!='.')img.data.writeUInt32BE(parseInt((palette[c]||c)+'ff',16),4*(y*img.width+x));
}
function rect(x,y,w,h,c){for(let i=0;i<w;i++)for(let j=0;j<h;j++)dot(x+i,y+j,c)}
function oval(x,y,w,h,c){for(let j=-h;j<=h;j++){let a=Math.round(w*Math.sqrt(1-j*j/(h*h)));rect(x-a,y+j,2*a+1,1,c)}}
function stamp(x,y,rows){rows.forEach((row,j)=>[...row].forEach((c,i)=>dot(x+i,y+j,c)))}
function tree(x,y){
 stamp(x,y,['..f..','.fgf.','.fgG.','fggGf','.gGG.','fgGGf','fGGff','..d..']);
 if(rand(2))dot(x+2,y+1,'a7df18')
}
function cottage(x,y){stamp(x,y,['.......nd..','..ddddddd..','.dorrorrdd.','doyooooorrd','drrrrrrrrrd','.swwswwswb.','.suvsbdvws.','.swwsbdwwb.','.bbbbbbbbb.'])}
function rock(x,y){stamp(x,y,['..kk..','.klnk.','klnnvk','kvvvkk','.aa.a.'])}
function islet(x,y,w,h){
 oval(x,y,w+3,h+3,'44c8da');oval(x,y,w+1,h+1,'w');oval(x,y,w,h,'df9d47');oval(x,y-1,w,h,'ffe075');
 for(let i=0;i<w*2;i++){
 let dx=rand(w*2-2)-w+1,dy=rand(h*2)-h;
 if(dx*dx/(w*w)+dy*dy/(h*h)<.8)dot(x+dx,y+dy,rand(2)?'eda751':'ffef9b')
}
}
function gull(x,y){stamp(x,y,['ww...ww','..w.w..','...v...'])}
start(132,61);
for(let x=0;x<132;x++){
 const end=Math.floor(33+4*Math.sin(x*.098)+2*Math.sin(x*.24)+Math.sin(x*.46)-Math.max(0,x-88)*.85);
 for(let y=0;y<end+6;y++){
 let h=end-y;
 dot(x,y,h< -3?'57c9eb':h<0?'76dcec':h===0?'w':h<6?(rand(10)?'ffda69':'ec9e43'):h==6?'bc762f':h==7?'f':h==8?'G':rand(17)?'76d509':'b4ea2b')
 }
}
for(let y=0;y<36;y++){
 let x=Math.floor(75+Math.sin(y*.18)*5);
 rect(x-5,y,11,1,y>25?'w':'f');rect(x-4,y,9,1,'48c6e3');rect(x-3,y,7,1,'347ec3');if(rand(4)==1)dot(x,y,'a')
}
for(let i=0;i<46;i++){const y=i%5*5,x=rand(103);if(x<22||x>88&&x<98||y<6&&x<65)tree(x,y)}
for(let i=0;i<8;i++)tree(rand(17),18+rand(7));
rect(23,17,74,3,'f7ca60');rect(40,10,3,24,'f7ca60');
for(let x=71;x<=85;x++)rect(x,16,1,5,x%2?'b':'o');
cottage(24,9);cottage(46,7);cottage(58,8);tree(36,8);tree(55,11);tree(65,19);
for(let i=0;i<7;i++)tree(84+rand(7),15+rand(4));
for(let j=31;j<52;j++){rect(39,j,6,1,'d');rect(40,j,4,1,j%3?'ca7534':'934321')}
rect(42,41,19,5,'d');rect(43,41,17,3,'bc6930');
cottage(47,34);
for(const x of [39,44,59])for(const y of [41,45]){dot(x,y,'d');dot(x,y-1,'y')}
for(let i=0;i<8;i++)tree(94+rand(8),rand(5))
for(const [x,y] of [[27,20],[48,20],[57,20],[90,8]]){
 rect(x,y,8,4,'477f16')
 for(let j=0;j<3;j++)for(let k=0;k<4;k++)dot(x+2*k+1,y+j,j%2?'efbb40':'b5e124')
}
for(let x=26;x<57;x+=4)if(x<38||x>44)stamp(x,24,['b...','osss','d...'])
for(let i=0;i<35;i++)dot(4+rand(62),rand(6),rand(2)?'g':'G')
for(let i=0;i<16;i++){
 let x=48+rand(20),y=30+rand(3)
 if(x<58)dot(x,y,'w')
}
tree(22,17);tree(60,17);tree(86,7);
stamp(42,37,['...dd','..doyd','.drrrd','..wvw.'])
rock(11,45);rock(18,42);gull(76,49);gull(84,44);save('port');
start(70,55);
islet(30,24,19,10);islet(48,20,10,7);islet(14,41,7,4);
for(const [x,y] of [[18,8],[26,9],[43,6],[10,30]])stamp(x,y,['..GG..GG..','.GggGGggG.','GgggGggggG','f.fGbfG..f','..G.b..G..','....b.....','....db....','.....b....','.....db...','.....db...','....sbb...']);
for(const [x,y] of [[22,26],[34,22],[49,22],[13,42]]){
 stamp(x,y,['....GgG..','..GgGggG.','.GggggGf.','..ffGff..'])
}
for(let i=0;i<16;i++){
 let x=26+rand(36),y=34+rand(16);oval(x,y,4,2,'43cad1');stamp(x-2,y-3,['.p..p','prpr.','.rrrp','..b..'])
}
rock(3,22);rock(59,14);save('reef');
start(40,30);
stamp(3,10,['......................a..a..','....................aa.aa.aa','......................aa....','......................a.....','kk....kk..........kkkkkkkk..','.kukkuk.......kkkknnnnnnnnk.','..kvvk.....kkknnvvvvvvvvvvvk','...kvvkkkkkvvvvvvvvvvvvvkkvk','....kvvvvvvvvvvvvvvvvvvvvvvk','..aaakkkkkkkvvvkkkllllllllk.','...www..aawwkukvvkaawwwwww..','....aa...a...kkvk...a...aa..','...............k............']);
gull(8,2);gull(17,5);save('whale');
start(54,48);
for(let i=0;i<24;i++)rock(4+rand(39),27+rand(13));
islet(26,28,18,7);oval(26,26,17,6,'G');oval(26,25,16,5,'g');
for(let i=0;i<8;i++)tree(13+rand(22),15+rand(5));tree(10,17);tree(16,15);tree(37,19);cottage(27,19);
stamp(19,3,['....d....','...drd...','..drord..','.ddddddd.','..kywyk..','..kyyyk..','.kkkkkkk.','..kwwlk..','..kwwlk..','..krrdk..','..krrdk..','..krrdk..','..kwwlk..','..kwwlk..','.kwwwwlk.','.krrrppk.','.krrrppk.','.krrrppk.','.kwwwwlk.','.kwwvwlk.','.kwwwwlk.','.kwwwwlk.','kwwdddllk','kwwdbdllk','kkkkkkkkk']);
rock(44,42);rock(1,37);save('beacon');
start(46,33);
oval(22,16,20,12,'375aac');oval(22,16,16,9,'324890');oval(22,16,10,6,'26346c');oval(22,16,6,3,'202951');
for(let j=0;j<3;j++)for(let i=0;i<125;i++){
 let a=j*2.094+i*.037,r=2+i*.155;
 dot(22+r*Math.cos(a),16+r*.55*Math.sin(a),i%38<4?'w':i<60?'5081c8':'86c2e7')
}save('vortex');
start(28,24);
stamp(1,2,['................b....','...............db....','...........dddbb.d...','.......d......db..bd.','......db.....db......','...bbdbbbb...db......','.....db.....db......d','.....b......db.....bd','db..db.....db....dbbd','dbbbbd.....db..dbbdd.','.dobbdbbbbbbbbbbdkd..','.dbdbbbbbobbbdbdbd...','..dkbbdbbbkdbbbkd....','..awwwddddddddwwww...','...a....ww.ww.....a..']);
rock(20,17);save('wreck');
