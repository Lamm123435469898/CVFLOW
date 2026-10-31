import test from 'node:test';
import assert from 'node:assert/strict';
import {DemoApi} from '../src/demo.js';
import {LiveApi,ApiError} from '../src/api.js';

test('Lost mutation response is explicitly unconfirmed, sanitized and never retried',async()=>{
 const original=global.fetch;let sends=0;
 global.fetch=async()=>{sends++;throw Error('SYNTHETIC_PRIVATE_TRANSPORT');};
 try{await assert.rejects(new LiveApi().publish('synthetic-job'),e=>e instanceof ApiError&&e.outcomeUnconfirmed===true&&/tải lại/i.test(e.message)&&!e.message.includes('PRIVATE'));assert.equal(sends,1);}
 finally{global.fetch=original;}
});
test('Mutation success with unreadable JSON is unconfirmed rather than a proxy-configuration diagnosis',async()=>{
 const original=global.fetch;let sends=0;
 global.fetch=async()=>{sends++;return {ok:true,status:200,json:async()=>{throw Error('SYNTHETIC_PRIVATE_BODY');}};};
 try{await assert.rejects(new LiveApi().createJob({title:'Synthetic'}),e=>e instanceof ApiError&&e.outcomeUnconfirmed===true&&/tải lại/i.test(e.message)&&!e.message.includes('PRIVATE'));assert.equal(sends,1);}
 finally{global.fetch=original;}
});
test('Server mutation failure preserves uncertainty without echoing diagnostics',async()=>{
 const original=global.fetch;global.fetch=async()=>({ok:false,status:500,json:async()=>({error:'SYNTHETIC_PRIVATE_SERVER'})});
 try{await assert.rejects(new LiveApi().apply('synthetic-check',true),e=>e instanceof ApiError&&e.outcomeUnconfirmed===true&&/tải lại/i.test(e.message)&&!e.message.includes('PRIVATE'));}
 finally{global.fetch=original;}
});
test('Known rejection and read failure do not claim a mutation happened',async()=>{
 const original=global.fetch;
 try{
  global.fetch=async()=>({ok:false,status:409,json:async()=>({error:'JD đã thay đổi.'})});
  await assert.rejects(new LiveApi().apply('synthetic',true),e=>e instanceof ApiError&&e.outcomeUnconfirmed===false&&e.message==='JD đã thay đổi.');
  global.fetch=async()=>({ok:false,status:500,json:async()=>({})});
  await assert.rejects(new LiveApi().list(),e=>e instanceof ApiError&&e.outcomeUnconfirmed===false);
 }finally{global.fetch=original;}
});
test('Late 401 from an old request token does not invalidate the replacement token',async()=>{
 const original=global.fetch;let complete,expired=0,token='synthetic-old';
 global.fetch=()=>new Promise(resolve=>{complete=resolve;});
 try{
  const api=new LiveApi(()=>token,()=>expired++);const pending=api.historyPage();token='synthetic-new';
  complete({ok:false,status:401,json:async()=>({})});
  await assert.rejects(pending,e=>e.status===401);assert.equal(expired,0);
 }finally{global.fetch=original;}
});

test('Screening keeps whole-job behavior and supports an explicit bounded-page candidate set',async()=>{
 const original=global.fetch;const bodies=[];
 global.fetch=async(url,options)=>{assert.equal(url,'/api/jobs/synthetic-job/screening-runs');bodies.push(JSON.parse(options.body));return {ok:true,status:202,json:async()=>({screeningRunId:'synthetic-run'})};};
 try{const api=new LiveApi();await api.startScreening('synthetic-job');await api.startScreening('synthetic-job',['synthetic-candidate']);
  assert.deepEqual(bodies,[{},{candidateIds:['synthetic-candidate']}]);
 }finally{global.fetch=original;}
});

test('Logout-all sends no caller-selected identity and never retries an uncertain response',async()=>{
 const original=global.fetch;let calls=0;
 global.fetch=async(url,options)=>{
  calls++;assert.equal(url,'/api/auth/logout-all');assert.equal(options.method,'POST');
  assert.equal(options.body,undefined);assert.equal(options.headers.Authorization,'Bearer synthetic-only-token');
  assert.equal(options.credentials,'omit');assert.equal(options.redirect,'error');
  return {ok:false,status:500,json:async()=>({error:'SYNTHETIC_PRIVATE_DIAGNOSTIC'})};
 };
 try{await assert.rejects(new LiveApi(()=>'synthetic-only-token').logoutAll(),e=>e instanceof ApiError&&e.status===500&&!e.message.includes('DIAGNOSTIC'));assert.equal(calls,1);}
 finally{global.fetch=original;}
});

test('401 expires only an authenticated session; failed login does not clear another session',async()=>{
 const original=global.fetch;let expired=0;
 global.fetch=async()=>({ok:false,status:401,json:async()=>({error:'synthetic-private-error'})});
 try{
  const authenticated=new LiveApi(()=>'synthetic-token',()=>expired++);
  await assert.rejects(authenticated.historyPage(),e=>e instanceof ApiError&&e.status===401);
  assert.equal(expired,1);
  await assert.rejects(new LiveApi(()=>null,()=>expired++).login('synthetic@example.invalid','synthetic-only'),/mật khẩu không đúng/);
  assert.equal(expired,1);
 }finally{global.fetch=original;}
});

test('429 preserves a bounded retry delay and never retries a mutating request',async()=>{
 const original=global.fetch;let calls=0;
 global.fetch=async()=>{calls++;return {ok:false,status:429,headers:new Headers({'retry-after':'90'}),json:async()=>({error:'synthetic-provider-sensitive-body'})};};
 try{await assert.rejects(new LiveApi().apply('synthetic-check',true),e=>e instanceof ApiError&&e.status===429&&e.retryAfter===90&&!e.message.includes('sensitive'));
  assert.equal(calls,1);
 }finally{global.fetch=original;}
});

test('Provider errors never display raw response bodies; conflicts keep bounded business guidance',async()=>{
 const original=global.fetch;
 try{
  global.fetch=async()=>({ok:false,status:502,json:async()=>({error:'SYNTHETIC_PRIVATE_PROVIDER_CONTENT'})});
  await assert.rejects(new LiveApi().historyPage(),e=>e.status===502&&!e.message.includes('SYNTHETIC'));
  global.fetch=async()=>({ok:false,status:409,json:async()=>({error:'JD đã thay đổi. Hãy kiểm tra lại.'})});
  await assert.rejects(new LiveApi().apply('synthetic',true),/JD đã thay đổi/);
 }finally{global.fetch=original;}
});

test('503 reports service/budget unavailability without echoing diagnostics or automatically retrying',async()=>{
 const original=global.fetch;let calls=0;
 global.fetch=async()=>{calls++;return {ok:false,status:503,json:async()=>({error:'SYNTHETIC_PRIVATE_BUDGET_DIAGNOSTIC'})};};
 try{
  await assert.rejects(new LiveApi().check('synthetic-job',new Blob(['synthetic']),'true'),e=>
   e.status===503&&e.message.includes('ngân sách')&&e.message.includes('Chưa tự gửi lại')&&!e.message.includes('DIAGNOSTIC'));
  assert.equal(calls,1);
 }finally{global.fetch=original;}
});

test('Paged Live reads use exact resource routes and keep identity out of parameters',async()=>{
 const original=global.fetch;const seen=[];
 global.fetch=async(path,options)=>{seen.push({path,options});return {ok:true,status:200,json:async()=>({items:[],page:2,hasMore:false})};};
 try{
  const api=new LiveApi(()=>'synthetic-token');
  await api.historyPage(2);await api.applicationsPage(2);await api.resumesPage('job/a',2);await api.runsPage('job/a',2);
  assert.deepEqual(seen.map(x=>x.path),['/api/candidate/checks/page?page=2','/api/candidate/applications/page?page=2','/api/jobs/job%2Fa/resumes/page?page=2','/api/jobs/job%2Fa/screening-runs?page=2']);
  for(const {path,options}of seen){assert.equal(options.headers.Authorization,'Bearer synthetic-token');assert.equal(options.credentials,'omit');assert.ok(!path.includes('token')&&!path.includes('userId'));}
 }finally{global.fetch=original;}
});

test('Demo pagination reaches all checks, applications, CVs and runs without duplication',async()=>{
 const api=new DemoApi();const job=await api.createJob({title:'Synthetic paging'});
 api.checks=Array.from({length:25},(_,i)=>({id:'check-'+i}));api.applications=Array.from({length:25},(_,i)=>({id:'application-'+i}));
 api.resumesByJob.set(job.id,Array.from({length:25},(_,i)=>({id:'resume-'+i})));
 for(let i=0;i<25;i++)await api.startScreening(job.id);
 for(const read of [p=>api.historyPage(p),p=>api.applicationsPage(p),p=>api.resumesPage(job.id,p),p=>api.runsPage(job.id,p)]){
  const a=await read(1),b=await read(2),c=await read(3);
  assert.equal(a.items.length,20);assert.equal(a.hasMore,true);assert.equal(b.items.length,5);assert.equal(b.hasMore,false);assert.equal(c.items.length,0);
  assert.equal(new Set([...a.items,...b.items].map(x=>x.id)).size,25);
 }
});

test('Demo JD edits stay private until explicit republish and stale checks cannot newly apply',async()=>{
 const api=new DemoApi();const original=(await api.list()).items[0];const check=await api.check(original.id,null,true);
 await api.updateJob(original.id,{title:original.title,department:original.department,description:'PRIVATE_UNPUBLISHED_SENTINEL'});
 assert.equal((await api.detail(original.id)).description,original.description);
 const published=await api.publish(original.id);assert.ok(published.revision>check.publicationRevision);
 assert.equal(published.description,'PRIVATE_UNPUBLISHED_SENTINEL');
 await assert.rejects(api.apply(check.id,true),/JD đã thay đổi/);
 const fresh=await api.check(original.id,null,true);await api.apply(fresh.id,true);
 await api.status(original.id,'Closed');assert.equal((await api.apply(fresh.id,true)).jobId,original.id);
});

test('Live CV download uses bearer only in header, no cookies, redirects or caching',async()=>{
 const original=global.fetch;let seen;
 global.fetch=async(path,options)=>{seen={path,options};return {ok:true,headers:new Headers({'content-type':'application/pdf'}),blob:async()=>new Blob(['%PDF-synthetic'])};};
 try{const blob=await new LiveApi(()=>'synthetic-token').download('job-a','resume-a');
  assert.equal(await blob.text(),'%PDF-synthetic');
  assert.equal(seen.path,'/api/jobs/job-a/resumes/resume-a/file');
  assert.equal(seen.options.headers.Authorization,'Bearer synthetic-token');
  assert.equal(seen.options.credentials,'omit');assert.equal(seen.options.cache,'no-store');assert.equal(seen.options.redirect,'error');
  assert.ok(seen.options.signal instanceof AbortSignal);
 }finally{global.fetch=original;}
});

test('Live CV download rejects auth failures and HTML responses instead of saving them',async()=>{
 const original=global.fetch;
 try{global.fetch=async()=>({ok:false,status:403});await assert.rejects(new LiveApi().download('a','b'),/không có quyền/);
  global.fetch=async()=>({ok:true,headers:new Headers({'content-type':'text/html'})});
  await assert.rejects(new LiveApi().download('a','b'),/không trả file/);
 }finally{global.fetch=original;}
});

test('Demo upload is isolated by Job and never reads source file bytes',async()=>{
 const api=new DemoApi();const a=await api.createJob({title:'A'});const b=await api.createJob({title:'B'});
 const file={name:'synthetic.pdf',size:15,arrayBuffer(){throw Error('Must not read bytes');}};
 await api.upload(a.id,[file]);assert.equal((await api.resumes(a.id)).length,1);assert.equal((await api.resumes(b.id)).length,0);
 await api.status(b.id,'Closed');await assert.rejects(api.upload(b.id,[file]),/đã đóng/);
 await assert.rejects(api.download(a.id,'x'),/không đọc/);
});

test('Demo check requires consent and creates no application implicitly',async()=>{
 const api=new DemoApi(); const job=(await api.list()).items[0];
 await assert.rejects(api.check(job.id,null,false),/đồng ý/);
 const check=await api.check(job.id,{name:'ignored-real-file.pdf'},true);
 assert.equal(check.fileName,'CV-minh-hoa.pdf');
 assert.equal((await api.applicationsList()).length,0);
 assert.match(check.result.requirements[0].evidence,/minh họa/);
});
test('Demo apply requires separate consent and is idempotent per job',async()=>{
 const api=new DemoApi();const job=(await api.list()).items[0];
 const c=await api.check(job.id,null,true);
 await assert.rejects(api.apply(c.id,false),/đồng ý/);
 const a=await api.apply(c.id,true); const b=await api.apply(c.id,true);
 assert.equal(a.id,b.id);assert.equal((await api.applicationsList()).length,1);
});
test('Live errors never fall back to synthetic results or disclose response body',async()=>{
 const original=global.fetch;
 global.fetch=async()=>{throw Error('synthetic network failure');};
 try {await assert.rejects(new LiveApi().list(),/không tự chuyển sang demo/);}
 finally {global.fetch=original;}
});
test('Live submission uses exact consent contract and bearer, not caller user ID',async()=>{
 const original=global.fetch;let seen;
 global.fetch=async(path,options)=>{seen={path,options};return {ok:true,status:200,json:async()=>({id:'application'})};};
 try{
  await new LiveApi(()=>'synthetic-token').apply('check-id',true);
  assert.equal(seen.path,'/api/candidate/checks/check-id/apply');
  assert.deepEqual(JSON.parse(seen.options.body),{consentToShare:true});
  assert.equal(seen.options.headers.Authorization,'Bearer synthetic-token');
  assert.equal(seen.options.credentials,'omit');
 }finally{global.fetch=original;}
});


test('Demo private Draft is excluded until confirmed and explicitly published',async()=>{
 const api=new DemoApi();
 const draft=await api.createJob({title:'PRIVATE SENTINEL',department:'Internal',description:'Private description'});
 assert.equal((await api.list('PRIVATE SENTINEL')).items.length,0);
 await assert.rejects(api.detail(draft.id),/Không tìm thấy/);
 await assert.rejects(api.publish(draft.id),/Cần Published/);
 await api.status(draft.id,'Published');
 await api.saveRequirements(draft.id,1,[{id:'synthetic-rule',category:'Skills',requirement:'C#',isHardRequirement:false}]);
 await api.confirm(draft.id,2);
 await api.publish(draft.id);
 assert.equal((await api.list('PRIVATE SENTINEL')).items.length,1);
 await api.unpublish(draft.id);
 assert.equal((await api.list('PRIVATE SENTINEL')).items.length,0);
});

