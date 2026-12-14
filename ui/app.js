'use strict';
const $=id=>document.getElementById(id);
const show=(id,on)=>{$(id).hidden=!on};
const el=(tag,cls='',content='')=>{const e=document.createElement(tag);e.className=cls;e.textContent=content;return e};
function icon(name){
  const uri='http://www.w3.org/2000/svg',svg=document.createElementNS(uri,'svg'),use=document.createElementNS(uri,'use');
  use.setAttribute('href','#'+name);svg.classList.add('glyph');svg.append(use);return svg;
}
function btn(label,cls,fn){const e=el('button',cls,label);e.onclick=fn;return e}
const api=window.cdzBridge||window.chrome?.webview;
// This also works on older WebViews that block method=dialog under form-action 'none'.
$('confirm').querySelector('form').addEventListener('submit',e=>{
  e.preventDefault();$('confirm').close(e.submitter?.value==='ok'?'ok':'cancel');
});
let preferManual=false;
const send=(action,data={})=>api?.postMessage({action,...data});
let state={ready:false,items:[],drafts:[]},mode='text',options=[],stamp='',image='',current='',toastTimer;
const fmt=(date,opts)=>new Intl.DateTimeFormat('ru-RU',{...opts,timeZone:'Europe/Moscow'}).format(date);
const iso=offset=>new Date(Date.now()+10800000+offset*86400000).toISOString().slice(0,10);
const upper=s=>s[0].toUpperCase()+s.slice(1);
function toast(message){
  const dialog=[...document.querySelectorAll('dialog[open]')].pop(),holder=dialog||document.body;
  if($('toast').parentElement!==holder)holder.append($('toast'));
  $('toast').textContent=message;show('toast',true);clearTimeout(toastTimer);toastTimer=setTimeout(()=>show('toast',false),5400)}
function confirmAction(title,text,label,fn){
  const d=$('confirm');$('confirmHeading').textContent=title;$('questionText').textContent=text;$('yes').textContent=label;
  d.returnValue='cancel';d.onclose=()=>{if(d.returnValue==='ok')fn()};d.showModal();
}
const errors={auth:'Проверьте ключ и доступ к модели в настройках OpenCode.',limit:'Лимит бесплатных запросов исчерпан.',price:'Бесплатность модели не подтверждена. Запрос остановлен.',unavailable:'Сервис временно недоступен.',timeout:'Модель не успела ответить.',cancelled:'Остановлено.',missing:'Не найден OpenCode.',unclear:'Не хватает данных для ответа.',invalid:'Ответ или файл не удалось прочитать.'};
function result(){
  const d=state.drafts.find(x=>x.key===current),target=$('results');target.replaceChildren();
  const group=d?.group?state.drafts.filter(x=>x.group===d.group):[];
  show('batchSummary',group.length>0);
  if(group.length){
    const choices=el('div','nums');
    for(const entry of group){
      const b=btn(String(entry.number),entry.agreed?'agree':entry.pending?'':'differ',()=>send('draft',{id:entry.key}));
      b.title=entry.label;b.setAttribute('aria-pressed',String(d.key===entry.key));choices.append(b);
    }
    $('batchSummary').replaceChildren(el('small','', 'Совпало ответов — '+group.filter(x=>x.agreed).length+' из '+group.length),choices);
    const fillable=group.filter(x=>x.canFind&&x.agreed&&!x.pending&&state.ai?.mode==='both'&&state.ai?.provider!=='disabled');
    if(fillable.length&&!state.working)$('batchSummary').append(btn('Проверить перед заполнением','outline',()=>previewFill(d.group,fillable)));
  }
  if(!d)return;
  const card=el('article','answer'),hasError=d.answers.some(x=>x.error);
  const solo=d.answers.length===1&&!hasError&&!d.pending;
  const title=d.agreed?'Ответы совпали':state.working&&d.answers.length<2?'Получаем ответы':d.pending?'Ожидает повтора':hasError?'Проверка не завершена':solo?'Ответ одной модели':'Ответы различаются';
  card.append(el('div','head '+(d.agreed?'success':'warn'),title));
  if(d.agreed)card.append(el('p','', 'Сверьте объяснения перед отправкой. Обе модели могут ошибиться.'));
  if(d.pending&&state.retry)card.append(el('p','',state.hourly?'Повтор не раньше '+state.retry+' мск, пока программа открыта.':'Автоповтор отключён. Вопрос сохранён.'));
  for(const a of d.answers){
    const r=el('div','row');r.append(el('small','',a.model==='mimo-v2.6-flash-free'?'MiMo V2.6 Flash':'Hy4 Flash'));
    if(a.error)r.append(el('span','warn',errors[a.error]||'Нет ответа.'));
    else {
      const sol=mode==='text'?a.answer:a.answer.split(',').map(n=>'Вариант '+n+' — '+options[Number(n)-1]).join(' · ');
      r.append(el('strong','',sol),el('p','',a.why));
    }
    card.append(r);
  }
  const ops=el('div','tools');
  if(d.agreed){
    ops.append(btn('Копировать ответ','outline',()=>copy(d.agreed)));
    if(d.canFill&&!state.working)ops.append(btn('Подставить','primary',()=>confirmAction('Подставить ответ?','Изменится поле текущего вопроса. Сайт может сразу сохранить выбор. Кнопки проверки и отправки приложение не нажимает.','Подставить',()=>send('fill',{id:d.key}))));
  }
  if(!d.canFill&&d.canFind&&!state.working)ops.append(btn('Открыть № '+d.number,'outline',()=>send('find',{id:d.key})));
  if((hasError||d.pending)&&!state.working)ops.append(btn('Повторить сейчас','outline',()=>send('retry',{id:d.key})));
  if(solo)ops.append(btn('Копировать ответ','outline',()=>copy(d.answers[0].answer)));
  if(!hasError&&!d.agreed&&!d.pending)card.append(el('p','', 'Выберите ответ самостоятельно. Автозаполнение отключено.'));
  card.append(ops);target.append(card);
}
function history(){
  const root=$('drafts');root.replaceChildren();
  if(!state.drafts.length)root.append(el('p','','Здесь появятся вопросы с ответами и те, которые ждут свободного лимита.'));
  for(const d of state.drafts){
    const div=el('div','draft'),button=btn(d.label,'',()=>{$('historyModal').close();send('draft',{id:d.key})});
    button.append(el('small','',d.created+' · '+(d.agreed?'Совпали':d.pending?'В очереди':'Проверить')));
    const remove=btn('','square',()=>confirmAction('Удалить вопрос?', 'С устройства будут удалены условие, вложение и ответы на этот вопрос.','Удалить',()=>send('remove',{id:d.key})));
    remove.disabled=state.working;remove.append(icon('x'));remove.title='Удалить вопрос';div.append(button,remove);root.append(div);
  }
}
function updateButtons(){
  $('solve').disabled=!state.ready||state.working||(!$('body').value.trim()&&!image)||!!current;
  $('solve').textContent=state.working?state.waitText:current?'Вопрос в истории':needsConnection()?'Подключить ИИ':state.retry?'Поставить в очередь':state.ai?.mode==='both'?'Решить и сверить':'Решить';
  show('cancel',state.working);$('body').disabled=state.working;
  for(const id of ['clear','read','collect','removePic','attach','historyBtn'])$(id).disabled=state.working;
  $('copyQuestion').disabled=!$('body').value.trim();
}
function render(){
  document.body.classList.toggle('split',!!state.split);show('mini',state.split);
  const phone=!!window.cdzBridge,exam=phone?!!state.examPage:state.split&&state.host==='uchebnik.mos.ru';
  const inline=phone&&exam&&!state.openTab;
  show('tabs',state.split||phone&&(state.openTab||inline)&&!$('workspace').hidden);show('backBtn',state.split);show('instructions',state.split);
  show('inDiary',!inline);show('inTest',state.openTab||inline);show('closeTest',state.inTest);show('read',exam);
  $('inTest').textContent=phone?'К тесту':'Задание';
  show('collect',!$('read').hidden);
  $('inTest').setAttribute('aria-pressed',String(state.inTest));$('inDiary').setAttribute('aria-pressed',String(!state.inTest));
  $('host').textContent=state.host;
  $('diary').disabled=!state.ready;$('startup').checked=state.autoStart;$('hourly').checked=state.hourly;
  const sel=state.items.find(i=>i.id===state.selected);
  if(!state.split)preferManual=false;
  const login=state.split&&!state.connected&&state.host!=='uchebnik.mos.ru'&&!preferManual&&!current&&!state.working;
  show('loginGuide',login);show('panel',!login);show('modelNote',!login);show('instructions',state.split&&!login);
  $('workspace').querySelector('.top').hidden=login;
  $('checkLogin').disabled=state.scanning;$('checkLogin').textContent=state.scanning?'Проверяем…':'Проверить дневник';
  $('instructions').textContent=state.host==='uchebnik.mos.ru'?'Откройте нужный вопрос, затем проверьте, что условие прочитано полностью.':sel?'Найдите «'+sel.title+'» и нажмите «Перейти». Проверьте таймер и число попыток перед началом.':!state.connected?'Войдите на странице МЭШ справа. Вернитесь к списку и нажмите «Обновить», если он не обновится сам.':'Выберите материал в дневнике. Можно вернуться к списку, не закрывая задание.';
  $('nh').textContent=state.drafts.length||'';
  const count=state.drafts.filter(d=>d.pending).length;
  $('modelNote').textContent=state.retry?'Лимит или сбой OpenCode. В очереди — '+count+'. '+(state.hourly?'Следующая попытка после '+state.retry+' мск.':'Автоповтор выключен.'):'Только бесплатные модели. Ответы в МЭШ отправляете вы.';
  dashboard();history();updateButtons();result();
}
function showImage(container,data,description){
  const frame=$(container);
  frame.querySelector('img')?.remove();
  if(data){
    const img=new Image();img.alt=description;img.src=data;frame.prepend(img);
  }
  show(container,!!data);
}
function setQuestion(q={},draft=''){
  $('body').value=q.body||'';mode=q.mode||'text';options=q.options||[];stamp=q.stamp||'';image=q.image||'';current=draft;
  $('options').replaceChildren(...options.map(v=>el('li','',v)));show('options',!!options.length);
  showImage('picture',image,'Вложение к вопросу');
  updateButtons();result();
}
async function copy(value,notify=true){
  try{if(api?.copy)await api.copy(value);else await navigator.clipboard.writeText(value);if(notify)toast('Скопировано');return true;}
  catch{if(notify)toast('Не удалось скопировать. Выделите текст вручную.');return false;}
}
async function attach(file,forNote=false){
  if(!file||state.working)return;
  try{
    if(!['image/png','image/webp','image/jpeg'].includes(file.type)||file.size>15000000)throw Error();
    const pic=await createImageBitmap(file);
    const c=document.createElement('canvas'),ctx=c.getContext('2d');let scale=Math.min(1,1800/Math.max(pic.width,pic.height));
    let data='';
    for(let i=0;i<5;i++){
      c.width=Math.floor(pic.width*scale);c.height=Math.floor(pic.height*scale);
      ctx.drawImage(pic,0,0,c.width,c.height);data=c.toDataURL('image/png');if(data.length<3300000)break;scale*=.8;
    }
    pic.close();
    if(data.length>=3300000||data==='data:,')throw Error();
    if(forNote)setPhoto(data);else setQuestion({body:$('body').value,options,mode,image:data});
  }catch{toast('Нужен небольшой снимок в формате PNG, JPEG или WebP.')}
}
window.addEventListener('paste',e=>{
  const imageFile=[...e.clipboardData.files].find(f=>f.type.startsWith('image/'));
  if(imageFile&&($('sourceModal').open||(!$('workspace').hidden&&!document.querySelector('dialog[open]')))){e.preventDefault();attach(imageFile,$('sourceModal').open);}
});
$('body').oninput=()=>{current='';stamp='';result();updateButtons()};
$('attach').onclick=()=>$('file').click();$('file').onchange=e=>{attach(e.target.files[0]);e.target.value=''};
$('removePic').onclick=()=>setQuestion({body:$('body').value,options,mode});
$('copyQuestion').onclick=()=>copy([$('body').value,...options.map((v,i)=>(i+1)+'. '+v)].join('\n'));
$('clear').onclick=()=>setQuestion();
$('solve').onclick=()=>send('solve',{question:{body:$('body').value,options,mode,image,stamp}});
$('historyBtn').onclick=()=>{history();$('historyModal').showModal()};
$('collect').onclick=()=>confirmAction('Собрать вопросы?','Программа пройдёт по доступным номерам в открытом тесте. Таймер не останавливается. Ответы не изменятся. Перед обращением к моделям вы увидите список.','Собрать',()=>send('collect'));
function previewBatch(m){
  const root=$('questions');root.replaceChildren();
  const skip=Array.from({length:m.total},(_,i)=>i+1).filter(n=>!m.questions.some(q=>q.number===n));
  $('batchCount').textContent='Прочитано '+m.questions.length+' из '+m.total+'. '+(skip.length?'Проверьте отдельно № '+skip.join(', ')+'.':'');
  for(const q of m.questions){
    const row=el('label'),check=el('input');check.type='checkbox';check.value=String(q.number);check.checked=true;
    row.append(check,el('span','',[q.body,...q.options.map((s,i)=>(i+1)+'. '+s)].join('\n')));root.append(row);
  }
  const clip=$('copyBatch'),label=clip.querySelector('span');
  root.onchange=()=>{
    clip.disabled=$('sendBatch').disabled=!root.querySelector('input:checked');
    label.textContent='Скопировать выбранные';
  };
  root.onchange();
  clip.onclick=async()=>{
    const text=[...root.querySelectorAll('input:checked')].map(e=>e.nextElementSibling.textContent).join('\n\n');
    if(!text)return;
    const ok=await copy(text,false);
    label.textContent=ok?'Вопросы скопированы':'Выделите текст и нажмите Ctrl + C';
  };
  $('sendBatch').textContent=needsConnection()?'Подключить ИИ':state.retry?'Поставить в очередь':state.ai?.mode==='both'?'Решить и сверить':'Решить';
  $('batchModal').showModal();
}
function previewFill(key,group){
  const root=$('agreedQuestions');root.replaceChildren();
  for(const d of group){
    const row=el('label'),box=el('input'),body=el('span');
    box.type='checkbox';box.value=String(d.number);box.checked=true;
    body.append(el('small','',d.label),el('strong','',d.displayAnswer));
    row.append(box,body);root.append(row);
  }
  const fill=$('fillSelected');
  root.onchange=()=>{fill.disabled=!root.querySelector('input:checked')};
  fill.disabled=false;
  fill.onclick=()=>{
    const numbers=[...root.querySelectorAll('input:checked')].map(b=>Number(b.value));
    $('fillModal').close();send('fillBatch',{id:key,numbers});
  };
  $('fillModal').showModal();
}
$('sendBatch').onclick=()=>{
  if(needsConnection()){studio.openSettings('ai');return}
  const numbers=[...$('questions').querySelectorAll('input:checked')].map(e=>Number(e.value));
  $('batchModal').close();send('batch',{numbers});
};
$('prefs').onclick=()=>$('settingsModal').showModal();
$('showManual').onclick=()=>{preferManual=true;render();$('body').focus()};
$('checkLogin').onclick=()=>send('scan');
$('hide').onclick=()=>{$('settingsModal').close();send('hide')};
$('closeTest').onclick=()=>confirmAction('Закрыть задание?','Если тест уже идёт, несохранённые ответы могут потеряться.','Закрыть',()=>send('closeTest'));
for(const [id,action] of Object.entries({scan:'scan',diary:'open',backBtn:'list',read:'read',cancel:'cancel'}))$(id).onclick=()=>send(action);
$('inDiary').onclick=()=>send('tab',{value:false});$('inTest').onclick=()=>send('tab',{value:true});
for(const id of ['hourly','startup','prepare'])$(id).onchange=e=>send(id,{value:e.target.checked});
for(const b of document.querySelectorAll('[data-dismiss]'))b.onclick=()=>b.closest('dialog').close();

function receive(e){
  const m=e.data;
  if(m.type==='transfer')transfer.reply(m);
  if(m.type==='toast')toast(m.content);
  if(m.type==='question'){setQuestion(m.question,m.draft);if(!state.split)view('workspace')}
  if(m.type==='preview')previewBatch(m);
  if(m.type==='work')updateWork(m);
  if(m.type==='diagram'){
    const box=$('diagram-'+m.id);
    if(box&&box.parentElement.open&&m.diagram.startsWith('data:image/png;base64,')){
      const img=new Image();img.alt='Рисунок к заданию из учебника';img.src=m.diagram;
      box.replaceChildren(img);
    }
  }
  if(m.type==='added'){
    $('addModal').close();$('addForm').reset();expanded.add(m.id);setDay(m.date);
  }
  if(m.type==='document'&&$('sourceModal').open&&activeSource===m.id){
    $('sourceBody').value=m.content;updateSource();
    if(m.images)toast("В документе есть рисунки. Если они важны, приложите снимок.");
  }
  if(m.type==='state'){
    if(m.lastDraft!==state.lastDraft&&m.lastDraft)current=m.lastDraft;
    if(current&&!m.drafts.some(d=>d.key===current))current='';
    state=m;studio.syncState(m);render();
  }
  studio.receive(m);
}
