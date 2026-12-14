'use strict';
// Generate an ephemeral, wholly fictional test package using the actual desktop
// export implementation. Only -TestMode includes it in the Android application.
const fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const crypto=require('node:crypto').webcrypto;
const context=vm.createContext({crypto,btoa,atob,TextEncoder,TextDecoder,window:{}});
const root=path.dirname(__dirname);
const load=name=>vm.runInContext(fs.readFileSync(path.join(root,name),'utf8'),context);
load('tests/mobile-demo.js');
load('ui/transfer.js');
(async()=>{
  const mock=context.window.phoneFixture(new Date(Date.now()+10800000).toISOString().slice(0,10));
  context.rows=mock.notes.map(({subject,due,task,answer,mark})=>({subject,due,task,answer,mark}));
  const pack=await vm.runInContext('transfer.seal(rows)',context);
  fs.writeFileSync(process.argv[2],pack.code+'\n'+pack.file,'ascii');
})().catch(err=>{console.error(err);process.exitCode=1});
