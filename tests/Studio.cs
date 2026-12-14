#if TESTS
using System;
using System.IO;
using System.Linq;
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
        const desk={...state,items:state.items.map(copyRow),lastCheck:'15.03.2027 15:18',lastGood:'15.03.2027 15:18'};
        window.demoRender=()=>{
          updateWork(sample);state=desk;studio.syncState(desk);manualDay=false;expanded.clear();month='';daySignature='';calSignature='';render();$('canvas').scrollTop=0;
        };
        demoRender();
      })()");
      await WaitJs("chosen==='2027-03-16'&&state.lastGood==='15.03.2027 15:18'&&document.querySelectorAll('.task').length===6","synthetic documentation data");
      await SavePreview("showcase-desk");
      await Js("$('designBtn').click();document.activeElement.blur()");
      await SavePreview("showcase-style");
      await Js("$('themes').close();$('collapse').click();document.querySelector('[data-theme-choice=ink]').click()");
      await WaitJs("work.theme==='ink'","black showcase");
      await Js("demoRender();document.querySelector('#written .task').click()");
      await SavePreview("showcase-ink");
      await Js("$('collapse').click();document.querySelector('[data-theme-choice=ice]').click()");
      await WaitJs("work.theme==='ice'","light showcase");
      ClientSize=new Size(390,844);Arrange();await Task.Delay(180);
      await Js("demoRender();document.querySelector('#written .task').click()");
      await SavePreview("showcase-phone");
      ClientSize=full;MinimumSize=min;Arrange();
      await Js("document.querySelector('[data-theme-choice=glass]').click();delete window.demoRender;expanded.clear();manualDay=false;month='';daySignature='';calSignature='';");
      await WaitJs("work.theme==='glass'&&work.today!=='2027-03-15'||work.theme==='glass'&&state.lastGood!=='15.03.2027 15:18'","restore normal profile");
    }
    async Task WaitJs(string condition,string name,int seconds=5){
      for(int i=0;i<seconds*10;i++){
        if(await Js("Boolean("+condition+")")=="true"){Expect(true,name);return;}
        await Task.Delay(100);
      }
      throw new Exception("FAIL "+name+" "+await Js("({width:innerWidth, height:innerHeight, ready:document.readyState, notice:$('notice')?.innerText, toast:$('toast')?.innerText, err:window.cdzFailure})"));
    }
    async Task CheckStudio(){
      pulse.Stop();
      await Js("window.cdzFailure='';window.onerror=message=>{window.cdzFailure=String(message)};window.onunhandledrejection=e=>{window.cdzFailure=String(e.reason)};");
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
      await Js("(()=>{const c=document.createElement('canvas');c.width=48;c.height=36;const context=c.getContext('2d');context.fillStyle='#386742';context.fillRect(0,0,48,36);c.toBlob(blob=>studio.setMedia(blob,true));})()");
      await WaitJs("document.documentElement.dataset.scene==='personal'&&$('wallMedia').querySelector('img')?.naturalWidth===48","custom image");
      await Js("$('themes').close();$('collapse').click()");
      ui.CoreWebView2.Reload();await Task.Delay(650);
      await WaitJs("state.ready&&document.documentElement.classList.contains('collapsed')&&$('wallMedia').querySelector('img')?.naturalWidth===48&&document.documentElement.dataset.theme==='glass'","image and sidebar survive reload");
      await Js("$('collapse').click();$('designBtn').click();document.querySelector('[data-visual=wall]').click();$('unloadWall').click()");
      await WaitJs("!$('wallMedia').childElementCount&&$('unloadWall').hidden","remove file");
      await Js(@"(()=>{
        const canvas=document.createElement('canvas');canvas.width=80;canvas.height=64;
        const ctx=canvas.getContext('2d'),stream=canvas.captureStream(12);
        const recorder=new MediaRecorder(stream,{mimeType:'video/webm;codecs=vp8'}),chunks=[];
        recorder.ondataavailable=ev=>chunks.push(ev.data);
        recorder.onstop=()=>{stream.getTracks().forEach(x=>x.stop());studio.setMedia(new Blob(chunks,{type:'video/webm'}),true).catch(e=>window.cdzFailure=e.message)};
        recorder.start();let i=0;
        const loop=setInterval(()=>{ctx.fillStyle=i%2?'#606':'#406';ctx.fillRect(0,0,80,64);if(++i===9){clearInterval(loop);recorder.stop()}},90);
      })()");
      await WaitJs("$('wallMedia').querySelector('video')?.readyState>=2&&$('wallMedia').firstChild.muted&&$('wallMedia').firstChild.loop","local video muted loop",12);
      await Js("studio.receive({type:'visibility',visible:false})");
      await WaitJs("$('wallMedia').firstChild.paused","hidden video stops");
      await Js("studio.receive({type:'visibility',visible:true});$('playWall').click()");
      await WaitJs("$('wallMedia').firstChild.paused&&!JSON.parse(localStorage['cdz.look']).play","video switch paused");
      await Js("$('unloadWall').click()");
      await WaitJs("!$('wallMedia').childElementCount","remove video");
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
      foreach(var size in new[]{new Size(320,640),new Size(360,800),new Size(412,915),new Size(680,720),new Size(720,580),new Size(1100,768)}){
        ClientSize=size;Arrange();await Task.Delay(250);
        await WaitJs("document.documentElement.scrollWidth<=innerWidth+1&&$('canvas').scrollWidth<=$('canvas').clientWidth+1","agenda width "+size.Width);
        if(size.Width<=680){
          await WaitJs("$('phoneNav').clientHeight>35&&$('phoneWeek').children.length===7","phone navigation "+size.Width);
          if(size.Width==360||size.Width==412)await SavePreview("mobile-"+size.Width);
          await Js("$('phoneCalendar').click()");
          await WaitJs("$('calendarPopup').open&&$('phoneMonth').contains($('monthCalendar'))","phone date picker "+size.Width);
          await Js("$('calendarPopup').close()");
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
