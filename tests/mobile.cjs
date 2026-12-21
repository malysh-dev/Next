'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const assert=require('node:assert/strict');
const {webcrypto}=require('node:crypto');
const root=path.join(__dirname,'..','android','app','src','main','assets');
const read=f=>fs.readFileSync(path.join(root,f),'utf8');
let passed=0;
function check(value,msg){assert.ok(value,msg);passed++}
const ms=Date.now()+10800000;
const day=n=>new Date(ms+n*86400000).toISOString().slice(0,10);
const label=n=>new Intl.DateTimeFormat('ru-RU',{timeZone:'UTC',day:'numeric',month:'long'}).format(new Date(ms+n*86400000));
const home='https://school.mos.ru/diary/homeworks/homeworks';
function card(subject,task,id,count=0,offset=1){
  return {subject,task,count,date:label(offset),url:home+'/'+id+'_normal?active_tab=homework&sidebar=homeworks_'+id};
}
const cards=[card('Биология','Запишите определение фотосинтеза',1),card('Химия','Видео к уроку',2,3),
  card('Литература','Выполнить задание, записанное в тетради',3,1),card('Физика','Устно повторить правило',4,0,2)];
const material=(kind,index,status='todo')=>({kind,title:'Повторение '+index,status,index});
let port,catalog={},ready=false,stored={},visits=0,failVisit=false,willLimit=false,permission=false;
const asks=[],events=[];
let wasSaved=false,clockOffset=0,primaryIssue='',backupIssue='';
let questionIndex=1,secondQuestion='Прибавьте 3 к 1',writes=0;
class TestClock extends Date {static now(){return Date.now()+clockOffset}}
const native={
  addEventListener(name,f){port=data=>f({data})},
  postMessage(m){
    const reply=(result,problem)=>queueMicrotask(()=>port({type:'reply',ticket:m.ticket,result,problem}));
    switch(m.op){
      case 'boot':reply({data:stored,hasKey:false});break;
      case 'save':stored=JSON.parse(JSON.stringify(m.snapshot));catalog=m.summary;wasSaved=true;reply(true);break;
      case 'ready':ready=true;break;
      case 'visit':
        visits++;
        if(failVisit&&m.text===cards[1].url){reply(null,'timeout');break}
        if(m.text===home)reply({state:'list',cards});
        else if(m.text===home+'?view=past')reply({state:'list',cards:[]});
        else if(m.text===cards[1].url)reply({state:'detail',count:3,materials:[material('Видео',0),material('Кратковременный тест',1),material('Тест',2,'done')]});
        else reply({state:'detail',count:1,materials:[material('Тематический тест',0)]});
        break;
      case 'key':case 'zaiKey':reply(true);break;
      case 'permission':permission=true;break;
      case 'numbers':
        if(m.set)questionIndex=m.set.to;
        reply({current:questionIndex,total:2});break;
      case 'read':
        if(m.set){
          if(m.set.phase==='select')reply({state:'filled'});
          else if(m.set.phase==='confirm'){writes++;reply({state:'clicked',before:0,total:2})}
          else reply({state:'saved'});
          break;
        }
        reply({state:'ok',editable:true,mode:'text',options:[],body:'ЗАДАНИЕ '+questionIndex+'\n'+(questionIndex===1?'Сложите 2 и 2':secondQuestion)});break;
      case 'ask':{
        asks.push(m);
        if(m.model==='google/gemma-4-31b-it:free'&&m.text.includes('Повтор резерва')){reply(null,'unavailable');break}
        const error=m.model.startsWith('glm-')?backupIssue:willLimit?'limit':primaryIssue;
        if(error)reply(null,error);
        else if(m.group)reply(JSON.stringify([1,2].map(n=>({n,answer:'4',why:'Сложение.'}))));
        else reply('{"answer":"4","why":"Два плюс два."}');
        break;
      }
      default:if(m.ticket)reply(null,'unexpected');
    }
  }
};
const context=vm.createContext({window:{cdzBridge:native},Date:TestClock,TextEncoder,crypto:webcrypto,setInterval:()=>{},setTimeout,clearTimeout,console});
vm.runInContext(fs.readFileSync(path.join(__dirname,'..','ui','catalog.js'),'utf8')+'\n'+read('library.js')+'\nthis.lib=phoneLibrary;',context);
const lib=context.lib;
async function main(){
  for(const name of ['Задание в тетради','См. в тетради','Сделать задание, записанное в тетради.','Д/з записано в тетради!','Подготовиться к диктанту','ЦДЗ','Просмотреть видео','Устно: номер 12','Письменно не нужно','По желанию посмотреть видео','Видео к уроку'])
    check(!lib.written('Алгебра',name),'skip '+name);
  for(const name of ['Выписать слова','Решить пример','Составьте план','Выполнить упр. 77','Стр 50, № 91, 92','34','Задание в тетради № 33','Заполнить таблицу','Выполнить задание в тетради № 22','Выучить правило. Письменно составить схему.'])
    check(lib.written('Алгебра',name),'written '+name);
  check(lib.book('Практикум по математике')==='math'&&lib.book('История')==='','textbook selection');
  check(lib.written('География','Сделать дневник погоды'),'weather diary is written work');
  check(lib.written('География','Начните вести «дневник наблюдений за погодой».'),'weather observations are written work');
  check(lib.caption('Посмотреть видео. Сделать дневник погоды.')==='Сделать дневник погоды.','written summary skips the weather video');
  check(!lib.written('География','Посмотреть видео «Как сделать дневник погоды».'),'skip weather diary video');
  check(!lib.written('География','Не нужно делать дневник погоды.'),'skip cancelled weather diary');
  check(lib.parse('Стр. 42, номера 91 и 92','math').numbers.join(',')==='91,92','number pair');
  check(lib.parse('Упр. 5-7, 9','ru').numbers.join(',')==='5,6,7,9','ranges');
  check(lib.parse('§ 12 вопросы 1,3 устно. Вопрос 2 письменно','earth').numbers.join(',')==='2','only written question');
  assert.throws(()=>lib.parse('№ 1-12','math'));
  const books={grade:8,review:true,practice:true,picks:[{subject:'Алгебра',code:'b154'},{subject:'Всеобщая история',code:'b356'},{subject:'История России',code:'b355'},{subject:'Физика',year:'2025',author:'Автор примера'}]};
  const shelf=lib.selectBooks(books);
  const pair='Стр 24 №81б стр25 №83',ordered=lib.parse(pair,'math');
  check(ordered.sections.length===2&&ordered.sections[0].page===24&&ordered.sections[0].parts[81]==='б'&&ordered.sections[1].page===25&&ordered.numbers.join(',')==='81,83','pages and suffix');
  check(lib.query({subject:'Алгебра',task:'№ 9(а, в), 10б, г, 12'},shelf).endsWith('№ 9(а, в), 10(б, г), 12'),'several lettered subparts');
  const posted=lib.parse('№81(б) (стр. 24), №83 (с. 25)','math');
  check(JSON.stringify(ordered)===JSON.stringify(posted),'page before and after each exercise');
  check(lib.parse('с. 24 № 81б, 82; стр. 25 № 83–85','math').numbers.join(',')==='81,82,83,84,85','two pages with range');
  check(lib.parse('стр. 31 вопросы 1, 2, стр. 32 вопрос 1','b355').numbers.join(',')==='1,2,1','question numbers can repeat across pages');
  check(lib.parse('Стр. 24 № 81 устно, стр. 25 № 83 письменно','math').numbers.join(',')==='83','skip oral page');
  check(lib.query({subject:'Алгебра',task:pair+', записать в тетрадь'},shelf).endsWith('стр. 24 № 81б, стр. 25 № 83'),'safe search for both pages');
  for(const sample of ['стр. 24 № 1–7 стр. 25 № 8, 9','Стр. 24 № 1 стр. 25','стр. 0 № 7',
      'Стр. 24 № 1 стр. 25 № 2 из сборника','№ 1 стр. 24 № 2 стр. 25 № 3','стр. 24 № 1, стр. 25 № 2 Мерзляк']){
    assert.throws(()=>lib.parse(sample,'math'));passed++;
  }
  const bookTitle='<h1>Алгебра 8 класс. Макарычев, Миндюк</h1>';
  const fakeBook=async address=>{
    if(address.endsWith('/gdz/view/322'))return bookTitle+'2023-2026 год'+[81,83].map(n=>'<a href="/gdztask/view/'+n+'" title="Номер '+n+'">'+n+'</a>').join('');
    const item=Number(address.split('/').pop());
    return bookTitle+'<a href="/gdz/view/322">Книга</a>№'+item+' учебника 2023-2026 (стр. '+(item===81?24:25)+'):</b>'+
      '<div data-audit-panel-participants=""><p>Только условие '+item+'</p></div><hr class="edition-element"><p>Ответ</p>';
  };
  const looked=await lib.lookup({task:pair,book:'math'},fakeBook);
  check(looked.links.map(l=>l.title).join('/')==='С. 24 · № 81б/С. 25 · № 83'&&looked.text.includes('условие 83')&&!looked.text.includes('Ответ'),'verified references and no solutions');
  await assert.rejects(lib.lookup({task:pair.replace('стр25','стр26'),book:'math'},fakeBook),/material/);passed++;
  check(shelf.review&&lib.forSubject(shelf,'Практикум по математике','22').code==='b154','default practice book follows algebra');
  check(!lib.forSubject(shelf,'История','Стр. 27')&&lib.forSubject(shelf,'История','Всеобщая история, стр. 27').code==='b356','history disambiguation');
  check(lib.query({subject:'Физика',task:'Стр. 44 № 8, запишите вывод'},shelf)==='Физика 8 класс Автор примера учебник 2025 стр. 44 № 8','author search without original text');
  check(!lib.query({subject:'Физика',task:'Стр. 44 № 8 https://example.invalid'},shelf),'private text never in search');
  const separate=lib.selectBooks({...books,picks:[...books.picks,{subject:'Практикум по математике',code:'math'}]});
  check(!separate.practice&&lib.forSubject(separate,'Практикум по математике','22').code==='math','separate practice');
  check(!lib.selectBooks({...books,grade:9})&&!lib.selectBooks({...books,picks:[...books.picks,books.picks[0]]}),'grade and duplicates');
  check(!lib.selectBooks({grade:8,picks:[{subject:'Физика',year:'2025',author:'https://example.invalid'}]}),'private author');
  for(const sample of ['№ 11, Мерзляк','Рабочая тетрадь № 7','вариант 3 № 5']){
    assert.throws(()=>lib.parse(sample,'math'));passed++;
  }
  check(lib.parse('Упр. 71, выписать из текста два слова','ru').numbers[0]===71,'numbered assignment in a book');
  const row={subject:'Алгебра',book:'math',answer:'4',condition:'Задание',task:'№ 11',state:'draft',links:[{url:'https://budu5.com/gdztask/view/123'}]};
  const waitRow={...row,state:'waiting',answer:'',requested:true};
  lib.bind(row,shelf);lib.bind(waitRow,shelf);
  check(row.bookOrigin==='math'&&row.book==='b154'&&row.answer==='4','previous answer marked');
  check(!waitRow.links.length&&!waitRow.condition&&waitRow.state==='waiting','old source cleared');
  check(lib.verbatim({samples:['А.','Б.'],wanted:2},'2,1')==='1. Б.\n2. А.','verbatim');
  check(!lib.verbatim({samples:['А.','Б.'],wanted:2},'2,2'),'duplicate rejected');
  check(lib.privateData('Телефон +7 (000) 000-00-00')&&lib.privateData('тест https://example.invalid'),'privacy filter');
  check(lib.privateTask('Учитель: пример')&&lib.privateTask('Отправить в 8 А класс')&&lib.privateTask('Иван Иванович'),'identifying data in automatic requests');
  check(!lib.privateTask('Решить пример на проценты за 8 класс'),'ordinary school task');
  vm.runInContext(read('mobile.js'),context);
  const api=context.window.cdzBridge,action=(action,fields={})=>api.postMessage({action,...fields});
  api.addEventListener('message',e=>events.push(JSON.parse(JSON.stringify(e.data))));
  const get=type=>events.filter(m=>m.type===type).pop(),state=()=>get('state');
  await action('init');
  check(ready&&wasSaved&&visits===4&&state().stage==='ok','first scan');
  check(stored.notes.length===1&&stored.notes[0].subject==='Биология','written tasks');
  check(stored.items.length===2&&stored.items.every(row=>lib.test.test(row.kind)),'video filtering');
  check(catalog.days[day(1)].notes===1&&catalog.days[day(1)].tests===2,'widget summary');
  check(!state().ai.hasKey&&asks.length===0,'default AI disabled');
  check(!get('work').shelf.configured&&!get('work').shelf.picks.length,'clean profile requires selection');
  await action('shelf',{shelf:{grade:8,picks:[]}});
  check(!!get('shelfResult').problem,'cannot save empty list');
  await action('shelf',{shelf:{grade:8,practice:true,picks:[{subject:'Алгебра',code:'math'},{subject:'Русский язык',code:'ru'}]}});
  check(stored.shelf?.configured&&stored.shelf.picks.length===2&&!get('shelfResult').problem,'selected books saved');
  await action('write',{id:stored.notes[0].id});
  check(!!get('setupAI')&&asks.length===0,'disabled writes prompt setup only');
  failVisit=true;await action('scan');
  check(stored.items.length===2&&stored.items.some(x=>x.stale)&&state().stage==='partial','retain incomplete rows');
  failVisit=false;
  await action('addNote',{subject:'Алгебра',date:day(1),text:'Сложите 2 и 2'});
  const id=get('added').id;
  await action('saveWriting',{id,text:'2 + 2 = 4'});
  await action('done',{id,value:true});
  await action('scan');
  check(stored.notes.some(x=>x.id===id&&x.answer==='2 + 2 = 4'&&x.done),'manual note survives scan');
  await action('deleteNote',{id});
  check(!stored.notes.some(x=>x.id===id),'manual note removed');
  const sample={subject:'Алгебра',due:day(2),task:'Решить пример 1 + 1',answer:'1 + 1 = 2',why:'',extra:'',mark:''};
  await action('loadPackage',{rows:[sample],number:1});
  check(get('transfer').added===1&&stored.notes.some(n=>n.transferred&&n.answer===sample.answer),'read an offline answer');
  await action('loadPackage',{rows:[{...sample,answer:'3'}],number:2});
  check(!get('transfer').added&&!stored.notes.some(n=>n.answer==='3'),'import cannot replace an answer');
  cards.push(card(sample.subject,sample.task,21,0,2));await action('scan');
  check(stored.notes.filter(n=>n.task===sample.task).length===1&&stored.notes.some(n=>n.transferred&&!n.manual&&n.answer===sample.answer),'later diary link without duplication');
  await action('saveMemo',{date:day(1),text:'Линейка'});await action('getMemo',{date:day(2)});
  check(!get('memo').text,'isolated date');
  await action('getMemo',{date:day(1)});check(get('memo').text==='Линейка','memo persisted');
  await action('alerts',{id:'reminder',value:true});
  check(permission&&catalog.alerts.reminder,'notification preferences');
  await action('aiProvider',{text:'key'});
  await action('aiKey',{text:'SAMPLE_'+'7'.repeat(21)});
  await action('checkAI');
  check(asks.length===2&&!state().ai.error&&asks.every(a=>a.text.includes('2 + 2')&&!a.text.includes('mos.ru')),'neutral check only');
  check(!JSON.stringify(stored).includes('SAMPLE_')&&!JSON.stringify(events).includes('SAMPLE_'),'key excluded');
  await action('aiMode',{text:'mimo'});
  const q={body:'Сколько будет два плюс два?',mode:'text',options:[],image:''};
  await action('solve',{question:q});
  check(stored.drafts.length===1&&stored.drafts[0].answers.length===1&&!state().drafts[0].agreed,'single answer');
  await action('aiMode',{text:'both'});
  await action('solve',{question:{...q,body:'Найди сумму 1 и 3'}});
  check(state().drafts[0].agreed==='4'&&!state().drafts[0].canFill,'consensus outside test');
  const before=asks.length;
  await action('solve',{question:{...q,body:'Сайт https://example.invalid'}});
  check(asks.length===before,'no URLs sent');
  port({type:'site',page:'mock',host:'uchebnik.mos.ru',inTest:true,exam:true});
  for(let i=0;i<50&&(!get('preview')||state().working);i++)await new Promise(resolve=>setTimeout(resolve,80));
  check(!!get('preview')&&!writes,'opening exam automatically previews without submitting');
  port({type:'site',page:'mock',host:'uchebnik.mos.ru',inTest:true,exam:true});
  await new Promise(resolve=>setTimeout(resolve,700));
  check(!state().working&&events.filter(m=>m.type==='preview').length===1,'same page never repeats preview');
  check(get('preview').questions.length===2&&questionIndex===1&&asks.length===before,'preview reads only, returns to start');
  await action('batch',{numbers:[1,2]});
  const firstBatch=asks.length;
  check(firstBatch===before+2&&asks.slice(-2).every(a=>a.group)&&state().drafts[0].agreed==='4','a pair of questions goes as one request per model');
  await action('batch',{numbers:[1,2]});
  check(asks.length===firstBatch&&state().drafts.slice(0,2).every(d=>d.agreed==='4'),'re-open answers for no quota cost');
  secondQuestion='Сколько будет восемь поделить на два?';
  await action('collect');await action('batch',{numbers:[1,2]});
  check(asks.length===firstBatch+2&&asks.slice(-2).every(a=>!a.group&&a.text.includes(secondQuestion)),'send only the changed question, no answered task');
  check(!writes&&state().drafts[0].group===state().drafts[1].group,'no automatic answers, saved as a set');
  await action('batch',{numbers:[1,2],value:true});
  check(writes===2&&questionIndex===1,'fill in a single action then return');
  await action('aiProvider',{text:'disabled'});
  secondQuestion='Сколько будет восемь минус четыре?';
  await action('collect');await action('batch',{numbers:[1,2],anonymous:true,value:true});
  check(asks.at(-1).model==='google/gemma-4-31b-it:free'&&!asks.at(-1).group&&writes===4&&questionIndex===1,'no key needed for missing question, fill solo and saved answers');
  secondQuestion='Повтор резерва 2+2';
  await action('collect');await action('batch',{numbers:[1,2],anonymous:true,value:true});
  check(asks.at(-1).model==='google/gemma-4-26b-a4b-it:free'&&writes===6,'alternate guest model recovers unavailable service');
  await action('aiProvider',{text:'key'});
  const revision=state().reviewRevision,historySize=state().drafts.length;
  port({type:'site',page:'mock',host:'uchebnik.mos.ru',inTest:true,exam:true});
  check(state().reviewRevision===revision&&!!state().lastDraft,'same exam keeps review');
  port({type:'site',page:'chemistry',host:'uchebnik.mos.ru',inTest:true,exam:true});
  check(state().reviewRevision===revision+1&&!state().lastDraft&&state().drafts.length===historySize,'new exam clears selection but keeps history');
  port({type:'site',page:'',host:'school.mos.ru',inTest:false,exam:false});
  const requestsAtLimit=asks.length;willLimit=true;
  await action('write',{id:stored.notes[0].id});
  check(stored.notes[0].state==='waiting'&&stored.cooldown>Date.now()+13*60000&&stored.cooldown<Date.now()+16*60000&&state().retry,'quota queue');
  check(asks.length===requestsAtLimit+1,'stop on first quota signal');
  await action('stopNote',{id:stored.notes[0].id});
  check(stored.notes[0].state==='stopped','cancel a queued request');
  await action('zaiKey',{text:'DEMO_'+'6'.repeat(21)});
  check(state().ai.hasZaiKey&&!state().ai.backup&&!state().ai.usingZai&&state().retry,'backup requires explicit consent');
  await action('zaiBackup',{value:true});
  check(state().ai.usingZai&&!state().retry&&state().ai.ocRetry&&!state().ai.zaiRetry,'independent cooldowns');
  const a=asks.length;
  await action('write',{id:stored.notes[0].id});
  check(stored.notes[0].model==='GLM-4.7-Flash'&&stored.notes[0].state==='draft'&&asks.length===a+1,'reserve for written answer');
  await action('solve',{question:{...q,body:'Картинка с примером',image:'data:image/png;base64,AA=='}});
  check(asks.at(-1).model==='glm-4.6v-flash'&&state().drafts[0].displayAnswer==='4'&&!state().drafts[0].agreed&&!state().drafts[0].canFill,'reserve vision and no automatic fill');
  check(!JSON.stringify(stored).includes('DEMO_')&&!JSON.stringify(events).includes('DEMO_'),'exclude backup key');
  await action('checkAI');check(asks.length===a+2,'no primary check during cooldown');
  await action('checkZai');check(asks.at(-1).model==='glm-4.7-flash'&&state().ai.zaiAttempts===3,'reserve connection test and counts');
  clockOffset+=7*3600000;
  await action('solve',{question:{...q,body:'Сложите единицу и тройку'}});
  check(asks.at(-2).model==='mimo-v2.6-flash-free'&&asks.at(-1).model==='glm-4.7-flash'&&state().drafts[0].answers.length===1,'first failure then one reserve call');
  backupIssue='limit';
  await action('solve',{question:{...q,body:'Ещё один пример'}});
  check(state().retry&&state().ai.zaiRetry&&stored.zaiCooldown>TestClock.now()+13*60000&&stored.zaiCooldown<=TestClock.now()+15*60000,'independent limit on both providers');
  for(let i=0;i<28;i++)await action('solve',{question:{...q,body:'Пример сложения '+i}});
  const pendingBefore=state().drafts.filter(d=>d.pending).length;
  check(pendingBefore>=28,'single questions stay queued beyond history limit');
  port({type:'site',page:'overflow',host:'uchebnik.mos.ru',inTest:true,exam:true});
  secondQuestion='Новый пример из теста';
  await action('collect');await action('batch',{numbers:[2]});
  check(state().drafts.filter(d=>d.pending).length===pendingBefore+1&&state().drafts[0].number===2,'new batch accepted with full pending queue');
  port({type:'site',page:'',host:'school.mos.ru',inTest:false,exam:false});
  backupIssue='';willLimit=false;clockOffset+=7*3600000;
  for (const reason of ['price','auth','invalid']){
    const start=asks.length;primaryIssue=reason;
    await action('solve',{question:{...q,body:'Проверяем '+reason}});
    check(asks.length>start&&asks.slice(start).every(x=>!x.model.startsWith('glm-')),'avoid fallback for '+reason);
  }
  primaryIssue='';willLimit=true;backupIssue='auth';
  await action('solve',{question:{...q,body:'Повтор после отказа резерва'}});
  check(state().drafts[0].pending&&state().ai.zaiRejected&&state().retry&&!state().ai.usingZai,'failed backup preserves queue');
  backupIssue='';willLimit=false;
  await action('zaiKey',{text:'DEMO_'+'7'.repeat(21)});
  check(!state().drafts[0].pending&&state().drafts[0].displayAnswer==='4','replacement key resumes retry');
  await action('aiProvider',{text:'zai'});
  await action('solve',{question:{...q,body:'Обычное сложение'}});
  check(asks.at(-1).model==='glm-4.7-flash'&&state().ai.usingZai&&!state().ai.backup,'direct service');
  await action('forgetZai');
  check(!state().ai.hasZaiKey&&state().ai.provider==='disabled'&&state().ai.hasKey,'delete one key without losing the other');
  await action('forgetKey');check(!state().ai.hasKey&&state().ai.provider==='disabled','forget');
  console.log('Android OK',passed);
}
main().catch(e=>{console.error(e);process.exitCode=1});
