'use strict';
const transfer=(()=>{
  // Each exported file has a fresh random AES key. Neither the key nor the IV is reused.
  const signature='CDZ3.',encoder=new TextEncoder(),limit=2500000;
  let outgoing=[],incoming=[],cipher='',epoch=0;
  const status=text=>{$('moveStatus').textContent=text};
  function bytes64(bytes){
    let binary='';
    for(let i=0;i<bytes.length;i+=16000)binary+=String.fromCharCode(...bytes.subarray(i,i+16000));
    return btoa(binary);
  }
  async function seal(rows){
    const iv=crypto.getRandomValues(new Uint8Array(12)),raw=crypto.getRandomValues(new Uint8Array(16));
    const key=await crypto.subtle.importKey('raw',raw,'AES-GCM',false,['encrypt']);
    const bytes=encoder.encode(JSON.stringify({version:1,rows}));
    if(bytes.length>1750000)throw Error('size');
    const blob=await crypto.subtle.encrypt({name:'AES-GCM',iv,additionalData:encoder.encode(signature)},key,bytes);
    const code=[...raw].map(x=>x.toString(16).padStart(2,'0')).join('').match(/.{4}/g).join('-');
    raw.fill(0);
    return {code,file:signature+bytes64(iv)+'.'+bytes64(new Uint8Array(blob))};
  }
  async function unseal(file,keyText){
    const digits=keyText.replace(/[-\s]/g,'');
    if(!/^[a-f0-9]{32}$/i.test(digits)||file.length>limit||!/^CDZ3\.[A-Za-z0-9+/]{16}\.[A-Za-z0-9+/]+={0,2}$/.test(file))throw Error();
    const [,iv,data]=file.split('.');
    const decode=s=>Uint8Array.from(atob(s),x=>x.charCodeAt(0));
    const raw=Uint8Array.from(digits.match(/../g),x=>parseInt(x,16));
    const key=await crypto.subtle.importKey('raw',raw,'AES-GCM',false,['decrypt']);raw.fill(0);
    const text=await crypto.subtle.decrypt({name:'AES-GCM',iv:decode(iv),additionalData:encoder.encode(signature)},key,decode(data));
    const pack=JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(text));
    if(pack.version!==1||!Array.isArray(pack.rows)||!pack.rows.length||pack.rows.length>75)throw Error();
    return pack.rows.map(fields);
  }
  function fields(row){
    const result={};
    for(const [name,max] of Object.entries({subject:100,due:10,task:6000,answer:18000,extra:9000,why:9000,mark:12})){
      const value=row[name]??'';
      if(typeof value!=='string'||value.length>max||/[\0\u202A-\u202E\u2066-\u2069]/.test(value))throw Error();
      result[name]=value.trim();
    }
    const {due,subject,task,answer,mark}=result;
    if(!/^\d{4}-\d\d-\d\d$/.test(due)||!subject||!task||!answer||!['','subject','predicate'].includes(mark)||new Date(due+'T12:00Z').toISOString().slice(0,10)!==due)throw Error();
    return result;
  }
  const eligible=n=>!!n.answer&&!n.hasPhoto&&!n.picture&&![n.subject,n.task,n.answer,n.why,n.extra].some(x=>/https?:\/\/|@\w|(?:пароль|токен|фамилия|логин|ученик|пользователя)\s*[:=]/i.test(x||''));
  const selected=(name,rows)=>[...$(name).querySelectorAll('input:checked')].map(i=>fields(rows[Number(i.value)]));
  function listing(name,rows,button,all=false){
    const box=$(name);box.replaceChildren();
    function counts(){
      const count=box.querySelectorAll('input:checked').length;
      $(button).disabled=!count||count>75;
      if(count>75)status('За один раз можно перенести до 75 записей.');
      else status('');
    }
    rows.forEach((row,i)=>{
      const label=el('label'),check=el('input');check.type='checkbox';check.value=String(i);
      check.checked=all||row.due===chosen;
      const column=el('span');column.append(el('strong','',row.subject+' · '+formatDate(row.due)),el('small','',row.task));
      label.append(check,column);box.append(label);
    });
    box.onchange=counts;counts();
  }
  function clearIncoming(){
    incoming=[];show('importPack',false);$('movePreview').replaceChildren();status('');
  }
  function tab(write){
    show('moveExport',write);show('moveImport',!write);
    $('moveOut').setAttribute('aria-pressed',String(write));$('moveIn').setAttribute('aria-pressed',String(!write));
    status(write&&!outgoing.length?'Готовых записей для переноса пока нет.':'');
  }
  function open(){
    reset();
    $('settingsModal').close();
    outgoing=work.notes.filter(eligible);
    listing('moveList',outgoing,'makePack');tab(!window.cdzBridge);
    $('moveNotes').showModal();
  }
  function reset(){
    epoch++;outgoing=[];incoming=[];cipher='';
    $('moveList').replaceChildren();$('movePreview').replaceChildren();
    $('moveCode').value='';$('moveFile').value='';$('moveSecret').textContent='';
    $('choosePack').querySelector('span').textContent='Выбрать файл .cdz';
    show('secretPanel',false);show('importPack',false);$('decryptPack').disabled=false;
    $('makePack').disabled=false;status('');
  }
  function install(){
    $('moveOpen').onclick=open;
    $('moveOut').onclick=()=>tab(true);$('moveIn').onclick=()=>tab(false);
    $('moveNotes').onclose=()=>{if(!$('moveNotes').open)reset()};
    $('makePack').onclick=async()=>{
      const key=epoch;$('makePack').disabled=true;
      try{
        const rows=selected('moveList',outgoing);
        if(!rows.length||rows.length>75)throw Error('size');
        const encrypted=await seal(rows);if(key!==epoch)return;
        $('moveSecret').textContent=encrypted.code;show('secretPanel',false);
        send('savePackage',{text:encrypted.file,number:key});
      }catch{status('Файл не подготовлен. Попробуйте выбрать меньше записей.');$('makePack').disabled=false}
    };
    $('copySecret').onclick=()=>copy($('moveSecret').textContent);
    $('choosePack').onclick=()=>$('moveFile').click();
    $('moveCode').oninput=clearIncoming;
    $('moveFile').onchange=async e=>{
      const key=epoch,file=e.target.files[0];e.target.value='';if(!file)return;
      clearIncoming();cipher='';
      $('choosePack').querySelector('span').textContent='Выбрать файл .cdz';
      if(file.size>limit||!file.name.toLowerCase().endsWith('.cdz')){status('Выберите файл .cdz до 2,5 МБ.');return}
      try{
        const raw=await file.text();if(key!==epoch)return;
        if(!raw.startsWith(signature))throw Error();
        cipher=raw;$('choosePack').querySelector('span').textContent='Файл выбран · заменить';
        $('moveCode').focus();
      }catch{status('Файл не удалось прочитать. Откройте файл с записями Next.')}
    };
    $('decryptPack').onclick=async()=>{
      clearIncoming();if(!cipher){status('Сначала выберите файл .cdz.');return}
      const key=epoch;$('decryptPack').disabled=true;
      try{
        const rows=await unseal(cipher,$('moveCode').value);if(key!==epoch)return;
        incoming=rows.filter(eligible);
        if(!incoming.length){status('В файле нет записей для переноса.');return}
        listing('movePreview',incoming,'importPack',true);show('importPack',true);
      }catch{status('Проверьте код. Он должен подходить именно к этому файлу.')}
      finally{$('decryptPack').disabled=false}
    };
    $('importPack').onclick=()=>{
      if(state.working||state.scanning){status('Дождитесь окончания проверки.');return}
      const rows=selected('movePreview',incoming);
      if(!rows.length)return;
      $('importPack').disabled=true;send('loadPackage',{rows,number:epoch});
    };
  }
  function reply(m){
    if(m.number!==epoch||!$('moveNotes').open)return;
    $('makePack').disabled=false;$('importPack').disabled=false;
    if(m.saved){
      $('makePack').disabled=true;
      for(const check of $('moveList').querySelectorAll('input'))check.disabled=true;
      show('secretPanel',true);$('secretPanel').scrollIntoView({block:'nearest'});
      status('Файл сохранён. Код показывается до закрытия окна.');
    }else if(m.added){
      $('moveNotes').close();setDay(m.date);toast('Добавлено записей — '+m.added+'.');
    }else{status(m.message||'Записи уже есть на этом устройстве.')}
  }
  return {install,reply,seal,unseal};
})();
