'use strict';
let work={notes:[],books:[],days:[],theme:'glass',today:iso(0),fontSize:19,activeNote:''};
let chosen='',month='',manualDay=false,wholeList=false,page='agenda',daySignature='',calSignature='',activeReader='',readingLine=-1,activeSource='',noteImage='',splitBefore=false;
const expanded=new Set(),shown=new Set();
const dateFor=d=>new Date(d+'T12:00:00+03:00');
const jump=(day,n)=>new Date(dateFor(day).getTime()+n*86400000).toISOString().slice(0,10);
const todayIso=()=>work.today||iso(0);
const formatDate=d=>fmt(dateFor(d),{day:'numeric',month:'long'});
const localName=n=>n.replace(/^Иностранный \(английский\) язык$/i,'Английский язык');
const codeDay=(month,n)=>month+'-'+String(n).padStart(2,'0');
const allDates=()=>[...new Set([...work.notes,...state.items].map(x=>x.due))].sort();
function closest(){
  const all=allDates(),now=todayIso();
  const morning=(work.moscowHour??new Date(Date.now()+10800000).getUTCHours())<9;
  if(morning&&all.includes(now))return now;
  const future=all.find(d=>d>now);
  if(future)return future;
  if(all.includes(now))return now;
  return work.days?.find(d=>d>now)||jump(now,1);
}
function uiButton(title,style,call,svg){
  const b=btn(title,style,call);if(svg)b.prepend(icon(svg));return b;
}
function iconButton(title,svg,call){
  const b=uiButton('','square',call,svg);b.setAttribute('aria-label',title);b.title=title;return b;
}
function updateWork(m){
  if(work.today!==m.today){manualDay=false;month='';daySignature='';}
  work=m;
  studio.syncWork(m);
  document.documentElement.style.setProperty('--reading',m.fontSize+'px');
  $('fontLabel').textContent=String(m.fontSize);
  for(const id of ['fontUp','readerUp'])$(id).disabled=m.fontSize>=30;
  for(const id of ['fontDown','readerDown'])$(id).disabled=m.fontSize<=15;
  $('prepare').checked=m.prepare;
  shelf.sync(m);
  if(activeReader&&$('reader').open) {
    const row=work.notes.find(n=>n.id===activeReader);
    if(!row)$('reader').close();else $('readerDone').textContent=row.done?'Снять отметку':'Готово';
  }
}
function view(target){
  if(!['agenda','workspace','booksPage'].includes(target))return;
  page=target;
  if(page==='agenda')wholeList=false;
  dashboard();$('canvas').scrollTop=0;
}
function setDay(d){
  if($('calendarPopup').open)$('calendarPopup').close();
  manualDay=true;chosen=d;month=d.slice(0,7);wholeList=false;page='agenda';
  dashboard();$('canvas').scrollTop=0;
}
function monthBy(n){
  const day=dateFor(month+'-01');day.setUTCMonth(day.getUTCMonth()+n);
  month=day.toISOString().slice(0,7);calendar();
}
function calendar(){
  const now=todayIso();
  if(!month)month=chosen.slice(0,7);
  const all=allDates(),sig=JSON.stringify([chosen,month,all,wholeList,now]);
  if(sig===calSignature)return;calSignature=sig;
  const first=dateFor(month+'-01'),length=new Date(Date.UTC(first.getUTCFullYear(),first.getUTCMonth()+1,0)).getUTCDate();
  $('monthText').textContent=upper(fmt(first,{month:'long'}))+' '+first.getUTCFullYear();
  const grid=$('grid');grid.replaceChildren();
  for(const x of ['Пн','Вт','Ср','Чт','Пт','Сб','Вс'])grid.append(el('span','dow',x));
  for(let i=0;i<((first.getUTCDay()+6)%7);i++)grid.append(el('span'));
  for(let day=1;day<=length;day++){
    const d=codeDay(month,day),isToday=now===d,picked=!wholeList&&chosen===d;
    const b=btn(String(day),'date',()=>setDay(d));
    if(all.includes(d))b.classList.add('has');
    if(isToday)b.setAttribute('aria-current','date');
    b.setAttribute('aria-pressed',String(picked));
    const label=formatDate(d)+(isToday?', сегодня':'')+(all.includes(d)?', есть задания':'');
    b.setAttribute('aria-label',label);b.title=label;b.dataset.date=d;
    grid.append(b);
  }
  $('nearest').textContent='Ближайшие задания';
  $('nearest').title='Открыть задания на '+formatDate(closest());
}
function subjectIcon(subject){
  const label=localName(subject);
  const [name,theme]=/математи|алгебр/i.test(label)?['calc','blue']:/русск/i.test(label)?['ru','coral']:/географ/i.test(label)?['globe','green']:/хими|научн/i.test(label)?['lab','violet']:/геометр/i.test(label)?['geometry','blue']:/английск|иностран/i.test(label)?['language','honey']:/информ/i.test(label)?['screen','aqua']:/истори/i.test(label)?['historyPic','honey']:/биолог/i.test(label)?['leaf','green']:/литератур/i.test(label)?['feather','violet']:['document','violet'];
  const glyph=el('span','subjectIcon '+theme);glyph.setAttribute('aria-hidden','true');glyph.append(icon(name));return glyph;
}
function showState(){
  const s=state,has=!!allDates().length;
  let message=s.notice||'Подключаем дневник…';
  let last=s.lastGood||s.lastCheck;
  if(s.stage==='ok')message='МЭШ обновлена'+(last?' в '+last.split(' ').pop()+' мск':'');
  if(s.stage==='login')message=has?'Показаны сохранённые задания'+(last?' от '+last.split(' ')[0]:''):'Войдите в дневник, чтобы загрузить задания';
  if(s.scanning&&s.total)message+=' · '+Math.min(s.progress+1,s.total)+' из '+s.total;
  if(s.stage==='partial')message='Часть материалов не загрузилась. Сохранённые данные отмечены в списке.';
  $('notice').textContent=message;
  $('status').className='state '+s.stage;
  $('status').title=last?'Последняя проверка — '+last:'';
  $('scan').disabled=!s.ready||s.scanning||s.working;
  $('addBtn').disabled=!s.ready||s.working||s.scanning;
  show('connect',s.stage==='login');
  show('progress',s.scanning&&s.total>0);
  if(s.total){$('progress').max=s.total;$('progress').value=s.progress;}
}
function dashboard(){
  const split=!!state.split;
  if(window.cdzBridge)show('tabs',!!(state.openTab||state.examPage)&&page==='workspace');
  show('rail',!split);
  for(const target of ['agenda','booksPage','workspace'])show(target,target===(split?'workspace':page));
  if(split!==splitBefore){$('canvas').scrollTop=0;splitBefore=split}
  for(const b of document.querySelectorAll('[data-view]'))b.setAttribute('aria-pressed',String(b.dataset.view===page));
  if(!manualDay||!chosen){
    const target=closest();
    if(target!==chosen){chosen=target;month=chosen.slice(0,7);}
  }
  calendar();showState();
  studio.widgets();
  const now=todayIso(),date=dateFor(chosen);
  const suffix=now===chosen?'сегодня':chosen===jump(now,1)?'завтра':chosen===jump(now,-1)?'вчера':'';
  $('dateText').textContent=wholeList?'Все задания':formatDate(chosen);
  $('weekday').textContent=wholeList?'По датам сдачи':upper(fmt(date,{weekday:'long'}))+(suffix?' · '+suffix:'');
  $('allBtn').replaceChildren(document.createTextNode(wholeList?'К выбранному дню':'Все задания'),icon('arrow'));
  $('today').setAttribute('aria-pressed',String(!wholeList&&chosen===now));
  const signature=JSON.stringify([work.notes,state.items,chosen,wholeList,state.working,state.scanning,state.stage,work.activeNote,state.retry,state.waitText,now]);
  if(daySignature===signature)return;
  daySignature=signature;
  const scroll=$('canvas').scrollTop;
  const focusKey=document.activeElement?.dataset.focus;
  const written=work.notes.filter(r=>r.due===chosen);
  const digital=state.items.filter(r=>r.due===chosen);
  const old=state.stage==='login'||state.stage==='error';
  $('writtenCount').textContent=written.some(n=>n.done)?written.filter(n=>n.done).length+' из '+written.length:written.length;
  $('digitalCount').textContent=digital.length;
  $('expandAll').textContent=written.every(n=>expanded.has(n.id))?'Свернуть всё':'Развернуть всё';
  show('writtenGroup',written.length>0&&!wholeList);show('digitalGroup',digital.length>0&&!wholeList);
  show('allDays',wholeList);show('empty',false);
  $('written').replaceChildren();$('items').replaceChildren();$('allDays').replaceChildren();
  if(wholeList){
    const dates=allDates().filter(d=>d>=now);
    if(!dates.length)empty(true);
    for(const due of dates){
      const section=el('section','group'),title=el('h2','groupHead');
      title.append(btn(formatDate(due)+' · '+fmt(dateFor(due),{weekday:'short'}),'plain',()=>setDay(due)));
      const sheet=el('div','sheet');
      for(const row of work.notes.filter(n=>n.due===due))sheet.append(writtenRow(row,old));
      for(const row of state.items.filter(n=>n.due===due))sheet.append(digitalRow(row,old));
      section.append(title,sheet);$('allDays').append(section);
    }
  }else{
    if(!written.length&&!digital.length)empty(false);
    for(const row of written)$('written').append(writtenRow(row,old));
    for(const row of digital)$('items').append(digitalRow(row,old));
  }
  $('note').textContent=state.retry?'Запросы к ИИ на паузе до '+state.retry+' мск.':'Видео не входят в список.';
  $('canvas').scrollTop=scroll;
  if(focusKey)document.querySelector('[data-focus="'+CSS.escape(focusKey)+'"]')?.focus({preventScroll:true});
}
function redraw(){daySignature='';dashboard();}
function empty(all){
  show('empty',true);
  const s=state,blank=allDates().length===0;
  let title='На этот день заданий нет',text='Здесь появятся письменные задания и тесты из МЭШ.',kind='check',cta=null;
  if(s.scanning){title='Проверяем дневник';text='Список появится после проверки вложений.';kind='sync';}
  else if(blank&&s.stage==='login'){title='Подключите дневник';text='Откройте МЭШ в приложении и войдите в аккаунт ученика. Пароль остаётся на странице входа.';kind='calendar';cta=uiButton('Открыть дневник','primary',()=>send('open'),'open');}
  else if(s.stage==='error'||s.stage==='partial'||s.stage==='login'){
    title='Нет сохранённых заданий';text='Проверьте дневник, чтобы увидеть актуальный список.';kind='calendar';
  }else if(all){title='Новых заданий нет';}
  if(!all&&!blank&&chosen!==closest())cta=btn('К заданиям на '+formatDate(closest()),'outline',()=>setDay(closest()));
  $('empty').replaceChildren(icon(kind),el('h2','',title),el('p','',text));if(cta)$('empty').append(cta);
}
function digitalRow(row,old){
  const b=btn('','task',()=>send('select',{id:row.id}));
  const col=el('span','subject'),title=localName(row.subject);
  const meta=el('small','',row.title);
  if(wholeList)meta.prepend('ЦДЗ · ');
  col.append(el('strong','',title),meta);b.title=row.kind+' · '+row.title;b.dataset.focus=row.id;
  b.append(subjectIcon(title),col);
  if((row.stale&&!old)||row.status!=='todo')b.append(el('span','rowLabel warn',row.status==='todo'?'Сохранено':'Сверить статус'));
  b.append(icon('open'));b.disabled=!state.ready;return b;
}
function writtenRow(row,old){
  const entry=el('article','entry'+(row.done?' done':'')),bar=el('div','bar'),open=expanded.has(row.id);
  const check=btn('','check',()=>send('done',{id:row.id,value:!row.done}));
  check.setAttribute('role','checkbox');check.setAttribute('aria-checked',String(row.done));check.dataset.focus=row.id+'check';
  check.title=row.done?'Снять отметку':'Отметить готовым на устройстве';check.setAttribute('aria-label',check.title+'. '+row.subject);
  check.append(icon('check'));
  const b=btn('','task',()=>{if(open)expanded.delete(row.id);else expanded.add(row.id);redraw()});
  b.dataset.focus=row.id;b.setAttribute('aria-expanded',String(open));
  const col=el('span','subject'),title=localName(row.subject);
  col.append(el('strong','',title),el('small','',row.summary));b.title=row.task;
  b.append(subjectIcon(title),col);
  let label=row.done?'Готово':row.state==='loading'?'Готовим…':row.state==='waiting'?'В очереди':row.state==='needs'?'Нужно условие':row.state==='draft'?'Черновик':row.stale&&!old?'Сохранено':row.state==='new'?'К разбору':row.state==='own'?'Своя запись':'';
  if(label)b.append(el('span','rowLabel '+(row.state==='needs'&&!row.done?'warn':''),label));
  b.append(icon(open?'down':'arrow'));bar.append(b,check);entry.append(bar);
  if(open)entry.append(solution(row));
  return entry;
}

function answerContent(node,n,reader=false){
  node.replaceChildren();node.classList.toggle('predicate',n.mark==='predicate');
  for(const line of n.answer.split('\n')){
    const p=el('div',line.trim()===''?'breakLine':/^№\s/.test(line)?'line number':'line');
    for(const [i,t] of line.split('**').entries()){
      if(i%2===1&&n.mark)p.append(el('u','',t));else p.append(document.createTextNode(t));
    }
    if(reader&&line.trim())p.onclick=()=>highlight(p);
    node.append(p);
  }
}
function solution(n){
  const area=el('div','solution');
  const prompt=el('div','assignment',n.task);
  if(n.task!==n.summary)area.append(prompt);
  if(n.changedBook)area.append(el('p','caution','Запись сделана по прежнему учебнику. Проверьте условие перед тем, как переписывать.'));
  if(n.reason)area.append(el('p','caution',n.reason));
  if(n.state==='loading')area.append(el('p','muted',state.waitText));
  if(n.state==='waiting'&&state.retry)area.append(el('p','muted','Повтор после '+state.retry+' мск.'));
  if(n.answer){
    const sheet=el('div','answerText'),bar=el('div','solBar');
    const header=el('strong','',n.state==='draft'?'Черновик для тетради':'В тетрадь');
    const focus=uiButton('Крупнее','plain',()=>openReader(n),'focus');
    const cp=iconButton('Скопировать только запись','copy',()=>copy(plainAnswer(n)));
    bar.append(header,el('div','gap'),focus,cp);area.append(bar);
    answerContent(sheet,n);area.append(sheet);
    if(n.mark)area.append(el('small','hint',n.mark==='subject'?'Подчёркнуты подлежащие.':'Двойной чертой отмечены сказуемые.'));
  if(n.model)area.append(el('small','hint','Подготовлено с помощью '+n.model+'. Проверьте ответ по условию.'));
  }
  const linkBar=el('div','sources');
  if(n.source)linkBar.append(el('span','',n.source));
  (n.links||[]).forEach((a,i)=>linkBar.append(uiButton(a.title,'plain',()=>send('source',{id:n.id,number:i}),'open')));
  if(linkBar.childElementCount)area.append(linkBar);
  const disclosures=[['condition','Условие из источника'],['why','Как объяснить'],['extra','Дополнительно']];
  for(const [field,title] of disclosures){
    if(!n[field])continue;
    const div=el('details','explain'),toggle=el('summary','',title);
    toggle.prepend(icon('arrow'));div.append(toggle,el('p','',n[field]));
    const key=n.id+field;div.open=shown.has(key);
    if(n.hasDiagram&&field==='condition'){
      const box=el('div','diagram');box.id='diagram-'+n.id;div.append(box);
      toggle.lastChild.textContent='Условие и рисунок';
    }
    div.ontoggle=()=>{
      if(!div.isConnected)return;
      if(div.open){
        shown.add(key);
        if(n.hasDiagram&&field==='condition'&&!div.querySelector('img'))send('diagram',{id:n.id});
      }else shown.delete(key);
    };
    area.append(div);
  }
  const ops=el('div','entryTools');
  if(n.search&&(!n.answer||n.changedBook))ops.append(uiButton('Найти в Яндексе','plain',()=>confirmAction('Открыть поиск в Яндексе?',n.search,'Найти',()=>send('findBook',{id:n.id})),'magnify'));
  if(n.hasDiary)ops.append(uiButton('В МЭШ','plain',()=>send('diaryNote',{id:n.id}),'open'));
  if(!n.answer||n.state==='own'){
    const task=[n.subject,n.task,n.condition,n.supplement].filter(Boolean).join('\n\n');
    ops.append(iconButton('Скопировать задание и условие','copy',()=>copy(task)));
    if(!state.working&&!state.scanning)ops.append(uiButton(n.answer?'Изменить':'Своя запись','plain',()=>editOwn(n),'pen'));
  }
  if(n.manual)ops.append(iconButton('Удалить из списка','trash',()=>confirmAction('Удалить задание?','Задание и ответ исчезнут с этого устройства.','Удалить',()=>send('deleteNote',{id:n.id}))));
  ops.append(el('div','gap'));
  if(work.activeNote===n.id)ops.append(btn('Остановить','outline',()=>send('cancel')));
  else if(n.state==='waiting')ops.append(btn('Убрать из очереди','outline',()=>send('stopNote',{id:n.id})));
  else {
    const source=uiButton(n.answer?'Уточнить условие':n.state==='needs'?'Добавить условие':'Текст или фото',n.state==='needs'?'primary':'plain',()=>openSource(n),'photo');
    source.disabled=!!state.working||!!state.scanning;
    ops.append(source);
    if(!n.answer||n.changedBook){
      const ask=btn(n.changedBook?'По новой книге':n.state==='needs'?'Повторить поиск':state.retry?'В очередь':'Подготовить',n.state==='needs'?'plain':'primary',()=>n.changedBook?confirmAction('Обновить запись?','Когда решение по новому учебнику будет готово, оно заменит старое.','Обновить',()=>send('write',{id:n.id})):send('write',{id:n.id}));
      ask.disabled=!!state.working||!!state.scanning;ops.append(ask);
    }
  }
  area.append(ops);
  return area;
}
const plainAnswer=n=>n.mark?n.answer.replaceAll('**',''):n.answer;
function openReader(n){
  activeReader=n.id;readingLine=-1;
  $('readerName').textContent=localName(n.subject);
  $('readerDone').textContent=n.done?'Снять отметку':'Готово';
  $('readerDone').onclick=()=>{const row=work.notes.find(r=>r.id===activeReader);if(row)send('done',{id:row.id,value:!row.done});$('reader').close()};
  $('readerCopy').onclick=()=>copy(plainAnswer(n));
  answerContent($('readerPage'),n,true);
  $('reader').showModal();$('readerPage').scrollTop=0;
}
function highlight(target){
  const lines=[...$('readerPage').querySelectorAll('.line')];
  let next=typeof target==='number'?Math.max(0,Math.min(lines.length-1,target)):lines.indexOf(target);
  if(typeof target!=='number'&&next===readingLine)next=-1;
  readingLine=next;
  lines.forEach((line,i)=>line.classList.toggle('active',i===next));
  if(lines[next])lines[next].scrollIntoView({block:'nearest'});
}
function openSource(n){
  activeSource=n.id;$('sourceTitle').textContent=localName(n.subject);
  $('originalTask').textContent=n.task;$('sourceBody').value=n.supplement||'';
  setPhoto('');$('sourceModal').showModal();$('sourceBody').focus();
}
function editOwn(n){
  $('ownText').value=n.state==='own'?n.answer:'';
  $('saveText').disabled=!$('ownText').value.trim();
  $('ownInfo').textContent='Текст останется на этом устройстве.'+(n.state==='waiting'?' После сохранения запрос исчезнет из очереди.':'');
  $('saveText').onclick=()=>{
    if(state.working||state.scanning){toast('Дождитесь окончания проверки.');return}
    send('saveWriting',{id:n.id,text:$('ownText').value});$('writingModal').close();
  };
  $('writingModal').showModal();$('ownText').focus();
}
$('ownText').oninput=()=>{$('saveText').disabled=!$('ownText').value.trim()};
function needsConnection(){
  return !state.ai||state.ai.provider==='disabled'||state.ai.provider==='key'&&!state.ai.hasKey||state.ai.provider==='zai'&&!state.ai.hasZaiKey;
}
function updateSource(){
  $('submitSource').disabled=!(noteImage||$('sourceBody').value.trim())||state.working||state.scanning;
  $('submitSource').textContent=needsConnection()?'Подключить ИИ':state.retry?'Добавить в очередь':'Подготовить запись';
}
function setPhoto(img){
  noteImage=img;showImage('sourcePicture',img,'Условие задания');updateSource();
}
$('submitSource').onclick=()=>{
  if(needsConnection()){studio.openSettings('ai');return}
  send('write',{value:true,id:activeSource,text:$('sourceBody').value,image:noteImage});
  $('sourceModal').close();
};
$('sourceModal').onclose=()=>{activeSource='';$('sourceBody').value='';setPhoto('')};
$('sourceBody').oninput=updateSource;
$('pickImage').onclick=()=>$('sourceFile').click();
$('sourceFile').onchange=e=>{attach(e.target.files[0],true);e.target.value=''};
$('importDoc').onclick=()=>send('document',{id:activeSource});
$('unsetImage').onclick=()=>setPhoto('');
$('addBtn').onclick=()=>{$('newDate').value=chosen;$('newDate').min=jump(todayIso(),-14);$('newDate').max=jump(todayIso(),365);$('addModal').showModal()};
$('addForm').onsubmit=e=>{
  e.preventDefault();send('addNote',{subject:$('newSubject').value,date:$('newDate').value,text:$('newTask').value});
};
$('expandAll').onclick=()=>{
  const keys=work.notes.filter(r=>r.due===chosen).map(n=>n.id),collapse=keys.every(k=>expanded.has(k));
  for(const id of keys)collapse?expanded.delete(id):expanded.add(id);redraw();
};
$('today').onclick=()=>setDay(todayIso());$('nearest').onclick=()=>setDay(closest());
$('prevMonth').onclick=()=>monthBy(-1);$('nextMonth').onclick=()=>monthBy(1);
$('prevDay').onclick=()=>setDay(jump(chosen,-1));$('nextDay').onclick=()=>setDay(jump(chosen,1));
$('reviewBtn').onclick=()=>view('workspace');
$('allBtn').onclick=()=>{wholeList=!wholeList;dashboard();$('canvas').scrollTop=0;};
$('connect').onclick=()=>send('open');
$('designBtn').onclick=()=>$('themes').showModal();
for(const b of document.querySelectorAll('[data-view]'))b.onclick=()=>view(b.dataset.view);
for(const id of ['fontUp','readerUp','fontDown','readerDown'])$(id).onclick=()=>send('font',{number:work.fontSize+(id.endsWith('Up')?1:-1)});
window.addEventListener('keydown',e=>{
  if(e.altKey||e.ctrlKey||e.metaKey||e.shiftKey)return;
  if($('reader').open&&['ArrowUp','ArrowDown'].includes(e.key)){e.preventDefault();highlight(readingLine+(e.key==='ArrowDown'?1:-1));return}
  if(document.querySelector('dialog[open]')||state.split||page!=='agenda'||e.target.matches('input,textarea,select'))return;
  if(e.key==='ArrowLeft'||e.key==='ArrowRight'){e.preventDefault();setDay(jump(chosen,e.key==='ArrowRight'?1:-1))}
});
shelf.install();
studio.install();
transfer.install();
api?.addEventListener('message',receive);
send('init');
