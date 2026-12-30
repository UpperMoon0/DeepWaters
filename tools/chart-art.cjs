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
function cottage(x,y){stamp(x,y,['.......nd..','..ddddddd..','.byyyoyybd.','boyroorrrbd','drrrrrrrbbd','dbsssssssbd','.dawdowawd.','.duwbdsuvd.','.dbbddbbbd.'])}
function rock(x,y){stamp(x,y,['..kk..','.klnk.','klnnvk','kvvvkk','.aa.a.'])}
function islet(x,y,w,h){
 oval(x,y,w+3,h+3,'44c8da');oval(x,y,w+1,h+1,'w');oval(x,y,w,h,'df9d47');oval(x,y-1,w,h,'ffe075');
 for(let i=0;i<w*2;i++){
 let dx=rand(w*2-2)-w+1,dy=rand(h*2)-h;
 if(dx*dx/(w*w)+dy*dy/(h*h)<.8)dot(x+dx,y+dy,rand(2)?'eda751':'ffef9b')
}
}
function gull(x,y){stamp(x,y,['ww...ww','..w.w..','...v...'])}
// The vanilla map supplies the shore. The only additional landmark here is the Tidefin.
start(16,12)
stamp(0,0,['....drro........','....d...........','..ktttk.........','.ktatttk........','.dwywyd.ddddd..b','.doyoydyyyyyyybk','kdddddddddddddk.','kwyyyyyyyyyywk..','ktptttttttpttk..','kvwvvvvvvwvvk...','.kkkkkkkkkkk....','..aawww.aaa.....'])
save('port')
seed=548
start(70,55);
islet(30,24,19,10);islet(48,20,10,7);islet(14,41,7,4);
for(const [x,y] of [[18,8],[26,9],[43,6],[10,30]])stamp(x,y,['..GG..GG..','.GggGGggG.','GgggGggggG','f.fGbfG..f','..G.b..G..','....b.....','....db....','.....b....','.....db...','.....db...','....sbb...']);
for(const [x,y] of [[22,26],[34,22],[49,22],[13,42]]){
 stamp(x,y,['....GgG..','..GgGggG.','.GggggGf.','..ffGff..'])
}
for(let i=0;i<16;i++){
 let x=26+rand(36),y=34+rand(16);oval(x,y,4,2,'43cad1');stamp(x-2,y-3,['.p..p','prpr.','.rrrp','..b..'])
}
for(const [x,y] of [[3,18],[16,32],[42,31],[55,26],[6,46],[39,48],[60,39]]){
 stamp(x,y,['..p..w...','prp.pr..p','prp.pr.pr','.prrrrpr.','..dbbrd..','...bbd...'])
}
for(const [x,y] of [[12,18],[23,19],[40,15],[9,36]]){
 stamp(x,y,['..d.b..','..b.b..','.bbdb..','dbbd...','db.....'])
 stamp(x-4,y-6,['....gG.gG...','..gGyGggGf..','.gGGggGGf...','gGffGggggGf.','f..gGdbf.GGf','..gG.ddGf..f','..f..dd.f...'])
}
rock(3,22);rock(59,14);save('reef');
start(40,30);
stamp(3,10,['......................a..a..','....................aa.aa.aa','......................aa....','......................a.....','kk....kk..........kkkkkkkk..','.kukkuk.......kkkknnnnnnnnk.','..kvvk.....kkknnvvvvvvvvvvvk','...kvvkkkkkvvvvvvvvvvvvvkkvk','....kvvvvvvvvvvvvvvvvvvvvvvk','..aaakkkkkkkvvvkkkllllllllk.','...www..aawwkukvvkaawwwwww..','....aa...a...kkvk...a...aa..','...............k............']);
stamp(12,14,['.......awwl..','....aalllnn..','.aannnnvvvv..','aauuvvvvv....'])
stamp(27,16,['.wk.','..k.'])
stamp(19,19,['vnnnl','kvvkl','kvvk.','.kk..'])
stamp(17,24,['awwaaaa....wwww','...uuu...uaaa..'])
gull(8,2);gull(17,5);save('whale');
start(54,48);
for(let i=0;i<24;i++)rock(4+rand(39),27+rand(13));
islet(26,28,18,7);oval(26,26,17,6,'G');oval(26,25,16,5,'g');
for(let i=0;i<8;i++)tree(13+rand(22),15+rand(5));tree(10,17);tree(16,15);tree(37,19);cottage(27,19);
stamp(19,3,['....d....','...drd...','..drord..','.ddddddd.','..kywyk..','..kyyyk..','.kkkkkkk.','..kwwlk..','..kwwlk..','..krrdk..','..krrdk..','..krrdk..','..kwwlk..','..kwwlk..','.kwwwwlk.','.krrrppk.','.krrrppk.','.krrrppk.','.kwwwwlk.','.kwwvwlk.','.kwwwwlk.','.kwwwwlk.','kwwdddllk','kwwdbdllk','kkkkkkkkk']);
for(let i=0;i<9;i++)stamp(12+rand(30),31+rand(3),['.bss.','bsnnb','.kvk.','..aw.'])
stamp(1,28,['.....kk.....','....kln..k..','...klln.knk.','...klnvklnvk','..kllnvnnnvk','.kllnnvvvnkk','.knnvkkkkaa.','akkkkaaaa...'])
stamp(43,18,['...n...','..knk..','..kln..','.klnvk.','.klnvk.','klnnvvk','klnvvvk','kvvvvkk','..aaa..'])
rock(44,42);rock(1,37);save('beacon');
start(46,33);
oval(22,16,20,12,'375aac');oval(22,16,16,9,'324890');oval(22,16,10,6,'26346c');oval(22,16,6,3,'202951');
for(let j=0;j<3;j++)for(let i=0;i<125;i++){
 let a=j*2.094+i*.037,r=2+i*.155;
 dot(22+r*Math.cos(a),16+r*.55*Math.sin(a),i%38<4?'w':i<60?'5081c8':'86c2e7')
}
for(let i=0;i<3;i++)for(let j=0;j<74;j++){
 let a=i*2.094+j*.06,r=5+j*.19
 dot(22+r*Math.cos(a+.55),16+r*.55*Math.sin(a+.55),j%12<2?'77afe0':'274085')
 if(j%13<6)dot(22+r*Math.cos(a+.74),16+r*.55*Math.sin(a+.74),'5287cc')
}
stamp(20,15,['..wa.','aa..w','.uaa.'])
for(let i=0;i<3;i++)for(let k=0;k<42;k++){
 let a=i*2.094+k*.031,r=14+k*.14
 let x=22+r*Math.cos(a),y=16+r*.55*Math.sin(a)
 dot(x,y,k%9<3?'b2eef5':'5fa1df')
 if(k%12<4)dot(x,y+1,'294482')
}
save('vortex');
start(28,24);
stamp(1,2,['................b....','...............db....','...........dddbb.d...','.......d......db..bd.','......db.....db......','...bbdbbbb...db......','.....db.....db......d','.....b......db.....bd','db..db.....db....dbbd','dbbbbd.....db..dbbdd.','.dobbdbbbbbbbbbbdkd..','.dbdbbbbbobbbdbdbd...','..dkbbdbbbkdbbbkd....','..awwwddddddddwwww...','...a....ww.ww.....a..']);
stamp(10,4,['..bb....','..oby...','.dwws...','.dws....','dbws....','..b.....'])
stamp(6,8,['.ss..','ssw..','s.s..','..s..'])
stamp(16,5,['.swss','..sw.','..s..'])
stamp(4,13,['ododooooddodoo','bdobbbbdbbbbd.'])
rock(20,17);save('wreck');
start(16*10,16)
function icon(n,rows){stamp(n*16+Math.floor((16-Math.max(...rows.map(r=>r.length)))/2),Math.floor((16-rows.length)/2),rows)}
// Energy, current, depth, home, helm, shoal, pennant, lock, check, wake.
icon(0,['....dddddd','...dwyyyd.','..dwyoyd..','..dyyod...','.dyyod....','dwyyodddd','dyyyyyyod.','dddddyod..','...dyod...','..dyod....','.dyod.....','.dod......','.dd.......'])
icon(1,['...vvv.....vvv.','..vwwav...vwwav','.vwaauvvvvwaauv','vwauuuuaaauuuv.','vuuuvvvuuuvvv..','.vvv...vvv.....','...vvv.....vvv.','..vwwav...vwwav','.vwaauvvvvwaauv','vwauuuuaaauuuv.','vuuuvvvuuuvvv..','.vvv...vvv.....'])
icon(2,['..bbbbbbbbb..','.dyyyoyoyoyd.','..bbbbbbbbb..','......k......','......n......','......k......','......n......','.....kkk.....','....klwnk....','....klank....','...klwankk...','...kllannk...','..kllannvvk..','..kvvvvvvvk..','...kkkkkkk...'])
icon(3,['.....ddd..dd.','....doyod.db.','...doyyyoddb.','..doyrrryodb.','.doyrrrrryod.','doyrooooooyod','dddwwwwwwwddd','..dwwdwwwwd..','..dwdodauwd..','..dwdoduvwd..','..dsdbdsssd..','..ddddddddd..'])
icon(4,['......ddd......','..dd..dyd..dd..','.dyddddyddddyd.','.ddoyyyyyyyodd.','..dydsdydbdyd..','..dydbdddssyd..','dddyddyyyddyddd','dyyyydywydyyyyd','dddyddyyyddyddd','..dydsdddssyd..','..dydbdydsdyd..','.ddoyyyyyyyodd.','.dyddddyddddyd.','..dd..dyd..dd..','......ddd......'])
icon(5,['....kkk......','..kkaauk..kk.','.kwkaaukkkkk.','kwwaauuuvuk..','.kaauuvkkvk..','..kkvvk..kkk.','....kk.......','.........kk..','..kk...kkauk.','..kukkkauukvk','...kvuvuuvvk.','..kkk..kkk...'])
for(let i=0;i<2;i++)icon(i?7:6,i?['.....kkk.....','....kllnk....','...klk.klk...','...klk.klk...','..kkkkkkkkk..','..kllllllnk..','..kllkkklnk..','..klllkllnk..','..klnnknnnk..','..knnnnnnnk..','...kkkkkkk...','..waaaaaaaw..','....uuuuu....']:['...ddd.......','...dyd.......','...ddddddd...','...dwppprrdd.','...dwrrrrrrrd','...dprrrrrbd.','...ddddddd...','...dsd.......','...dsd.......','...dsd.......','..ddddd......','.drrprrd.....','.dwwwwwd.....','..ddddd......','waaaaaaaw....','..uuuuu......'])
icon(8,['..........ff.','.........fgGf','........fggGf','.......fggGf.','.ff...fggGf..','fgGf.fggGf...','fggGfggGf....','.fggggGf.....','..fggGf......','...fGf.......','....f........'])
icon(9,['....www...w..','...waaw..waw.','..waauw.wauuw','..wuw...wuw..','..w....w.....','....wwwww....','...waaaaaw...','..wauuuuuw...','..uuuvvvuu...'])
save('symbols')
