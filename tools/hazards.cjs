// Original 16px tackle-bar sprites. Run with pngjs from repository root.
const fs=require('fs'),{PNG}=require('pngjs');
const colors={k:'291d39',b:'45405c',s:'696088',v:'8853bd',l:'d9aaff',w:'fffdec',a:'192f67',t:'1a8ab0',u:'2ad7d1',i:'adfff0',o:'ff9837',r:'dd3542',d:'89284e',y:'ffe36b',p:'ff86a6'};
const atlas=new PNG({width:16*9,height:16});
function stamp(n,rows){
 const width=Math.max(...rows.map(r=>r.length));
 rows.forEach((row,j)=>[...row].forEach((ink,x)=>{
  if(ink=='.')return;
  if(row.length>16||rows.length>16||!colors[ink])throw Error(row);
  atlas.data.writeUInt32BE(parseInt(colors[ink]+'ff',16),4*((j+Math.floor((16-rows.length)/2))*atlas.width+n*16+Math.floor((16-width)/2)+x));
 }));
}
stamp(0,['......kkk......','..kk..kyk..kk..','.ksbkkkkkkkbbk.','..kkslssbbkkk..','..kswsbbbbbbk..','.kbsbbkkkbbbkk.','kkbkbkrowkbkbkk','kybkbdryrdbkbok','kkbbbkrrrkbbbkk','.kkbbbkkkbbbkk.','..kbbbbbbbbbk..','..kkbbbbbbbkk..','.kbkkkbbkkkbsk.','..kk..kbk..kk..','......kkk......']);
stamp(1,['....aaaaaa....','...alwwllva...','..alwlllpvva..','.alwllpppvvaa.','.alllavlavvva.','allavvllvvvvaa','avavvvlvvvavva','aaalvaaaalvaaa','..ava.aw.avva.','..ala.ay..ava.','.ava.ayyy..ala','.ala..aya..ava','..ava.ay..ala.','...aa..a..aa..']);
stamp(2,['.....aaaaa.....','...aaiiiuuaa...','..aiiuuttaata..','.aiutaaaa..ata.','aiuta..aaa..ata','aiuta.atiuua.ta','atutaatiaaua.ta','atuuuiua.aiuaaa','.attuuuaatuuta.','..aaaaatiuta...','...aaiiuuta....','..aiuuta.......','...aauta.......','.....ata.......']);
stamp(3,['....y....y....','.w..oy..yo..y.','..yooyyyooyo..','...oywwwwyo...','royywwwwwwyyor','.roywwwwwwyor.','..oywwwwwwyo..','.royywwwyyyyo.','..oooyyyooorr.','.ro..oooor..o.','....ro..r.....']);
stamp(4,['.....aaaa....','...aaiiiiaa..','..aiiuiuuua..','.aiuuuuuuuta.','.aiuawuuawta.','.auuaauuaata.','.auuuuuuutta.','.auitutittua.','.aiaataitaua.','..a..aaa..aa.']);
stamp(5,['....dddddd...','..ddyyyyoord.','.dyyorrrrood.','dyordyyoordo.','dordyrrroord.','dordyroorord.','doyrdooorord.','.doyrrrrord..','..ddoooorrd..','....dddddd...']);
stamp(6,['..kk.....kk..','.kok.....kok.','koyk.k.k.kyok','krokrykyrokrk','krrkrrkrrkrrk','.krrrkkkrrrk.','..krrk.krrk..','..krk...krk..','.krk.....krk.']);
stamp(7,['....aaaaa.....','..aaiwwiua....','.aiwuuaaiua...','aiwuta..ata...','aiuta..aaa....','aiuta.....aa..','atuuuaaaaiia..','atuuiiiiiuuta.','aattuuuuttuaa.','..aaaaaaaa....']);
stamp(8,['......a......','....aawaa....','.aa..aia..aa.','.aiiaaiaaiia.','..atiiiiita..','.aaaiwwwiaaa.','aiiiiwwwiiiia','.aaaiwwwiaaa.','..atiiiiita..','.aiiaaiaaiia.','.aa..aia..aa.','....aawaa....','......a......']);
fs.writeFileSync('assets/hazards.png',PNG.sync.write(atlas));
