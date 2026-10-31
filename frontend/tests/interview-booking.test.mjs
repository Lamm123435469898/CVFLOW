import test from 'node:test';
import assert from 'node:assert/strict';
import {takeInterviewLink} from '../src/interviewLink.js';
import {LiveApi} from '../src/api.js';

test('invitation fragment is consumed before use and removed from the address',()=>{
 const token='Zm9vKysvPQ==',location={pathname:'/',search:'',hash:'#interview='+encodeURIComponent(token)};let replaced='';
 const link=takeInterviewLink(location,{replaceState(_state,_title,path){replaced=path;}});
 assert.deepEqual(link,{token});assert.equal(replaced,'/');
});

test('invitation bearer token is rejected from query strings and malformed fragments',()=>{
 for(const location of [
  {pathname:'/',search:'?interview=Zm9v',hash:''},
  {pathname:'/',search:'',hash:'#interview=Zm9v&extra=1'},
  {pathname:'/',search:'',hash:'#interview=bad!'},
  {pathname:'/nested',search:'',hash:'#interview=Zm9v'}
 ]){
  let cleared=false;const result=takeInterviewLink(location,{replaceState(){cleared=true;}});
  assert.deepEqual(result,{invalid:true});if(location.hash)assert.equal(cleared,true);
 }
});

test('slot lookup uses a non-mutating POST body and never places token in URL',async()=>{
 const original=global.fetch,calls=[];global.fetch=async(url,options)=>{calls.push({url,options});return {ok:true,status:200,json:async()=>[]};};
 try{
  await new LiveApi().interviewSlots('synthetic-bearer');
  assert.equal(calls[0].url,'/api/interviews/public/slots');assert.equal(calls[0].options.method,'POST');
  assert.deepEqual(JSON.parse(calls[0].options.body),{token:'synthetic-bearer'});
 }finally{global.fetch=original;}
});

test('slot selection sends token, slot and optimistic version without automatic retry',async()=>{
 const original=global.fetch,calls=[];global.fetch=async(url,options)=>{calls.push({url,options});throw Error('SYNTHETIC_NETWORK');};
 try{
  await assert.rejects(new LiveApi().selectInterviewSlot('synthetic-bearer','slot-1',7),e=>e.outcomeUnconfirmed===true);
  assert.equal(calls.length,1);assert.equal(calls[0].url,'/api/interviews/public/select-slot');
  assert.deepEqual(JSON.parse(calls[0].options.body),{token:'synthetic-bearer',slotId:'slot-1',expectedVersion:7});
 }finally{global.fetch=original;}
});
