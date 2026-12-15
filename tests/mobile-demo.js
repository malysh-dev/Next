'use strict';
// Entirely fictional. Only included by android/build.ps1 -TestMode.
window.phoneFixture=day=>{
  const date=n=>new Date(Date.parse(day+'T12:00Z')+n*86400000).toISOString().slice(0,10);
  const notes=[
    ['Алгебра','Решить уравнение 3(x + 2) = 24','3(x + 2) = 24\nx + 2 = 8\nx = 6\nОтвет. 6.'],
    ['Биология','Сравнить клетку растения и животного','У обеих клеток есть ядро, цитоплазма и мембрана. У растительной клетки есть клеточная стенка и крупная вакуоль.'],
    ['География','Перечислить части реки','Исток, русло, устье.'],
    ['Русский язык','Подчеркнуть грамматическую основу','На реке **плывёт** лодка.']
  ].map(([subject,task,answer],i)=>({id:'demo'+i,due:date(1),task,summary:task,subject,manual:true,answer,state:'ready',done:i===2,links:[],mark:i===3?'predicate':''}));
  const items=[['Английский язык','Времена глагола'],['Информатика','Двоичная система счисления']].map(([subject,title],i)=>({id:'quiz'+i,due:date(1),subject,title,status:'todo',kind:'Тест'}));
  return {notes,items,days:[date(1),date(2)],lastGood:day.split('-').reverse().join('.')+' 15:18'};
};

// Explicit check rounds in a disposable emulator use the real WebMessagePort,
// Android Keystore and local WebView storage. Normal launches skip this.
window.checkPhone=async round=>{
  let step=0;
  const sleep=t=>new Promise(resolve=>setTimeout(resolve,t));
  async function check(test){
    step++;
    for(let i=0;i<60;i++){
      if(test())return;
      await sleep(100);
    }
    throw Error('failed');
  }
  try{
    await check(()=>state.ready&&state.connected&&work.notes.length>=4&&state.items.length===2);
    await check(()=>!state.ai.hasKey&&state.ai.provider==='disabled'&&!$('aiProvider').querySelector('[value=free]'));
    await check(()=>document.documentElement.scrollWidth<=innerWidth+1&&$('canvas').scrollWidth<=$('canvas').clientWidth+1);
    await document.fonts.ready;
    await check(()=>document.fonts.check('16px Onest','Задания'));
    if(round===1){
      await check(()=>$('schoolSetup').open&&$('saveShelf').disabled&&$('catalogList').scrollWidth<=$('catalogList').clientWidth+1);
      document.querySelector('[data-book$="-math"]').click();$('saveShelf').click();
      await check(()=>!$('schoolSetup').open&&work.shelf.configured&&work.shelf.picks[0].code==='math');
      document.querySelector('#written .task').click();
      await check(()=>$('written').innerText.includes('x = 6'));
      $('phoneCalendar').click();
      await check(()=>$('calendarPopup').open);
      $('calendarPopup').close();
      await check(()=>$('rail').contains($('monthCalendar')));
      $('phoneStyle').click();document.querySelector('[data-theme-choice=ink]').click();$('themes').close();
      await check(()=>work.theme==='ink'&&getComputedStyle(document.documentElement).getPropertyValue('--bg').trim()==='#000');
      $('phoneSettings').click();$('toAI').click();
      await check(()=>!$('aiSection').hidden&&$('checkAI').disabled);
      document.querySelector('[data-pref=base]').click();
      await check(()=>$('autoUpdate').checked&&$('versionMark').textContent.includes('Next '));
      $('autoUpdate').click();
      await check(()=>!$('autoUpdate').checked&&$('updateHint').textContent.includes('вручную'));
      $('checkUpdate').click();
      await check(()=>!$('autoUpdate').checked&&$('updateStatus').textContent.includes('последняя версия'));
      $('settingsModal').close();
      $('addBtn').click();$('newSubject').value='Физика';$('newTask').value='Путь при скорости 3 м/с за 2 с';
      $('addForm').requestSubmit();
      await check(()=>work.notes.length===5&&!$('addModal').open);
      editOwn(work.notes.find(n=>n.subject==='Физика'));
      $('ownText').value='6 м';$('ownText').dispatchEvent(new Event('input'));$('saveText').click();
      await check(()=>work.notes.some(n=>n.answer==='6 м'));
      await sleep(2400);
    }else if(round===2){
      await check(()=>!$('schoolSetup').open&&work.shelf.configured&&work.shelf.picks[0].code==='math');
      await check(()=>!$('autoUpdate').checked&&!$('autoUpdate').disabled);
      $('autoUpdate').click();
      await check(()=>$('autoUpdate').checked&&$('updateStatus').textContent.includes('последняя версия'));
      await check(()=>work.theme==='ink'&&work.notes.length===5&&work.notes.some(n=>n.answer==='6 м'));
      const pack=await transfer.seal([{subject:'Язык',due:chosen,task:'Подберите антоним',answer:'День — ночь.'}]);
      const restored=await transfer.unseal(pack.file,pack.code);
      await check(()=>restored.length===1&&restored[0].answer==='День — ночь.');
      $('phoneSettings').click();$('moveOpen').click();
      await check(()=>$('moveNotes').open&&!$('moveImport').hidden);
      $('moveNotes').close();
      $('phoneStyle').click();document.querySelector('[data-theme-choice=ice]').click();$('themes').close();
      await check(()=>work.theme==='ice'&&document.documentElement.dataset.mode==='light'&&getComputedStyle(document.documentElement).getPropertyValue('--bg').trim()==='#e6f3ff');
      document.querySelector('#written .task').click();
      await check(()=>$('written').innerText.includes('x = 6'));
    }else if(round===4){
      await check(()=>!$('schoolSetup').open&&work.shelf.configured&&work.shelf.picks[0].code==='math');
      await check(()=>work.theme==='ice'&&work.notes.length===5&&work.notes.some(n=>n.answer==='6 м'));
      await check(()=>$('autoUpdate').checked&&!$('autoUpdate').disabled&&$('updateStatus').textContent.includes('последняя версия'));
    }else throw Error('round');
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve())));
    await sleep(900);
    console.info('Device checks passed '+round+' step '+step);
  }catch{console.info('Device checks failed '+round+' step '+step)}
};
