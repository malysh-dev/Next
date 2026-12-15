using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Run the exact assets from the signed APK with an in-memory stand-in for
// WebMessagePort. The test is offline and has its own temporary user profile.
class PhoneHost : Form {
    readonly WebView2 web=new WebView2{Dock=DockStyle.Fill};
    readonly string assets;
    readonly bool demo;
    int passed;
    Task<string> Js(string js){return web.CoreWebView2.ExecuteScriptAsync(js);}
    async Task Expect(string expression,string label){
        for(int i=0;i<60;i++){
            if(await Js("!!("+expression+")")=="true"){
                Console.WriteLine("OK "+label);passed++;return;
            }
            await Task.Delay(80);
        }
        throw new Exception("FAIL "+label+" / "+await Js("JSON.stringify([window.failures,window.events,$('moveStatus').textContent,$('moveNotes').open,$('moveSecret').textContent.length,$('makePack').disabled,$('moveList').childElementCount])"));
    }
    const string Bridge=@"(()=>{
      const c=new MessageChannel(),p=c.port1;
      window.events=[];window.saved={};
      window.fromHost=m=>p.postMessage(JSON.stringify(m));
      p.onmessage=e=>{
        const m=JSON.parse(e.data);events.push(m.op);
        let result=true;
        if(m.op==='boot')result={data:JSON.parse(sessionStorage.getItem('snapshot')||'{}'),hasKey:false};
        if(m.op==='visit')result={state:'login'};
        if(m.op==='ready'||m.op==='autoUpdate'||m.op==='checkUpdate'){
          if(m.op==='autoUpdate')sessionStorage.updates=String(m.value);
          fromHost({type:'update',current:'3.2.0',enabled:sessionStorage.updates!=='false',phase:m.op==='checkUpdate'||sessionStorage.updates!=='false'?'latest':'idle'});
        }
        if(m.op==='save'){saved=m.snapshot;sessionStorage.setItem('snapshot',JSON.stringify(saved))}
        if(m.op==='read')result={state:'ok',editable:true,mode:'text',body:'Сколько будет два плюс два?',options:[]};
        if(m.ticket)fromHost({type:'reply',ticket:m.ticket,result});
      };
      window.dispatchEvent(new MessageEvent('message',{source:window,data:'unexpected',ports:[new MessageChannel().port2]}));
      window.dispatchEvent(new MessageEvent('message',{data:'cdz-android-3',ports:[c.port2]}));
    })()";
    async Task Exercise(){
        await Js(Bridge);
        await Expect("state.ready&&events.includes('ready')&&!state.scanning","phone handshake");
        await Expect("$('schoolSetup').open&&$('saveShelf').disabled&&$('catalogList').clientWidth>240","phone onboarding");
        await Js("fromHost({type:'androidBack'});document.querySelector('[data-book$=\"-math\"]').click();$('saveShelf').click()");
        await Expect("!$('schoolSetup').open&&saved.shelf.picks[0].code==='math'","phone saves textbook");
        await Js("$('phoneSettings').click();$('autoUpdate').click()");
        await Expect("!$('autoUpdate').checked&&sessionStorage.updates==='false'&&$('updateHint').textContent.includes('вручную')","phone toggle off");
        await Js("$('checkUpdate').click()");
        await Expect("!$('autoUpdate').checked&&$('updateStatus').textContent.includes('последняя версия')","phone manual update check");
        await Js("$('autoUpdate').click();$('settingsModal').close()");
        await Expect("sessionStorage.updates==='true'","phone toggle on");
        await Js("view('booksPage');$('editShelf').click();fromHost({type:'androidBack'});view('agenda')");
        await Expect("!$('schoolSetup').open&&work.shelf.picks.length===1","back cancels edit");
        await Expect("window.cdzBridge&&$('phoneSettings').getBoundingClientRect().width>0&&!$('phoneHead').hidden","phone navigation");
        await Expect("!$('aiProvider').querySelector('[value=free]')&&state.ai.provider==='disabled'","no CLI or default key");
        if(demo){
            await Expect("work.notes.length===4&&state.items.length===2&&$('written').children.length>=4","demo fixtures");
            await Js("document.querySelector('#written .task').click()");
            await Expect("$('written').innerText.includes('x = 6')","expanded exercise");
        }else{
            await Expect("work.notes.length===0&&state.items.length===0&&state.stage==='login'&&!$('connect').hidden","empty release");
            await Js("$('connect').click()");
            await Expect("events.includes('open')","connect diary");
        }
        await Js("$('phoneCalendar').click()");
        await Expect("$('calendarPopup').open&&$('phoneMonth').contains($('monthCalendar'))","open calendar");
        await Js("fromHost({type:'androidBack'})");
        await Expect("!$('calendarPopup').open&&$('rail').contains($('monthCalendar'))","android back closes calendar");
        await Js("$('phoneStyle').click();document.querySelector('[data-theme-choice=ink]').click();$('themes').close()");
        await Expect("document.documentElement.dataset.theme==='ink'&&saved.theme==='ink'","phone saves black theme");
        await Js("$('phoneSettings').click();$('toAI').click();$('aiProvider').value='key';$('aiProvider').dispatchEvent(new Event('change'))");
        await Expect("$('settingsModal').open&&!$('keyPanel').hidden&&$('checkAI').disabled&&!$('aiKey').value","no key supplied");
        await Js("$('aiProvider').value='disabled';$('aiProvider').dispatchEvent(new Event('change'));$('settingsModal').close();$('phoneSettings').click();$('moveOpen').click()");
        await Expect("$('moveNotes').open&&!$('moveImport').hidden&&$('moveExport').hidden","phone defaults to import");
        await Js("$('moveNotes').close();$('addBtn').click();$('newSubject').value='Физика';$('newTask').value='Расстояние за 2 с при скорости 3 м/с';$('addForm').requestSubmit()");
        await Expect("!$('addModal').open&&work.notes.some(n=>n.subject==='Физика')","add homework");
        await Js("editOwn(work.notes.find(n=>n.subject==='Физика'));$('ownText').value='6 м';$('ownText').dispatchEvent(new Event('input'));$('saveText').click()");
        await Expect("saved.notes.some(n=>n.answer==='6 м'&&n.state==='own')","write offline");
        await Js("openSource(work.notes.find(n=>n.subject==='Физика'));$('sourceBody').value='Условие';$('sourceBody').dispatchEvent(new Event('input'));$('submitSource').click()");
        await Expect("$('sourceModal').open&&$('settingsModal').open&&!$('aiSection').hidden","keep source while setting up AI");
        await Js("fromHost({type:'androidBack'})");
        await Expect("!$('settingsModal').open&&$('sourceModal').open&&$('sourceBody').value==='Условие'","return to preserved source");
        await Js("$('sourceModal').close()");
        await Js("$('phoneSettings').click();$('moveOpen').click();$('moveOut').click();$('makePack').click()");
        await Expect("events.includes('savePackage')&&!$('secretPanel').hidden&&$('moveSecret').textContent.length===39","export encrypted file");
        await Js("$('moveNotes').close();view('workspace');fromHost({type:'site',host:'uchebnik.mos.ru',exam:true,inTest:true,page:'/exam/100'})");
        await Expect("!$('read').hidden&&!$('tabs').hidden&&!$('inTest').hidden","Android test tab");
        await Js("fromHost({type:'takeQuestion'})");
        await Expect("$('body').value==='Сколько будет два плюс два?'&&stamp","read from mock exam");
        await Js("$('inTest').click()");
        await Expect("events.includes('tab')","return to exam");
        await Js("fromHost({type:'site',host:'uchebnik.mos.ru',exam:false,inTest:false,page:'/exam/100'})");
        await Expect("!$('inTest').hidden&&!$('tabs').hidden&&$('inDiary').hidden&&$('closeTest').hidden","return to in-place exam");
        await Js("fromHost({type:'androidBack'})");
        await Expect("page==='agenda'","back to agenda");
        await Js("$('phoneSettings').click();$('testAlert').click();$('settingsModal').close();$('phoneStyle').click();$('showWidget').click()");
        await Expect("events.includes('testAlert')&&events.includes('widget')","native widget and notification");
        foreach(int width in new[]{320,360,412,580,788}){
            ClientSize=new Size(width,720);await Task.Delay(180);
            await Expect("document.documentElement.scrollWidth<=innerWidth+1&&$('canvas').scrollWidth<=$('canvas').clientWidth+1","phone width "+width);
        }
        await Expect("failures.length===0&&events.every(op=>!['ask','resource','key'].includes(op))","no JS errors or remote requests");
        if(demo){
            ClientSize=new Size(400,820);
            await Js("sessionStorage.clear();localStorage.clear()");
            for(int round=1;round<=2;round++){
                var core=web.CoreWebView2;
                var finished=new TaskCompletionSource<bool>();
                core.NavigationCompleted+=(s,e)=>finished.TrySetResult(e.IsSuccess);
                core.Reload();
                if(await Task.WhenAny(finished.Task,Task.Delay(10000))!=finished.Task||!finished.Task.Result)throw new Exception("Test page did not reload");
                await Js(Bridge);
                await Expect("state.ready&&events.includes('ready')","demo restart "+round);
                await Js("console.info=t=>window.deviceReport=t;window.checkPhone("+round+")");
                for(int n=0;n<150;n++){
                    if(await Js("!!window.deviceReport")=="true")break;
                    await Task.Delay(100);
                }
                Console.WriteLine(await Js("window.deviceReport"));
                await Expect("window.deviceReport?.startsWith('Device checks passed "+round+" ')&&failures.length===0","emulator script round "+round);
            }
        }
        Console.WriteLine("PASS "+passed+" Android WebView asset checks ("+(demo?"demo":"release")+")");
    }
    public PhoneHost(string path){
        assets=Path.GetFullPath(path);
        demo=File.Exists(Path.Combine(assets,"mobile-demo.js"));
        ShowInTaskbar=false;Opacity=0.01;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;Location=new Point(-9000,-9000);
        ClientSize=new Size(360,780);Controls.Add(web);
        Shown+=async (sender,args)=>{
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetDirectoryName(assets),"profile"));
                await web.EnsureCoreWebView2Async(env);
                var core=web.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("dev.malysh.cdz",assets,CoreWebView2HostResourceAccessKind.DenyCors);
                core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=(s,e)=>{
                    if(!e.Request.Uri.StartsWith("https://dev.malysh.cdz/",StringComparison.Ordinal))
                      e.Response=env.CreateWebResourceResponse(new MemoryStream(),403,"Test offline","Content-Type: text/plain");
                };
                await core.AddScriptToExecuteOnDocumentCreatedAsync(@"window.failures=[];addEventListener('error',e=>failures.push(e.message));addEventListener('unhandledrejection',e=>failures.push(String(e.reason)))");
                var navigated=new TaskCompletionSource<bool>();
                core.NavigationCompleted+=(s,e)=>navigated.TrySetResult(e.IsSuccess);
                core.Navigate("https://dev.malysh.cdz/index.html");
                if(await Task.WhenAny(navigated.Task,Task.Delay(30000))!=navigated.Task||!navigated.Task.Result)throw new Exception("Cannot load assets");
                await Exercise();Environment.ExitCode=0;
            }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
            finally{Close();}
        };
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        Environment.ExitCode=1;
        Application.Run(new PhoneHost(args[0]));
    }
}
