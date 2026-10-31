'use strict';
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const {startFixtureService}=require('./fixture-service.cjs');
const fixtures=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/synthetic-events.json'),'utf8'));
const output='D:/CVFlow/scratch/n8n-runtime-evidence';fs.mkdirSync(output,{recursive:true});
const receipt={observedUtc:new Date().toISOString(),passed:0,failed:0,blocked:0,cases:[],realEffects:false,n8nRuntimeVerified:false,mainCvflowIntegrated:false};
let service,stage='n8n-health-prerequisite';
async function run(){
 const health=await fetch('http://127.0.0.1:5678/healthz',{signal:AbortSignal.timeout(5000),redirect:'error'});
 if(health.status!==200)throw Error('N8N_HEALTH_PREREQUISITE');
 const directory=fs.mkdtempSync('D:/CVFlow/.local/n8n-temp/n8n-runtime-');
 const filename=path.join(directory,'ledger.sqlite'),key=crypto.randomBytes(32);
 stage='owned-adapter-prerequisite';service=await startFixtureService({filename,key});
 async function post(event,{stale=false,tamper=false}={}){
  const raw=Buffer.from(JSON.stringify(event)),timestamp=String(Math.floor(Date.now()/1000)-(stale?301:0));
  const signature=crypto.createHmac('sha256',key).update(timestamp+'.','ascii').update(raw).digest('hex');
  const response=await fetch('http://127.0.0.1:5678/webhook/cvflow/local-synthetic-events',{method:'POST',headers:{'content-type':'application/json','x-cvflow-timestamp':timestamp,'x-cvflow-signature':signature},body:tamper?Buffer.concat([raw,Buffer.from(' ')]):raw,signal:AbortSignal.timeout(15000),redirect:'error'});
  const data=await response.json();return {status:response.status,data};
 }
 function requireThat(condition){if(!condition)throw Error('RUNTIME_ASSERTION_FAILED');}
 function pass(name){receipt.cases.push({name,result:'PASS'});receipt.passed++;}
 stage='approved-delivery-and-duplicate';
 let result=await post(fixtures.approved);requireThat(result.status===200&&result.data.accepted===true&&result.data.duplicate===false&&result.data.syntheticOnly===true&&result.data.realEffects===false);
 result=await post(fixtures.approved);requireThat(result.status===200&&result.data.duplicate===true);requireThat(service.summary().effects===1);pass(stage);
 stage='booking-delivery-and-duplicate';
 result=await post(fixtures.confirmed);requireThat(result.status===200&&result.data.duplicate===false);
 result=await post(fixtures.confirmed);requireThat(result.status===200&&result.data.duplicate===true);requireThat(service.summary().events===2&&service.summary().effects===3);pass(stage);
 stage='tamper-stale-and-non-fixture-rejected';
 requireThat((await post(fixtures.approved,{tamper:true})).status===401);requireThat((await post(fixtures.approved,{stale:true})).status===401);
 requireThat((await post({...fixtures.approved,eventId:crypto.randomUUID()})).status===400);requireThat(service.summary().effects===3);pass(stage);
 stage='adapter-reopen-and-concurrent-duplicates';
 await service.close();service=undefined;service=await startFixtureService({filename,key});
 const responses=await Promise.all(Array.from({length:4},()=>post(fixtures.confirmed)));
 requireThat(responses.every(r=>r.status===200&&r.data.duplicate===true));requireThat(service.summary().events===2&&service.summary().effects===3);pass(stage);
 receipt.n8nRuntimeVerified=true;receipt.summary=service.summary();
}
(async()=>{
 try{await run();}
 catch{const prerequisite=stage.endsWith('prerequisite');receipt[prerequisite?'blocked':'failed']++;receipt.cases.push({name:stage,result:prerequisite?'BLOCKED':'FAIL',category:prerequisite?'PREREQUISITE_UNAVAILABLE':'RUNTIME_ASSERTION_OR_TRANSPORT_FAILURE'});process.exitCode=1;}
 finally{
  if(service)try{await service.close();}catch{receipt.failed++;receipt.cases.push({name:'owned-adapter-cleanup',result:'FAIL'});process.exitCode=1;}
  receipt.unexecuted=Math.max(0,4-receipt.passed-(receipt.failed?1:0));
  fs.writeFileSync(path.join(output,'runtime-'+Date.now()+'.json'),JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));
 }
})();
