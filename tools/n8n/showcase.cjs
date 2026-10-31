// Offline showcase of repository-owned FAKE Code nodes. Not an n8n runtime or production ingress.
'use strict';
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const crypto=require('node:crypto');
const root=path.resolve(__dirname,'../../integrations/n8n');
const files=['01-approved-invitation.fake.json','02-booking-confirmation.fake.json'];
function load(file){return JSON.parse(fs.readFileSync(path.join(root,file),'utf8'));}
function execute(node,items,secret){
 if(node.type!=='n8n-nodes-base.code'||node.parameters.language!=='javaScript')throw Error('UNSUPPORTED_NODE');
 const context=vm.createContext({$input:{first:()=>items[0]},$env:{CVFLOW_N8N_TEST_SECRET:secret},Buffer,URL,
  require:name=>{if(name!=='crypto')throw Error('MODULE_DENIED');return crypto;}});
 // Synchronous wrapper: these fixed export nodes must not introduce async external operations.
 const result=new vm.Script('(function(){"use strict";'+node.parameters.jsCode+'})()').runInContext(context,{timeout:500});
 if(result?.then)throw Error('ASYNC_NODE_NOT_SUPPORTED');
 const clean=JSON.parse(JSON.stringify(result));
 if(!Array.isArray(clean)||clean.length!==1||clean[0]?.json?.syntheticOnly!==true)throw Error('INVALID_SYNTHETIC_RESULT');
 return clean;
}
function runFlow(flow,secret){
 if(flow.active!==false||flow.nodes[0]?.type!=='n8n-nodes-base.manualTrigger')throw Error('MANUAL_INACTIVE_FLOW_REQUIRED');
 const byName=new Map(flow.nodes.map(n=>[n.name,n]));
 if(byName.size!==flow.nodes.length)throw Error('DUPLICATE_NODE');
 let current=flow.nodes[0],items=[{json:{}}];const visited=new Set([current.name]);
 while(flow.connections[current.name]){
  const branches=flow.connections[current.name].main;
  if(!Array.isArray(branches)||branches.length!==1||branches[0].length!==1)throw Error('LINEAR_FLOW_REQUIRED');
  const link=branches[0][0];current=byName.get(link.node);
  if(!current||visited.has(current.name)||link.type!=='main'||link.index!==0)throw Error('INVALID_CONNECTION');
  visited.add(current.name);items=execute(current,items,secret);
 }
 if(visited.size!==flow.nodes.length)throw Error('UNREACHABLE_NODE');
 return items[0].json;
}
function buildReceipt(){
 const invitation=runFlow(load(files[0]),''),booking=runFlow(load(files[1]),'');
 if(invitation.fakeGmail?.sent!==false||invitation.callback!==null||booking.fakeGmail?.sent!==false||booking.fakeCalendar?.created!==false||booking.callbackPreview?.sent!==false)throw Error('FAKE_ONLY_REQUIRED');
 const preview=booking.callbackPreview,body=JSON.parse(preview.rawBody);
 if(preview.hmacRequired!==true||preview.signatureIncluded!==false||preview.headers['x-cvflow-signature']!==undefined||preview.headers['x-cvflow-timestamp']!==undefined)throw Error('UNSIGNED_PREVIEW_REQUIRED');
 if(preview.path!=='/api/webhooks/n8n/interview-events'||body.EventType!=='InterviewCalendarCreated'||body.InterviewId!==load('synthetic-events.json').confirmed.payload.InterviewId)throw Error('CALLBACK_CONTRACT_INVALID');
 return {mode:'OFFLINE_FAKE_CODE_NODES',observedUtc:new Date().toISOString(),n8nRuntimeVerified:false,durableDeduplicationVerified:false,
  realEmailSent:false,realCalendarCreated:false,callbackSent:false,callbackSignatureVerifiedInProcess:false,
  workflowFiles:files.map(file=>({file,sha256:crypto.createHash('sha256').update(fs.readFileSync(path.join(root,file))).digest('hex')})),
  invitation:{eventType:'InterviewApproved',recipient:invitation.fakeGmail.recipient,messageId:invitation.fakeGmail.messageId,sent:false},
  booking:{eventType:'InterviewConfirmed',recipient:booking.fakeGmail.recipient,startTimeUtc:booking.fakeCalendar.startTimeUtc,endTimeUtc:booking.fakeCalendar.endTimeUtc,calendarEventId:booking.fakeCalendar.eventId,meetingUrl:booking.fakeCalendar.meetingUrl,created:false},
  callback:{path:preview.path,eventType:body.EventType,eventId:body.EventId,sent:false},
  ingress:{status:503,reason:'DURABLE_DEDUPLICATION_NOT_CONFIGURED',note:'Contract status; not an HTTP runtime observation.'}};
}
function render(receipt){
 const template=fs.readFileSync(path.join(__dirname,'showcase.html'),'utf8');
 const data=JSON.stringify(receipt).replace(/</g,'\\u003c').replace(/\u2028/g,'\\u2028').replace(/\u2029/g,'\\u2029');
 return template.replace('/*RECEIPT*/null',()=>data);
}
if(require.main===module){
 try{
  const directory=path.resolve(__dirname,'../../scratch/automation-showcase');fs.mkdirSync(directory,{recursive:true});
  const receipt=buildReceipt();fs.writeFileSync(path.join(directory,'index.html'),render(receipt));
  fs.writeFileSync(path.join(directory,'receipt.json'),JSON.stringify(receipt,null,2));
  console.log('OFFLINE_FAKE_SHOWCASE_READY D:\\CVFlow\\scratch\\automation-showcase\\index.html; n8n runtime NOT VERIFIED; real sends=0');
 }catch{console.error('OFFLINE_SHOWCASE_FAILED; no automatic retry');process.exitCode=1;}
}
module.exports={buildReceipt,render,runFlow};
