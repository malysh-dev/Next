(() => {
  'use strict';
  const base = '/diary/homeworks/homeworks';
  const url = new URL(location.href);
  if (url.origin !== 'https://school.mos.ru' || !url.pathname.startsWith(base)) return {state:'login'};
  const visible = e => !!e && e.getBoundingClientRect().width>0 && getComputedStyle(e).visibility!=='hidden';
  const clean = s => String(s || '').replace(/\s+/g,' ').trim();
  const lines = e => e.innerText.split('\n').map(clean).filter(Boolean);
  const text = document.body?.innerText || '';
  if (/Не удалось загрузить|обновите страницу чуть позже/i.test(text)) return {state:'error'};
  if (/Войти через mos\.ru|Войти в дневник|Войти в МЭШ|Авторизуйтесь/i.test(text)) return {state:'login'};
  if (url.pathname.replace(/\/$/,'') === base) {
    const all=[...document.querySelectorAll('a[href*="/diary/homeworks/homeworks/"]')].filter(visible);
    if (!all.length) {
      if (/домашних заданий нет|нет домашних заданий|домашние задания отсутствуют|заданий пока нет|задания не найдены|на этот период нет заданий/i.test(text)) return {state:'list',cards:[]};
      return {state:'loading'};
    }
    const cards=[];
    let missing=0;
    for (const a of all) {
      const raw=clean(a.innerText);
      const match = raw.match(/(\d+)\s+материал(?:а|ов)?\s+к\s+ДЗ/i);
      const link = new URL(a.href);
      const lesson = link.pathname.match(/^\/diary\/homeworks\/homeworks\/(\d+_[a-zA-Z]+)\/?$/);
      const sidebar = link.searchParams.get('sidebar');
      const card = a.closest('[class*="-homeworkCard"]');
      const group = a.closest('[class*="-homeworksForDay"]');
      const subject = clean(card?.querySelector('h6,[role=heading]')?.innerText);
      const date = group && lines(group.parentElement)[0]?.match(/(\d{1,2})\s+(января|февраля|марта|апреля|мая|июня|июля|августа|сентября|октября|ноября|декабря)/i);
      if (!lesson || !/^homeworks_\d+$/.test(sidebar) || link.origin!==url.origin || !subject || !date) { missing++;continue; }
      const safe = url.origin+base+'/'+lesson[1]+'?active_tab=homework&sidebar='+sidebar;
      const task=clean(raw.replace(/(\d+)\s+материал(?:а|ов)?\s+к\s+ДЗ/ig,' '));
      const done=!!a.parentElement?.querySelector('input[type=checkbox]')?.checked;
      const existing=cards.find(c=>c.url===safe);
      if (!existing) cards.push({url:safe,subject:subject.slice(0,100),date:date[0],count:match?Number(match[1]):0,task:task.slice(0,6000),done});
      else {
        if(match) existing.count=Number(match[1]);
        if(task.length>existing.task.length)existing.task=task.slice(0,6000);
      }
    }
    if (!cards.length && (/материал(?:а|ов)?\s+к\s+ДЗ/i.test(text) || !all.some(a=>a.closest('[class*="-homeworkCard"]')))) return {state:'error'};
    return {state:'list',cards,missing};
  }
  const header = [...document.querySelectorAll('h6,[role=heading]')].find(e=>visible(e)&&clean(e.innerText)==='Материалы к ДЗ');
  if (!header) return {state:'loading'};
  const box=header.parentElement.parentElement;
  const nodes=[...box.querySelectorAll('[class*="-materialList"] > div')].filter(visible);
  if (!nodes.length) return {state:'loading'};
  const materials=[];
  for(const [index,el] of nodes.entries()) {
    const head=el.querySelector('[class*="-header"]');
    const parts=lines(el);
    const top=head?lines(head):parts.slice(0,3);
    const kind=top[1] || '', title=clean(top.slice(2).join(' '));
    if(!kind || !title) return {state:'loading'};
    // Классификация строго по типу. Даже видео с названием «Тест» не считается.
    if(!/^(?:(?:тематический|кратковременный|диагностический|итоговый|интерактивный|тренировочный|контрольный|проверочный)\s+)?тест(?:овое задание)?$/iu.test(kind)) continue;
    const tail=parts.slice(top.length);
    let status='unknown';
    if(tail.some(s=>/^(?:выполнено|пройдено|завершено)(?:\s|$)|^результат$/i.test(s))) status='done';
    else if(tail.some(s=>/^(?:не выполнено|не начато|не пройдено|в процессе|начато|выполняется)$/i.test(s))) status='todo';
    materials.push({kind,title:title.slice(0,260),index,status});
  }
  return {state:'detail',materials,count:nodes.length};
})()
