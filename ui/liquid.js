'use strict';
// A separate displacement map follows each rounded pane. Only the backdrop is
// filtered. All of the content, including text and keyboard focus, stays crisp.
const liquid=(()=>{
  const ns='http://www.w3.org/2000/svg',root=document.documentElement;
  function svg(name,attrs={}){
    const node=document.createElementNS(ns,name);
    for(const [k,v] of Object.entries(attrs))node.setAttribute(k,String(v));
    return node;
  }
  const bank=svg('svg',{width:0,height:0,'aria-hidden':true,class:'optics'});
  const defs=svg('defs');bank.append(defs);document.body.append(bank);
  const elements=[...document.querySelectorAll('#rail,.sheet,.dateControls,#addBtn,.unit,#phoneNav,#phoneWeek,#toneSample>div')];
  const previous=new Map();
  const supported=typeof ResizeObserver==='function'&&CSS.supports('backdrop-filter','url(#lens)');
  let active=false,scheduled=false,config={},id=0;
  // R,G encode an inward displacement. B is the mask of the clearer meniscus.
  // Snell's law, with a circular rim and an index of refraction of 1.49.
  function makeMap(width,height,radius,band){
    const canvas=document.createElement('canvas'),s=Math.min(1,Math.sqrt(300000/(width*height)));
    const w=canvas.width=Math.ceil(width*s),h=canvas.height=Math.ceil(height*s);
    const ctx=canvas.getContext('2d'),im=ctx.createImageData(w,h),pixels=im.data;
    const rx=width/2-radius,ry=height/2-radius;
    new Uint32Array(pixels.buffer).fill(0xff008080);
    const values=Array.from({length:Math.ceil(band*4)+1},(_,i)=>{
      const t=Math.max(0,1-i/(4*band)),angle=Math.asin(t);
      const bend=Math.tan(angle-Math.asin(t/1.49))*(.64+.36*Math.cos(angle));
      return [Math.min(1,bend*1.35)*126,Math.round(255*t*t*(3-2*t))];
    });
    for(let j=0;j<h;j++){
      const y=(j+.5)*height/h-height/2,dy=Math.max(0,Math.abs(y)-ry);
      for(let i=0;i<w;i++){
        const x=(i+.5)*width/w-width/2,dx=Math.max(0,Math.abs(x)-rx);
        if(dx===0&&dy===0)continue;
        const len=Math.sqrt(dx*dx+dy*dy),edge=radius-len;
        if(edge>=band||!len)continue;
        const [amount,coverage]=values[Math.max(0,Math.round(edge*4))];
        const k=(i+j*w)*4;
        pixels[k]=128-Math.sign(x)*dx*amount/len;
        pixels[k+1]=128-Math.sign(y)*dy*amount/len;
        pixels[k+2]=coverage;
      }
    }
    ctx.putImageData(im,0,0);
    return canvas.toDataURL('image/png');
  }
  function release(node){
    const ref=previous.get(node);
    if(ref){ref.filter.remove();previous.delete(node)}
    node.style.removeProperty('--optic');
  }
  function lens(node){
    const w=node.offsetWidth,h=node.offsetHeight;
    if(!active||!supported||!config.bend||w<12||h<12||w*h>1650000||Math.max(w,h)>3400)return release(node);
    const radius=Math.min(w/2,h/2,parseFloat(getComputedStyle(node).borderTopLeftRadius)||20);
    const band=Math.min(radius,Math.max(7,Math.min(w,h)*.17),18);
    const key=[w,h,radius,band].join('/');
    let ref=previous.get(node);
    if(ref?.key!==key){
      release(node);
      const name='cdzLens'+(++id);
      const filter=svg('filter',{id:name,x:0,y:0,width:w,height:h,filterUnits:'userSpaceOnUse',colorInterpolationFilters:'sRGB','color-interpolation-filters':'sRGB'});
      const map=svg('feImage',{x:0,y:0,width:w,height:h,preserveAspectRatio:'none',href:makeMap(w,h,radius,band),result:'map'});
      const center=svg('feGaussianBlur',{in:'SourceGraphic',edgeMode:'duplicate',result:'soft'});
      const glass=svg('feGaussianBlur',{in:'SourceGraphic',edgeMode:'duplicate',result:'glass'});
      const lens=svg('feDisplacementMap',{in:'glass',in2:'map',xChannelSelector:'R',yChannelSelector:'G',result:'rim'});
      const mask=svg('feColorMatrix',{in:'map',type:'matrix',values:'0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 1 0 0',result:'mask'});
      const clear=svg('feComposite',{in:'rim',in2:'mask',operator:'in',result:'clear'});
      const join=svg('feComposite',{in:'clear',in2:'soft',operator:'over'});
      filter.append(map,center,glass,lens,mask,clear,join);defs.append(filter);
      ref={filter,key,lens,center,glass,name};previous.set(node,ref);
      node.style.setProperty('--optic','url(#'+name+')');
    }
    const strength=Number((band*.034*config.bend).toFixed(2));
    const blur=Math.min(config.blur,Math.max(4,h/5));
    const value=blur+'/'+strength;
    if(ref.value===value)return;
    ref.value=value;
    ref.center.setAttribute('stdDeviation',blur);
    ref.glass.setAttribute('stdDeviation',Math.min(1.2,blur/6));
    ref.lens.setAttribute('scale',strength);
  }
  function update(){
    scheduled=false;
    for(const el of elements){
      try{lens(el)}catch{release(el)}
    }
  }
  function schedule(){if(!scheduled){scheduled=true;requestAnimationFrame(update)}}
  if(supported){
    const resizer=new ResizeObserver(schedule);
    elements.forEach(e=>resizer.observe(e));
  }
  function refresh(p){
    active=p.frost&&p.material==='liquid'&&!matchMedia('(forced-colors: active)').matches;
    root.dataset.liquid=active?'on':'off';
    root.style.setProperty('--lightPower',String(p.shine/100));
    root.style.setProperty('--bodyTint',Math.max(15,100-p.alpha)+'%');
    const changed=config.active!==active||config.bend!==p.bend||config.blur!==p.blur;
    config={active,bend:p.bend,blur:p.blur};
    if(changed)schedule();
  }
  return {refresh};
})();
