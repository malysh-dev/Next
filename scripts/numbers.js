(request=>{
  const no={total:0,current:0};
  if(location.origin!=='https://uchebnik.mos.ru'||!location.pathname.startsWith('/exam/'))return no;
  const text=document.body?.innerText||'';
  if(/открыта панель разработчика|доступ ограничен|прокторинг|режим контроля|для продолжения.*закрыть|начать тест/i.test(text))return no;
  const number=text.match(/(?:^|\n)\s*ЗАДАНИЕ\s*№?\s*(\d+)(?:\s|$)/i);
  if(!number)return no;
  const visible=e=>e&&e.getBoundingClientRect().width>0&&getComputedStyle(e).visibility!=='hidden';
  const flag=[...document.querySelectorAll('button[id="player_onboard_run_task_number_button"]')].find(visible);
  if(!flag)return no;
  let parent=flag.parentElement,best=[];
  for(let i=0;i<5&&parent&&parent!==document.body;i++,parent=parent.parentElement){
    const bs=[...parent.querySelectorAll('button')].filter(visible);
    if(bs.length>25||bs.some((b,i)=>b.innerText.trim()!==String(i+1)||b.form&&b.type==='submit'))break;
    if(bs.length>best.length)best=bs;
  }
  const current=Number(number[1]);
  if(best.length<2||current<1||current>best.length)return no;
  if(request){
    if(request.from!==current||request.total!==best.length||!Number.isInteger(request.to))return no;
    const target=best[request.to-1];
    if(!target||target.disabled||target.getAttribute('aria-disabled')==='true'||target.closest('a,form'))return no;
    if(current!==request.to)target.click();
  }
  // Не уходим с вопроса, если ученик уже начал вводить ответ.
  const started=/вы не сохранили ответ|просматриваете прохождение|тест пройден|Мои ответы|Ваш ответ (?:не)?верн/i.test(text)||
    [...document.querySelectorAll('input:checked,input[type=text],input[type=number],input:not([type]),textarea')]
      .some(e=>visible(e)&&(e.checked||e.value.trim()));
  return {current,total:best.length,started};
})(/*REQUEST*/null)
