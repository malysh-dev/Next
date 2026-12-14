'use strict';
// Parsing is local. Only numeric references and fixed public-domain works form network URLs.
const phoneLibrary=(()=>{
  const books=[
    {code:'math',subject:'Алгебра и практикум',author:'Ю. Н. Макарычев, Н. Г. Миндюк',series:'8 класс',index:322,match:/Алгебра 8 класс\. Макарычев, Миндюк/i},
    {code:'ru',subject:'Русский язык',author:'С. Г. Бархударов, С. Е. Крючков',series:'8 класс',index:160,match:/Русский язык 8 класс\. Бархударов/i},
    {code:'geo',subject:'Геометрия',author:'Л. С. Атанасян, В. Ф. Бутузов',series:'7–9 классы · М34 · Базовый уровень',index:63,match:/Геометрия 7[-–]9 класс\. Атанасян/i},
    {code:'earth',subject:'География',author:'А. И. Алексеев, В. В. Николина',series:'8 класс · Полярная звезда',match:/географии 8 класс учебник Алексеев, Николина/i}
  ];
  const book=name=>/алгебра|практикум по математике/i.test(name)?'math':/^геометри/i.test(name)?'geo':/^географи/i.test(name)?'earth':/^русский/i.test(name)?'ru':'';
  const base='https://budu5.com',geo='https://gdz.top/8-klass/geografiya/alekseev-poljarnaja-zvezda-uchebnik/';
  const clean=s=>(s||'').replace(/\s+/g,' ').trim();
  const questionURL=/^https:\/\/school\.mos\.ru\/diary\/homeworks\/homeworks\/\d+_[a-zA-Z]+\?active_tab=homework&sidebar=homeworks_\d+$/;
  const test=/^(?:(?:тематический|кратковременный|диагностический|итоговый|интерактивный|тренировочный|контрольный|проверочный)\s+)?тест(?:овое задание)?$/i;
  const privateData=t=>/https?:\/\/|@\S+|(?:пароль|токен|фамилия|логин|ученик|пользователя)\s*[:=]|(?:\+7|8)[\s\-()]*\d{3}[\s\-()]*\d{3}[\s\-]*\d{2}[\s\-]*\d{2}|[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}/i.test(t);
  const quotes=t=>/выпи(?:сать|шите)|подберит[еь].*цитат|подобрать.*цитат|найти.*цитат|привести.*цитат|цитат[уы].*из\s|приведите.*цитат/i.test(t);
  function written(subject,raw){
    let t=clean(raw).toLowerCase().replace(/ё/g,'е');
    const words=clean(t.replace(/[.,!?:;…«»"()–—-]+/g,' '));
    if(!t||/^(?:нет|не задано|без (?:д\/з|дз)|не задавалось)$/.test(words))return false;
    if(/^(?:(?:выполнить|выполните|выполни|сделать|сделайте|решить|решите|см|смотреть|смотри(?:те)?|повторить|доделать|доделайте) )?(?:(?:все )?(?:домашн(?:ее|ие) )?(?:задани[ея]|дз|д\/з|упражнени[ея]|пример[ы]?|номера?|задач[уиа]) )?(?:(?:то )?(?:котор[а-я]+|что) )?(?:(?:мы )?(?:записа[а-я]+|задал[аи]?|даны?|данн[а-я]+|отмечен[а-я]+|указан[а-я]+|смотр[а-я]+|см) )?(?:в|из|по) (?:рабочей )?тетрад[ьи](?: в классе)?$/.test(words))return false;
    t=t.replace(/(?:не надо|не нужно|не требуется|необязательно)\s+(?:выполнять\s+)?(?:письменно|записывать|писать)|(?:письменно|записывать|писать)\s+(?:не надо|не нужно|не требуется|необязательно)/g,'')
      .replace(/(?:при (?:наличии )?(?:тех[а-я]* )?(?:трудностях|проблемах)|если (?:есть )?(?:тех[а-я]* )?(?:сложности|проблемы|не получается|не открыва[а-я]*)).*$/,'');
    if(quotes(t)||/(?:^|[^а-я])(?:письменно|письменн(?:ый|ые|ого|ых) (?:ответ|упражнен|задан)|выпис|записать|запишите|переписать|перепишите|списать|спишите|напи(?:сать|шите)|сочинить|построить|постройте|заполнить|заполните|начертить|начертите|зарисовать|нарисовать|сделать записи|законспектировать|состав(?:ить|ьте) (?:и записать )?(?:\d+ )?(?:таблиц|схем|план|предложени|уравнени|конспект|диалог|текст|кроссворд)|подготовить (?:реферат|эссе|презентаци)|оформить|выполнить (?:задание|упражнение|анализ|разбор|практическую|проект|лабораторную)|разобр(?:ать|ать по составу)|перевести текст|сделать (?:упр|таблиц|конспект|разбор))/.test(t))return true;
    if(/устно|наизусть/.test(t)&&!/(?:№|упр|номер[а-я]*|задач[а-я]*)\s*\.?\s*\d+[^.;]*в тетрад/.test(t))return false;
    if(/(?:составьте|выполните|сделайте|решите|решить|напиши|подготовьте|подберите|расставить|подчеркнуть|расставьте|подчеркните|вычислить|вычислите|найдите) (?!цдз|тест|задание онлайн|работу в мэш|устно)(?:в тетради |письменно )?(?:(?:\d+|кратк[а-я]+|письменн[а-я]+) )?(?:предложени|разбор|задани|задач|упражнени|уравнени|пример|схем|таблиц|цитат|текст|знаки|подлежащ|сказуем|грамматическ|математическ|значени|корни)/.test(t))return true;
    if(/(?:^|[\s,;])(?:упр(?:ажн(?:ение|ения|ений)?)?\.?|номер(?:а|ов)?|задач[иауы]?|примеры?|задани[еяй]|решить|решите|ex(?:ercise)?\.?|№)\s*(?:№\s*)?\d/.test(t)&&!/^(?:прочита|повтори|просмотр|посмотр|выучи)[а-я]* (?:задание|задач|видео|пример|упражнение|№)/.test(t))return true;
    if(/в (?:рабочей |рабочую )?тетрад[ьи]|(?:р\.?\s?т\.?|рабочая тетрадь)\s+(?:с(?:тр)?\.?\s*)?\d/.test(t)&&!/записи в тетради|(?:повтори|учи|выучи|изучи|чита|см\.|посмотри)[а-я]* .*тетрад/.test(t))return true;
    return /математи|алгебра|геометрия/i.test(subject)&&/^(?:(?:ст\.?|с\.|стр(?:аница)?\.?)\s*\d{1,3}\s*[,.;\-]?\s*)?(?:№\s*)?\d{1,4}[-–—,.()а-я№\s\d]*[.!]?$/.test(t);
  }
  function caption(raw){
    let t=clean(raw);
    const pieces=t.split(/(?<![А-ЯЁ]\.)(?<=[.!?])\s+(?=[А-ЯЁ])/);
    if(pieces.length>1){
      let part=pieces.filter(p=>written('',p)).join(' ');
      if(part.length>3){
        const para=t.match(/(?:параграф|§)\s*(\d{1,3})/i);
        if(para&&!part.includes(para[0]))part='§ '+para[1]+' · '+part;
        t=part;
      }
    }
    return /^\d+$/.test(t)?'№ '+t:t.length>105?t.slice(0,102)+'…':t;
  }
  const problem=()=>{throw Error('material')};
  function parse(task,code){
    let t=clean(task).toLowerCase();
    const page=t.match(/(?:^|\s)с(?:тр(?:аниц[аеуы])?)?\.?\s*(\d{1,3})\b/);
    const para=t.match(/(?:параграф(?:а|у)?|§)\s*\.?\s*(\d{1,3})\b/);
    if(page)t=t.replace(page[0],' ').trim();
    if(para)t=t.replace(para[0],' ').trim();
    if(/устн/.test(t)&&/письмен/.test(t)){
      t=t.split(/[.;]|(?<=устно)\s*,?\s*|(?<=письменно)\s*,?\s*/).filter(x=>!x.includes('устно')&&x.includes('письмен')).join(' ');
      if(!t.trim())problem();
    }
    const numbers=[];
    const list=/(?:№+|(?:номера?|упр(?:ажнени[яе])?|задани[яе]|задач[иауы]?|вопрос[аы]?|решить|решите|ex(?:ercise)?|письменно)\s*[.:]?|^\s*[,:\-–]?)\s*№?\s*(\d{1,4}(?:\s*(?:[,;и№\-–—]|\s)\s*№?\s*\d{1,4})*)/gi;
    for(const entry of t.matchAll(list)){
      let prev=0;
      for(const token of entry[1].matchAll(/([\-–—]?)\s*(\d{1,4})/g)){
        const n=Number(token[2]);
        if(!n||token[1]&&(!prev||n<=prev||n-prev>7))problem();
        if(token[1])for(let i=prev+1;i<n;i++)if(!numbers.includes(i))numbers.push(i);
        if(!numbers.includes(n))numbers.push(n);
        prev=n;
      }
    }
    if(!numbers.length&&!page&&!para&&!/(?:из учебника|в учебнике|рабочая тетрадь|задача из|№\s*\d|упр\.)/i.test(task))return null;
    if(!numbers.length||numbers.length>8||!code||/из сборника|дидактич|рабоч[аеуюй]+ тетрад|р\.?\s?т\.?|карточк|вариант\s*\d|другой учебник|мордкович|мерзляк|разумеев|разумовск|ладыженск|погорелов/i.test(task)||(code==='earth')!==!!para)problem();
    return {numbers,page:Number(page?.[1]||0),para:Number(para?.[1]||0)};
  }
  function plain(html){
    const value=html.replace(/<(?:script|style|noscript)\b[^>]*>[\s\S]*?<\/(?:script|style|noscript)>/gi,' ')
      .replace(/<(?:br|\/p|\/li)\b[^>]*>/gi,'\n').replace(/<sup>([1234567])<\/sup>/gi,'^$1').replace(/<[^>]+>/g,'')
      .replace(/&(?:#(\d+)|#x([\da-f]+)|([a-z]+));/gi,(all,d,h,k)=>{
        if(d||h)return String.fromCodePoint(parseInt(d||h,d?10:16));
        return ({nbsp:' ',laquo:'«',raquo:'»',mdash:'—',ndash:'–',quot:'"',amp:'&',lt:'<',gt:'>',hellip:'…',minus:'−',sup2:'²',sup3:'³',times:'×'})[k]||all;
      });
    return value.replace(/[ \t\r\u00a0]+/g,' ').replace(/\n\s*/g,'\n').trim();
  }
  function heading(b,html){
    let title=clean(plain(html.match(/<h1\b[^>]*>([\s\S]*?)<\/h1>/i)?.[1]||''));
    if(!b.match.test(title))problem();
    return title;
  }
  function find(b,html,n){
    heading(b,html);
    const link=html.match(new RegExp('href\\s*=\\s*"(/gdztask/view/\\d+)"[^>]{0,250}title="(?:Упражнение|Задание)\\s+'+n+'">\\s*'+n+'\\s*</a>','i'));
    if(!link)problem();
    return base+link[1];
  }
  function exercise(b,html,n,ref,images){
    const title=heading(b,html);
    let fragment='';
    if(b.code==='earth'){
      if(!html.includes('rel="canonical" href="'+geo+ref.para+'-'+n+'"')||!/2023\s*[-–]\s*2026/.test(html)||!title.startsWith('Номер '+n+', страница '+(ref.page?ref.page+' -':'')))problem();
      fragment=html.match(/<div class="exercisetool"\s*>([\s\S]{1,18000}?)<\/div>/i)?.[1]||'';
      if(!fragment.includes('<strong>'))problem();
    }else{
      const header=html.match(new RegExp('№\\s*'+n+'\\s+учебника\\s+20(?:23|24|25)\\s*[-–]\\s*2026\\s*\\(стр\\.\\s*(\\d+)\\):</b>','i'));
      if(!header||ref.page&&Number(header[1])!==ref.page||!html.includes('/gdz/view/'+b.index+'"'))problem();
      let start=html.indexOf('data-audit-panel-participants=',header.index+header[0].length);
      if(start<0||start>header.index+800)problem();
      start=html.indexOf('>',start)+1;
      const end=Math.min(...[html.indexOf('<hr class="edition-element"',start),html.indexOf('<h3',start)].filter(x=>x>start));
      if(start<1||end-start>25000)problem();
      fragment=html.slice(start,end);
    }
    if(/(?:Подсказка|Ответ|Решение)\s*<\/|№\s*\d+ учебника \d{4}|<svg\b|<canvas\b|<iframe\b|<math\b|<picture\b|\bsrcset\s*=|url\s*\(/i.test(fragment))problem();
    let picture=false;
    fragment=fragment.replace(/<img\s+class="w-response"\s+src="(\/files\/panelimage\/(?:\d{1,9}\/){3}\d{1,10}\.(?:png|jpe?g))"\s*\/?>/gi,(_,path)=>{
      const url=base+path;
      if(!images.includes(url))images.push(url);
      if(images.length>4)problem();
      picture=true;
      return ' [Фрагмент '+'АБВГ'[images.indexOf(url)]+'] ';
    });
    if(/<img\b/i.test(fragment))problem();
    const body=plain(fragment);
    if(body.length<7||body.length>6500||/(?:схема на странице|см\. образец|www\.|https?:\/\/|@\S)/i.test(body)||!picture&&/(?:рис\.|по рисунку|черт[её]ж|рассмотрите иллюстрацию|по таблице|по графику)/i.test(body))problem();
    return body;
  }
  async function bundle(images,fetch){
    if(!images.length)return '';
    const pages=[];
    for(const url of images){
      const pic=new Image();pic.src=await fetch(url);await pic.decode();pages.push(pic);
    }
    const scale=Math.min(1,1700/Math.max(...pages.map(p=>p.width)),1800/pages.reduce((s,p)=>s+p.height,0));
    const canvas=document.createElement('canvas'),ctx=canvas.getContext('2d');
    canvas.width=Math.max(300,Math.ceil(Math.max(...pages.map(p=>p.width))*scale));
    canvas.height=pages.reduce((s,p)=>s+Math.ceil(p.height*scale)+42,0);
    ctx.fillStyle='white';ctx.fillRect(0,0,canvas.width,canvas.height);ctx.fillStyle='black';ctx.font='20px sans-serif';
    let top=0;
    pages.forEach((p,i)=>{
      ctx.fillText('Фрагмент '+'АБВГ'[i],5,top+23);ctx.drawImage(p,0,top+32,p.width*scale,p.height*scale);
      top+=Math.ceil(p.height*scale)+42;
    });
    const data=canvas.toDataURL('image/png');if(data.length>1400000)problem();return data;
  }
  const texts={
    'Шинель':'Шинель_(Гоголь)/СС_1967_(СО)','Ревизор':'Ревизор_(Гоголь)/Действие_',
    'Капитанская дочка':'Капитанская_дочка_(Пушкин)/1978_(СО)','Пиковая дама':'Пиковая_дама_(Пушкин)',
    'После бала':'После_бала_(Толстой)','Бедная Лиза':'Бедная_Лиза_(Карамзин)','Мцыри':'Мцыри_(Лермонтов)',
    'Смерть чиновника':'Смерть_чиновника_(Чехов)'
  };
  const roman=['','I','II','III','IV','V','VI','VII','VIII','IX','X','XI','XII','XIII','XIV'];
  function amount(task){
    const value=task.toLowerCase().match(/(\d{1,2}|одн[оу]|дв[ае]|три|четыре|пять|шесть|семь|восемь|девять|десять)\s+(?:любых\s+|разных\s+|коротких\s+|простых\s+|сложных\s+)?(?:предложени|цитат|пример|отрывк|высказывани|реплик)/)?.[1];
    if(!value)return 0;
    return Number(value)||(/^одн/.test(value)?1:/^дв/.test(value)?2:['','','','три','четыре','пять','шесть','семь','восемь','девять','десять'].indexOf(value));
  }
  function part(task,name){
    const m=task.match(new RegExp(name+'[а-я]*\\s*№?\\s*(\\d{1,2}|[IVX]{1,5})|(\\d{1,2}|[IVX]{1,5})(?:-?(?:го|е|й|я|ой))?\\s*'+name+'[а-я]*','i'));
    if(!m)return 0;
    const token=m[1]||m[2];
    return Number(token)||roman.indexOf(token.toUpperCase());
  }
  function extract(html,title){
    const head=plain(html.match(/<title>([^<]+)<\/title>/i)?.[1]||'');
    if(!head.toLowerCase().startsWith(title.toLowerCase()))problem();
    const lines=[];
    let active=!html.includes('Если произведение является переводом')&&html.includes('mw-parser-output');
    for(const m of html.matchAll(/<p>([\s\S]{1,36000}?)<\/p>/gi)){
      const raw=m[1];
      if(!active){if(raw.includes('Если произведение является переводом'))active=true;continue;}
      if(/Впервые напечатано|Публичная Электронная Библиотека|Сверка произведена|^<i>Версия |^<i>Примечания/i.test(raw))break;
      if(/<table|<script|<style|<iframe|\.org\/|<img|проверена участниками/i.test(raw))continue;
      const p=clean(plain(raw.replace(/<sup\b[^>]*>[\s\S]*?<\/sup>/gi,'')));
      if(/http|Викитека/.test(p))continue;
      for(const line of p.split(/(?<=[!?….])\s+(?=[А-ЯЁ«—])/)){
        if(line.length<9||line.length>340||!/[!.?…][»”]?$/.test(line)||!/^[«—\s]*[А-ЯЁ]/.test(line)||
          /(?:^|\s)(?:[А-Я]\.){1,3}$|[\[\]{}@<>]|сочинени[йя].{0,25}\d{4}|редакци[а-я]*\s+\d{4}/.test(line))continue;
        if(line.split('«').length===line.split('»').length)lines.push(line);
      }
    }
    if(!lines.length)problem();return lines;
  }
  async function literature(task,fetch){
    const title=Object.keys(texts).find(t=>task.toLowerCase().includes(t.toLowerCase()))||
      (/шинел[ия]/i.test(task)?'Шинель':/пиков(?:ой|ую) дам[ыу]/i.test(task)?'Пиковая дама':/капитанск(?:ой|ую) дочк[иуе]/i.test(task)?'Капитанская дочка':'');
    if(!title)return null;
    const paths=[],links=[],lines=[],wanted=amount(task),act=part(task,'действи'),chapter=part(task,'глав');
    if(wanted>30||/(?:явлени[а-я]*|строф[а-я]*|страниц[а-я]*)\s*\d|\d+\s*[-–—]\s*\d+\s*(?:глав|действ)/i.test(task))problem();
    if(title==='Ревизор'&&act>=0&&act<=5&&!chapter){
      for(let i=1;i<=5;i++)if(!act||i===act)paths.push(texts[title]+roman[i]);
    }else if(title==='Капитанская дочка'&&chapter>=1&&chapter<=14)paths.push('Капитанская_дочка_(Пушкин)/1960_(СО)/Глава_'+roman[chapter]);
    else if(!chapter&&!act)paths.push(texts[title]);else problem();
    for(const p of paths){
      const url='https://ru.wikisource.org/wiki/'+p.split('/').map(encodeURIComponent).join('/');
      lines.push(...extract(await fetch(url),title));links.push({url,title:paths.length===1?'Текст':'Действие '+(links.length+1)});
    }
    const terms=[...new Set((task.toLowerCase().match(/[а-яё]{5,}/g)||[]).map(x=>x.slice(0,x.length>7?-2:-1)))].slice(0,15);
    const score=s=>terms.filter(t=>s.toLowerCase().includes(t)).length*1000+(/сложн|причаст|оборот/i.test(task)&&s.includes(',')?150:0)-Math.abs(s.length-48)-Math.max(0,s.length-70)*4;
    const samples=[];let len=0;
    for(const line of [...new Set(lines)].sort((a,b)=>score(b)-score(a))){
      if(len+line.length+9>7200||samples.length>=100)continue;
      len+=line.length+9;samples.push(line);
    }
    if(samples.length<Math.max(1,wanted))problem();
    return {text:samples.map((s,i)=>'['+(i+1)+'] '+s).join('\n'),links,source:'Викитека · «'+title+'»',samples,wanted};
  }
  function verbatim(spec,raw){
    if(!spec.samples)return raw;
    if(!/^\d{1,3}(?:\s*,\s*\d{1,3}){0,29}$/.test(raw))return '';
    const indices=raw.split(',').map(Number);
    if(new Set(indices).size!==indices.length||indices.some(i=>i<1||i>spec.samples.length)||spec.wanted&&indices.length!==spec.wanted)return '';
    return indices.map((n,i)=>(i+1)+'. '+spec.samples[n-1]).join('\n');
  }
  async function lookup(row,fetch){
    if(row.supplement||row.picture)return {text:row.supplement||'',diagram:row.picture||'',links:[],source:row.picture?'Снимок задания':'Текст задания'};
    const task=row.task;
    if(quotes(task)){
      const exact=await literature(task,fetch);
      if(exact)return exact;
      if(/произведени|повест|роман|текст|цитат|рассказ|книг|«/i.test(task))problem();
    }
    if(/файл|вложен|по фото|на картинке|приложен|см\. материал|по видео/i.test(task))problem();
    const ref=parse(task,row.book);
    if(!ref)return {text:'',links:[],source:''};
    const b=books.find(x=>x.code===row.book);if(!b)problem();
    const index=b.code==='earth'?'':await fetch(base+'/gdz/view/'+b.index);
    const images=[],links=[],texts=[];
    for(const n of ref.numbers){
      const url=b.code==='earth'?geo+ref.para+'-'+n:find(b,index,n);
      const label=(ref.para?'§ '+ref.para+' · ':'')+'№ '+n;
      const body=exercise(b,await fetch(url),n,ref,images);
      texts.push(label+'\n'+body);links.push({title:label,url});
    }
    const text=texts.join('\n\n');if(text.length>7800)problem();
    return {text,links,source:b.author+' · 2025–2026',diagram:await bundle(images,fetch)};
  }
  const privateTask=t=>privateData(t)||/(?:www\.|[\w.%-]+@|телефон\s*[:=]|адрес\s*[:=]|соцсети|фио\s*[:=]|почт[ау]\s*[:=]|телеграм|(?:учител|классн[а-яё]* руководител|преподавател)[а-яё]*\s*:|[А-ЯЁ][а-яё]{2,}\s+[А-ЯЁ][а-яё]+(?:ович|евич|овна|евна)(?![а-яё])|\b\d{9,}\b|\b\d{1,2}\s*[А-ЯЁ]\s+класс)/i.test(t);
  return {books,book,clean,test,questionURL,privateData,privateTask,written,caption,lookup,parse,find,exercise,extract,verbatim};
})();
