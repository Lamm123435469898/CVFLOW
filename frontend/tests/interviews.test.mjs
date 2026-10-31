import test from 'node:test';
import assert from 'node:assert/strict';
import {LiveApi,ApiError} from '../src/api.js';
test('interview creation sends existing DTO and approval is a separate explicit request',async()=>{
 const original=global.fetch,calls=[];
 global.fetch=async(url,options)=>{calls.push({url,options});return {ok:true,status:200,json:async()=>({interviewId:'synthetic-interview'})};};
 try{
  const api=new LiveApi(()=> 'synthetic-token'),slots=[{startTime:'2030-01-01T09:00:00.000Z',endTime:'2030-01-01T10:00:00.000Z'}];
  await api.createInterview('synthetic-job','synthetic-candidate',slots);assert.equal(calls.length,1);
  assert.equal(calls[0].url,'/api/interviews');assert.equal(calls[0].options.method,'POST');
  assert.deepEqual(JSON.parse(calls[0].options.body),{jobId:'synthetic-job',candidateId:'synthetic-candidate',proposedSlots:slots});
  await api.approveInterview('synthetic/interview');assert.equal(calls.length,2);assert.equal(calls[1].url,'/api/interviews/synthetic%2Finterview/approve');
 }finally{global.fetch=original;}
});
test('ineligible interview creation returns a specific Vietnamese explanation',async()=>{
 const original=global.fetch;global.fetch=async()=>({ok:false,status:422,json:async()=>({error:'Candidate must be Shortlisted'})});
 try{await assert.rejects(new LiveApi().createInterview('job','candidate',[]),e=>e instanceof ApiError&&e.status===422&&/Shortlist/.test(e.message)&&!e.outcomeUnconfirmed);}finally{global.fetch=original;}
});
test('lost interview creation acknowledgement stays unconfirmed and sends once',async()=>{
 const original=global.fetch;let calls=0;global.fetch=async()=>{calls++;throw Error('SYNTHETIC_PRIVATE');};
 try{await assert.rejects(new LiveApi().createInterview('job','candidate',[]),e=>e instanceof ApiError&&e.outcomeUnconfirmed===true&&!e.message.includes('PRIVATE'));assert.equal(calls,1);}finally{global.fetch=original;}
});
