#if TESTS
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Cdz {
  public partial class Desk {
    // Marketing images only ever use the mock profile and fictional schoolwork.
    async Task Showcase(){
      var full=ClientSize;var min=MinimumSize;
      MinimumSize=Size.Empty;
      await Js(@"(()=>{
        const fixed='2027-03-15';
        const copyRow=r=>({...r,due:jump(fixed,Math.round((dateFor(r.due)-dateFor(work.today))/86400000)),done:r.subject==='Биология'});
        const sample={...work,today:fixed,moscowHour:16,notes:work.notes.map(copyRow),days:[]};
        const desk={...state,items:state.items.map(copyRow),lastCheck:'15.03.2027 15:18',lastGood:'15.03.2027 15:18',
          update:{...state.update,enabled:true,supported:true,phase:'latest',when:'15.03.2027 15:19'}};
        window.demoRender=()=>{
          updateWork(sample);state=desk;studio.syncState(desk);manualDay=false;expanded.clear();month='';daySignature='';calSignature='';render();$('canvas').scrollTop=0;
        };
        demoRender();
      })()");
      await WaitJs("chosen==='2027-03-16'&&state.lastGood==='15.03.2027 15:18'&&document.querySelectorAll('.task').length===6","synthetic documentation data");
      await Js("document.body.style.pointerEvents='none';document.querySelector('[data-theme-choice=dark]').click();document.querySelector('[data-accent=mono]').click();if($('subjectColor').checked)$('subjectColor').click();document.activeElement?.blur()");
      await WaitJs("work.theme==='dark'&&document.documentElement.classList.contains('monoIcons')&&getComputedStyle(document.documentElement).getPropertyValue('--accent')==='#ffffff'","white accent on graphite");
      await Js("demoRender()");
      await SavePreview("showcase-desk");
      await Js("$('prefs').click();document.activeElement?.blur()");
      await WaitJs("$('settingsModal').open&&$('versionMark').textContent.includes('Next ')&&$('updateStatus').textContent.includes('15:19')&&$('autoUpdate').checked","synthetic updates screenshot");
      await SavePreview("showcase-updates");
      await Js("$('settingsModal').close()");
      await Js("$('wall-rain').click();demoRender()");
      await WaitJs("document.documentElement.dataset.scene==='rain'&&$('rainLayer').querySelector('canvas')?.width>1","procedural rain wallpaper");
      await Task.Delay(750);
      await SavePreview("showcase-rain");
      await Js("$('wall-default').click();demoRender()");
      await Js("$('designBtn').click();document.activeElement.blur()");
      await SavePreview("showcase-style");
      await Js("$('themes').close();$('collapse').click();document.querySelector('[data-theme-choice=ink]').click()");
      await WaitJs("work.theme==='ink'","black showcase");
      await Js("demoRender();document.querySelector('#written .task').click()");
      await SavePreview("showcase-ink");
      await Js("$('collapse').click();document.querySelector('[data-accent=auto]').click();$('subjectColor').click();document.querySelector('[data-theme-choice=ice]').click()");
      await WaitJs("work.theme==='ice'","light showcase");
      ClientSize=new Size(390,844);Arrange();await Task.Delay(180);
      await Js("demoRender();document.querySelector('#written .task').click()");
      await SavePreview("showcase-phone");
      ClientSize=full;MinimumSize=min;Arrange();
      await Js("document.body.style.pointerEvents='';document.querySelector('[data-theme-choice=glass]').click();delete window.demoRender;expanded.clear();manualDay=false;month='';daySignature='';calSignature='';");
      await WaitJs("work.theme==='glass'&&work.today!=='2027-03-15'||work.theme==='glass'&&state.lastGood!=='15.03.2027 15:18'","restore normal profile");
    }
    async Task WaitJs(string condition,string name,int seconds=5){
      for(int i=0;i<seconds*10;i++){
        if(await Js("Boolean("+condition+")")=="true"){Expect(true,name);return;}
        await Task.Delay(100);
      }
      throw new Exception("FAIL "+name+" "+await Js("({width:innerWidth, height:innerHeight, ready:document.readyState, notice:$('notice')?.innerText, toast:$('toast')?.innerText, err:window.cdzFailure})"));
    }
    async Task CheckShelf(){
      await WaitJs("$('schoolSetup').open&&$('saveShelf').disabled&&$('leaveShelf').hidden","selection required");
      await Js("$('schoolSetup').dispatchEvent(new Event('cancel',{cancelable:true}));$('bookSearch').value='Миндюк';$('bookSearch').dispatchEvent(new Event('input'))");
      await WaitJs("$('schoolSetup').open&&document.querySelectorAll('.pickBook').length===1","search by surname, initial cannot close");
      await Js("document.querySelector('.pickBook').click();$('showCatalog').click();document.querySelector('[data-book$=\"-ru\"]').click();$('ownBook').click();$('ownSubject').value='Геометрия';$('ownAuthor').value='Атанасян';$('bookForm').requestSubmit()");
      await WaitJs("$('pickCount').textContent==='3'&&!$('addBookDialog').open&&document.querySelector('[data-book$=\"-geo\"]')","recognise typed book");
      await Js("$('showCatalog').click();document.activeElement.blur()");
      await SavePreview("setup");
      await Js("$('bookGrade').value=6;$('bookGrade').dispatchEvent(new Event('change'))");
      await WaitJs("$('saveShelf').disabled&&!document.querySelector('[data-book$=\"-math\"]')","grade filters sources");
      await Js("for(const code of ['b37','b102','b341'])document.querySelector('[data-book$=\"-'+code+'\"]').click();$('showPicks').click();$('schoolTitle').focus();$('catalogList').scrollTop=0;");
      await WaitJs("$('pickCount').textContent==='3'&&$('catalogList').innerText.includes('Баранов')&&$('bookGrade').value==='6'","example bookshelf in another grade");
      await Js("document.querySelector('[data-theme-choice=dark]').click();document.querySelector('[data-accent=mono]').click();if($('subjectColor').checked)$('subjectColor').click()");
      await WaitJs("work.theme==='dark'&&$('bookGrade').value==='6'&&$('pickCount').textContent==='3'","dark shelf preview");
      await SavePreview("showcase-shelf");
      await Js("document.querySelector('[data-theme-choice=glass]').click();document.querySelector('[data-accent=auto]').click();if(!$('subjectColor').checked)$('subjectColor').click()");
      await WaitJs("work.theme==='glass'&&$('bookGrade').value==='6'","restore palette after setup");
      await Js("$('bookGrade').value=8;$('bookGrade').dispatchEvent(new Event('change'));$('saveShelf').click()");
      await WaitJs("!$('schoolSetup').open&&work.shelf.configured&&work.shelf.practice&&work.shelf.picks.length===3","save and restore switching grade");
      Expect(Data.Load().shelf.picks.Count==3,"books survive restart");
      await Js("view('booksPage');$('editShelf').click();$('ownBook').click();$('ownSubject').value='Физика';$('ownAuthor').value='Автор примера';$('bookForm').requestSubmit()");
      await WaitJs("$('pickCount').textContent==='4'&&$('catalogList').innerText.includes('Поиск в браузере')","custom title");
      await Js("$('leaveShelf').click();view('agenda')");
      await WaitJs("!$('schoolSetup').open&&work.shelf.picks.length===3&&$('bookList').childElementCount===3","cancel keeps original selection");
    }
    async Task CheckFallback(){
      var oldWritten=askWritten;var oldGroup=askGroup;
      var counts=new[]{data.ocAttempts,data.zaiAttempts};
      var before=data.attemptDay;
      var route=new List<string>();
      var problem="limit";
      try{
        data.cooldown=DateTime.UtcNow.AddHours(6);
        var saved=new Answer{model=Models.Mimo,answer="4",why="Сложение."};
        var completed=new Draft{key="already-ready",group="pending-before-reserve",question=new Question{body="Сколько будет 2 + 2?"}};
        completed.answers.Add(saved);
        var queued=new Draft{key="waiting",group=completed.group,pending=true,question=new Question{body="Сколько будет 2 + 3?"}};
        data.drafts.AddRange(new[]{completed,queued});
        askGroup=(model,qs,token)=>{
          route.Add(model);
          if(qs.Count!=1||qs[0]!=queued.question)throw new InvalidOperationException("Unexpected question in reserve");
          return new List<Answer>{new Answer{model=model,answer="5",why="Сложение."}};
        };
        Save();Send();
        await WaitJs("state.retry&&$('saveZai').textContent==='Подключить резерв'","offer reserve during an OpenCode pause");
        await Js("$('zaiKey').value='DEMO_'+String(6).repeat(21);$('saveZai').click()");
        await WaitJs("state.ai.hasZaiKey&&!$('zaiKey').value&&state.ai.backup&&!state.retry&&!state.working&&!JSON.stringify(state).includes('DEMO_')&&!JSON.stringify(localStorage).includes('DEMO_')","first reserve key enables fallback without exposing the key");
        Expect(route.SequenceEqual(new[]{Models.ZaiText})&&queued.answers.Single().answer=="5"&&!queued.pending&&ReferenceEquals(completed.answers.Single(),saved),"resume queued questions through the reserve without touching completed answers");
        Expect(Models.KeyValid(Data.Load().zaiKey)&&!Encoding.UTF8.GetString(File.ReadAllBytes(Data.State)).Contains("DEMO_"),"protected backup key");
        data.drafts.Clear();data.cooldown=DateTime.MinValue;route.Clear();Save();Send();
        await WaitJs("state.ai.backup&&!state.ai.usingZai&&$('sourcePrivacy').textContent.includes('Z.ai')","reserve disclosure");
        data.attemptDay="2001-02-03";data.ocAttempts=99;data.zaiAttempts=88;
        askWritten=(model,q,cancel)=>{
          route.Add(model);
          if(!Models.ZaiModel(model))return new Answer{model=model,error=problem};
          return new Answer{model=model,answer="4",why="Сложение."};
        };
        var note=new Note{subject="Математика",task="Чему равна сумма двух двоек?",id="reserve-demo",manual=true};
        await Prepare(note);
        Expect(note.state=="draft"&&note.answer=="4"&&note.model=="GLM-4.7-Flash"&&route.SequenceEqual(new[]{Models.Mimo,Models.ZaiText}),"free quota fallback for a written question");
        Expect(data.ocAttempts==1&&data.zaiAttempts==1&&data.cooldown>DateTime.UtcNow.AddMinutes(13)&&data.cooldown<DateTime.UtcNow.AddMinutes(16)&&NextAI<=DateTime.UtcNow&&UsingZai&&!CanCompare,"daily reset, reserve stays available");
        await WaitJs("state.ai.usingZai&&state.ai.ocRetry&&!state.retry&&$('ocAttempts').textContent==='1'&&$('zaiAttempts').textContent==='1'&&$('aiShort').textContent.includes('резерв')","independent limits in settings");
        await TestConnection();Expect(route.Count==2,"no connection ping during cooldown");
        await TestConnection(true);Expect(route.Count==3&&route.Last()==Models.ZaiText&&!connectionError,"check backup explicitly");
        note=new Note{subject="Математика",task="Чему равна сумма?",maySend=true,picture="data:image/png;base64,AA==",manual=true};
        await Prepare(note);
        Expect(route.Last()==Models.ZaiVision&&note.model=="GLM-4.6V-Flash"&&note.picture=="","use vision only for images");
        await Js("$('settingsModal').close();view('workspace')");
        data.cooldown=DateTime.MinValue;
        route.Clear();problem="timeout";
        var rows=Enumerable.Range(1,10).Select(i=>new Draft{key="row"+i,label="Вопрос "+i,created=Data.Now,group="demo-set",question=new Question{
          number=i,body="Сколько будет 2 + 2?",mode="one",options=new List<string>{"3","4","5"}}}).ToList();
        data.drafts.AddRange(rows);
        askGroup=(model,qs,token)=>{
          route.Add(model);
          return qs.Select(q=>Models.ZaiModel(model)?new Answer{model=model,answer="2",why="Два плюс два равно четырём."}:new Answer{model=model,error=problem}).ToList();
        };
        await RunGroup(rows,true);
        Expect(route.SequenceEqual(new[]{Models.Mimo,Models.ZaiText})&&rows.All(d=>d.answers.Single().model==Models.ZaiText&&!d.pending&&Models.Consensus(d)==""),"ten questions use one call per service, no auto-fill");
        await WaitJs("!$('lastReview').hidden&&$('lastReviewLabel').textContent.includes('10 из 10')","latest review available");
        await Js("$('lastReview').click()");
        await WaitJs("$('reviewModal').open&&$('reviewAnswers').childElementCount===10&&$('reviewAnswers').firstChild.textContent.includes('Вариант 2 — 4')","all ten answers in order");
        await SavePreview("all-reviews");
        await Js("$('reviewAnswers').lastChild.click()");
        await WaitJs("current==='row10'&&!$('reviewModal').open&&$('results').textContent.includes('четырём')&&!$('results').textContent.includes('Подставить')&&!$('batchSummary').textContent.includes('заполнением')","explanation without substitution");
        await Js("$('batchSummary').querySelector('.reviewLine button').click()");
        await WaitJs("$('reviewModal').open&&$('reviewAnswers').lastChild.textContent.startsWith('№ 10')","return to review list");
        await Js("$('reviewModal').close();$('clear').click();view('agenda')");
        data.drafts.Clear();
        foreach(string err in new[]{"auth","price","invalid","cancelled"}){
          problem=err;route.Clear();data.cooldown=DateTime.MinValue;
          await RunGroup(new List<Draft>{new Draft{key="check",question=new Question{body="Сколько будет два плюс два?"}}},true);
          Expect(route.Count>0&&route.All(Models.Approved)&&!UsingZai,"do not route to reserve on "+err);
        }
        data.cooldown=DateTime.UtcNow.AddHours(1);
        PauseService(true,"limit");
        int now=route.Count;
        await RunGroup(rows,true);
        Expect(route.Count==now&&NextAI==data.zaiCooldown&&NextAI>DateTime.UtcNow.AddMinutes(13)&&NextAI<DateTime.UtcNow.AddMinutes(16),"both limits, earliest eligible retry");
        data.zaiCooldown=data.cooldown=DateTime.MinValue;route.Clear();
        askGroup=(model,qs,token)=>{
          route.Add(model);
          return qs.Select(q=>model==Models.Mimo?new Answer{model=model,answer="2",why="OK"}:new Answer{model=model,error="limit"}).ToList();
        };
        await RunGroup(rows,true);
        Expect(route.SequenceEqual(new[]{Models.Mimo,Models.Hy})&&rows.All(d=>!d.pending&&d.answers.Single().model==Models.Mimo),"do not send a third request when first model succeeded");
        data.zaiCooldown=data.cooldown=DateTime.MinValue;
        var shuffled=new Question{body=rows[0].question.body,mode="one",options=new List<string>{"4","5","3"}};
        Expect(Reordered(rows,shuffled).answer=="1","map shuffled options by text");
        shuffled.options[1]="4";
        Expect(Reordered(rows,shuffled)==null,"no ambiguous reuse");
        foreach(var row in rows)row.answers.Clear();
        data.drafts.AddRange(rows);
        route.Clear();
        askGroup=(model,qs,token)=>{
          route.Add(model);
          return qs.Select(q=>new Answer{model=model,error=Models.ZaiModel(model)?"auth":"limit"}).ToList();
        };
        await RunGroup(rows,true);
        Expect(route.Count==2&&!UsingZai&&NextAI>DateTime.UtcNow&&rows.All(d=>d.pending&&ZaiDenied(d)),"bad backup key waits for primary without dropping questions");
        await RetryOne();Expect(route.Count==2,"no repeated auth calls during pause");
        rows.ForEach(d=>d.pending=false);
        Expect(PendingGroup(rows[0],true).Count==10,"retry all failed questions");
        ConnectionOption(new MessageIn{action="zaiKey",text="DEMO_"+new string('7',21)});
        Expect(UsingZai&&rows.All(d=>d.pending),"new key resumes previous auth errors");
        askGroup=(model,qs,token)=>qs.Select(q=>new Answer{model=model,answer="2",why="OK"}).ToList();
        await RetryOne();
        Expect(rows.All(d=>!d.pending&&Models.Display(d)!=""),"recover entire group");
        data.drafts.Clear();
        data.zaiCooldown=data.cooldown=DateTime.MinValue;
        ConnectionOption(new MessageIn{action="aiProvider",text="zai"});
        Expect(HasAI&&!CanCompare&&!Backup&&UsingZai,"direct GLM provider");
        ConnectionOption(new MessageIn{action="forgetZai"});
        Expect(!HasAI&&Data.Load().zaiKey==""&&!Backup,"remove active GLM key disables provider");
      }finally{
        data.attemptDay=before;data.ocAttempts=counts[0];data.zaiAttempts=counts[1];
        data.zaiKey="";data.zaiBackup=false;data.provider="free";data.zaiCooldown=data.cooldown=DateTime.MinValue;
        askWritten=oldWritten;askGroup=oldGroup;lastDraft="";connection="";connectionError=false;
        data.drafts.Clear();Save();Send();
      }
      await Js("$('prefs').click();document.querySelector('[data-pref=ai]').click()");
      await WaitJs("$('settingsModal').open&&!state.ai.hasZaiKey&&state.ai.provider==='free'","return to the previous provider");
    }
    async Task CheckStudio(){
      pulse.Stop();
      await Js("window.cdzFailure='';window.onerror=message=>{window.cdzFailure=String(message)};window.onunhandledrejection=e=>{window.cdzFailure=String(e.reason)};");
      await Js("$('prefs').click()");
      await WaitJs("!$('autoUpdate').disabled&&$('autoUpdate').checked&&$('versionMark').textContent.includes('"+Installed.ToString(3)+"')&&!cdzSafeToUpdate()","updates on by default and no idle restart with a dialog");
      await Js("$('autoUpdate').click()");
      await WaitJs("!$('autoUpdate').checked&&$('updateHint').textContent.includes('вручную')","disable automatic installation");
      Expect(!Data.Load().autoUpdate&&Data.Restore("{}").autoUpdate,"upgrade setting persists, existing profiles opt in by default");
      await Js("$('checkUpdate').click()");
      await WaitJs("!$('autoUpdate').checked&&$('updateStatus').textContent.includes('последняя версия')","manual check while disabled");
      await Js("$('autoUpdate').click()");
      await WaitJs("$('autoUpdate').checked&&$('updateStatus').textContent.includes('последняя версия')","resume automatic updates");
      await SavePreview("updates-desktop");
      await Js("studio.receive({type:'update',current:'3.3.0',latest:'3.3.1',phase:'download',enabled:true,percent:48})");
      await WaitJs("$('checkUpdate').disabled&&!$('updateProgress').hidden&&$('updateProgress').value===48","signed file transfer in progress");
      await Js("studio.receive({type:'update',current:'3.3.0',latest:'3.3.1',phase:'ready',enabled:true});$('installUpdate').click()");
      await WaitJs("$('confirm').open&&$('confirmHeading').textContent.includes('3.3.1')","manual restart requires confirmation");
      await Js("$('confirm').close('cancel');studio.receive({type:'update',current:'3.3.0',phase:'invalid',enabled:true})");
      await WaitJs("$('installUpdate').hidden&&!$('checkUpdate').disabled&&$('updateStatus').textContent.includes('подлинность')","unsigned file cannot be installed");
      await Js("$('settingsModal').close()");
      Send();
      await Js("$('collapse').click()");
      await WaitJs("document.documentElement.classList.contains('collapsed')&&$('rail').clientWidth<=80&&$('collapse').getAttribute('aria-expanded')==='false'","collapse side panel");
      await Js("$('designBtn').click();document.querySelector('[data-theme-choice=ink]').click();$('themes').close()");
      await WaitJs("document.documentElement.dataset.theme==='ink'&&JSON.parse(localStorage['cdz.look']).dark==='ink'","black theme persisted");
      await SavePreview("collapsed");
      await Js("$('quickMode').click()");
      await WaitJs("document.documentElement.dataset.mode==='light'","quick light mode");
      await Js("document.querySelector('[data-theme-choice=mint]').click();$('quickMode').click()");
      await WaitJs("document.documentElement.dataset.theme==='ink'&&JSON.parse(localStorage['cdz.look']).light==='mint'","independent light and dark palettes");
      await Js("$('collapse').click();$('designBtn').click()");
      foreach(string name in new[]{"dark","ink","forest","plum","ice","dune","mint","lilac","paper","glass"}){
        await Js("document.querySelector('[data-theme-choice="+name+"]').click()");
        await WaitJs("work.theme==='"+name+"'&&document.querySelectorAll('[data-theme-choice]:not([hidden])').length===5","palette "+name);
      }
      await Js("document.querySelector('[data-scheme=system]').click()");
      await WaitJs("document.documentElement.dataset.mode===(matchMedia('(prefers-color-scheme: dark)').matches?'dark':'light')","system theme");
      await Js("document.querySelector('[data-scheme=dark]').click();$('frostToggle').click();document.querySelector('[data-accent=iris]').click()");
      await WaitJs("document.documentElement.dataset.glass==='off'&&document.documentElement.style.getPropertyValue('--accent')==='#ccbbff'","custom accent and glass off");
      await Js("$('frostToggle').click();$('alphaRange').value=45;$('alphaRange').dispatchEvent(new Event('input'));$('blurRange').value=24;$('blurRange').dispatchEvent(new Event('input'));document.querySelector('[data-visual=wall]').click();$('wall-hills').click()");
      await WaitJs("document.documentElement.dataset.scene==='hills'&&getComputedStyle(document.documentElement).getPropertyValue('--blur')==='24px'&&$('alphaLabel').textContent==='45%'","wall and glass controls");
      await SavePreview("wallpaper");
      await WaitJs("getComputedStyle($('rail')).borderRightWidth==='0px'&&$('rail').getBoundingClientRect().x>0&&getComputedStyle($('written')).borderTopWidth==='0px'","floating sidebar, no panel outlines");
      await Js("document.querySelector('[data-material=regular]').click()");
      await WaitJs("document.documentElement.dataset.liquid==='off'&&!document.querySelector('feDisplacementMap')","flat frost releases filters");
      await Js("document.querySelector('[data-material=liquid]').click();$('bendRange').value=80;$('bendRange').dispatchEvent(new Event('input'))");
      await WaitJs("document.documentElement.dataset.liquid==='on'&&getComputedStyle($('written')).backdropFilter.includes('cdzLens')&&Number(document.querySelector('feDisplacementMap')?.getAttribute('scale'))>0","liquid refraction mapped to the task sheet");
      await Js("$('wall-rain').click();if(!$('playWall').checked)$('playWall').click()");
      await WaitJs("$('rainLayer').dataset.running==='true'&&['2d','webgl2'].includes($('rainLayer').querySelector('canvas')?.dataset.engine)","rain renderer active");
      await Js("studio.receive({type:'visibility',visible:false})");
      await WaitJs("$('rainLayer').dataset.running==='false'","no rain while hidden");
      await Js("studio.receive({type:'visibility',visible:true})");
      await WaitJs("$('rainLayer').dataset.running==='true'","resume rain");
      await Js("(()=>{const c=document.createElement('canvas');c.width=48;c.height=36;const context=c.getContext('2d');context.fillStyle='#386742';context.fillRect(0,0,48,36);c.toBlob(blob=>studio.setMedia(blob,true));})()");
      await WaitJs("document.documentElement.dataset.scene==='personal'&&$('wallMedia').querySelector('img')?.naturalWidth===48","custom image");
      await Js("$('themes').close();$('collapse').click()");
      ui.CoreWebView2.Reload();await Task.Delay(650);
      await WaitJs("state.ready&&document.documentElement.classList.contains('collapsed')&&$('wallMedia').querySelector('img')?.naturalWidth===48&&document.documentElement.dataset.theme==='glass'","image and sidebar survive reload");
      await Js("$('collapse').click();$('designBtn').click();document.querySelector('[data-visual=wall]').click();$('unloadWall').click()");
      await WaitJs("!$('wallMedia').childElementCount&&$('unloadWall').hidden","remove file");
      // A hidden WebView may suspend canvas.captureStream. Use a fixed 0.9s VP8 clip.
      string clip=Convert.ToBase64String(System.IO.File.ReadAllBytes(System.IO.Path.Combine(Data.Root,"clip.webm")));
      await Js("window.clipFixture=new Blob([Uint8Array.from(atob('"+clip+"'),c=>c.charCodeAt(0))],{type:'video/webm'});studio.setMedia(clipFixture,true).catch(e=>window.cdzFailure=e.message)");
      await WaitJs("$('wallMedia').querySelector('video')?.readyState>=2&&$('wallMedia').firstChild.muted&&$('wallMedia').firstChild.loop","local video muted loop",12);
      await Js("studio.receive({type:'visibility',visible:false})");
      await WaitJs("$('wallMedia').firstChild.paused","hidden video stops");
      await Js("studio.receive({type:'visibility',visible:true});$('playWall').click()");
      await WaitJs("$('wallMedia').firstChild.paused&&!JSON.parse(localStorage['cdz.look']).play","video switch paused");
      await Js("$('unloadWall').click()");
      await WaitJs("!$('wallMedia').childElementCount","remove video");
      await WaitJs("studio.wallpaperURL('https://cdn.example.org/movie.mp4?a=b')&&['http://a.example/test.mp4','https://user@a.example/a.mp4','https://a.example/test.html','https://youtube.com/watch?v=AbCdEfG1234','https://aa.googlevideo.com/movie.mp4','https://127.0.0.1/1.mp4','https://a.local/file.webm','https://school.mos.ru/a.mp4'].every(s=>!studio.wallpaperURL(s))","wallpaper links are explicit video files only");
      await Js(@"window.normalFetch=window.fetch;
        window.fetch=async (url,opt)=>{
          window.downloadSafe=opt.credentials==='omit'&&opt.redirect==='error'&&opt.referrerPolicy==='no-referrer'&&opt.mode==='cors'&&opt.cache==='no-store';
          return new Response(clipFixture,{headers:{'Content-Type':'video/webm','Content-Length':String(clipFixture.size)}});
        };
        $('wallLink').value='https://cdn.example.org/fixture.webm';$('applyWallLink').click()");
      await WaitJs("window.downloadSafe&&$('wallMedia').firstChild?.loop&&$('wallMedia').firstChild.muted&&!$('wallLink').value&&!JSON.stringify(localStorage).includes('fixture.webm')","one-time download, local playback, no URL retained",12);
      await Js("window.fetch=async()=>new Response(clipFixture,{headers:{'Content-Type':'video/webm','Content-Length':'300000000'}});$('wallLink').value='https://cdn.example.org/large.webm';$('applyWallLink').click()");
      await WaitJs("$('wallLinkHint').textContent.includes('200 МБ')&&$('wallMedia').firstChild?.loop&&!$('uploadWall').disabled","size guard preserves previous wallpaper");
      await Js("window.fetch=normalFetch;delete window.normalFetch;delete window.clipFixture;$('unloadWall').click();$('wallLink').value=''");
      await WaitJs("!$('wallMedia').childElementCount","clear linked movie");
      const string video="AbCdEfG1234";
      await WaitJs("['https://youtu.be/"+video+"?si=demo','https://youtube.com/watch?v="+video+"','https://www.youtube.com/shorts/"+video+"'].every(v=>studio.parseVideo(v)==='"+video+"')","YouTube link formats");
      await WaitJs("['https://youtube.com.evil.invalid/watch?v="+video+"','https://youtu.be/"+video+"/more','javascript:alert(1)','http://youtu.be/"+video+"','https://a@youtu.be/"+video+"'].every(v=>!studio.parseVideo(v))","unsafe YouTube URLs rejected");
      var profile=ui.CoreWebView2;
      profile.AddWebResourceRequestedFilter("https://www.youtube-nocookie.com/*",CoreWebView2WebResourceContext.All);
      profile.WebResourceRequested+=(s,e)=>{
        if(e.Request.Uri.StartsWith("https://www.youtube-nocookie.com/"))
          e.Response=profile.Environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes("<p>Video</p>")),200,"OK","Content-Type: text/html");
      };
      await Js("$('ytLink').value='https://youtu.be/"+video+"';$('applyVideo').click()");
      await WaitJs("$('youtubeSlot').firstChild?.src.startsWith('https://www.youtube-nocookie.com/embed/"+video+"?')","visible embedded video on allowed origin");
      await Js("$('prefs').click()");
      await WaitJs("!$('youtubeSlot').firstChild","video iframe removed under modal");
      await Js("$('settingsModal').close();$('closeYouTube').click();$('designBtn').click();document.querySelector('[data-visual=blocks]').click();for(const id of ['clock','done','timer','memo'])$('opt-'+id).click()");
      await SavePreview("widgets");
      await Js("$('themes').close();$('timerStart').click()");
      await WaitJs("!!JSON.parse(localStorage['cdz.timer']).end&&!$('homeWidgets').hidden&&$('doneValue').innerText==='0 из 4'","widgets and timer");
      await Js("$('timerStart').click();$('memoWidget').click();$('memoEdit').value='Взять линейку';$('memoSave').click()");
      await WaitJs("$('memoView').textContent==='Взять линейку'&&JSON.parse(localStorage['cdz.timer']).left>0","memo and timer pause");
      Expect(Data.Load().memos.Values.Contains("Взять линейку"),"protected note persisted");
      await Js("setDay(jump(chosen,1))");
      await WaitJs("$('memoView').textContent==='Добавить'","memo isolated by date");
      await Js("$('nearest').click();$('timerReset').click()");
      await WaitJs("$('memoView').textContent==='Взять линейку'","memo restored");
      await SavePreview("widget-day");
      await Js("$('prefs').click();document.querySelector('[data-pref=alerts]').click();$('reminder').click();$('newAlerts').click();$('quietFrom').value='21:15';$('quietFrom').dispatchEvent(new Event('change'))");
      await WaitJs("state.alerts.reminder&&!state.alerts.newAlerts&&state.alerts.quietFrom==='21:15'","notification preferences");
      var a=Data.Load().alerts;
      Expect(a.quietFrom=="21:15"&&a.reminder&&!a.newAlerts,"alerts saved");
      await SavePreview("alerts");
      await Js("document.querySelector('[data-pref=ai]').click();$('aiProvider').value='disabled';$('aiProvider').dispatchEvent(new Event('change'))");
      await WaitJs("state.ai.provider==='disabled'&&$('prepare').disabled","disabled by selection");
      var previous=askWritten;int calls=0;
      askWritten=(model,q,cancel)=>{calls++;return new Answer{model=model,answer=q.body.Contains("2 + 2")?"4":"?",why="OK"};};
      await ManualNote(new MessageIn{id=data.notes[0].id});
      await Solve(new Question{body="2 + 2"});
      Expect(calls==0&&!data.drafts.Any()&&!data.prepare,"no request or draft while disconnected");
      await Js("$('aiProvider').value='key';$('aiProvider').dispatchEvent(new Event('change'))");
      await WaitJs("state.ai.provider==='key'&&!$('keyPanel').hidden&&$('checkAI').disabled","key required");
      await Js("$('aiKey').value='SAMPLE_'+String(7).repeat(21);$('saveKey').click()");
      await WaitJs("state.ai.hasKey&&!$('aiKey').value&&!JSON.stringify(state).includes('SAMPLE_')&&!JSON.stringify(localStorage).includes('SAMPLE_')","secret never returned to page");
      Expect(Models.KeyValid(Data.Load().apiKey)&&!Encoding.UTF8.GetString(File.ReadAllBytes(Data.State)).Contains("SAMPLE_"),"API key protected");
      await Js("$('aiMode').value='mimo';$('aiMode').dispatchEvent(new Event('change'))");
      await WaitJs("state.ai.mode==='mimo'&&$('sourcePrivacy').textContent.includes('MiMo')&&!$('sourcePrivacy').textContent.includes('Hy4')","single model and matching disclosure");
      await TestConnection();
      Expect(calls==1&&!CanCompare&&!connectionError,"single-model check cannot unlock filling");
      await WaitJs("!state.working&&!$('forgetKey').disabled&&state.ai.status==='Модель ответила верно'","test is complete");
      await Js("$('aiProvider').value='disabled';$('aiProvider').dispatchEvent(new Event('change'))");
      await WaitJs("state.ai.provider==='disabled'&&state.ai.hasKey&&!$('forgetKey').hidden&&$('forgetKey').getBoundingClientRect().width>0","can forget stored key even when switched off");
      await Js("$('forgetKey').click()");
      await WaitJs("$('confirm').open","deletion requires confirmation");
      await Js("$('yes').click()");
      await WaitJs("!$('confirm').open&&$('confirm').returnValue==='ok'","confirmed deletion");
      await WaitJs("state.ai.provider==='disabled'&&!state.ai.hasKey","key deletion");
      await Js("$('aiProvider').value='free';$('aiProvider').dispatchEvent(new Event('change'));$('aiMode').value='both';$('aiMode').dispatchEvent(new Event('change'))");
      await WaitJs("state.ai.provider==='free'&&state.ai.mode==='both'","both free models");
      await TestConnection();askWritten=previous;
      Expect(calls==3&&CanCompare&&!connectionError,"synthetic model check");
      await CheckFallback();
      connection="";data.alerts=new Alerts();Send();
      await Js("show('toast',false)");
      await SavePreview("connection");
      await Js("$('moveOpen').click()");
      await WaitJs("$('moveNotes').open&&$('moveList').querySelectorAll('input:checked').length===4","ready records available to transfer");
      await Js(@"(async()=>{
        const rows=[work.notes[0]],pack=await transfer.seal(rows);
        const restored=await transfer.unseal(pack.file,pack.code);
        window.packSafe=!pack.file.includes(rows[0].subject)&&!pack.file.includes(pack.code)&&restored[0].answer===rows[0].answer&&!('url' in restored[0]);
        try{await transfer.unseal(pack.file,(pack.code[0]==='1'?'2':'1')+pack.code.slice(1))}catch{window.packWrongCode=true}
        try{await transfer.unseal(pack.file.slice(0,22)+(pack.file[22]==='p'?'r':'p')+pack.file.slice(23),pack.code)}catch{window.packTampered=true}
      })()");
      await WaitJs("window.packSafe&&window.packWrongCode&&window.packTampered","authenticated transfer format and reject wrong code");
      await Js("$('moveNotes').close()");
      var toLoad=new Note{subject="История",due=dayKey,task="Записать одну дату",answer="1147 г."};
      LoadPackage(new MessageIn{rows=new System.Collections.Generic.List<Note>{toLoad}});
      toLoad.answer="0000 г.";
      LoadPackage(new MessageIn{rows=new System.Collections.Generic.List<Note>{toLoad}});
      Expect(data.notes.Single(x=>x.transferred).answer=="1147 г.","no overwrite by imported answers");
      data.notes.RemoveAll(x=>x.transferred);Send();
      await Js("$('settingsModal').close();$('designBtn').click();$('resetLook').click();$('yes').click()");
      await WaitJs("document.documentElement.dataset.theme==='glass'&&$('homeWidgets').hidden&&JSON.parse(localStorage['cdz.look']).accent==='auto'","appearance reset");
      await Js("$('themes').close()");
      var full=ClientSize;var min=MinimumSize;MinimumSize=Size.Empty;
      foreach(var size in new[]{new Size(320,640),new Size(360,800),new Size(412,915),new Size(680,720),new Size(681,720),new Size(720,580),new Size(1100,768)}){
        ClientSize=size;Arrange();await Task.Delay(250);
        await WaitJs("document.documentElement.scrollWidth<=innerWidth+1&&$('canvas').scrollWidth<=$('canvas').clientWidth+1","agenda width "+size.Width);
        if(size.Width<=680){
          await WaitJs("$('phoneNav').clientHeight>35&&$('phoneWeek').children.length===7","phone navigation "+size.Width);
          if(size.Width==360||size.Width==412)await SavePreview("mobile-"+size.Width);
          await Js("$('phoneCalendar').click()");
          await WaitJs("$('calendarPopup').open&&$('phoneMonth').contains($('monthCalendar'))","phone date picker "+size.Width);
          await Js("$('calendarPopup').close()");
        }else{
          await WaitJs("document.title==='Next · Задания из МЭШ'&&(()=>{const b=document.querySelector('#rail .brand');return b.textContent.trim()==='Next'&&b.querySelector('img').naturalWidth>0&&b.clientWidth>0&&b.scrollWidth<=b.clientWidth+1})()","Next and its icon fit the sidebar at "+size.Width);
        }
        await Js("$('designBtn').click()");
        foreach(string pane in new[]{"tone","wall","blocks","type"}){
          await Js("document.querySelector('[data-visual="+pane+"]').click()");
          await WaitJs("$('themes').scrollWidth<=$('themes').clientWidth+1&&document.querySelector('#themes .studioContent').scrollWidth<=document.querySelector('#themes .studioContent').clientWidth+1","preferences "+pane+" at "+size.Width);
          if(size.Width==360)await SavePreview("mobile-"+pane);
        }
        await Js("$('themes').close();$('prefs').click()");
        foreach(string pane in new[]{"base","ai","alerts"}){
          await Js("document.querySelector('[data-pref="+pane+"]').click()");
          await WaitJs("$('settingsModal').scrollWidth<=$('settingsModal').clientWidth+1","settings "+pane+" at "+size.Width);
          if(pane=="base"){
            await WaitJs("$('updates').scrollWidth<=$('updates').clientWidth+1&&$('checkUpdate').getBoundingClientRect().right<=innerWidth","update controls fit "+size.Width);
            if(size.Width==360)await SavePreview("updates-mobile");
          }
        }
        await Js("$('settingsModal').close();document.querySelector('#written .task').click()");
        await WaitJs("$('canvas').scrollWidth<=$('canvas').clientWidth+1","opened answer fits "+size.Width);
        if(size.Width==360)await SavePreview("mobile-expanded");
        await Js("document.querySelector('#written .task').click();view('workspace')");
        await WaitJs("$('canvas').scrollWidth<=$('canvas').clientWidth+1","workspace fits "+size.Width);
        await Js("view('agenda')");
      }
      ClientSize=full;MinimumSize=min;Arrange();await Task.Delay(250);
      await Js("$('designBtn').click();document.querySelector('[data-visual=tone]').click();$('themes').close()");
      await WaitJs("!window.cdzFailure&&$('monthCalendar').parentElement===$('rail')","no JavaScript runtime errors");
      data.memos.Clear();Save();Send();
      await Task.Delay(200);
      await Showcase();
    }
  }
}
#endif
