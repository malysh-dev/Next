// Requires Node and @resvg/resvg-js 2.6.2. The release includes the raster assets.
const fs=require('node:fs'),path=require('node:path');
process.chdir(path.join(__dirname,'..'));
const {Resvg}=require(require.resolve('@resvg/resvg-js',{paths:[__dirname,path.resolve('.tools/art')]}));
const art=fs.readFileSync('scripts-art/mark.svg','utf8');
const render=(svg,n)=>new Resvg(svg,{fitTo:{mode:'width',value:n}}).render().asPng();
const write=(name,bytes)=>{fs.mkdirSync(path.dirname(name),{recursive:true});fs.writeFileSync(name,bytes)};
const symbolAt=(source,scale)=>source.replace('<g id="symbol">','<g id="symbol" transform="translate(60 60) scale('+scale+') translate(-60 -60)">');
// Keep the calendar dot and both stems distinct in small taskbar and tray icons.
const compact=symbolAt(art,1.103).replaceAll('url(#A)','#fff').replaceAll('url(#B)','#52edc9').replaceAll('url(#C)','#2bd7b8');
write('ui/mark.png',render(art,144));
write('docs/icon.png',render(art,384));
// Full-height welcome panel at 3x the classic 164:314 wizard aspect ratio.
const panel=fs.readFileSync('scripts-art/setup.svg','utf8').replace('<!-- icon -->',
  '<g transform="translate(113 290) scale(2.21867)">'+art.slice(art.indexOf('<defs>'),art.indexOf('</svg>'))+'</g>');
write('windows/wizard.png',render(panel,492));
// Fit the complete N inside Android's 66 dp safe circle on a 108 dp canvas.
const fg=symbolAt(art.replace(/<g id="base">[\s\S]*?<\/g>/,''),.65);
write('android/app/src/main/res/drawable-nodpi/ic_foreground.png',render(fg,432));
write('android/app/src/main/res/drawable-nodpi/ic_launcher_flat.png',render(art,192));
const sizes=[16,20,24,32,40,48,64,96,128,256];
const parts=sizes.map(w=>render(w<=24?compact:art,w));
const header=Buffer.alloc(6+16*sizes.length);
header.writeUInt16LE(1,2);header.writeUInt16LE(sizes.length,4);
let offset=header.length;
sizes.forEach((w,i)=>{
 const p=6+i*16;header[p]=header[p+1]=w%256;
 header.writeUInt16LE(1,p+4);header.writeUInt16LE(32,p+6);header.writeUInt32LE(parts[i].length,p+8);
 header.writeUInt32LE(offset,p+12);offset+=parts[i].length;
});
write('ui/icon.ico',Buffer.concat([header,...parts]));
const sheet='<svg width="540" height="260" xmlns="http://www.w3.org/2000/svg"><rect width="540" height="260" fill="#141b29"/><rect width="540" height="125" y="135" fill="#e6edf6"/>'+
[0,135].map(y=>[16,20,24,32,48,64,96].map((w,i)=>'<image x="'+[25,69,121,177,240,315,415][i]+'" y="'+(y+64-w/2)+'" width="'+w+'" height="'+w+'" href="data:image/png;base64,'+parts[sizes.indexOf(w)].toString('base64')+'"/>').join('')).join('')+'</svg>';
write('artifacts/icon-check.png',render(sheet,540));
