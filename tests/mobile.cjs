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
let wasSaved=false;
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
      case 'key':reply(true);break;
      case 'permission':permission=true;break;
      case 'ask':asks.push(m);if(willLimit)reply(null,'limit');else reply('{"answer":"4","why":"Два плюс два."}');break;
      default:if(m.ticket)reply(null,'unexpected');
    }
  }
};
const context=vm.createContext({window:{cdzBridge:native},TextEncoder,crypto:webcrypto,setInterval:()=>{},setTimeout,clearTimeout,console});
vm.runInContext(read('library.js')+'\nthis.lib=phoneLibrary;',context);
const lib=context.lib;
async function main(){
  for(const name of ['Задание в тетради','См. в тетради','Сделать задание, записанное в тетради.','Д/з записано в тетради!','Подготовиться к диктанту','ЦДЗ','Просмотреть видео','Устно: номер 12','Письменно не нужно','По желанию посмотреть видео','Видео к уроку'])
    check(!lib.written('Алгебра',name),'skip '+name);
  for(const name of ['Выписать слова','Решить пример','Составьте план','Выполнить упр. 77','Стр 50, № 91, 92','34','Задание в тетради № 33','Заполнить таблицу','Выполнить задание в тетради № 22','Выучить правило. Письменно составить схему.'])
    check(lib.written('Алгебра',name),'written '+name);
  check(lib.book('Практикум по математике')==='math'&&lib.book('История')==='','textbook selection');
  check(lib.parse('Стр. 42, номера 91 и 92','math').numbers.join(',')==='91,92','number pair');
  check(lib.parse('Упр. 5-7, 9','ru').numbers.join(',')==='5,6,7,9','ranges');
  check(lib.parse('§ 12 вопросы 1,3 устно. Вопрос 2 письменно','earth').numbers.join(',')==='2','only written question');
  assert.throws(()=>lib.parse('№ 1-12','math'));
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
  const requestsAtLimit=asks.length;willLimit=true;
  await action('write',{id:stored.notes[0].id});
  check(stored.notes[0].state==='waiting'&&stored.cooldown>Date.now()+5*3600000&&state().retry,'quota queue');
  check(asks.length===requestsAtLimit+1,'stop on first quota signal');
  await action('stopNote',{id:stored.notes[0].id});
  check(stored.notes[0].state==='stopped','cancel a queued request');
  await action('forgetKey');check(!state().ai.hasKey&&state().ai.provider==='disabled','forget');
  console.log('Android OK',passed);
}
main().catch(e=>{console.error(e);process.exitCode=1});
