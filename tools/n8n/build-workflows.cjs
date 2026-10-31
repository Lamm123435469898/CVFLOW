// Rebuild inactive F1/F2 preparation artifacts. Uses Node built-ins only.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../../integrations/n8n');
const fixture = {
  approved: { eventId: '11111111-1111-4111-8111-111111111111', eventType: 'InterviewApproved', payload: {
    InterviewId: '22222222-2222-4222-8222-222222222222', Action: 'Approve',
    CandidateId: '33333333-3333-4333-8333-333333333333', JobId: '44444444-4444-4444-8444-444444444444',
    RecipientEmail: 'candidate@example.invalid',
    InvitationUrl: 'https://cvflow.example.invalid/#interview=SYNTHETIC-NOT-A-VALID-TOKEN'
  }},
  confirmed: { eventId: '55555555-5555-4555-8555-555555555555', eventType: 'InterviewConfirmed', payload: {
    InterviewId: '22222222-2222-4222-8222-222222222222', SlotId: '66666666-6666-4666-8666-666666666666', Action: 'Confirm',
    RecipientEmail: 'candidate@example.invalid', StartTimeUtc: '2030-04-05T03:00:00.0000000Z', EndTimeUtc: '2030-04-05T04:00:00.0000000Z'
  }}
};
const verify = `
const reject = (statusCode, error) => [{json:{statusCode,response:{accepted:false,error}}}];
let secret;
try { secret = $env.CVFLOW_N8N_TEST_SECRET; } catch { return reject(503,'TEST_SECRET_UNAVAILABLE'); }
if (typeof secret !== 'string' || !secret.trim()) return reject(503,'TEST_SECRET_UNAVAILABLE');
let crypto;
try { crypto = require('crypto'); } catch { return reject(503,'CRYPTO_UNAVAILABLE'); }
const item = $input.first();
// Webhook v2 rawBody supplies inline base64 binary.data. Never stringify parsed body for verification.
const encoded = item.binary?.data?.data;
if (typeof encoded !== 'string' || !/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(encoded))
  return reject(503,'RAW_BODY_UNAVAILABLE');
const bytes = Buffer.from(encoded,'base64');
if (bytes.length > 65536) return reject(413,'BODY_TOO_LARGE');
const headers = item.json.headers || {};
const timestamp = headers['x-cvflow-timestamp'];
const signature = headers['x-cvflow-signature'];
const now = Math.floor(Date.now()/1000);
if (typeof timestamp !== 'string' || !/^[0-9]+$/.test(timestamp) || !Number.isSafeInteger(Number(timestamp)) ||
    Math.abs(now-Number(timestamp)) > 300 || typeof signature !== 'string' || !/^[0-9a-fA-F]{64}$/.test(signature))
  return reject(401,'INVALID_SIGNATURE_OR_TIMESTAMP');
const expected = crypto.createHmac('sha256',secret).update(timestamp+'.','ascii').update(bytes).digest();
if (!crypto.timingSafeEqual(expected,Buffer.from(signature,'hex'))) return reject(401,'INVALID_SIGNATURE_OR_TIMESTAMP');
let envelope;
try { envelope = JSON.parse(bytes.toString('utf8')); } catch { return reject(400,'MALFORMED_JSON'); }
const uuid = value => typeof value === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value) && value !== '00000000-0000-0000-0000-000000000000';
const p = envelope?.payload;
if (!uuid(envelope?.eventId) || !p || typeof p !== 'object' || Array.isArray(p) || !uuid(p.InterviewId))
  return reject(400,'INVALID_EVENT_CONTRACT');
if (envelope.eventType === 'InterviewApproved') {
  if (p.Action !== 'Approve' || !uuid(p.CandidateId) || !uuid(p.JobId) || p.RecipientEmail !== 'candidate@example.invalid' || typeof p.InvitationUrl !== 'string')
    return reject(400,'INVALID_APPROVAL_CONTRACT');
  // Do not fetch the invitation URL. It contains a bearer token.
  let u; try { u = new URL(p.InvitationUrl); } catch { return reject(400,'INVALID_INVITATION_URL'); }
  const invitation = new URLSearchParams(u.hash.slice(1));
  if (!['http:','https:'].includes(u.protocol) || u.username || u.password || u.search ||
      (u.protocol === 'http:' && !['localhost','127.0.0.1','[::1]'].includes(u.hostname)) ||
      u.pathname !== '/' || [...invitation.keys()].length !== 1 || invitation.getAll('interview').length !== 1 || !invitation.get('interview'))
    return reject(400,'INVALID_INVITATION_URL');
} else if (envelope.eventType === 'InterviewConfirmed') {
  if (p.Action !== 'Confirm' || !uuid(p.SlotId) || p.RecipientEmail !== 'candidate@example.invalid' ||
      p.StartTimeUtc !== '2030-04-05T03:00:00.0000000Z' || p.EndTimeUtc !== '2030-04-05T04:00:00.0000000Z')
    return reject(400,'INVALID_CONFIRMATION_CONTRACT');
} else return reject(400,'UNSUPPORTED_EVENT_TYPE');
// No durable ledger is available/approved. This is a blocker, never an acceptance.
// Do not emit the raw payload/token into subsequent execution data.
return reject(503,'DURABLE_DEDUPLICATION_NOT_CONFIGURED');
`;
const fakeGmail = `
const item = $input.first().json;
if (item.syntheticOnly !== true || item.envelope?.eventType !== 'InterviewApproved') throw new Error('SYNTHETIC_APPROVAL_ONLY');
const p = item.envelope.payload;
if (p.Action !== 'Approve' || !p.InterviewId || !p.CandidateId || !p.JobId || p.RecipientEmail !== 'candidate@example.invalid' ||
    !p.InvitationUrl?.startsWith('https://cvflow.example.invalid/'))
  throw new Error('INVALID_SYNTHETIC_APPROVAL');
return [{json:{syntheticOnly:true,eventId:item.envelope.eventId,interviewId:p.InterviewId,
  fakeGmail:{operation:'invitation',sent:false,recipient:p.RecipientEmail,
    messageId:'fake-invitation-'+item.envelope.eventId,subject:'Synthetic interview invitation'},
  callback:null,note:'No InvitationSent callback exists in the CVFlow contract.'}}];
`;
const fakeCalendar = `
const item = $input.first().json;
if (item.syntheticOnly !== true || item.envelope?.eventType !== 'InterviewConfirmed' ||
    item.envelope.payload?.Action !== 'Confirm' || !item.envelope.payload?.InterviewId || !item.envelope.payload?.SlotId ||
    item.envelope.payload?.RecipientEmail !== 'candidate@example.invalid' ||
    item.envelope.payload?.StartTimeUtc !== '2030-04-05T03:00:00.0000000Z' || item.envelope.payload?.EndTimeUtc !== '2030-04-05T04:00:00.0000000Z')
  throw new Error('SYNTHETIC_CONFIRMATION_ONLY');
return [{json:{syntheticOnly:true,envelope:item.envelope,
  fakeCalendar:{created:false,eventId:'fake-calendar-'+item.envelope.eventId,
    startTimeUtc:item.envelope.payload.StartTimeUtc,endTimeUtc:item.envelope.payload.EndTimeUtc,
    meetingUrl:'https://meet.example.invalid/'+item.envelope.eventId}}}];
`;
const fakeConfirmation = `
const item = $input.first().json;
if (item.syntheticOnly !== true || item.fakeCalendar?.created !== false || item.envelope?.payload?.RecipientEmail !== 'candidate@example.invalid') throw new Error('SYNTHETIC_CALENDAR_ONLY');
return [{json:{...item,fakeGmail:{operation:'confirmation',sent:false,recipient:item.envelope.payload.RecipientEmail,
  messageId:'fake-confirmation-'+item.envelope.eventId,subject:'Synthetic booking confirmation'}}}];
`;
const callback = `
const item = $input.first().json;
if (item.syntheticOnly !== true || item.fakeCalendar?.created !== false || item.fakeGmail?.sent !== false)
  throw new Error('SYNTHETIC_CALLBACK_ONLY');
const body = {EventId:'n8n-calendar:'+item.envelope.eventId,EventType:'InterviewCalendarCreated',
  InterviewId:item.envelope.payload.InterviewId,SlotId:item.envelope.payload.SlotId,
  CalendarEventId:item.fakeCalendar.eventId,MeetingUrl:item.fakeCalendar.meetingUrl};
const rawBody = JSON.stringify(body);
return [{json:{...item,callbackPreview:{method:'POST',path:'/api/webhooks/n8n/interview-events',
  rawBody,headers:{'content-type':'application/json'},hmacRequired:true,signatureIncluded:false,sent:false,
  note:'Synthetic contract preview only. HMAC timestamp/signature are omitted; no callback is sent.'}}}];
`;
function code(name, jsCode, x) {return {id:name.toLowerCase().replaceAll(' ','-'),name,type:'n8n-nodes-base.code',typeVersion:2,position:[x,0],parameters:{mode:'runOnceForAllItems',language:'javaScript',jsCode:jsCode.trim()}};}
function workflow(name,nodes) {
  const connections = {};
  for(let i=0;i<nodes.length-1;i++) connections[nodes[i].name]={main:[[{node:nodes[i+1].name,type:'main',index:0}]]};
  return {name,active:false,nodes,connections,settings:{executionOrder:'v1',saveDataErrorExecution:'none',saveDataSuccessExecution:'none',saveManualExecutions:false,saveExecutionProgress:false},pinData:{},tags:[]};
}
const ingress = workflow('CVFlow F1 F2 BLOCKED Durable Ingress',[
  {id:'ingress-webhook',name:'CVFlow Raw Webhook',type:'n8n-nodes-base.webhook',typeVersion:2,position:[0,0],webhookId:'cvflow-f1-f2-ingress',parameters:{httpMethod:'POST',path:'cvflow/interview-events',authentication:'none',responseMode:'responseNode',options:{rawBody:true}}},
  code('Verify HMAC and Fail Closed',verify,260),
  {id:'respond',name:'Explicit Response',type:'n8n-nodes-base.respondToWebhook',typeVersion:1.4,position:[520,0],parameters:{respondWith:'json',responseBody:'={{ $json.response }}',options:{responseCode:'={{ $json.statusCode }}'}}}
]);
const manual = {id:'manual',name:'Manual Synthetic Only',type:'n8n-nodes-base.manualTrigger',typeVersion:1,position:[0,0],parameters:{}};
const approved = workflow('CVFlow FAKE Approved Interview Invitation',[
  manual,code('Synthetic Approved Fixture',`return [{json:{syntheticOnly:true,envelope:${JSON.stringify(fixture.approved)}}}];`,260),code('FAKE Gmail Invitation',fakeGmail,520)
]);
const confirmed = workflow('CVFlow FAKE Candidate Booking Confirmation',[
  {...manual},code('Synthetic Confirmed Fixture',`return [{json:{syntheticOnly:true,envelope:${JSON.stringify(fixture.confirmed)}}}];`,260),
  code('FAKE Calendar',fakeCalendar,520),code('FAKE Gmail Confirmation',fakeConfirmation,780),code('Unsigned Callback Contract Preview No HTTP',callback,1040)
]);
fs.mkdirSync(root,{recursive:true});
for(const [file,value] of Object.entries({'00-guarded-ingress.json':ingress,'01-approved-invitation.fake.json':approved,'02-booking-confirmation.fake.json':confirmed,'synthetic-events.json':fixture}))
  fs.writeFileSync(path.join(root,file),JSON.stringify(value,null,2)+'\n');
console.log('Generated 3 inactive workflows and synthetic fixtures. Durable ingress remains blocked.');
