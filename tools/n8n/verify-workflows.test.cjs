const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const crypto = require('node:crypto');
const root = path.resolve(__dirname,'../../integrations/n8n');
const load = file => JSON.parse(fs.readFileSync(path.join(root,file),'utf8'));
const ingress = load('00-guarded-ingress.json');
const approved = load('01-approved-invitation.fake.json');
const confirmed = load('02-booking-confirmation.fake.json');
const fixtures = load('synthetic-events.json');
const secret = crypto.randomBytes(32).toString('hex'); // Ephemeral synthetic secret; never logged.
const epoch = 1800000000;
class FixedDate extends Date {static now(){return epoch*1000;}}
async function execute(node,items,env={CVFLOW_N8N_TEST_SECRET:secret},allowCrypto=true) {
  const context = vm.createContext({$input:{first:()=>items[0],all:()=>items},$env:env,Buffer,URL,URLSearchParams,Date:FixedDate,
    require:name=>{if(name!=='crypto'||!allowCrypto)throw new Error('Module unavailable'); return crypto;}});
  const result = await new vm.Script('(async function(){'+node.parameters.jsCode+'})()').runInContext(context,{timeout:1000});
  return JSON.parse(JSON.stringify(result));
}
function signed(value=fixtures.approved,timestamp=String(epoch)) {
  const bytes=Buffer.from(typeof value==='string'?value:JSON.stringify(value),'utf8');
  return {json:{headers:{'x-cvflow-timestamp':timestamp,'x-cvflow-signature':crypto.createHmac('sha256',secret).update(timestamp+'.','ascii').update(bytes).digest('hex')}},binary:{data:{data:bytes.toString('base64'),mimeType:'application/json'}}};
}
const check = async (item,status,env,allow) => {
  const result=await execute(ingress.nodes[1],[item],env,allow);
  assert.equal(result[0].json.statusCode,status);
  assert.equal(result[0].json.response.accepted,false);
  assert.equal(JSON.stringify(result).includes('InvitationUrl'),false);
  return result;
};
for(const flow of [ingress,approved,confirmed]) test('JSON structure and safety: '+flow.name,()=>{
  assert.equal(flow.active,false);
  const names=new Set(flow.nodes.map(n=>n.name));
  assert.equal(names.size,flow.nodes.length);
  assert.equal(new Set(flow.nodes.map(n=>n.id)).size,flow.nodes.length);
  for(const [source,outputs] of Object.entries(flow.connections)){
    assert.ok(names.has(source));
    for(const output of outputs.main)for(const link of output)assert.ok(names.has(link.node));
  }
  const reachable=new Set([flow.nodes[0].name]);
  for(const node of flow.nodes)for(const output of flow.connections[node.name]?.main||[])for(const link of output){assert.ok(reachable.has(node.name));reachable.add(link.node);}
  assert.equal(reachable.size,flow.nodes.length);
  for(const node of flow.nodes){
    assert.equal(node.credentials,undefined);
    assert.ok(['n8n-nodes-base.webhook','n8n-nodes-base.code','n8n-nodes-base.respondToWebhook','n8n-nodes-base.manualTrigger'].includes(node.type));
    if(node.type==='n8n-nodes-base.code')new vm.Script('(async function(){'+node.parameters.jsCode+'})()');
  }
  assert.equal(flow.settings.saveDataSuccessExecution,'none');
  assert.equal(flow.settings.saveDataErrorExecution,'none');
});
test('Single ingress uses POST raw body and explicit response',()=>{
  const p=ingress.nodes[0].parameters;
  assert.equal(p.httpMethod,'POST');assert.equal(p.options.rawBody,true);assert.equal(p.responseMode,'responseNode');
  assert.equal(ingress.nodes.at(-1).parameters.options.responseCode,'={{ $json.statusCode }}');
});
test('Valid approved delivery is blocked without durable acceptance',()=>check(signed(),503));
test('Valid confirmed delivery is blocked without durable acceptance',()=>check(signed(fixtures.confirmed),503));
test('Duplicate and concurrent deliveries never acknowledge or run effects',async()=>{
  const results=await Promise.all(Array.from({length:25},()=>check(signed(),503)));
  for(const result of results)assert.equal(result[0].json.response.error,'DURABLE_DEDUPLICATION_NOT_CONFIGURED');
});
test('Fresh timestamp and changed invitation token remain blocked',()=>{
  const changed=structuredClone(fixtures.approved);changed.payload.InvitationUrl+='-RETRY';
  return check(signed(changed,String(epoch+1)),503);
});
test('Missing private test secret fails closed',()=>check(signed(),503,{}));
test('Crypto module unavailable fails closed',()=>check(signed(),503,undefined,false));
test('Parsed body without raw bytes fails closed',()=>check({json:{body:fixtures.approved,headers:signed().json.headers}},503));
test('Wrong signature rejected',()=>{const i=signed();i.json.headers['x-cvflow-signature']='0'.repeat(64);return check(i,401);});
test('Missing signature rejected',()=>{const i=signed();delete i.json.headers['x-cvflow-signature'];return check(i,401);});
test('Malformed signature rejected',()=>{const i=signed();i.json.headers['x-cvflow-signature']='z'.repeat(64);return check(i,401);});
test('Tampered exact raw bytes rejected',()=>{const i=signed();i.binary.data.data=Buffer.from(JSON.stringify(fixtures.approved)+' ').toString('base64');return check(i,401);});
test('Tampered signed timestamp rejected',()=>{const i=signed();i.json.headers['x-cvflow-timestamp']=String(epoch+1);return check(i,401);});
test('Stale and future timestamps rejected',async()=>{await check(signed(undefined,String(epoch-301)),401);await check(signed(undefined,String(epoch+301)),401);});
test('Replay-window boundaries accepted only as blocked preparation',async()=>{await check(signed(undefined,String(epoch-300)),503);await check(signed(undefined,String(epoch+300)),503);});
test('Malformed JSON rejected after authentication',()=>check(signed('{invalid'),400));
test('Unknown event type rejected',()=>check(signed({...fixtures.approved,eventType:'CandidateShortlisted'}),400));
test('Missing booked SlotId rejected',()=>{const value=structuredClone(fixtures.confirmed);delete value.payload.SlotId;return check(signed(value),400);});
test('Invitation URL cannot target remote plain HTTP',()=>{const value=structuredClone(fixtures.approved);value.payload.InvitationUrl='http://remote.example.invalid/#interview=fake';return check(signed(value),400);});
test('Oversized raw body rejected',()=>check(signed(' '.repeat(65537)),413));
test('Invitation fake flow completes without send or invented callback',async()=>{
  const fixture=await execute(approved.nodes[1],[{json:{}}]);
  const output=await execute(approved.nodes[2],fixture);
  assert.equal(output[0].json.fakeGmail.sent,false);
  assert.equal(output[0].json.callback,null);
  assert.equal(output[0].json.fakeGmail.recipient,fixtures.approved.payload.RecipientEmail);
  assert.match(output[0].json.fakeGmail.recipient,/\.invalid$/);
  await assert.rejects(execute(approved.nodes[2],[{json:{syntheticOnly:false,envelope:fixtures.approved}}]),/SYNTHETIC_APPROVAL_ONLY/);
  const changed=structuredClone(fixtures.approved);changed.payload.RecipientEmail='person@example.com';
  await assert.rejects(execute(approved.nodes[2],[{json:{syntheticOnly:true,envelope:changed}}]),/INVALID_SYNTHETIC_APPROVAL/);
});
test('Booking fake flow uses payload recipient and UTC slot in unsigned preview without HTTP',async()=>{
  let items=[{json:{}}];
  for(const node of confirmed.nodes.slice(1))items=await execute(node,items);
  const j=items[0].json;
  assert.equal(j.fakeCalendar.created,false);assert.equal(j.fakeGmail.sent,false);assert.equal(j.callbackPreview.sent,false);
  assert.equal(j.fakeGmail.recipient,fixtures.confirmed.payload.RecipientEmail);
  assert.equal(j.fakeCalendar.startTimeUtc,fixtures.confirmed.payload.StartTimeUtc);
  assert.equal(j.fakeCalendar.endTimeUtc,fixtures.confirmed.payload.EndTimeUtc);
  const preview=j.callbackPreview,body=JSON.parse(preview.rawBody);
  assert.equal(body.EventType,'InterviewCalendarCreated');assert.equal(body.InterviewId,fixtures.confirmed.payload.InterviewId);
  assert.equal(body.SlotId,fixtures.confirmed.payload.SlotId);assert.equal(body.EventId,'n8n-calendar:'+fixtures.confirmed.eventId);
  assert.equal(preview.path,'/api/webhooks/n8n/interview-events');
  assert.equal(preview.hmacRequired,true);assert.equal(preview.signatureIncluded,false);
  assert.equal(preview.headers['x-cvflow-signature'],undefined);assert.equal(preview.headers['x-cvflow-timestamp'],undefined);
  const retry=await execute(confirmed.nodes.at(-1),[{json:j}]);
  assert.equal(JSON.parse(retry[0].json.callbackPreview.rawBody).EventId,body.EventId);
  const changed=structuredClone(fixtures.confirmed);changed.payload.StartTimeUtc='2030-04-05T10:00:00+07:00';
  await assert.rejects(execute(confirmed.nodes[2],[{json:{syntheticOnly:true,envelope:changed}}]),/SYNTHETIC_CONFIRMATION_ONLY/);
});
