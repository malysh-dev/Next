'use strict';
// A single MessagePort is delivered by MainActivity only to the local UI's main
// document. Diary pages, YouTube frames and external tabs never get a port.
if(location.origin==='https://dev.malysh.cdz'&&window.top===window){
  (()=>{
    let port;const backlog=[],listeners=[];
    window.cdzBridge={
      postMessage(value){if(port)port.postMessage(JSON.stringify(value));else backlog.push(value)},
      addEventListener(type,fn){if(type==='message')listeners.push(fn)}
    };
    window.addEventListener('message',e=>{
      if(port||e.data!=='cdz-android-3'||e.source||e.ports.length!==1)return;
      port=e.ports[0];
      port.onmessage=event=>{
        let data;
        try{data=JSON.parse(event.data)}catch{return}
        listeners.forEach(fn=>fn({data}));
      };
      for(const value of backlog.splice(0))port.postMessage(JSON.stringify(value));
    });
  })();
}
