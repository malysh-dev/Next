// Static wallpaper for the two transparent themes. Run with Node from the project root.
import { writeFileSync } from 'node:fs';
import { deflateSync } from 'node:zlib';
const {sin,cos,exp,min,max,pow,hypot,abs,round}=Math;
const unit=v=>max(0,min(1,v));
function smooth(v){v=unit(v);return v*v*(3-2*v)}
function gauss(x){return exp(-x*x)}
function lerp(a,b,t){return a+(b-a)*t}
function rgb(a,b,v){return a.map((k,i)=>lerp(k,b[i],v))}
function lit(a,b,v){return a.map((k,i)=>k+b[i]*v)}
const ink=[8,17,39],air=[31,67,118],sky=[73,151,202],shade=[9,32,63],purple=[58,64,125],ice=[121,224,255],aqua=[61,198,226],violet=[172,176,248];
function arc(color,d,point,inside,light,alpha) {
  if(d<-.19)return color;
  const edge=gauss(d/.0021), halo=gauss(d/.027), band=gauss((d-.034)/.017);
  let glass=rgb(shade,inside,.56+.42*sin(point*6.8+3*d));
  glass=rgb(glass,ink,.5*gauss((d-.006)/.006));
  glass=rgb(glass,sky,.42*gauss((d-.019)/.01)*(.5+.5*cos(point*10)));
  glass=rgb(glass,light,.54*band*(.5+.47*sin(point*6.3)));
  glass=rgb(glass,ink,.55*gauss((d-.11)/.059));
  glass=rgb(glass,light,.37*gauss((d-.18)/.074)*(.6+.4*sin(point*3.1+3)));
  glass=lit(glass,light,.12*gauss((d-.079)/.018));
  const spec=.5+.5*cos(point*9+1);
  let v=rgb(color,glass,smooth(.5+380*d)*alpha);
  v=lit(v,light,(edge*(.17+.65*spec)+.19*halo*spec)*alpha);
  return v;
}
function sample(x,y){
  let col=rgb(ink,air,.16+.51*gauss((x-.84)/.45));
  col=rgb(col,purple,.3*gauss(hypot((x-.34)*2.1,(y-.92)*1.6)));
  col=lit(col,sky,.22*gauss(hypot((x-.05)*3,(y-.32)*2.8)));
  const u=x-.21;
  const d=x-.77+.16*y+.076*sin(y*5.7-.58);
  col=arc(col,d-.18,y+.31,purple,violet,.69);
  col=arc(col,d-.092,y+.57,air,ice,.87);
  col=arc(col,d,y+.09,sky,ice,.89);
  const c=y-.78-.143*sin(4.2*u-.53)+.61*(u-.25)*(u-.25);
  col=arc(col,c+.24,x+.54,air,violet,.62);
  col=arc(col,c+.06,x+.02,purple,violet,.71);
  col=arc(col,c-.058,x+.5,sky,ice,.85);
  col=arc(col,y-.77-.14*sin(x*3.6-.9)+.09*(x-.5),x+.38,air,aqua,.82);
  col=arc(col,y-.95-.082*sin(x*4.4-2.85),x+.49,sky,ice,.68);
  const edge=smooth((x-.52)*2.2);
  col=rgb(col,ink,.14+.32*gauss((y-.24)/.28)*edge);
  const gate=.43+.42*gauss((x-.81)/.26)+.27*gauss((y-.8)/.26);
  col=rgb(ink,col,gate);
  return col;
}
function crc32(buf){
  let c=0xffffffff;
  for(const v of buf){c^=v;for(let i=0;i<8;i++)c=c&1?0xedb88320^(c>>>1):c>>>1;}
  return (c^0xffffffff)>>>0;
}
function bytes(i){const b=Buffer.alloc(4);b.writeUInt32BE(i);return b}
function chunk(type,data){const raw=Buffer.concat([Buffer.from(type),data]);return Buffer.concat([bytes(data.length),raw,bytes(crc32(raw))])}
function render(width,height,file){
  let seed=298512;
  const raw=Buffer.alloc(height*(1+width*3));let p=0;
  for(let j=0;j<height;j++) {
    raw[p++]=1;let prev=[0,0,0];
    for(let i=0;i<width;i++){
      const values=sample(i/width,j/height);
      seed=(Math.imul(seed,1664525)+1013904223)>>>0;
      const grain=(seed/4294967296-.5)*1.85;
      for(let k=0;k<3;k++){
        const next=min(255,max(0,round(values[k]+grain)));
        raw[p++]=(next-prev[k])&255;prev[k]=next;
      }
    }
  }
  writeFileSync(file,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),
    chunk('IHDR',Buffer.concat([bytes(width),bytes(height),Buffer.from([8,2,0,0,0])])),
    chunk('IDAT',deflateSync(raw,{level:9})),chunk('IEND',Buffer.alloc(0))]));
}
if(process.argv.includes('--preview'))render(840,560,'artifacts/test/optics.png');
else render(1920,1280,'ui/ribbon.png');
