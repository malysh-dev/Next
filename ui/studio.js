'use strict';
const studio=(()=>{
  const root=document.documentElement;
  const android=!!window.cdzBridge, darkSystem=matchMedia('(prefers-color-scheme: dark)');
  const narrow=matchMedia('(max-width: 680px)');
  const palettes={
    glass:['Лунный','#243f68','#83dafb'],dark:['Графит','#292b31','#a1b0c7'],
    ink:['Чёрный','#050505','#626262'],forest:['Малахит','#12463e','#8af1bc'],plum:['Слива','#412e52','#e7c2ff'],
    paper:['Бумага','#fff','#578ace'],ice:['Лёд','#e3f2ff','#5399db'],
    dune:['Песок','#fff4e3','#ce8b59'],mint:['Мята','#e1f6ef','#44a584'],lilac:['Сирень','#efe8fc','#956dda']
  };
  const lights=Object.keys(palettes).slice(5);
  const accents={
    auto:['По теме','',''],blue:['Небо','#9bd7ff','#155ab2'],jade:['Мята','#83edc6','#09674d'],
    iris:['Ирис','#ccbbff','#6845a9'],rose:['Роза','#ffb3cf','#a42e60'],
    orange:['Мандарин','#ffbd88','#a4480e'],gold:['Песок','#ffdb76','#865c00'],mono:['Монохром','#ffffff','#21242e']
  };
  const backgrounds={default:'По теме',plain:'Без фона',wave:'Волна',hills:'Горизонт',prism:'Перелив',rain:'Дождь',personal:'Свой файл'};
  const modules={clock:'Часы',done:'Прогресс',timer:'Таймер фокуса',memo:'Заметка на день'};
  const defaults={scheme:'dark',dark:'glass',light:'paper',accent:'auto',frost:true,material:'liquid',alpha:60,blur:10,bend:70,shine:65,
    wall:'default',tint:55,soft:0,panX:50,panY:50,play:true,yt:'',face:'onest',density:'normal',colors:true,
    widgets:[],duration:25,collapsed:false};
  const get=(k,fallback)=>{try{return JSON.parse(localStorage.getItem('cdz.'+k))??fallback}catch{return fallback}};
  const put=(k,v)=>{try{localStorage.setItem('cdz.'+k,JSON.stringify(v));return true}catch{return false}};
  const validID=x=>typeof x==='string'&&/^[a-zA-Z0-9_-]{11}$/.test(x);
  function parseVideo(input){
    try{
      const url=new URL(input.trim());
      if(url.protocol!=='https:'||url.port||url.username||url.password)return '';
      let id='';
      if(url.hostname==='youtu.be')id=url.pathname.slice(1).replace(/\/$/,'');
      else if(['youtube.com','m.youtube.com','www.youtube.com','music.youtube.com','www.youtube-nocookie.com'].includes(url.hostname)){
        if(url.pathname==='/watch')id=url.searchParams.get('v');
        else id=url.pathname.match(/^\/(?:embed|shorts|live)\/([\w-]{11})\/?$/)?.[1];
      }
      return validID(id)?id:'';
    }catch{return ''}
  }
  function wallpaperURL(text){
    try{
      const u=new URL(String(text).trim()),host=u.hostname.toLowerCase();
      if(u.protocol!=='https:'||u.port||u.username||u.password||u.hash||u.href.length>1600||!/^[a-z0-9.-]+\.[a-z]{2,24}$/.test(host))return '';
      if(/(?:^|\.)(?:localhost|local|lan|internal|onion|mos\.ru|mosreg\.ru|youtube\.com|youtube-nocookie\.com|youtu\.be|googlevideo\.com|ytimg\.com|malysh\.cdz)$/.test(host))return '';
      return /\.(?:mp4|webm)$/i.test(u.pathname)?u.href:'';
    }catch{return ''}
  }
  let importing=null;
  async function importWall(){
    const hint=$('wallLinkHint'),button=$('applyWallLink'),box=$('wallLink');
    if(importing){importing.abort();return}
    const url=wallpaperURL(box.value);
    if(!url){
      hint.textContent=parseVideo(box.value)?'YouTube поддерживает отдельный плеер. Для фона выберите «Дождь» или приложите свой файл.':'Нужна прямая HTTPS-ссылка на файл .mp4 или .webm.';
      return;
    }
    const task=importing=new AbortController(),limit=200*1048576;
    const timeout=setTimeout(()=>task.abort(),120000);
    hint.textContent='Подключаемся к сайту…';button.textContent='Отменить';box.disabled=true;
    $('uploadWall').disabled=true;$('unloadWall').disabled=true;
    try{
      const response=await fetch(url,{signal:task.signal,mode:'cors',credentials:'omit',cache:'no-store',redirect:'error',referrerPolicy:'no-referrer'});
      const mime=(response.headers.get('content-type')||'').split(';')[0].trim().toLowerCase();
      const size=Number(response.headers.get('content-length'));
      if(size>limit)throw Error('size');
      if(!response.ok||!response.body||!['video/mp4','video/webm'].includes(mime))throw Error('format');
      const reader=response.body.getReader(),chunks=[];
      let sum=0,progress=-1;
      for(;;){
        const {value,done}=await reader.read();
        if(done)break;
        sum+=value.byteLength;
        if(sum>limit){await reader.cancel();throw Error('size')}
        chunks.push(value);
        if(Math.floor(sum/1048576)!==progress){
          progress=Math.floor(sum/1048576);
          hint.textContent='Загружено '+progress+' МБ'+(size?' из '+Math.ceil(size/1048576):'')+'.';
        }
      }
      if(task.signal.aborted)throw Error('stop');
      const file=new Blob(chunks,{type:mime});
      button.disabled=true;
      await setMedia(file,true);
      box.value='';hint.textContent='Видео установлено. Теперь оно работает без интернета.';
    }catch(e){
      hint.textContent=e.message==='size'?'Выберите видео меньше 200 МБ.':task.signal.aborted?'Загрузка остановлена.':
        'Не удалось прочитать видео. Проверьте ссылку и доступ с других сайтов или выберите файл с устройства.';
    }finally{
      clearTimeout(timeout);task.abort();importing=null;
      button.textContent='На фон';box.disabled=false;button.disabled=false;
      $('uploadWall').disabled=false;$('unloadWall').disabled=false;
    }
  }
  const inList=(v,list)=>list.includes(v);
  function verified(raw){
    const x={...defaults};
    if(!raw||typeof raw!=='object')return x;
    for(const k of ['frost','play','colors','collapsed'])if(typeof raw[k]==='boolean')x[k]=raw[k];
    for(const [k,list] of Object.entries({material:['regular','liquid'],dark:Object.keys(palettes).slice(0,5),light:lights,scheme:['dark','light','system'],accent:Object.keys(accents),wall:Object.keys(backgrounds),duration:[15,25,45],density:['normal','short','airy'],face:['onest','mono','serif']})){
      if(inList(raw[k],list))x[k]=raw[k];
    }
    for(const [k,min,max] of [['alpha',10,85],['blur',0,36],['bend',0,100],['shine',0,100],['tint',20,90],['soft',0,24],['panX',0,100],['panY',0,100]]){
      if(Number.isFinite(raw[k]))x[k]=Math.min(max,Math.max(min,Math.round(raw[k])));
    }
    if(Array.isArray(raw.widgets))x.widgets=Object.keys(modules).filter(k=>raw.widgets.includes(k));
    x.yt=validID(raw.yt)?raw.yt:'';
    return x;
  }
  let pref=verified(get('look',null)),mediaURL='',wallNode=null,localType='',live=false,initial=false,ytOpen=false,ytVisible=false;
  let timer=get('timer',{}),lastFinish=0,lastMemoDate='',memoDate='',storedMemo='',showingScheme='';
  const effective=()=>pref.scheme==='system'?(darkSystem.matches?'dark':'light'):pref.scheme;
  const palette=()=>pref[effective()];
  const $all=q=>[...document.querySelectorAll(q)];
  function tabSelect(forVisual,tab){
    const key=forVisual?'visual':'pref';
    $all('[data-'+key+']').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset[key]===tab)));
    $all(forVisual?'.visualPage':'.prefPage').forEach(s=>s.hidden=s.id!==tab+(forVisual?'Page':'Section'));
    const box=document.querySelector(forVisual?'#themes .studioContent':'#settingsModal .studioContent');
    if(forVisual&&tab==='wall')$('wall-rain').firstChild.style.backgroundImage='url('+rain.thumbnail()+')';
    box.scrollTop=0;
  }
  function openSettings(section='base'){
    tabSelect(false,section);
    if(!$('settingsModal').open)$('settingsModal').showModal();
  }
  function decorate(){
    for(const b of $all('[data-theme-choice]')){
      const id=b.dataset.themeChoice,selected=id===palette();
      b.hidden=lights.includes(id)!==(effective()==='light');b.setAttribute('aria-pressed',String(selected));
    }
    for(const [key,val] of [['material',pref.material],['scheme',pref.scheme],['accent',pref.accent],['wall',pref.wall],['face',pref.face],['density',pref.density],['duration',String(pref.duration)]]){
      for(const b of $all('button[data-'+key+']'))b.setAttribute('aria-pressed',String(b.dataset[key]===val));
    }
    for(const [key,flag] of [['frostToggle',pref.frost],['playWall',pref.play],['subjectColor',pref.colors]])$(key).checked=flag;
    for(const key of ['alpha','blur','bend','shine','tint','soft','panX','panY']){
      $(key+'Range').value=pref[key];
      $(key+'Label').textContent=pref[key]+(['blur','soft'].includes(key)?' px':'%');
    }
    for(const k of Object.keys(modules))$('opt-'+k).checked=pref.widgets.includes(k);
    show('focusSettings',pref.widgets.includes('timer'));
    $('veilName').textContent=effective()==='light'?'Осветление':'Затемнение';
    show('wallSliders',pref.wall!=='plain'&&(pref.wall!=='default'||!['ink','dark','paper'].includes(palette())));
    show('frostOptions',pref.frost);show('frostSliders',pref.frost);show('bendField',pref.material==='liquid');show('shineField',pref.material==='liquid');show('positionBox',pref.wall==='personal');show('videoControl',pref.wall==='rain'||pref.wall==='personal'&&localType==='video');
    show('unloadWall',!!wallNode);show('wall-personal',!!wallNode);
    $('collapse').setAttribute('aria-expanded',String(!pref.collapsed));
    $('collapse').title=pref.collapsed?'Развернуть панель':'Свернуть панель';
    $('collapse').setAttribute('aria-label',$('collapse').title);
    $('quickMode').replaceChildren(icon(effective()==='dark'?'sun':'moon'));
    $('quickMode').title=effective()==='dark'?'Включить светлый режим':'Включить тёмный режим';
    $('quickMode').setAttribute('aria-label',$('quickMode').title);
    show('disableVideo',!!pref.yt);
  }
  function paint(save=true,notify=true){
    const chosenTone=palette(),dark=effective()==='dark';
    root.dataset.theme=chosenTone;root.dataset.mode=effective();
    root.dataset.material=pref.material;
    root.dataset.glass=pref.frost?'on':'off';root.dataset.face=pref.face;
    root.dataset.density=pref.density;root.classList.toggle('monoIcons',!pref.colors);
    root.classList.toggle('monoAccent',pref.accent==='mono');
    root.classList.toggle('collapsed',pref.collapsed);root.classList.toggle('android',android);
    const natural=pref.wall==='default';
    const wall=natural?({glass:'wave',forest:'wave',plum:'prism',mint:'hills',ice:'wave',lilac:'prism',dune:'hills'}[chosenTone]||'plain'):pref.wall;
    root.dataset.scene=wall==='personal'&&!wallNode?'plain':wall;
    root.style.setProperty('--coat',String(100-pref.alpha)+'%');
    root.style.setProperty('--blur',pref.blur+'px');
    root.style.setProperty('--soft',pref.soft+'px');
    root.style.setProperty('--pan',pref.panX+'% '+pref.panY+'%');
    const veil=wall==='rain'?(dark?Math.max(.18,pref.tint/100-.09)*100:Math.max(58,pref.tint)):natural&&['glass','forest'].includes(chosenTone)?Math.max(0,pref.tint-55):Math.max(dark?38:55,pref.tint);
    root.style.setProperty('--veil',String(veil/100));
    const accent=accents[pref.accent][dark?1:2];
    for(const [key,val] of Object.entries({accent,focus:accent,onAccent:accent?(dark?'#101722':'#fff'):'',selected:accent?accent+(dark?'29':'1c'):''})){
      if(val)root.style.setProperty('--'+key,val);else root.style.removeProperty('--'+key);
    }
    if(save)put('look',pref);
    if(live&&notify&&showingScheme!==chosenTone){showingScheme=chosenTone;send('theme',{text:chosenTone})}
    decorate();playMedia();liquid.refresh(pref);
    if(live)widgets();
  }
  function set(k,val){pref[k]=val;paint()}
  function syncWork(m){
    if(!initial&&m.books?.length){
      initial=true;
      if(!get('look',null)&&Object.prototype.hasOwnProperty.call(palettes,m.theme)){
        pref.scheme=lights.includes(m.theme)?'light':'dark';pref[pref.scheme]=m.theme;pref.frost=['glass','forest','ice','mint','plum','lilac'].includes(m.theme);
      }
      showingScheme=m.theme;
    }
    root.dataset.theme=palette();
    if(initial)paint(false,false);
  }
  function persistMedia(operation,value){
    return new Promise((resolve,reject)=>{
      const req=indexedDB.open('cdz.wallpaper',1);
      req.onupgradeneeded=()=>req.result.createObjectStore('files');
      req.onerror=()=>reject(req.error);
      req.onsuccess=()=>{
        const db=req.result;
        const tx=db.transaction('files',operation==='get'?'readonly':'readwrite'),files=tx.objectStore('files');
        const action=operation==='get'?files.get('wall'):operation==='delete'?files.delete('wall'):files.put(value,'wall');
        tx.oncomplete=()=>{db.close();resolve(action.result)};
        tx.onabort=()=>{db.close();reject(tx.error)};
      };
    });
  }
  const fileHint='Фото до 20 МБ или видео до 200 МБ. Файл остаётся на устройстве.';
  async function setMedia(file,save){
    if(!file)return;
    const video=['video/mp4','video/webm'].includes(file.type);
    if(!(file instanceof Blob)||(!video&&!['image/png','image/jpeg','image/webp'].includes(file.type))||file.size<1||file.size>(video?200:20)*1048576)throw Error('Выберите PNG, JPEG, WebP до 20 МБ либо MP4, WebM до 200 МБ.');
    const node=video?document.createElement('video'):new Image(),url=URL.createObjectURL(file);
    try{
      if(video){
        node.muted=true;node.defaultMuted=true;node.loop=true;node.playsInline=true;node.preload='auto';
        node.disablePictureInPicture=true;
        await new Promise((ok,bad)=>{
          const timeout=setTimeout(()=>bad(Error('Не удалось открыть видео.')),15000);
          node.onloadeddata=()=>{clearTimeout(timeout);ok()};node.onerror=()=>{clearTimeout(timeout);bad(Error('Кодек не поддерживается. Попробуйте другое видео.'))};
          node.src=url;
        });
      }else{
        node.alt='';node.src=url;await node.decode();
        if(node.naturalWidth*node.naturalHeight>50000000)throw Error('Слишком большое разрешение фото.');
      }
      if(save)await persistMedia('put',file.slice(0,file.size,file.type));
      clearMedia();
      wallNode=node;mediaURL=url;localType=video?'video':'image';
      $('wallMedia').replaceChildren(node);
      $('wallInfo').textContent=video?'Своё видео · без звука':'Своё изображение · хранится на устройстве';
      if(save){closeVideoIfActive();pref.wall='personal';pref.tint=50;pref.soft=0;pref.panX=pref.panY=50;pref.play=true}
      paint(save);
    }catch(e){URL.revokeObjectURL(url);throw e}
  }
  function clearMedia(){
    if(wallNode?.pause)wallNode.pause();
    if(mediaURL)URL.revokeObjectURL(mediaURL);
    wallNode=null;mediaURL='';localType='';$('wallMedia').replaceChildren();$('wallInfo').textContent=fileHint;
  }
  function playMedia(){
    const visible=!document.hidden&&!state.split&&!document.body.classList.contains('sleeping');
    rain.display(pref.wall==='rain',pref.play&&visible);
    if(!wallNode?.play)return;
    if(pref.wall!=='personal'||!pref.play||document.hidden||state.split||document.body.classList.contains('sleeping'))wallNode.pause();
    else if(wallNode.paused)wallNode.play().catch(()=>{$('wallInfo').textContent='Нажмите переключатель воспроизведения, чтобы запустить видео.'});
  }
  const videoVisible=()=>live&&pref.yt&&page==='agenda'&&!state.split&&!document.hidden&&!document.body.classList.contains('sleeping')&&!document.querySelector('dialog[open]');
  function videoGate(){
    const canShow=videoVisible();
    if(!canShow&&$('youtubeSlot').childElementCount)$('youtubeSlot').replaceChildren();
    show('youtubePanel',!!(canShow||live&&pref.yt&&page==='agenda'&&!state.split));
    if(!canShow||!ytVisible||$('youtubeSlot').childElementCount)return;
    const frame=document.createElement('iframe');
    frame.title='Видео YouTube';frame.referrerPolicy='strict-origin-when-cross-origin';
    frame.setAttribute('allow','encrypted-media; fullscreen; picture-in-picture');
    frame.allowFullscreen=true;
    frame.src='https://www.youtube-nocookie.com/embed/'+pref.yt+'?playsinline=1&controls=1&rel=0';
    $('youtubeSlot').append(frame);
  }
  function closeVideoIfActive(){
    if(!pref.yt)return;
    $('youtubeSlot').replaceChildren();pref.yt='';videoGate();
  }
  function selectWall(id){
    if(id==='rain'||id==='personal')closeVideoIfActive();
    if(id==='rain'&&pref.wall!=='rain'){pref.play=rain.autoplay();pref.tint=35;pref.soft=0}
    set('wall',id);
  }
  function closeVideo(){
    $('ytLink').value='';$('youtubeSlot').replaceChildren();set('yt','');videoGate();
  }
  function clearTimer(){timer={};put('timer',timer);if(android)send('focus',{end:0});tick()}
  function remain(){return Math.max(0,timer.end?Math.ceil((timer.end-Date.now())/1000):(timer.left??pref.duration*60))}
  const digits=n=>String(n).padStart(2,'0');
  function tick(){
    if(pref.widgets.includes('clock'))$('clockValue').textContent=fmt(new Date(),{hour:'2-digit',minute:'2-digit'});
    if(!timer.end&&!pref.widgets.includes('timer'))return;
    if(timer.end&&timer.end<=Date.now()&&lastFinish!==timer.end){
      lastFinish=timer.end;timer={};put('timer',timer);
      if(Date.now()-lastFinish<600000){toast('Время вышло. Пора отдохнуть.');send('timerFinished')}
    }
    const s=remain();$('timerValue').textContent=digits(Math.floor(s/60))+':'+digits(s%60);
    const b=$('timerStart');
    if(b.dataset.running!==String(!!timer.end)){
      b.dataset.running=String(!!timer.end);b.replaceChildren(icon(timer.end?'pausePic':'playPic'));
      b.title=timer.end?'Приостановить таймер':timer.left?'Продолжить отсчёт':'Запустить таймер';
      b.setAttribute('aria-label',b.title);
    }
  }
  function widgets(){
    const d=chosen||todayIso();
    const notes=work.notes.filter(n=>n.due===d),done=notes.filter(n=>n.done).length;
    const showWidgets=pref.widgets.filter(k=>!wholeList||!['done','memo'].includes(k));
    show('homeWidgets',!!showWidgets.length);
    for(const k of Object.keys(modules))show(k+'Widget',showWidgets.includes(k));
    $('doneValue').textContent=done+' из '+notes.length;
    $('doneArc').setAttribute('stroke-dasharray',String(notes.length?100*done/notes.length:0)+' 100');
    if(lastMemoDate!==d&&showWidgets.includes('memo')){lastMemoDate=d;send('getMemo',{date:d})}
    if(narrow.matches){
      const sig=JSON.stringify([d,allDates(),todayIso(),wholeList]),grid=$('phoneWeek');
      if(grid.dataset.key!==sig){
        grid.dataset.key=sig;grid.replaceChildren();
        const start=jump(d,-((dateFor(d).getUTCDay()+6)%7));
        for(let i=0;i<7;i++){
          const date=jump(start,i);const b=btn('','dayCell',()=>setDay(date));
          b.append(el('small','',['Пн','Вт','Ср','Чт','Пт','Сб','Вс'][i]),el('strong','',String(Number(date.slice(-2)))));
          b.setAttribute('aria-pressed',String(d===date&&!wholeList));b.classList.toggle('marked',allDates().includes(date));
          b.setAttribute('aria-label',formatDate(date));grid.append(b);
        }
      }
    }
    videoGate();playMedia();tick();
  }
  const switches=['newAlerts','solutionAlerts','reminder','quiet'];
  const times=['remindAt','quietFrom','quietTo'];
  let updateInfo=null;
  function showUpdate(u){
    if(!u)return;
    updateInfo=u;
    const active=u.enabled===true,supported=u.supported!==false;
    const phase=u.phase,current=u.current||'',next=u.latest||'';
    const downloading=phase==='download',pending=phase==='available'||phase==='ready'||phase==='permission';
    const busy=downloading||phase==='checking'||phase==='installing';
    const percent=Math.max(0,Math.min(100,Number(u.percent)||0));
    const hint=!supported?'Для автообновления установите Next из официального выпуска.':
      !active?'Проверить и установить новую версию можно вручную.':
      android?'Загружать новые версии с GitHub. Android может попросить разрешение на установку.':
      'Скачивать с GitHub и устанавливать при выходе или после двух минут в трее.';
    $('updateHint').textContent=hint;
    $('autoUpdate').disabled=!supported||phase==='installing';
    $('autoUpdate').checked=active;
    $('versionMark').textContent='Next'+(current?' '+current:'');
    let message=({
      checking:'Проверяем GitHub…',latest:'Установлена последняя версия',
      available:'Доступна версия '+next,download:'Загрузка '+next+' · '+percent+'%',
      ready:active&&!android?'Версия '+next+' установится при выходе':'Версия '+next+' готова к установке',
      permission:'Для версии '+next+' разрешите установку из Next в настройках Android.',
      installing:'Устанавливаем '+next+'…',
      invalid:'Не удалось подтвердить подлинность обновления. Установка отменена.',
      network:'Нет связи с GitHub. Повторите проверку позже.',
      storage:'Не удалось сохранить обновление. Проверьте свободное место.',
      failed:'Обновление не установлено. Попробуйте ещё раз.',
      cancelled:'Установка отменена. Можно повторить проверку.'
    })[phase]||'';
    if(phase==='latest'&&u.when)message+=' · '+u.when.replace(/\.\d{4} /,'\u00a0')+'\u00a0мск';
    if($('updateStatus').textContent!==message)$('updateStatus').textContent=message;
    show('updateProgress',downloading);$('updateProgress').value=percent;
    show('checkUpdate',supported&&!pending);
    $('checkUpdate').disabled=busy;
    $('checkUpdate').textContent=phase==='checking'?'Проверяем…':'Проверить сейчас';
    show('installUpdate',supported&&pending);
    $('installUpdate').textContent=phase==='available'?'Скачать':phase==='permission'?'Разрешить':'Установить сейчас';
    for(const id of ['prefs','phoneSettings','miniPrefs']){
      $(id).classList.toggle('updateWaiting',pending);
      $(id).setAttribute('aria-label',pending?'Настройки, доступно обновление':'Настройки');
    }
  }
  function syncState(m){
    showUpdate(m.update);
    live=!!m.ready;
    if(typeof m.visible==='boolean')document.body.classList.toggle('sleeping',!m.visible);
    if(live&&palette()!==showingScheme){showingScheme=palette();send('theme',{text:showingScheme})}
    $('meshState').textContent=m.connected?'Подключён · открыть дневник':m.scanning?'Проверяем дневник':'Открыть страницу входа';
    const cfg=m.ai||{provider:'disabled',mode:'both'};
    const off=cfg.provider==='disabled',key=cfg.provider==='key',hasKey=!!cfg.hasKey,zai=cfg.provider==='zai',saved=!!cfg.hasZaiKey;
    $('aiProvider').value=cfg.provider;$('aiMode').value=cfg.mode;
    show('keyPanel',key);show('aiConfig',!off);show('forgetKey',hasKey);
    show('aiModeLabel',!zai);show('reserveRow',!zai);show('forgetZai',saved);
    show('checkZai',!zai&&saved);show('checkAI',!zai||saved);show('autoOption',!off);
    $('zaiTitle').textContent=zai?'Z.ai · GLM Flash':'Резерв · Z.ai';
    $('saveZai').textContent=!zai&&!saved?'Подключить резерв':'Сохранить ключ';
    $('zaiBackup').checked=!!cfg.backup;$('zaiBackup').disabled=!saved||!!m.working;
    for(const [field,exists] of [['aiKey',hasKey],['zaiKey',saved]])$(field).placeholder=exists?'Сохранён · введите новый для замены':'Вставьте ключ';
    const tag=cfg.mode==='both'?'MiMo и Hy4':cfg.mode==='mimo'?'MiMo V2.6 Flash':'Hy4 Flash';
    const route=zai||cfg.usingZai?'Z.ai':tag+' через OpenCode'+(cfg.backup?' или при сбое в Z.ai':'');
    const setup=off||key&&!hasKey||zai&&!saved,both=cfg.mode==='both'&&!zai&&!cfg.usingZai;
    $('modeExplain').textContent=both?'Если обе модели дали одинаковый ответ, его можно подставить в пустое поле.':'Ответ одной модели можно подставить при заполнении всего теста.';
    let status=off?'ИИ выключен':setup?'Добавьте ключ '+(zai?'Z.ai':'OpenCode'):m.retry?'Пауза до '+m.retry+' мск':cfg.usingZai&&!zai?'OpenCode на паузе · работает резерв Z.ai':zai?'Выбрано · Z.ai':'Выбрано · '+tag;
    const lastTest=!setup&&!m.retry&&!!cfg.status&&!cfg.status.startsWith('Временный лимит')&&
      (!cfg.usingZai||zai||cfg.status.includes('Z.ai'));
    if(lastTest)status=cfg.status;
    const rejected=cfg.zaiRejected&&saved&&(zai||cfg.backup);
    if(rejected)status='Z.ai отклонил ключ'+(m.retry?' · повтор через OpenCode после '+m.retry+' мск':'');
    $('aiState').textContent=status;$('aiShort').textContent=status;
    $('aiLamp').className=off?'':rejected||m.retry||lastTest&&cfg.error||setup?'warnLight':lastTest&&cfg.status.includes('верно')?'connectedLight':'';
    $('checkAI').disabled=!!m.working||!!m.scanning||setup||!!(zai?cfg.zaiRetry:cfg.ocRetry);
    $('checkZai').disabled=!!m.working||!!m.scanning||!saved||!!cfg.zaiRetry;
    $('checkAI').textContent=m.working&&m.waitText?.includes('Подключение')?'Проверяем…':zai?'Проверить Z.ai':'Проверить OpenCode';
    $('prepare').disabled=setup;
    $('aiGuide').textContent='Проверка отправит по одному примеру без данных дневника. Две модели означают две попытки. Вопросы, собранные в один список, отправляются вместе.';
    for(const id of ['aiProvider','aiMode','saveKey','forgetKey','saveZai','forgetZai'])$(id).disabled=!!m.working;
    for(const id of ['oc','zai']){
      $(id+'Attempts').textContent=String(cfg[id+'Attempts']||0);
      $(id+'Pause').textContent=cfg[id+'Retry']?'Пауза до '+cfg[id+'Retry']+' мск':'';
    }
    for(const id of switches)$(id).checked=!!m.alerts?.[id];
    for(const id of times)if(document.activeElement!==$(id))$(id).value=m.alerts?.[id]||({remindAt:'16:00',quietFrom:'22:00',quietTo:'08:00'}[id]);
    show('remindWhen',!!m.alerts?.reminder);show('quietBox',!!m.alerts?.quiet);
    const safety='Уберите имена, ссылки и личные данные.';
    $('privacy').textContent=setup?'Для разбора подключите ИИ в настройках. Текст и снимок остаются на устройстве до запроса.':'В '+route+' уйдут текст, варианты и приложенный снимок. '+safety;
    $('batchPrivacy').textContent='Проверьте текст и снимите отметки с лишнего. '+(setup?'Сначала подключите ИИ в настройках.':'В '+route+' уйдут только выбранные условия и варианты ответа.');
    if(!$('batchReady').hidden)batchLabel();
    $('sourcePrivacy').textContent=setup?'Для разбора подключите ИИ. Пока открыто это окно, введённое условие и снимок сохранятся.':'В '+route+' уйдут предмет, условие и добавленные материалы. '+safety;
    updateSource();
    $('phoneSettings').setAttribute('aria-pressed',String($('settingsModal').open));
  }
  function receive(m){
    if(m.type==='update')showUpdate(m);
    if(m.type==='showUpdates'&&!document.querySelector('dialog[open]')){
      openSettings();$('autoUpdate').focus();$('updates').scrollIntoView({block:'center'});
    }
    if(m.type==='nearest')setDay(closest());
    if(m.type==='setupAI')openSettings('ai');
    if(m.type==='visibility'){document.body.classList.toggle('sleeping',!m.visible);videoGate();playMedia()}
    if(m.type==='memo'&&m.date===lastMemoDate){
      storedMemo=m.text||'';$('memoView').textContent=storedMemo||'Добавить';
      if($('memoPopup').open&&memoDate===m.date&&!$('memoEdit').value)$('memoEdit').value=storedMemo;
    }
    if(m.type==='openDate'&&/^\d{4}-\d\d-\d\d$/.test(m.date))setDay(m.date);
    if(m.type==='androidBack'){
      const d=document.activeElement?.closest('dialog[open]')||[...document.querySelectorAll('dialog[open]')].pop();
      if(d===$('schoolSetup')){shelf.back();return}
      if(d){d.close();return}
      if(page!=='agenda'||wholeList){view('agenda');return}
      if(expanded.size){expanded.clear();redraw();return}
      send('hide');
    }
  }
  function install(){
    $('aiKey').onkeydown=e=>{if(e.key==='Enter')$('saveKey').click()};
    $('settingsModal').addEventListener('close',()=>{$('aiKey').value=$('zaiKey').value='';$('phoneSettings').setAttribute('aria-pressed','false')});
    $('saveKey').onclick=()=>{
      const key=$('aiKey').value.trim();
      if(!/^[A-Za-z0-9._~-]{12,512}$/.test(key)){toast('Проверьте ключ OpenCode.');return}
      send('aiKey',{text:key});$('aiKey').value='';
    };
    $('forgetKey').onclick=()=>confirmAction('Удалить ключ?','Подключение по ключу OpenCode на этом устройстве отключится.','Удалить',()=>send('forgetKey'));
    $('zaiKey').onkeydown=e=>{if(e.key==='Enter')$('saveZai').click()};
    $('saveZai').onclick=()=>{
      const key=$('zaiKey').value.trim();
      if(!/^[A-Za-z0-9._~-]{12,512}$/.test(key)){toast('Проверьте ключ Z.ai.');return}
      const cfg=state.ai;
      const connectReserve=!cfg?.hasZaiKey&&(cfg?.provider==='free'||cfg?.provider==='key');
      send('zaiKey',{text:key,value:connectReserve});$('zaiKey').value='';
    };
    $('openZai').onclick=()=>send('openZai');
    $('zaiBackup').onchange=e=>send('zaiBackup',{value:e.target.checked});
    $('forgetZai').onclick=()=>confirmAction('Удалить ключ Z.ai?','Резерв и прямое подключение к Z.ai на этом устройстве отключатся.','Удалить',()=>send('forgetZai'));
    $('checkZai').onclick=()=>send('checkZai');
    $('checkAI').onclick=()=>send('checkAI');
    $('aiMode').onchange=e=>send('aiMode',{text:e.target.value});
    $('aiProvider').onchange=e=>{$('aiKey').value=$('zaiKey').value='';send('aiProvider',{text:e.target.value})};
    $('connectDiary').onclick=()=>{$('settingsModal').close();send('open')};
    $('toStudio').onclick=()=>{$('settingsModal').close();$('themes').showModal()};
    $('toAI').onclick=()=>openSettings('ai');
    $('autoUpdate').onchange=e=>send('autoUpdate',{value:e.target.checked});
    $('checkUpdate').onclick=()=>send('checkUpdate');
    $('installUpdate').onclick=()=>{
      if(!updateInfo)return;
      if(updateInfo.phase!=='ready'){send('installUpdate');return}
      const text=android?'Android может попросить подтверждение. Сохраните изменения перед установкой.':
        'Сохраните изменения. Next закроется и откроется снова после установки.';
      confirmAction('Установить Next '+updateInfo.latest+'?',text,'Установить',()=>send('installUpdate'));
    };
    window.cdzSafeToUpdate=()=>!timer.end&&!importing&&!document.querySelector('dialog[open]')&&
      page==='agenda'&&!state.openTab&&!state.split&&!state.working&&!state.scanning;
    $('prefs').onclick=$('phoneSettings').onclick=$('miniPrefs').onclick=()=>openSettings();
    $('phoneStyle').onclick=()=>$('themes').showModal();
    $('phoneScan').onclick=()=>send('open');
    $('testAlert').onclick=()=>send('testAlert');
    $('showWidget').onclick=()=>{send('widget');$('themes').close()};
    $('phoneCalendar').onclick=()=>{
      const section=$('monthCalendar');
      $('phoneMonth').append(section);$('calendarPopup').showModal();
    };
    $('calendarPopup').onclose=()=>$('rail').insertBefore($('monthCalendar'),$('rail').querySelector(':scope > .gap'));
    for(const id of [...switches,...times])$(id).onchange=e=>{
      if(times.includes(id)&&!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(e.target.value)){syncState(state);return}
      send('alerts',{id,text:e.target.value,value:e.target.checked})
    };
    for(const b of $all('[data-visual]'))b.onclick=()=>tabSelect(true,b.dataset.visual);
    for(const b of $all('[data-pref]'))b.onclick=()=>tabSelect(false,b.dataset.pref);
    for(const b of $all('#rail .sections button'))b.title=b.getAttribute('aria-label')||b.textContent.trim();
    $('collapse').onclick=()=>set('collapsed',!pref.collapsed);
    $('quickMode').onclick=()=>set('scheme',effective()==='light'?'dark':'light');
    for(const [id,p] of Object.entries(palettes)){
      const b=btn('','toneChoice',()=>{
        const mode=lights.includes(id)?'light':'dark';
        if(effective()!==mode)pref.scheme=mode;
        pref[mode]=id;paint();
      });
      b.dataset.themeChoice=id;const sample=el('span','paletteCard');
      sample.style.setProperty('--sw',p[1]);sample.style.setProperty('--sw2',p[2]);
      sample.append(el('span'),icon('check'));b.append(sample,el('span','',p[0]));$('paletteGrid').append(b);
    }
    for(const [id,p] of Object.entries(accents)){
      const b=iconButton(p[0],'check',()=>set('accent',id));
      b.className='swatch';b.dataset.accent=id;
      if(id!=='auto')b.style.setProperty('--sw',p[1]);
      if(id!=='auto')b.style.setProperty('--swlight',p[2]);
      $('swatches').append(b);
    }
    for(const [id,title] of Object.entries(backgrounds)){
      const b=btn('','wallButton',()=>selectWall(id));b.id='wall-'+id;b.dataset.wall=id;
      const chip=el('span','wallPicture');chip.append(icon(id==='personal'?'photo':'check'));
      b.append(chip,el('span','',title));$('wallChoices').append(b);
    }
    for(const [id,label] of Object.entries(modules)){
      const box=el('label','option'),input=el('input');input.type='checkbox';input.id='opt-'+id;
      input.setAttribute('role','switch');box.append(el('span','',label),input);$('widgetChoices').append(box);
      input.onchange=()=>{
        pref.widgets=Object.keys(modules).filter(k=>$('opt-'+k).checked);
        if(id==='timer'&&!input.checked)clearTimer();
        paint();
      };
    }
    for(const id of ['scheme','density','face','duration','material'])for(const b of $all('button[data-'+id+']')){
      b.onclick=()=>{
        if(id==='duration'){pref.duration=Number(b.dataset.duration);clearTimer();paint()}
        else set(id,b.dataset[id]);
      };
    }
    for(const [id,key] of [['frostToggle','frost'],['subjectColor','colors'],['playWall','play']])$(id).onchange=e=>set(key,e.target.checked);
    for(const id of ['alpha','blur','bend','shine','soft','tint','panX','panY'])$(id+'Range').oninput=e=>set(id,Number(e.target.value));
    $('applyWallLink').onclick=importWall;
    $('wallLink').onkeydown=e=>{if(e.key==='Enter')$('applyWallLink').click()};
    $('themes').addEventListener('close',()=>{importing?.abort();$('wallLink').value=''});
    $('uploadWall').onclick=()=>$('wallFile').click();
    $('wallFile').onchange=async e=>{
      const file=e.target.files[0];e.target.value='';if(!file)return;
      $('uploadWall').disabled=true;
      try{await setMedia(file,true)}catch(err){toast(['Error'].includes(err.name)?err.message:'Файл не удалось сохранить. Проверьте формат и свободное место.')}
      finally{$('uploadWall').disabled=false}
    };
    $('unloadWall').onclick=async()=>{
      try{await persistMedia('delete');clearMedia();if(pref.wall==='personal')pref.wall='default';paint()}
      catch{toast('Не удалось удалить копию файла.')}
    };
    $('resetLook').onclick=()=>confirmAction('Сбросить оформление?','Вернутся исходный вид, шрифт и расположение виджетов. Ваши задания и заметки сохранятся.','Сбросить',()=>{
      closeVideo();pref=verified(null);clearTimer();paint();send('font',{number:19});tabSelect(true,'tone')
    });
    $('timerStart').onclick=()=>{
      if(timer.end)timer={left:remain()};else timer={end:Date.now()+remain()*1000};
      put('timer',timer);if(android)send('focus',{end:timer.end||0});tick();
    };
    $('timerReset').onclick=clearTimer;
    $('memoWidget').onclick=()=>{memoDate=chosen;$('memoTitle').textContent='Заметка на '+formatDate(memoDate);$('memoEdit').value=storedMemo;$('memoPopup').showModal();$('memoEdit').focus()};
    $('memoSave').onclick=()=>{send('saveMemo',{date:memoDate,text:$('memoEdit').value.trim()});$('memoPopup').close()};
    $('memoClear').onclick=()=>{$('memoEdit').value='';$('memoEdit').focus()};
    darkSystem.addEventListener('change',()=>paint(false));narrow.addEventListener('change',()=>{if(live)widgets()});
    const observer=new IntersectionObserver(events=>{
      ytVisible=events[0].isIntersecting&&events[0].intersectionRatio>=.5;
      if(!ytVisible)$('youtubeSlot').replaceChildren();else videoGate();
    },{threshold:[0,.5,1]});
    observer.observe($('youtubeSlot'));
    new MutationObserver(videoGate).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
    document.addEventListener('visibilitychange',()=>{playMedia();videoGate();tick()});
    $('closeYouTube').onclick=$('disableVideo').onclick=closeVideo;
    $('applyVideo').onclick=()=>{
      const id=parseVideo($('ytLink').value);
      if(!id){$('ytMessage').textContent='Вставьте полную ссылку YouTube или youtu.be на один ролик.';return}
      pref.yt=id;$('ytLink').value='https://youtu.be/'+id;$('youtubeSlot').replaceChildren();
      $('ytMessage').textContent='Плеер появится над заданиями. Воспроизведение запускается вручную.';
      $('themes').close();paint();view('agenda');videoGate();$('youtubePanel').scrollIntoView({block:'nearest'});
    };
    if(pref.yt)$('ytLink').value='https://youtu.be/'+pref.yt;
    if(android){
      $('aiProvider').querySelector('[value=free]').remove();show('startupRow',false);
      $('hide').textContent='Свернуть';$('desktopAdvice').textContent='Данные хранятся на телефоне. Обновление выполняется при открытии и пока приложение активно.';
      $('widgetTip').textContent='Добавьте виджет «Next» на главный экран Android. Он показывает сохранённые задания.';$('showWidget').lastChild.textContent='Добавить виджет';
      $('alertInfo').textContent='Разрешите уведомления в Android. Напоминания используют последний сохранённый список.';
      $('hourlyInfo').textContent='Проверять дневник при открытии и каждый час, пока приложение активно.';
      $('saveText').textContent='Сохранить на устройстве';
      $('sourceBody').placeholder='Условие задания или фрагмент текста';
      document.querySelector('.tip').textContent='Выберите снимок только с заданием.';
    }
    setInterval(tick,1000);paint(false,false);
    persistMedia('get').then(b=>setMedia(b,false)).catch(()=>{if(pref.wall==='personal')toast('Выберите файл фона ещё раз.')});
  }
  return {install,syncWork,syncState,widgets,receive,parseVideo,wallpaperURL,openSettings,setMedia};
})();
