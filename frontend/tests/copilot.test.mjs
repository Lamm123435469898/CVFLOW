import test from 'node:test';
import assert from 'node:assert/strict';
import {LiveApi} from '../src/api.js';

test('Copilot uses scoped route and question only; no client CV, actor, scores or retries',async()=>{
 const original=global.fetch;const calls=[];
 global.fetch=async(url,options)=>{calls.push({url,options});return {ok:true,status:200,json:async()=>({answer:'synthetic'})};};
 try{
  await new LiveApi(()=> 'synthetic-token').askCopilot('run/id','candidate/id','Minh chứng C#?');
  assert.equal(calls.length,1);assert.equal(calls[0].url,'/api/screening-runs/run%2Fid/candidates/candidate%2Fid/copilot/ask');
  assert.equal(calls[0].options.method,'POST');assert.deepEqual(JSON.parse(calls[0].options.body),{question:'Minh chứng C#?'});
  assert.equal(calls[0].options.headers.Authorization,'Bearer synthetic-token');assert.equal(calls[0].options.credentials,'omit');
 }finally{global.fetch=original;}
});

test('Uncertain Copilot transport sends once and never falls back to a fake answer',async()=>{
 const original=global.fetch;let sends=0;global.fetch=async()=>{sends++;throw Error('SYNTHETIC_PROVIDER_SECRET');};
 try{await assert.rejects(new LiveApi().askCopilot('run','candidate','Question'),e=>!e.message.includes('SECRET'));assert.equal(sends,1);}
 finally{global.fetch=original;}
});
