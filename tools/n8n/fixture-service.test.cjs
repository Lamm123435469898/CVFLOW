'use strict';
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),crypto=require('node:crypto'),path=require('node:path');
const {startFixtureService,verifyTransport}=require('./fixture-service.cjs');
const fixtures=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/synthetic-events.json'),'utf8'));
const key=crypto.randomBytes(32);
function signed(event=fixtures.approved,timestamp=String(Math.floor(Date.now()/1000))){const raw=Buffer.from(JSON.stringify(event));return {timestamp,signature:crypto.createHmac('sha256',key).update(timestamp+'.','ascii').update(raw).digest('hex'),rawBodyBase64:raw.toString('base64')};}
test('signature binds exact bytes and timestamp; stale and non-fixture inputs denied',()=>{
 assert.ok(verifyTransport(signed(),key).event);
 const altered=signed();altered.rawBodyBase64=Buffer.from(JSON.stringify(fixtures.approved)+' ').toString('base64');assert.equal(verifyTransport(altered,key).statusCode,401);
 assert.equal(verifyTransport(signed(undefined,'1'),key).statusCode,401);
 assert.equal(verifyTransport(signed({...fixtures.approved,eventId:crypto.randomUUID()}),key).statusCode,400);
 const wrongRecipient=structuredClone(fixtures.approved);wrongRecipient.payload.RecipientEmail='real@example.com';assert.equal(verifyTransport(signed(wrongRecipient),key).statusCode,400);
 const wrongTime=structuredClone(fixtures.confirmed);wrongTime.payload.StartTimeUtc='2030-04-05T10:00:00+07:00';assert.equal(verifyTransport(signed(wrongTime),key).statusCode,400);
});
test('real loopback HTTP deliveries persist once across duplicates and service reopen',async()=>{
 const directory=fs.mkdtempSync('D:/CVFlow/.local/n8n-temp/service-test-'),filename=path.join(directory,'ledger.sqlite');
 let service=await startFixtureService({filename,key,port:0});
 const post=async(event)=>{const response=await fetch(service.origin+'/synthetic-delivery',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(signed(event)),signal:AbortSignal.timeout(5000)});return {status:response.status,json:await response.json()};};
 try{
  const first=await post(fixtures.approved);assert.equal(first.json.response.duplicate,false);assert.equal(first.json.response.eventId,fixtures.approved.eventId);
  const duplicates=await Promise.all(Array.from({length:8},()=>post(fixtures.approved)));for(const r of duplicates){assert.equal(r.status,200);assert.equal(r.json.response.duplicate,true);}
  await post(fixtures.confirmed);assert.deepEqual(service.summary(),{events:2,effects:3,realEffects:false});
 }finally{await service.close();}
 service=await startFixtureService({filename,key,port:0});
 try{assert.equal((await post(fixtures.confirmed)).json.response.duplicate,true);assert.equal(service.summary().effects,3);}finally{await service.close();}
});
test('raw HTTP keeps byte-sensitive signature semantics and rejects wrong origin',async()=>{
 const directory=fs.mkdtempSync('D:/CVFlow/.local/n8n-temp/raw-test-');
 const service=await startFixtureService({filename:path.join(directory,'ledger.sqlite'),key,port:0});
 try{
  const transport=signed(),body=Buffer.from(transport.rawBodyBase64,'base64');
  const headers={'content-type':'application/json','x-cvflow-timestamp':transport.timestamp,'x-cvflow-signature':transport.signature};
  const post=(bytes,extra={})=>fetch(service.origin+'/synthetic-raw-delivery',{method:'POST',headers:{...headers,...extra},body:bytes,signal:AbortSignal.timeout(5000)});
  assert.equal((await post(Buffer.concat([body,Buffer.from(' ') ]))).status,401);
  assert.equal((await post(body,{origin:'https://example.invalid'})).status,403);
  const response=await post(body);assert.equal(response.status,200);assert.equal((await response.json()).response.accepted,true);
  assert.deepEqual(service.summary(),{events:1,effects:1,realEffects:false});
 }finally{await service.close();}
});
test('generated runtime workflow keeps fixed raw-binary transport and inactive safe settings',()=>{
 const {workflow}=require('./build-local-durable-workflow.cjs');
 const exported=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/03-local-durable-synthetic.json'),'utf8'));
 assert.deepEqual(exported,workflow);assert.equal(exported.active,false);
 const httpNode=exported.nodes.find(n=>n.type==='n8n-nodes-base.httpRequest');
 assert.equal(httpNode.parameters.url,'http://127.0.0.1:5677/synthetic-raw-delivery');assert.equal(httpNode.parameters.contentType,'binaryData');
 assert.equal(exported.nodes[0].parameters.options.rawBody,true);assert.equal(exported.settings.saveDataSuccessExecution,'none');
 for(const node of exported.nodes){assert.equal(node.credentials,undefined);assert.notEqual(node.type,'n8n-nodes-base.code');}
});
test('accepted-but-unfinished fixture resumes after reopening without duplicate fake records',async()=>{
 const {SyntheticLedger}=require('./synthetic-ledger.cjs');
 const directory=fs.mkdtempSync('D:/CVFlow/.local/n8n-temp/unfinished-test-'),filename=path.join(directory,'ledger.sqlite');
 const initial=new SyntheticLedger(filename);initial.accept({syntheticOnly:true,envelope:fixtures.approved});assert.equal(initial.summary().effects,0);initial.close();
 const service=await startFixtureService({filename,key,port:0});
 try{
  const transport=signed();const response=await fetch(service.origin+'/synthetic-delivery',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(transport),signal:AbortSignal.timeout(5000)});
  assert.equal(response.status,200);assert.equal((await response.json()).response.duplicate,true);
  assert.deepEqual(service.summary(),{events:1,effects:1,realEffects:false});
 }finally{await service.close();}
});
