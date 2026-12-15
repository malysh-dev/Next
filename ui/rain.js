'use strict';
// A locally drawn, defocused city. No remote frames, player or external assets.
const rain=(()=>{
  let node,draw,active=false,running=false,frame=0,last=0,elapsed=13.2,preview='';
  const reduced=matchMedia('(prefers-reduced-motion: reduce)');
  function city(){
    let seed=38172;
    const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296};
    const between=(a,b)=>a+(b-a)*random();
    const pick=list=>list[Math.floor(random()*list.length)];
    const width=1920,height=1160,vanish=1137;
    const make=()=>{const c=document.createElement('canvas');c.width=width;c.height=height;return c};
    const bg=make(),layer=make(),ctx=bg.getContext('2d',{alpha:false}),c=layer.getContext('2d');
    function gradient(y0,y1,colors){
      const gr=c.createLinearGradient(0,y0,0,y1);
      colors.forEach((v,i)=>gr.addColorStop(i/(colors.length-1),v));return gr;
    }
    function blend(blur){
      ctx.filter=blur?'blur('+blur+'px)':'none';
      ctx.drawImage(layer,-blur*2,-blur*2,width+blur*4,height+blur*4);
      c.clearRect(0,0,width,height);
    }
    function rect(x,y,w,h,style,opacity=1){
      c.globalAlpha=opacity;c.fillStyle=style;c.fillRect(x,y,w,h);c.globalAlpha=1;
    }
    function light(x,y,w,h,tint,amp,iris=false){
      c.save();c.translate(x,y);c.scale(w,h);
      const gr=c.createRadialGradient(0,0,0,0,0,1);
      gr.addColorStop(0,tint);
      if(iris){gr.addColorStop(.63,tint+'e0');gr.addColorStop(.84,tint+'a0')}
      else{gr.addColorStop(.41,tint+'72');gr.addColorStop(.75,tint+'15')}
      gr.addColorStop(1,tint+'00');c.globalAlpha=amp;c.fillStyle=gr;c.fillRect(-1,-1,2,2);c.restore();
    }
    const glow=['#fbeaba','#fee3a2','#f8c575','#cfe8f3','#ebf6f7','#ffe1be'];
    rect(0,0,width,height,gradient(0,height,['#314e5f','#59818a','#678381','#373136','#12151c']));
    for(let i=0;i<36;i++){
      const left=between(-100,width),top=between(-80,580);
      rect(left,top,between(40,215),940-top,pick(['#22303a','#203037','#121d28','#48606a']),between(.28,.65));
    }
    light(vanish,370,500,630,'#5e9bb2',.58);
    blend(16);
    const buildings=[[-50,320,-40,'#141b25'],[178,155,48,'#303a3e'],[320,208,-50,'#20232b'],[554,115,142,'#263039'],
      [733,216,-120,'#191d23'],[947,99,334,'#22333a'],[1193,140,126,'#252938'],[1322,270,-20,'#131d25'],
      [1619,229,75,'#17202a'],[1764,211,-110,'#10171d']];
    for(const [x,w,top,col] of buildings){
      rect(x,top,w,910-top,gradient(top,900,[col,col,'#19242a']),.91);
      rect(x,top,w*.28,910-top,'#020a11',.26);
      const step=between(26,41);
      for(let y=top+18;y<811;y+=step){
        for(let l=x+19;l<x+w-9;l+=26){
          if(random()<.66)continue;
          rect(l,y,between(11,20),between(10,18),pick(glow),between(.1,.6));
        }
      }
      for(let j=0;j<4;j++)rect(x+w*random(),top,random()*7,820-top,'#5b9294',.16);
    }
    rect(0,857,width,343,gradient(857,1150,['#262a33','#111923','#1a2631']));
    for(const [x,y,tint] of [[307,296,'#75b6d2'],[639,414,'#437eff'],[870,136,'#c778d4'],[1094,404,'#5eafb8'],[1370,500,'#ffe7a0'],[1590,400,'#6a8bad'],[1847,529,'#c7e9ed']]){
      light(x,y,74,390,tint,.24);
      rect(x,y-236,10,360,tint,.69);
    }
    for(let i=0;i<70;i++){
      const x=between(10,1930),v=between(780,1150),w=between(5,38);
      rect(x,v,w,between(80,470),pick(['#73a7cb','#75cdd5','#e7a363','#ab6dce','#df7344']),random()*.23);
    }
    blend(13);
    // Defocused signage and street lights sit at different depths.
    const lamps=[[72,140,44,55,'#99b3ce'],[173,603,27,42,'#e5e3a8'],[348,248,20,36,'#ffeaa0'],[416,339,25,26,'#e5fdff'],
      [587,442,44,25,'#4279dc'],[646,744,52,54,'#ce9dc7'],[711,866,19,23,'#fbedbd'],[881,153,16,76,'#dd8bdd'],
      [1010,616,21,32,'#d7e9d8'],[1082,795,33,38,'#ffb35a'],[1196,516,21,80,'#f9d59c'],[1279,452,31,53,'#fcf4b4'],
      [1310,627,26,135,'#f9de8d'],[1302,756,34,48,'#ec6731'],[1439,828,51,43,'#a5e3f6'],[1421,327,24,51,'#ffc079'],
      [1568,489,48,42,'#6589e6'],[1659,794,32,28,'#fe9265'],[1743,750,85,81,'#e6c6fb'],[1887,675,39,69,'#ffe977']];
    c.globalCompositeOperation='lighter';
    for(let i=0;i<130;i++){
      const x=between(0,1960),y=between(360,899),r=between(5,31),tint=pick([...glow,'#df6944','#ec7e57','#afdcfb','#6daded']);
      light(x,y,r,r*between(.76,1.48),tint,between(.055,.4),true);
      light(x,y,r*3.1,r*2.7,tint,.08);
    }
    for(const [x,y,w,h,tint] of lamps){
      light(x,y,w*3.5,h*2.6,tint,.3);
      light(x,y,w,h,tint,.67,true);
      if(y>420)light(x*1.1-100,1030,w*.7,h*3.5,tint,.27);
    }
    for(let i=0;i<68;i++){
      const sign=random()>.5?1:-1,d=Math.pow(random(),1.7);
      const x=vanish+sign*(d*910+60),y=790+d*220+between(-26,21),r=9+d*22;
      const tint=sign<0?pick(['#ffc69e','#ff5a39','#ff9273']):pick(['#b2d1f6','#e4fbff','#fdedc3']);
      light(x,y,r,r*.91,tint,between(.1,.55),true);
      light(x,y,r*2.7,r*2.3,tint,.13);
      light(x,y+195,r*1.35,200,tint,.18);
    }
    c.globalCompositeOperation='source-over';blend(8);
    rect(0,0,width,height,gradient(0,height,['#0d171e24','#24394108','#01091722']));
    light(1175,400,410,580,'#7dbcbb',.16);
    blend(0);ctx.filter='none';
    return bg;
  }
  // Three scales of stationary condensation plus independent falling beads.
  // Normals are calculated in screen space, so light from the same window
  // is displaced while the bead descends. A draining trail clears the mist.
  const fragment=`#version 300 es
    precision highp float;
    uniform sampler2D city;
    uniform vec2 screen;
    uniform float t;
    out vec4 pixel;
    vec3 hash(vec2 p){
      vec3 v=fract(vec3(p.x,p.y,p.x)*vec3(.1031,.11369,.13787));
      v+=dot(v,v.yzx+19.19);
      return fract((v.xxy+v.yzz)*v.zyx);
    }
    vec4 bead(vec2 pos,float size){
      vec2 q=pos/size;
      vec2 cell=floor(q);
      vec3 seed=hash(cell);
      vec2 d=(fract(q)-.5-(seed.xy-.5)*.59);
      float r=.025+.154*seed.z*seed.z;
      d=vec2(d.x,d.y*(.83+.28*seed.x));
      d.x+=d.y*d.y*1.03*(seed.y-.5);
      float len=length(d)/r;
      float amount=smoothstep(.04,.77,seed.z)*(1.-smoothstep(.72,1.15,len));
      return vec4(d/r*amount,amount,0.);
    }
    vec4 running(vec2 p,float width,float time,float version){
      float i=floor(p.x/width)+version;
      vec3 k=hash(vec2(i,version));
      float drift=time*(.023+.19*pow(k.z,2.4));
      float f=drift+.005*sin(21.*drift+36.*k.x)+.0023*sin(47.*drift+77.*k.y);
      float len=.75+1.91*k.y;
      float tip=mod(f+p.y+k.x*3.1,len);
      float v=tip>len*.88?tip-len:tip;
      float x=(fract(p.x/width)-.22-.55*k.x)*width;
      x+=.0031*sin(p.y*18.+k.x*40.)+.0012*sin(p.y*62.+k.y*77.)+.0006*sin(p.y*194.);
      float r=.0016+.0037*k.z;
      vec2 rel=vec2(x/r,v/r*(.67-.27*k.z));
      float neck=smoothstep(.0,1.5,rel.y);
      rel.x*=1.+neck*.59;
      float d=length(rel);
      float drop=1.-smoothstep(.8,1.16,d);
      float trail=(1.-smoothstep(0.,r*1.2,abs(x)))*smoothstep(.0,.004,v)*(1.-smoothstep(.03,.54,v));
      float ripple=sin(v*260.+k.y*73.)*.16+.8;
      return vec4(rel*drop+vec2(x/r*trail*ripple,0.),drop,trail);
    }
    void main(){
      vec2 uv=gl_FragCoord.xy/screen;
      float ratio=screen.x/screen.y;
      vec2 p=uv*vec2(ratio,1.);
      vec2 scene=(uv-.5)*vec2(min(1.,ratio/1.655),min(1.,1.655/ratio))+.5;
      vec4 big=running(p,.067,t,7.)+running(p*1.27+.15,.104,t,126.);
      vec4 fine=bead(p,.0117)*.47+bead(p+.065,.028)*.67+bead(p-.2,.052)*.48;
      fine*=1.-min(1.,big.w*1.8);
      vec2 tilt=fine.xy+big.xy;
      float edge=clamp(fine.z+big.z,0.,1.);
      float l=dot(tilt,tilt);
      vec2 where=vec2(scene.x,1.-scene.y);
      vec3 color=texture(city,where).rgb;
      vec2 displacement=vec2(-tilt.x,tilt.y)*vec2(.075,.139);
      vec3 lens=texture(city,clamp(where+displacement,vec2(.001),vec2(.999))).rgb;
      vec3 sky=texture(city,clamp(where-2.7*displacement,vec2(.001),vec2(.999))).rgb;
      float rim=smoothstep(.1,.47,l);
      float reflection=pow(max(0.,dot(tilt,vec2(.27,-1.15))),3.);
      float highlight=pow(max(0.,dot(tilt,vec2(-.37,1.08))),6.);
      vec3 refracted=lens*(.84-.38*rim)+sky*.09;
      color=mix(color,refracted,min(1.,edge*1.5+big.w*.45));
      color+=reflection*(vec3(.30,.34,.36)+lens*.36)+highlight*.53;
      color*=1.-min(.36,big.w*.16+rim*.09);
      color*=.99-.28*dot(uv-.5,uv-.5);
      pixel=vec4(color,1.);
    }`;
  function shader(canvas,img){
    const g=canvas.getContext('webgl2',{alpha:false,antialias:false,powerPreference:'low-power',depth:false,stencil:false});
    if(!g)throw Error('software');
    const program=g.createProgram();
    function attach(type,source){
      const s=g.createShader(type);g.shaderSource(s,source);g.compileShader(s);
      if(!g.getShaderParameter(s,g.COMPILE_STATUS))throw Error('shader');
      g.attachShader(program,s);g.deleteShader(s);
    }
    attach(g.VERTEX_SHADER,'#version 300 es\nvoid main(){float x=float((gl_VertexID<<1)&2);float y=float(gl_VertexID&2);gl_Position=vec4(x*2.-1.,y*2.-1.,0.,1.);}');
    attach(g.FRAGMENT_SHADER,fragment);
    g.linkProgram(program);
    if(!g.getProgramParameter(program,g.LINK_STATUS))throw Error('link');
    g.useProgram(program);
    const tex=g.createTexture();
    g.bindTexture(g.TEXTURE_2D,tex);
    for(const key of [g.TEXTURE_WRAP_S,g.TEXTURE_WRAP_T])g.texParameteri(g.TEXTURE_2D,key,g.CLAMP_TO_EDGE);
    g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MIN_FILTER,g.LINEAR);
    g.texImage2D(g.TEXTURE_2D,0,g.RGBA,g.RGBA,g.UNSIGNED_BYTE,img);
    const screen=g.getUniformLocation(program,'screen'),time=g.getUniformLocation(program,'t');
    canvas.dataset.engine='webgl2';
    canvas.addEventListener('webglcontextlost',event=>{
      event.preventDefault();
      if(node!==canvas)return;
      const fallback=document.createElement('canvas');
      node=fallback;canvas.replaceWith(node);draw=software(node,img);resize();
    });
    return seconds=>{
      g.viewport(0,0,canvas.width,canvas.height);g.uniform2f(screen,canvas.width,canvas.height);
      g.uniform1f(time,seconds);g.drawArrays(g.TRIANGLES,0,3);
    };
  }
  function software(canvas,img){
    const c=canvas.getContext('2d',{alpha:false}),fixed=document.createElement('canvas');
    const base=fixed.getContext('2d',{alpha:false});
    canvas.dataset.engine='2d';
    function bead(ctx,x,y,r){
      ctx.beginPath();ctx.ellipse(x,y,r,1.35*r,0,0,Math.PI*2);ctx.fillStyle='#06172569';ctx.fill();
      ctx.beginPath();ctx.arc(x-.14*r,y+.45*r,.48*r,.2,2.7);ctx.lineWidth=Math.max(.6,r*.25);ctx.strokeStyle='#e7fcffad';ctx.stroke();
    }
    return t=>{
      const w=canvas.width,h=canvas.height;
      if(fixed.width!==w||fixed.height!==h||!fixed.dataset.ready){
        fixed.width=w;fixed.height=h;fixed.dataset.ready='true';
        const scale=Math.max(w/img.width,h/img.height);
        base.drawImage(img,(w-img.width*scale)*.5,(h-img.height*scale)*.5,img.width*scale,img.height*scale);
        let seed=8324;
        const rnd=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296};
        for(let i=0;i<Math.min(5000,3500*w/h);i++)bead(base,w*rnd(),h*rnd(),(.0006+Math.pow(rnd(),3)*.0028)*h);
      }
      c.drawImage(fixed,0,0);
      for(let i=0;i<32;i++){
        const f=(Math.sin(i*42.43)+1)/2;
        const y=(t*(.03+.09*f)+i*.361)%1.3*h;
        const x=(i+.44)*w/32+Math.cos(y*.02+i)*1.7,r=h*(.0017+f*.0031);
        c.strokeStyle='#03223930';c.lineWidth=r;
        c.beginPath();c.moveTo(x,y);c.lineTo(x+2,y-h*.13*f);c.stroke();bead(c,x,y,r);
      }
    };
  }
  function resize(){
    if(!node||!active)return;
    const w=innerWidth,h=innerHeight;
    const density=Math.min(1.75,devicePixelRatio||1,Math.sqrt(1540000/Math.max(1,w*h)));
    node.width=Math.max(2,Math.round(w*density));node.height=Math.max(2,Math.round(h*density));
    draw(elapsed);
  }
  function create(){
    const img=city();
    node=document.createElement('canvas');
    try{draw=shader(node,img)}
    catch{node=document.createElement('canvas');draw=software(node,img)}
    $('rainLayer').replaceChildren(node);
    resize();
  }
  function tick(now){
    if(!running)return;
    if(!last||now-last>=40){
      elapsed+=last?Math.min(.11,(now-last)/1000):0;
      last=now;draw(elapsed);
    }
    frame=requestAnimationFrame(tick);
  }
  function display(show,play){
    const enter=show&&!active;
    active=show;
    if(enter){if(!node)create();else resize()}
    const run=show&&play;
    if(run===running)return;
    running=run;last=0;
    $('rainLayer').dataset.running=String(run);
    if(run)frame=requestAnimationFrame(tick);else cancelAnimationFrame(frame);
  }
  function thumbnail(){
    if(!preview){
      const canvas=document.createElement('canvas');canvas.width=192;canvas.height=120;
      canvas.getContext('2d').drawImage(city(),0,0,192,120);
      preview=canvas.toDataURL('image/jpeg',.84);
    }
    return preview;
  }
  window.addEventListener('resize',resize);
  return {display,thumbnail,autoplay:()=>!reduced.matches};
})();
