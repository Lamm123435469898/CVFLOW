'use strict';
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {buildReceipt,render,runFlow}=require('./showcase.cjs');
test('actual FAKE Code nodes yield only unsent effects and an explicitly unsigned callback preview',()=>{
 const r=buildReceipt();assert.equal(r.realEmailSent,false);assert.equal(r.realCalendarCreated,false);assert.equal(r.callbackSent,false);
 assert.equal(r.callbackSignatureVerifiedInProcess,false);assert.equal(r.n8nRuntimeVerified,false);assert.equal(r.durableDeduplicationVerified,false);
 assert.equal(r.invitation.recipient,'candidate@example.invalid');assert.equal(r.callback.eventType,'InterviewCalendarCreated');
 assert.equal(r.workflowFiles.length,2);for(const f of r.workflowFiles)assert.match(f.sha256,/^[a-f0-9]{64}$/);
});
test('published receipt excludes raw body, signatures, invitation tokens and secrets',()=>{
 const s=JSON.stringify(buildReceipt());for(const forbidden of ['rawBody','x-cvflow-signature','x-cvflow-timestamp','InvitationUrl','CVFLOW_N8N_TEST_SECRET','SYNTHETIC-NOT-A-VALID-TOKEN'])assert.equal(s.includes(forbidden),false);
});
test('repeated calculations retain synthetic effect identities, without claiming durable acceptance',()=>{
 const a=buildReceipt(),b=buildReceipt();assert.equal(a.invitation.messageId,b.invitation.messageId);assert.equal(a.callback.eventId,b.callback.eventId);
 assert.equal(a.ingress.status,503);assert.equal(b.durableDeduplicationVerified,false);
});
function flow(code){return {active:false,nodes:[{name:'manual',type:'n8n-nodes-base.manualTrigger'},{name:'code',type:'n8n-nodes-base.code',parameters:{language:'javaScript',jsCode:code}}],connections:{manual:{main:[[{node:'code',type:'main',index:0}]]}}};}
test('non-code node and active flow rejected',()=>{
 const f=flow('return [{json:{syntheticOnly:true}}]');f.nodes[1].type='n8n-nodes-base.httpRequest';assert.throws(()=>runFlow(f,'synthetic'),/UNSUPPORTED_NODE/);
 f.active=true;assert.throws(()=>runFlow(f,'synthetic'),/MANUAL_INACTIVE/);
});
test('modules except crypto and missing network globals denied for fixed fixtures',()=>{
 for(const code of ["require('fs')","fetch('https://example.invalid')","process.env",'while(true){}'])assert.throws(()=>runFlow(flow(code),'synthetic'));
 // VM is fixture execution, not an adversarial-code security sandbox.
});
test('unreachable nodes and cycles rejected',()=>{
 const f=flow('return [{json:{syntheticOnly:true}}]');f.connections.code={main:[[{node:'code',type:'main',index:0}]]};assert.throws(()=>runFlow(f,'synthetic'),/INVALID_CONNECTION/);
 delete f.connections.manual;assert.throws(()=>runFlow(f,'synthetic'),/UNREACHABLE/);
});
test('HTML escapes embedded JSON and carries offline/no-network boundary',()=>{
 const r=buildReceipt();r.note='</script><img src=x onerror=alert(1)>';const html=render(r);
 assert.equal(html.includes(r.note),false);assert.ok(html.includes('\\u003c/script>'));
 assert.ok(html.includes("connect-src 'none'"));assert.ok(html.includes('chưa phải luồng nối React'));
 assert.equal(html.includes('/*RECEIPT*/null'),false);
});
