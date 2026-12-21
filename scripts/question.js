(fill => {
  'use strict';
  if(location.origin!=='https://uchebnik.mos.ru'||!location.pathname.startsWith('/exam/'))return {state:'outside'};
  const visible=e=>e&&e.getBoundingClientRect().width>0&&getComputedStyle(e).visibility!=='hidden';
  const compact=s=>String(s||'').replace(/\s+/g,' ').trim();
  const text=document.body?.innerText||'';
  if(/открыта панель разработчика|доступ ограничен|прокторинг|режим контроля|для продолжения.*закрыть/i.test(text))return {state:'blocked'};
  const scorePattern=/(\d+)\s*\/\s*(\d+)\s*отвечено/i;
  function readScore(){
    const shown=compact(text).match(scorePattern);
    if(shown)return shown;
    // В компактной раскладке счётчик может остаться в скрытой части панели.
    for(const node of document.querySelectorAll('footer,[role=contentinfo],span,div,p')){
      if(node.childElementCount>10||node.closest('dialog,[role=dialog],template'))continue;
      const value=node.textContent;
      if(value.length>100||!/отвечено/i.test(value))continue;
      const match=compact(value).match(/^(\d+)\s*\/\s*(\d+)\s*отвечено$/i);
      if(match)return match;
    }
    return null;
  }
  const score=fill&&readScore();
  if(fill?.phase==='layout')return {width:score?0:window.innerWidth};
  const unsaved=/вы\s+не\s+сохранили\s+ответ/i.test(text);
  const acknowledged=()=>[...document.querySelectorAll('button,[role=button],[role=status],span,p,div')].some(e=>
    e.childElementCount<4&&/^(?:ответ (?:сохран[её]н|принят)|изменить ответ)[.!]?$/i.test(compact(e.textContent))&&visible(e)&&!e.closest('label,dialog,[role=dialog]'));
  if(fill?.phase==='check'){
    if(/не удалось сохранить|ошибка сохранения|нет соединения|ошибка при сохранении/i.test(text))return {state:'failed'};
    if(unsaved||[...document.querySelectorAll('[aria-busy=true]')].some(visible))return {state:'waiting'};
    if(fill.total>0&&score&&Number(score[2])===fill.total&&Number(score[1])===fill.before+1)return {state:'saved'};
    if(!fill.total&&acknowledged()&&compact(text).includes(compact(fill.body.split('\n')[0])))return {state:'saved'};
    return {state:'waiting'};
  }
  const review=/просматриваете прохождение|тест пройден|Мои ответы|Ваш ответ (?:не)?верн/i.test(text);
  const title=/^задание\s*№?\s*\d+(?:\s|$)/i;
  const header=[...document.querySelectorAll('h1,h2,h3,h4,h5,h6,span,p,div,strong')].find(e=>
    visible(e)&&title.test(compact(e.innerText))&&compact(e.innerText).length<160&&
    ![...e.children].some(child=>title.test(compact(child.innerText)))
  );
  if(!header)return {state:'unknown'};
  let block=header;
  const selector='input[type="radio"],input[type="checkbox"],input[type="text"],input[type="number"],input:not([type]),textarea';
  let controls=[];
  for(let i=0;i<8 && block && block!==document.body;i++,block=block.parentElement){
    controls=[...block.querySelectorAll(selector)].filter(visible);
    if(controls.length)break;
  }
  if(!block||!controls.length||controls.length>30||block===document.body)return {state:'unknown'};
  const raw=block.innerText.trim();
  if(!title.test(compact(raw))||raw.length>11500||/ФИО|Библиотека МЭШ|прохождение тестового материала|Мои ответы|Выйти из аккаунта|Оценить прохождение|попытк[аиу]|ЗАДАНИЕ\s*\d+[\s\S]+ЗАДАНИЕ\s*\d+/i.test(raw))return {state:'unknown'};
  if([...block.querySelectorAll('img,canvas,video,audio,math,svg')].some(e=>{
    const r=e.getBoundingClientRect();return visible(e)&&(r.width>36||r.height>36||e.matches('math,video,audio'));
  }))return {state:'image'};
  const type=controls[0].type;
  if(!controls.every(e=>e.type===type))return {state:'unknown'};
  const mode=type==='radio'?'one':type==='checkbox'?'many':'text';
  if(mode==='text'&&controls.length!==1)return {state:'unknown'};
  const options=mode==='text'?[]:controls.map(e=>compact(e.labels?.[0]?.innerText||e.closest('label')?.innerText||e.getAttribute('aria-label')));
  if(options.some(s=>!s||s.length>1500)||new Set(options).size!==options.length||options.length===1)return {state:'unknown'};
  // Читаем только видимые строки условия, не дублируем подписи полей и кнопок.
  const skip=new Set(controls.flatMap(e=>[e,...(e.labels||[])]));
  const walk=e=>{
    if(e.nodeType===3)return e.nodeValue;
    if(e.nodeType!==1||skip.has(e)||e.matches('button,script,style,select,template,[hidden],[role=button],[aria-hidden=true]'))return '';
    if(e.tagName==='BR')return '\n';
    const style=getComputedStyle(e);
    if(style.visibility==='hidden'||style.display==='none'||style.opacity==='0')return '';
    const value=[...e.childNodes].map(walk).join('');
    return /^(inline|contents)/.test(style.display)?value:'\n'+value+'\n';
  };
  let pieces=walk(block).split('\n').map(compact).filter(Boolean).filter(s=>!/^вы не сохранили ответ[.!]?$|^Ваш ответ|^Правильный ответ|^ответить$|^далее$|^завершить|^пропустить$|^проверить$|^верно$|^неверно$|^\+?\d+\s+балл/i.test(s));
  for (const option of options.slice().reverse()) if(pieces[pieces.length-1]===option)pieces.pop();
  if(pieces.length<2)return {state:'unknown'};
  const body=pieces.join('\n');
  const enabled=!review&&controls.every(e=>!e.disabled&&!e.readOnly);
  const selected=mode==='text'?controls[0].value:controls.flatMap((e,i)=>e.checked?[i+1]:[]).join(',');
  const editable=enabled&&(!selected||unsaved);
  if(!fill)return {state:'ok',body,options,mode,editable};
  if(!enabled||fill.body!==body||fill.mode!==mode||JSON.stringify(options)!==JSON.stringify(fill.options)||!fill.answer)return {state:'changed'};
  if(fill.phase==='confirm'){
    if(selected!==fill.answer)return {state:'changed'};
    if(score?Number(score[1])>=Number(score[2]):acknowledged())return {state:'waiting'};
    const buttons=[...document.querySelectorAll('button,[role=button]')].filter(e=>
      visible(e)&&/^ответить$/i.test(compact(e.innerText||e.getAttribute("aria-label")))&&!e.closest('a,dialog,[role=dialog],[aria-hidden=true]'));
    if(buttons.length!==1)return {state:'waiting'};
    const button=buttons[0];
    if(button.disabled||button.getAttribute('aria-disabled')==='true'||getComputedStyle(button).pointerEvents==='none')return {state:'waiting'};
    if(button.form&&button.type==='submit')return {state:'changed'};
    button.scrollIntoView({block:"center",behavior:"instant"});
    button.click();
    return {state:'clicked',before:score?Number(score[1]):-1,total:score?Number(score[2]):0};
  }
  if(!editable)return {state:'changed'};
  if(selected)return {state:selected===fill.answer?'filled':'different'};
  if(mode==='text'){
    const el=controls[0];
    if(fill.answer.length>180||el.maxLength>0&&fill.answer.length>el.maxLength)return {state:'changed'};
    if(el.type==='number'&&!/^-?\d+(?:\.\d+)?$/.test(fill.answer))return {state:'changed'};
    const proto=el.tagName==='TEXTAREA'?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;
    Object.getOwnPropertyDescriptor(proto,'value').set.call(el,fill.answer);
    el.dispatchEvent(new Event('input',{bubbles:true}));
    if(el.value!==fill.answer)return {state:'changed'};
  } else {
    const nums=fill.answer.split(',').map(Number);
    if((mode==='one'&&nums.length!==1)||nums.some(n=>!Number.isInteger(n)||n<1||n>controls.length))return {state:'changed'};
    for(const n of nums) {
      const el=controls[n-1];
      if(!el.isConnected||el.disabled||el.checked||!visible(el)||!block.contains(el))return {state:'changed'};
      el.click();
      if(!el.checked)return {state:'changed'};
    }
  }
  return {state:'filled'};
})(/*FILL*/null)
