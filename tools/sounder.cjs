// Tidefin sounder art. Generate with node tools/sounder.cjs and pngjs.
// The band is clipped by the menu and stretched vertically to match fishing spread.
const {PNG}=require('pngjs'),fs=require('fs');
const img=new PNG({width:288,height:160});
const palette={k:'30233d',v:'403957',s:'536283',n:'809bb1',l:'bdd9d8',w:'fff8dc',
 d:'562435',b:'8e4231',c:'bd6236',o:'ec923e',y:'ffd467',h:'fff2a5',
 z:'842137',r:'c8362e',t:'f25b37',p:'ff9e68',a:'178fad',i:'3fd6d5',j:'a2fff1'};
function pixel(x,y,c,alpha=255){
 const rgb=parseInt(palette[c]||c,16);
 img.data.writeUInt32BE(rgb*256+Math.round(alpha),4*(y*img.width+x));
}
function art(x,y,rows){
 rows.forEach((row,j)=>[...row].forEach((c,i)=>{if(c!=='.')pixel(x+i,y+j,c)}));
}
// Broad, dithered falloff, with light catching individual ripples.
for(let x=0;x<288;x++)for(let y=0;y<128;y++){
 const side=Math.abs(x-144)/144;
 const dy=Math.abs(y-64+.9*Math.sin(x*.14)+.6*Math.cos(x*.28));
 const a=Math.max(0,1-dy/64);
 const crest=Math.max(0,1-dy/8);
 const value=70*a*a+42*crest+(((x+2*y)%4)-1.5)*5*a;
 pixel(x,y,crest>.45?'fff6a8':dy<17?'a7fcca':'47eee9',Math.round(value*(1-.45*side*side)/6)*6);
}
// Enamel spoon, split rings, polished hook.
art(0,128,[
'.......kkk.......',
'......klwsk......',
'......kn.kn......',
'.......kkk.......',
'......dhyod......',
'.....dhyyocd.....',
'.....dyttrod.....',
'....dytpprrcd....',
'....dhtwwtrbd....',
'....dytwtrznd....',
'....dhyttznld....',
'....dhywnlwyd....',
'....dyywwlyod....',
'.....dcolyod.....',
'.....dbcoobd.....',
'......ddbdd......',
'.......knk.......',
'.......kls...k...',
'.......kns..knk..',
'.......kns.kllk..',
'.......knsksslk..',
'........kns.knk..',
'........klllnk...',
'.........kkkk....'
]);
// Brass depth pointers, with a cream inlay and two dark facets.
art(20,128,['dd........','dyd.......','dhyd......','dhhyd.....','dhyood....','dhyyood...','dhhyyoob..','dhhhyyyob.','dhyyyoob..','dyooccb...','docccb....','doccb.....','docb......','dcb.......','db........']);
art(34,128,['..kkk..','.klnsk.','klwwwsk','knwjlnk','ksnlnsk','.ksvsk.','..kkk..']);
art(46,128,['..ddd..','.dhyod.','dhyhyod','dyyhycd','doccbbd','.dbbbd.','..ddd..']);
fs.writeFileSync('assets/sounder.png',PNG.sync.write(img));
