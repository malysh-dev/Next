'use strict';
const shelf=(()=>{
  let profile,books=[],draft,initial=true,busy=false,onlyPicks=false,edited='',signature='';
  const drafts=new Map();
  const course='Практикум по математике';
  const tidy=s=>s.trim().replace(/\s+/g,' ');
  const key=s=>tidy(s).toLowerCase().replace(/ё/g,'е');
  const same=(a,b)=>key(a)===key(b);
  const authors=s=>key(s).replace(/[а-яё]\.\s*/gi,'').replace(/[,·.]+/g,' ').split(/\s+/).filter(Boolean);
  const math=subject=>['математика','алгебра'].includes(key(subject));
  const selectOption=(text,value)=>{const o=el('option','',text);o.value=value;return o};
  const edition='2025–2026';
  const use=(book,subject=book.subject)=>({code:book.code,subject,author:book.author,year:edition});
  const catalog=()=>books.filter(b=>b.grade<=draft.grade&&draft.grade<=b.through);
  const available=name=>draft.picks.find(p=>same(p.subject,name));
  const present=()=>draft.picks.find(p=>math(p.subject));
  const selected=p=>available(p.subject)?.code===p.code;
  const filing=p=>p.code?books.find(x=>x.code===p.code)?.series||'':'Свой учебник';
  const title=p=>[p.subject,p.author,filing(p),p.year].join(' ');
  function sync(m){
    if(!m.shelf||!m.books?.length)return;
    books=m.books;profile=m.shelf;
    const next=JSON.stringify(profile);
    if(signature===next)return;
    signature=next;
    $('shelfCaption').textContent=profile.grade+' класс';
    $('bookList').replaceChildren();
    show('manualBooks',profile.picks.some(p=>!p.code));
    for(const p of profile.picks){
      const row=el('div','bookItem'),d=el('div');
      const labels=[filing(p),p.year];
      if(profile.practice&&math(p.subject))labels.push('Для практикума тоже');
      if(!p.code)labels.push('Поиск в браузере');
      d.append(el('strong','',p.subject),el('p','',p.author),el('small','',labels.join(' · ')));
      row.append(subjectIcon(p.subject),d);$('bookList').append(row);
    }
  }
  function ready(){
    if(!state.ready||!profile)return;
    if(initial){initial=false;if(!profile.configured||profile.review)open()}
    if($('schoolSetup').open)updateFooter();
  }
  function open(){
    if(!profile||$('schoolSetup').open)return;
    drafts.clear();
    draft=JSON.parse(JSON.stringify(profile));
    $('bookGrade').value=String(draft.grade);
    $('reviewShelf').checked=!!draft.review;
    $('bookSearch').value='';onlyPicks=false;busy=false;
    $('saveShelf').textContent=profile.configured?'Сохранить':'Продолжить';
    show('leaveShelf',profile.configured);show('shelfError',false);
    redrawList();$('schoolSetup').showModal();$('schoolTitle').focus({preventScroll:true});
    $('catalogList').scrollTop=0;
  }
  function back(){
    if(busy)return;
    if(profile?.configured)$('schoolSetup').close();
    else if($('bookSearch').value||onlyPicks)filter(false);
    else if(window.cdzBridge)send('hide');
  }
  function updateFooter(){
    $('saveShelf').disabled=busy||!draft.picks.length||!!state.working||draft.picks.length>40;
    $('pickCount').textContent=String(draft.picks.length);
    $('showPicks').setAttribute('aria-pressed',String(onlyPicks));
    $('showCatalog').setAttribute('aria-pressed',String(!onlyPicks));
    $('schoolSetup').setAttribute('aria-busy',String(busy));
    $('schoolSetup').querySelector('.shelfHeader').inert=busy;
    $('catalogList').inert=busy;
    $('reviewShelf').disabled=busy;
    if(state.working||draft.picks.length>40){
      $('shelfError').textContent=state.working?'Сохранить можно после завершения разбора.':'Можно выбрать до 40 книг.';
      $('shelfError').dataset.wait='true';show('shelfError',true);
    }else if($('shelfError').dataset.wait){delete $('shelfError').dataset.wait;show('shelfError',false)}
  }
  function put(p){
    drop(p.subject);draft.picks.push(p);
    if(same(p.subject,course))draft.practice=false;
  }
  function drop(name){draft.picks=draft.picks.filter(p=>!same(p.subject,name))}
  function toggle(p,focus){
    if(selected(p))drop(p.subject);else put(p);
    redrawList();
    const button=[...$('catalogList').querySelectorAll('button[data-book]')].find(x=>x.dataset.book===focus);
    if(button)button.focus({preventScroll:true});else $('showPicks').focus({preventScroll:true});
  }
  function choice(p){
    const tag=p.subject+'-'+p.code;
    const row=el('div','bookChoice'),button=btn('','pickBook',()=>toggle(p,tag));
    button.dataset.book=tag;
    button.setAttribute('aria-pressed',String(selected(p)));
    const copy=el('span','bookCopy');
    copy.append(el('strong','',p.subject),el('span','',p.author));
    if(p.code==='geo'||p.code==='earth'||!p.code||books.find(b=>b.code===p.code)?.kind==='page'){
      const label=!p.code?p.year+' · Поиск в браузере':filing(p);
      copy.append(el('small','',label));
    }
    const ring=el('span','pickMark');ring.append(icon('check'));
    button.append(subjectIcon(p.subject),copy,ring);row.append(button);
    if(!p.code)row.append(iconButton('Изменить учебник по предмету «'+p.subject+'»','pen',()=>own(p)));
    return row;
  }
  function practiceRow(mathBook){
    const box=el('label','practiceChoice'),s=el('select');
    box.append(el('span','',course),s);
    s.append(selectOption('Тот же учебник','same'),selectOption('Не использовать','off'));
    for(const b of catalog().filter(b=>math(b.subject)&&b.code!==mathBook.code))s.append(selectOption(b.author,b.code));
    s.append(selectOption('Свой учебник…','custom'));
    const ownPick=available(course);
    if(ownPick&&!ownPick.code)s.append(selectOption(ownPick.author,'manual'));
    if(ownPick?.code===mathBook.code){drop(course);draft.practice=true}
    s.value=draft.practice?'same':ownPick?.code===mathBook.code?'same':ownPick?ownPick.code||'manual':'off';
    s.onchange=()=>{
      if(s.value==='custom'){own(null,course);return}
      if(s.value==='manual')return;
      drop(course);draft.practice=s.value==='same';
      const other=catalog().find(b=>b.code===s.value);
      if(other)put(use(other,course));
      redrawList();$('catalogList').querySelector('select')?.focus({preventScroll:true});
    };
    return box;
  }
  function filter(chosen){
    onlyPicks=chosen;$('bookSearch').value='';redrawList();$('catalogList').scrollTop=0;
  }
  function redrawList(){
    const list=$('catalogList'),scroll=list.scrollTop,needle=key($('bookSearch').value);
    const matches=p=>needle.split(/[\s,.]+/).every(t=>key(title(p)).includes(t));
    const pool=onlyPicks?[...draft.picks]:[...draft.picks.filter(p=>!p.code),...catalog().map(b=>use(b))];
    const main=present();
    const visible=pool.filter(p=>matches(p)&&(!same(p.subject,course)||!main||!p.code||!matches(main)));
    const chunk=document.createDocumentFragment();
    for(const p of visible){
      chunk.append(choice(p));
      if(main&&same(main.subject,p.subject)&&p.code===main.code)chunk.append(practiceRow(p));
    }
    if(!visible.length){
      const empty=el('div','emptyShelf');
      if(onlyPicks&&!draft.picks.length){
        empty.append(el('strong','','Пока нет выбранных учебников'),btn('Показать все книги','outline',()=>filter(false)));
      }else{
        const reason=!catalog().length?'Для этого класса пока нет книг в каталоге.':'Такой книги в списке нет.';
        empty.append(el('strong','',reason),el('p','','Укажите предмет и автора, чтобы искать задания по своей книге.'),btn('Добавить свою книгу','outline',()=>own()));
      }
      chunk.append(empty);
    }
    list.replaceChildren(chunk);list.scrollTop=scroll;
    show('editionHint',!!catalog().length&&!onlyPicks);
    show('shelfError',false);updateFooter();
  }
  function matching(){
    const name=tidy($('ownSubject').value),tokens=authors($('ownAuthor').value);
    if(!tokens.length||![edition,'2025','2026'].includes($('ownYear').value))return;
    const hits=catalog().filter(b=>(same(name,b.subject)||same(name,course)&&math(b.subject))&&tokens.every(t=>authors(b.author).includes(t)));
    if(hits.length===1)return hits[0];
  }
  function hint(){
    const b=matching();
    $('ownHint').textContent=b?'В каталоге есть «'+b.subject+'», '+b.author+'. Условия будут находиться автоматически.':'Для книги вне каталога Next соберёт запрос по автору и номеру. Поиск откроется в браузере по нажатию.';
    show('ownError',false);
  }
  function own(p=null,name=''){
    const search=tidy($('bookSearch').value);
    edited=p?.subject||'';
    $('ownSubject').value=edited||name||[...$('schoolSubjects').options].find(o=>same(o.value,search))?.value||'';
    $('ownAuthor').value=p?.author||($('ownSubject').value?'':search.slice(0,100));
    $('ownYear').value=p?.year||edition;
    $('ownBookTitle').textContent=p?'Изменить учебник':'Свой учебник';
    $('addPick').textContent=p?'Сохранить':'Добавить';
    show('removePick',!!p);hint();$('addBookDialog').showModal();
    if(!window.cdzBridge)$(name?'ownAuthor':'ownSubject').focus();
  }
  function saveOwn(e){
    e.preventDefault();
    let subject=tidy($('ownSubject').value);
    const author=tidy($('ownAuthor').value),year=$('ownYear').value;
    subject=[...$('schoolSubjects').options].find(o=>same(o.value,subject))?.value||subject;
    const b=matching(),valid=s=>/^[а-яёa-z\d .,’'«»()№\-–—]+$/i.test(s)&&/[а-яёa-z]{2}/i.test(s)&&!/\d{5}|www\.|[a-zа-яё]{2,}\.(?:ru|com|org|net|рф|io)(?![a-zа-яё])|телефон|адрес|телеграм/i.test(s);
    if(!valid(subject)||!valid(author)){
      $('ownError').textContent='Укажите предмет и автора без ссылок, контактов и личных данных.';
      show('ownError',true);return;
    }
    const pick=b?use(b,subject):{code:'',subject,author,year};
    const save=()=>{
      if(edited)drop(edited);put(pick);$('addBookDialog').close();filter(true);
      $('catalogList').scrollTop=$('catalogList').scrollHeight;
    };
    if(available(subject)&&!same(subject,edited))confirmAction('Заменить учебник?',subject+' · '+available(subject).author,'Заменить',save);
    else save();
  }
  function save(){
    if(busy||!draft.picks.length||state.working)return;
    busy=true;updateFooter();draft.review=$('reviewShelf').checked;
    send('shelf',{shelf:draft});
  }
  function reply(m){
    busy=false;updateFooter();
    if(m.problem){$('shelfError').textContent=m.problem;show('shelfError',true);return}
    $('schoolSetup').close();
  }
  function install(){
    $('editShelf').onclick=open;
    for(let i=1;i<=11;i++)$('bookGrade').append(selectOption(i+' класс',i));
    for(const name of ['Алгебра','Русский язык','Геометрия','География','Математика',course,'Физика','Информатика','Химия','Литература','Английский язык','История России','Всеобщая история','Биология','Обществознание','Вероятность и статистика','Технология','Окружающий мир'])$('schoolSubjects').append(selectOption(name,name));
    $('ownYear').append(selectOption(edition,edition));
    for(let i=new Date().getFullYear();i>=1950;i--)$('ownYear').append(selectOption(i,i));
    $('schoolSetup').oncancel=e=>{e.preventDefault();back()};
    $('leaveShelf').onclick=back;
    $('bookGrade').onchange=e=>{
      drafts.set(draft.grade,draft);
      const grade=Number(e.target.value);
      draft=drafts.get(grade)||{grade,practice:true,picks:[]};filter(false);
    };
    $('bookSearch').oninput=()=>{redrawList();$('catalogList').scrollTop=0};
    $('bookSearch').onkeydown=e=>{
      if(e.key==='Enter'&&$('catalogList').querySelectorAll('.pickBook').length===1)$('catalogList').querySelector('.pickBook').click();
    };
    $('showCatalog').onclick=()=>filter(false);$('showPicks').onclick=()=>filter(true);
    $('ownBook').onclick=()=>own();
    for(const id of ['ownSubject','ownAuthor','ownYear'])$(id).oninput=hint;
    $('removePick').onclick=()=>{drop(edited);$('addBookDialog').close();redrawList()};
    $('bookForm').onsubmit=saveOwn;
    $('addBookDialog').onclose=redrawList;
    $('saveShelf').onclick=save;
  }
  return {install,sync,ready,reply,back};
})();
