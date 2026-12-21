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
const canCheckTwice=()=>state.ai?.mode==='both'&&!state.ai?.usingZai&&state.ai?.provider!=='zai'&&!needsConnection();
const modelTitle=id=>({'google/gemma-4-26b-a4b-it:free':'GrexLabs · Gemma 26B','google/gemma-4-31b-it:free':'GrexLabs','mimo-v2.6-flash-free':'MiMo V2.6 Flash','hy4-flash-free':'Hy4 Flash','glm-4.7-flash':'Z.ai · GLM-4.7-Flash','glm-4.6v-flash':'Z.ai · GLM-4.6V-Flash','saved-choice':'Из истории','chat-review':'ChatGPT'}[id]||'Модель');
const errors={guestDenied:'Сервис отклонил бесплатный запрос.',busy:'Сервис перегружен (503).',auth:'Проверьте ключ и доступ к модели в настройках ИИ.',limit:'Лимит бесплатных запросов исчерпан.',price:'Бесплатность модели не подтверждена. Запрос остановлен.',unavailable:'Сервис временно недоступен.',timeout:'Модель не успела ответить.',cancelled:'Остановлено.',missing:'Не найден OpenCode.',unclear:'Не хватает данных для ответа.',invalid:'Ответ или файл не удалось прочитать.'};
const sameGroup=id=>id?state.drafts.filter(x=>x.group===id).sort((a,b)=>a.number-b.number):[];
const completeCount=rows=>'Ответы Next · '+rows.filter(r=>r.displayAnswer).length+' из '+rows.length;
const reviewStatus=r=>r.agreed?'Ответы совпали':r.pending?'В очереди':r.displayAnswer?'Ответ для проверки':r.answers.length===2&&!r.answers.some(a=>a.error)?'Модели не согласны':'Нужна проверка';
function reviewList(id){
  const rows=sameGroup(id),box=$('reviewModal'),body=$('reviewAnswers');
  if(!rows.length||state.working)return;
  $('reviewCount').textContent=completeCount(rows)+'. Нажмите на строку, чтобы посмотреть объяснение.';
  body.replaceChildren();
  for(const row of rows){
    const b=btn('','',()=>{
      if(state.working||!state.drafts.some(x=>x.key===row.key&&x.group===id))return;
      box.close();send('draft',{id:row.key});
    });
    const text=el('span','',row.displayAnswer||reviewStatus(row));
    if(row.displayAnswer)text.append(el('small','',row.agreed?'Ответы совпали':modelTitle(row.answers[0].model)));
    b.append(el('span','qnum','№ '+row.number),text,icon('arrow'));
    body.append(b);
  }
  const ready=rows.filter(r=>r.displayAnswer);
  $('copyReview').disabled=!ready.length;
  $('copyReview').onclick=()=>copy(ready.map(r=>'№ '+r.number+' — '+r.displayAnswer).join('\n'));
  box.showModal();box.scrollTop=0;
}
function result(){
  const d=state.drafts.find(x=>x.key===current),target=$('results');target.replaceChildren();
  const group=sameGroup(d?.group);
  const last=!current&&!state.examPage&&!state.split&&!state.working&&!image&&!$('body').value.trim()?sameGroup(state.drafts[0]?.group):[];
  show('lastReview',last.length>1&&last.some(entry=>entry.displayAnswer));
  if(!$('lastReview').hidden){
    $('lastReviewLabel').textContent=completeCount(last)+' · '+last[0].created;
    $('lastReview').onclick=()=>reviewList(last[0].group);
  }
  show('batchSummary',group.length>0);
  if(!group.length)$('batchSummary').replaceChildren();
  if(group.length){
    const choices=el('div','nums');
    for(const entry of group){
      const b=btn(String(entry.number),entry.agreed?'agree':entry.displayAnswer||entry.pending?'':'differ',()=>send('draft',{id:entry.key}));
      b.setAttribute('aria-label','Вопрос '+entry.number+'. '+reviewStatus(entry));
      b.title=entry.label;b.setAttribute('aria-pressed',String(d.key===entry.key));choices.append(b);
    }
    const line=el('div','reviewLine'),matched=group.filter(x=>x.agreed).length;
    line.append(el('small','',completeCount(group)+(matched?' · Совпало '+matched:'')));
    if(!state.working&&group.length>1)line.append(btn('Все ответы','plain',()=>reviewList(d.group)));
    $('batchSummary').replaceChildren(line,choices);
    const fillable=group.filter(x=>x.canFind&&x.displayAnswer&&!x.pending);
    if(fillable.length&&!state.working)$('batchSummary').append(btn('Заполнить тест · '+fillable.length,'outline',()=>previewFill(d.group,fillable)));
  }
  const exam=!$('read').hidden,compact=!!d||exam;
  const editor=$('editor');
  if(editor.dataset.key!==(d?.key||String(exam))){
    editor.dataset.key=d?.key||String(exam);
    editor.open=!compact||(!d&&!!($('body').value||image));
  }
  editor.querySelector('summary').textContent=d?'Условие и варианты':exam?'Один вопрос или снимок':'Ввести вопрос';
  show('editor',!$('panel').hidden);
  show('instructions',state.split&&!exam&&!d&&$('loginGuide').hidden);
  show('modelNote',!compact&&$('loginGuide').hidden);
  show('solve',!d&&!state.working);
  show('jobStatus',state.working);
  $('jobStatus').textContent=state.waitText||'Идёт разбор…';
  $('collect').textContent=d?'Собрать тест заново':'Разобрать тест';
  $('collect').className=d?'plain':'primary';
  $('collect').hidden=!exam||state.working||!$('batchReady').hidden;
  if(!$('batchReady').hidden)batchLabel();
  if(!d)return;
  const card=el('article','answer sheet'),hasError=d.answers.some(x=>x.error);
  const solo=d.answers.length===1&&!hasError&&!d.pending;
  const denied=d.answers.find(a=>a.error==='auth');
  const service=denied?.model?.startsWith('glm-')?'Z.ai':'OpenCode';
  const title=denied?service+' отклонил ключ':d.agreed?'Ответы совпали':d.pending&&state.working?'Получаем ответы':d.pending?'Ожидает повтора':hasError?'Проверка не завершена':solo?d.answers[0].model==='chat-review'?'Разбор из чата':'Ответ одной модели':'Ответы различаются';
  card.append(el('div','head '+(d.agreed?'success':solo?'':'warn'),title));
  if(denied)card.append(el('p','',service==='Z.ai'?'Замените ключ Z.ai в настройках ИИ и проверьте подключение.':'Проверьте ключ OpenCode в настройках ИИ.'));
  if(state.focusReview&&$('body').value){
    const lines=$('body').value.trim().split('\n').filter(t=>!/^задание\s+\d+$|^выберите (один|несколько)/i.test(t));
    card.append(el('p','prompt',lines.join('\n')||$('body').value));
  }
  if(d.displayAnswer)card.append(el('strong','reviewAnswer',d.displayAnswer));
  const guestWaiting=d.group&&state.guestGroup===d.group&&!d.displayAnswer;
  if(guestWaiting)card.append(el('p','',state.guestRetry?'Повтор GrexLabs после '+state.guestRetry+' мск, пока открыт тест.':'Ожидаем повтор GrexLabs.'));
  else if(d.pending&&state.retry)card.append(el('p','',state.hourly?'Повтор не раньше '+state.retry+' мск, пока программа открыта.':'Автоповтор отключён. Вопрос сохранён.'));
  for(const a of d.answers){
    if(a.error==='auth'||!a.model?.startsWith('google/gemma-')&&d.pending&&state.retry&&['limit','timeout','unavailable'].includes(a.error))continue;
    const r=el('div','row');r.append(el('small','',modelTitle(a.model)));
    if(a.error)r.append(el('span','warn',errors[a.error]||'Нет ответа.'));
    else {
      const sol=mode==='text'?a.answer:a.answer.split(',').map(n=>'Вариант '+n+' — '+options[Number(n)-1]).join(' · ');
      if(!d.displayAnswer)r.append(el('strong','',sol));
      r.append(el('p','',a.why));
    }
    card.append(r);
  }
  const ops=el('div','tools');
  if(d.agreed){
    ops.append(btn('Копировать ответ','outline',()=>copy(d.agreed)));
    if(d.canFill&&!state.working)ops.append(btn('Ответить','primary',()=>confirmAction('Отправить ответ в МЭШ?','Next выберет этот ответ и нажмёт «Ответить». Изменить его после этого может быть нельзя.','Ответить',()=>send('fill',{id:d.key}))));
  }
  if(!state.focusReview&&!d.canFill&&d.canFind&&!state.working)ops.append(btn('Открыть № '+d.number,'outline',()=>send('find',{id:d.key})));
  if(guestWaiting&&!state.working)ops.append(btn('Отменить повтор GrexLabs','outline',()=>send('cancel')));
  if((hasError||d.pending)&&!state.working){
    if(!guestWaiting&&d.group&&group.some(x=>x.canFind&&!x.displayAnswer&&x.answers.every(a=>a.error))){
      ops.append(btn('Повторить через GrexLabs','primary',()=>confirmAction('Повторить и заполнить?','Текст и варианты нерешённых вопросов получит GrexLabs. Next нажмёт «Ответить» для каждого готового ответа.','Повторить и заполнить',()=>send('retryGuest',{id:d.group,value:true}))));
    }
    if(denied)ops.append(btn('Настройки ИИ','primary',()=>studio.openSettings('ai')));
    if(!state.retry)ops.append(btn(group.length>1?'Повторить оставшиеся':'Повторить сейчас','outline',()=>send('retry',{id:d.key})));
    else if(state.ai?.ocRetry&&!state.ai.backup&&['free','key'].includes(state.ai.provider))
      ops.append(btn('Подключить резерв','outline',()=>studio.openSettings('ai')));
  }
  if(solo)ops.append(btn('Копировать ответ','outline',()=>copy(mode==='one'?options[Number(d.answers[0].answer)-1]||d.answers[0].answer:d.answers[0].answer)));

  card.append(ops);target.append(card);
}
function history(){
  const root=$('drafts');root.replaceChildren();
  if(!state.drafts.length)root.append(el('p','','Здесь появятся вопросы с ответами и те, которые ждут свободного лимита.'));
  for(const d of state.drafts){
    const div=el('div','draft'),button=btn(d.label,'',()=>{$('historyModal').close();send('draft',{id:d.key})});
    button.append(el('small','',d.created+' · '+reviewStatus(d)));
    const remove=btn('','square',()=>confirmAction('Удалить вопрос?', 'С устройства будут удалены условие, вложение и ответы на этот вопрос.','Удалить',()=>send('remove',{id:d.key})));
    remove.disabled=state.working;remove.append(icon('x'));remove.title='Удалить вопрос';div.append(button,remove);root.append(div);
  }
}
function updateButtons(){
  $('solve').disabled=!state.ready||state.working||(!$('body').value.trim()&&!image)||!!current;
  $('solve').textContent=state.working?state.waitText:current?'Вопрос в истории':needsConnection()?'Подключить ИИ':state.retry?'Поставить в очередь':canCheckTwice()?'Решить и сверить':'Решить';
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
  show('focusReview',state.split&&exam&&!phone);
  $('focusReview').textContent=state.focusReview?'Показать МЭШ':'Скрыть МЭШ';
  $('focusReview').onclick=()=>send('focusReview',{value:!state.focusReview});
  if(state.focusReview)show('tabs',false);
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
  $('modelNote').textContent=state.retry&&count?'В очереди — '+count+'. '+(state.hourly?'Следующая попытка после '+state.retry+' мск.':'Автоповтор выключен.'):state.retry?'Новые запросы к ИИ на паузе до '+state.retry+' мск. Сохранённые ответы доступны.':'Только бесплатные модели. Завершаете тест вы.';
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
  if(!draft&&($('body').value||image))$('editor').open=true;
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
let submittingBatch=false;
function clearBatch(){
  submittingBatch=false;
  $('batchReady').hidden=true;
  $('batchOptions').open=false;
  $('questions').replaceChildren();
  $('copyBatch').onclick=null;
}
$('rescanBatch').onclick=$('collect').onclick=()=>{clearBatch();send('collect')};
function batchLabel(){
  const reserve=$('batchGrex').checked;
  $('sendBatch').textContent=!reserve&&needsConnection()?'Подключить ИИ':
    !reserve&&state.retry?'Поставить в очередь':$('batchFill').checked?'Решить и заполнить':'Только решить';
  const services=needsConnection()?[]:[state.ai?.provider==='zai'?'Z.ai':state.ai?.backup&&!state.ai?.zaiRejected?'OpenCode / Z.ai':'OpenCode'];
  if(reserve)services.push('GrexLabs');
  $('batchPrivacy').textContent=services.length?services.join(' · ')+($('batchFill').checked?' · Ответы будут отправлены в МЭШ.':''):'Для решения нужен ИИ.';
  $('sendBatch').disabled=submittingBatch||state.working||!$('questions').querySelector('input:checked');
  $('rescanBatch').disabled=state.working;
}
$('batchGrex').onchange=$('batchFill').onchange=batchLabel;
function previewBatch(m){
  const root=$('questions');root.replaceChildren();
  $('batchOptions').open=false;
  for(const q of m.questions){
    const row=el('label'),check=el('input');check.type='checkbox';check.value=String(q.number);check.checked=true;
    row.append(check,el('span','',[q.body,...q.options.map((s,i)=>(i+1)+'. '+s)].join('\n')));root.append(row);
  }
  const clip=$('copyBatch'),label=clip.querySelector('span');
  root.onchange=()=>{
    const count=root.querySelectorAll('input:checked').length;
    $('batchCount').textContent='Выбрано '+count+' из '+m.total+' · Настройки';
    clip.disabled=!count;
    batchLabel();
    label.textContent='Скопировать выбранные';
  };
  root.onchange();
  clip.onclick=async()=>{
    const text=[...root.querySelectorAll('input:checked')].map(e=>e.nextElementSibling.textContent).join('\n\n');
    if(!text)return;
    const ok=await copy(text,false);
    label.textContent=ok?'Вопросы скопированы':'Выделите текст и нажмите Ctrl + C';
  };
  $('batchReady').hidden=false;
  if(window.cdzBridge)view('workspace');
  setQuestion();
  $('batchReady').scrollIntoView({block:'nearest'});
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
  if(needsConnection()&&!$('batchGrex').checked){studio.openSettings('ai');return}
  const numbers=[...$('questions').querySelectorAll('input:checked')].map(e=>Number(e.value));
  if(submittingBatch||!numbers.length||state.working)return;
  submittingBatch=true;batchLabel();
  send('batch',{numbers,value:$('batchFill').checked,anonymous:$('batchGrex').checked});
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
  if(m.type==='batchAccepted'){clearBatch();result()}
  if(m.type==='batchFinished'&&submittingBatch){submittingBatch=false;batchLabel()}
  if(m.type==='work')updateWork(m);
  if(m.type==='shelfResult')shelf.reply(m);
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
    const changed=state.reviewRevision!==undefined&&state.reviewRevision!==m.reviewRevision;
    if(changed){
      clearBatch();
      for(const id of ['reviewModal','fillModal','historyModal'])if($(id).open)$(id).close();
      $('editor').removeAttribute('data-key');
      state=m;
      setQuestion();
    }else if(m.lastDraft!==state.lastDraft&&m.lastDraft)current=m.lastDraft;
    if(current&&!m.drafts.some(d=>d.key===current))current='';
    state=m;studio.syncState(m);render();shelf.ready();
  }
  studio.receive(m);
}
