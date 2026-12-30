// From the repository root run node tools/journal.cjs with pngjs.
// Cells follow the declaration order in FishingNotes, before sorting by rank.
const fs=require('fs'),{PNG}=require('pngjs');
const out=new PNG({width:640,height:16});
const ink={k:'302440',b:'784037',c:'bb6036',o:'ed933e',y:'ffce59',h:'fff2b4',w:'fffdeb',r:'d73739',p:'fa7971',a:'194378',s:'3376b1',t:'14b2b0',i:'85f5ec',v:'825994',l:'c8bafa',g:'4e9956'};
function draw(n,rows,x=0,y=0){
 const width=Math.max(...rows.map(r=>r.length));
 x+=Math.floor((16-width)/2);y+=Math.floor((16-rows.length)/2);
 rows.forEach((r,j)=>[...r].forEach((v,i)=>{
  if(v==='.')return;
  if(!ink[v]||x+i<0||x+i>15||y+j<0||y+j>15)throw Error(n);
  out.data.writeUInt32BE(parseInt(ink[v]+'ff',16),4*((j+y)*640+n*16+i+x));
 }));
}
function art(n,file,id,size=16){
 const src=PNG.sync.read(fs.readFileSync('assets/'+file+'.png'));
 for(let y=0;y<16;y++)for(let x=0;x<16;x++){
  const j=4*(Math.floor((y+.5)*size/16)*src.width+id*size+Math.floor((x+.5)*size/16));
  src.data.copy(out.data,4*(640*y+16*n+x),j,j+4);
 }
}
draw(0,['.bbbbbbbbbbbb.','bwwwwwwwwwwwhb','bhcwhhhhhhhchb','bhhcohhhhhochb','bhhhhcrrchhhob','bhhhbprrrbhhob','bhhcorrrbochob','bhcohbbbhhocob','boooooooooooob','.bbbbbbbbbbbb.']);

draw(4,['.....bbb.....','.bbbbhyobbbb.','bhhhhhhyyyyob','byyyykkyyyyoob','booykyykyyoob','byyyykkyyyyob','boyyykYYYYoob','bykyykyykyyob','bookkkkkoooob','bcooooooooocb','.bbbbbbbbbbb.','.....bcb.....','.....bob.....','.....bcb.....'].map(s=>s.toLowerCase()));
draw(5,['........kkk...','.......kwwsk..','......kwlssk..','.....kwlsskk..','....kwlsskyk..','...kwlsskkok..','....kkbokkck..','.....byb..k...','....bycb......','...bycb...kkk.','..bycb.....sk.','.bycb......sk.','..bb.......k..']);
const boat=['....brppb.....','....brbb......','....b.........','..aaaaa.......','.aitttta......','.attttta......','..bhbhb...bbb.','bbbybybbbbhyob','byyyyyyyyoocb.','bccccccccccb..','.atttiittta...','..aaaaaaaa....'];
draw(6,boat);
draw(7,['...bb.....bb..','.bbhybb.bbhob.','bhwwyhobhhhyob','bhwtyhhohttyob','bhttyhhottiyob','bhttyttottoyob','bhhiyhtohhryob','bhwhyrrohrhyob','bhhryhhorrhyob','bhrhyhhbhooyob','bhhhyoobbbbyob','.bbbbooob..bb.','.....bbb......']);
draw(8,['..kkk....kkk..','.koyok..kityk.','koyyyokkittttk','kbbbbbkkaaaaak','.khhok..khhok.','.kohok..kohok.','..kbk....kbk..','.krrrkk.ktttk.','kprhrpkkitwitk','krrhrrkkttwttk','kbbbbbkkaaaaak']);
draw(9,['.........kkk..','........khykk.','.......kyoak..','......kyo.ak..','.....kyo..ak..','....kyo...ak..','...kyokk..ak..','..kookisk.rr..','.kck.kask.wp..','kck...kk..bb..','.k........a...','..iit..iitaii.','aatttaatttatt.']);
const wave=['..iiia....iia..','.ittita..itta..','atsaatiaitaaa..','aa...attta...aa','...ii.aaa..iii.','.attia...aitta.','aa..aiiiaaaa...','.....aaa.......'];
draw(10,['...byyob....','..bhyhyyb...','...byyob....',...wave]);
art(11,'map-symbols',1);
draw(12,['......aa......','.....aia......','....aitaaaaaaa','...aitttttttta','....aitaaaaaaa','.....aia......','......aa......',...wave.slice(0,5)]);
art(13,'catch',6);
function book(n,f){
 draw(n,['..kkkkkkkkkk.','.khhhhhhhhhyb','kwwwwwwwwwyob','kbkkkkkkkkkkb','koaaaaaaaaaak','kyatttttttsak','koattthtttsak','kyatthhhttsak','koatthhhttsak','kyattthtttsak','koatttttttsak','kyassssssssak','kbkkkkkkkkkk.']);
 if(f)draw(n,['..kk..kk..','.khykkyhk.','.kyk..kyk.','..k....k..'],0,1);
}
book(14,false);art(15,'catch',8);
draw(16,['......bb......','.....bhob.....','....bhyyob....','...bhyyyyob...','..bhooooooob..','.bhohhhhhooob.','bhobbbbbbbbocb','.bbhhybbyybb..','..bhhybooybb..','..bbbbbooybb..','..byyybobybb..','..boccbccobb..','..bbbbbbbbbb..']);
draw(17,['.bb...........','byob..........','bocbbbbbbbbbb.','bcbwwwwbhhhhyb','bcbwhhhbsslvsb','bcboooobssvvsb','bcbbbbbbasssab','byyyyyyyyyyyyb','boooooooooooob','bbbbbbbbbbbbbb','bcb........bcb','bbb........bbb']);
draw(18,['..aaaaaaaaaa..','.aiiiiiiiiisa.','aisssssssssssa','aswsssssssslwa','aallaaaaaallaa','aaaaaayyoaaaaa','aslasabbbaslsa','assaahhhhaassa','aasawhhhoaasaa','aslaaaaaaaalsa','aaaaaaaaaaaaaa']);
art(19,'catch',17);
for(const [n,k] of [[20,0],[21,1],[22,2],[26,3],[28,4],[29,5],[30,6]])art(n,'gear',k,24);
art(23,'catch',9);book(24,true);art(25,'catch',0);
draw(27,['.......kk.......','......khyk......','......kyok......','..kkkkkyokkkkk..','.khhhyyyyyyyook.','..koyyyyyyyoob..','...koyyyyyook...','....koyyyyok....','....kyyoyyok....','...kyyobbbyok...','...kobk...bok...','...kk......kk...']);
draw(31,['..bbbbbbbbbb..','.bhyyhyhyhyob.','byocccocccoccb','boccccooccoccb','bbbbbbbbbbbbbb','bkaakbyybkaakb','byyyybokbyyyyb','bocccbbbbcoccb','boocccccccoccb','bbbbbbbbbbbbbb','..iiiatttiii..','aatttaaaaatta.']);
art(32,'map-symbols',4);draw(33,['..aiia...aia..','.aitsaa.aita..','.aa..aaita....',...wave]);art(34,'catch',15);
[1,4,7,10,13].forEach((id,i)=>art(35+i,'catch',id));
// Leave the old fish slots out of the packed sheet.
const sheet=new PNG({width:38*16,height:16});
PNG.bitblt(out,sheet,0,0,16,16,0,0);
PNG.bitblt(out,sheet,64,0,36*16,16,16,0);
PNG.bitblt(PNG.sync.read(fs.readFileSync('assets/hazards.png')),sheet,0,0,16,16,37*16,0);
fs.writeFileSync('assets/journal.png',PNG.sync.write(sheet));
