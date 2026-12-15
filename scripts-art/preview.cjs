// Run tests/run.ps1 first. Only the fictional showcase captures are used here.
'use strict';
const fs=require('node:fs'),path=require('node:path');
process.chdir(path.join(__dirname,'..'));
const {Resvg}=require(require.resolve('@resvg/resvg-js',{paths:[__dirname,path.resolve('.tools/art')]}));
fs.mkdirSync('docs',{recursive:true});
for(const key of ['desk','phone','style','ink','shelf','rain','updates']){
  fs.copyFileSync('artifacts/test/showcase-'+key+'.png','docs/'+key+'.png');
}
function embed(key){return 'data:image/png;base64,'+fs.readFileSync('docs/'+key+'.png').toString('base64')}
const scene='<svg xmlns="http://www.w3.org/2000/svg" width="1660" height="946" viewBox="0 0 1660 946">'+
'<defs>'+
'<linearGradient id="stone" x1="0" x2="1" y1="0" y2=".65"><stop stop-color="#3c3d44"/><stop offset=".45" stop-color="#1c1e24"/><stop offset="1" stop-color="#353942"/></linearGradient>'+
'<radialGradient id="fog" cx=".62" cy=".27" r=".65"><stop stop-color="#676975" stop-opacity=".72"/><stop offset="1" stop-color="#484b54" stop-opacity="0"/></radialGradient>'+
'<linearGradient id="line" x2=".28" y2="1"><stop stop-color="#dadce0"/><stop offset=".45" stop-color="#494b52"/><stop offset="1" stop-color="#888d99"/></linearGradient>'+
'<clipPath id="w"><rect x="58" y="77" width="1170" height="792" rx="22"/></clipPath>'+
'<clipPath id="p"><rect x="1266" y="104" width="341" height="738" rx="39"/></clipPath>'+
'<filter id="shade" x="-.3" y="-.3" width="1.6" height="1.7"><feGaussianBlur stdDeviation="30"/></filter></defs>'+
'<rect width="1660" height="946" fill="url(#stone)" rx="40"/><rect width="1660" height="946" fill="url(#fog)" rx="40"/>'+
'<rect x="63" y="105" width="1165" height="785" rx="30" fill="#030610" opacity=".58" filter="url(#shade)"/>'+
'<rect x="1263" y="121" width="336" height="750" rx="46" fill="#030610" opacity=".7" filter="url(#shade)"/>'+
'<rect x="56" y="75" width="1174" height="796" rx="24" fill="#0f182d" stroke="url(#line)" stroke-width="2"/>'+
'<image href="'+embed('desk')+'" x="58" y="77" width="1170" height="792" clip-path="url(#w)"/>'+
'<rect x="1257" y="95" width="359" height="756" rx="48" stroke="url(#line)" stroke-width="3" fill="#080b12"/>'+
'<image href="'+embed('phone')+'" x="1266" y="104" width="341" height="738" preserveAspectRatio="xMidYMid slice" clip-path="url(#p)"/>'+
'</svg>';
fs.writeFileSync('docs/overview.png',new Resvg(scene).render().asPng());
