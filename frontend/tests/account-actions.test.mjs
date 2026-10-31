import test from 'node:test';
import assert from 'node:assert/strict';
import {takeAccountLink} from '../src/accountLink.js';
import {LiveApi} from '../src/api.js';

const token='11111111111141118111111111111111.'+'a'.repeat(43);
test('Fragment is consumed once and stripped before API calls; query tokens are refused',()=>{
 const location={pathname:'/account',hash:'#action=reset-password&token='+token,search:''};let calls=0;
 const history={replaceState(_state,_title,path){assert.equal(path,'/account');location.hash='';location.search='';calls++;}};
 const link=takeAccountLink(location,history);assert.equal(link.action,'reset-password');assert.ok(link.token===token);assert.equal(calls,1);
 assert.deepEqual(takeAccountLink(location,history),{invalid:true});
 location.search='?token=synthetic-query';location.hash='#action=verify-email&token='+token;
 assert.deepEqual(takeAccountLink(location,history),{invalid:true});assert.equal(location.hash,'');
});
for(const fragment of ['','#action=verify-email','#action=verify-email&token=invalid','#action=verify-email&token='+token+'&token='+token,
 '#action=unknown&token='+token,'#action=reset-password&token='+token+'&redirect=https://other.invalid']){
 test('Malformed/duplicate link is rejected: '+fragment.split('&')[0],()=>{
  let stripped=false;assert.deepEqual(takeAccountLink({pathname:'/account',hash:fragment,search:''},{replaceState(){stripped=true;}}),{invalid:true});assert.ok(stripped);
 });
}
test('Ordinary app navigation does not consume or change history',()=>{
 assert.equal(takeAccountLink({pathname:'/',hash:'#other',search:''},{replaceState(){throw Error('Unexpected history mutation');}}),null);
});
test('Requests use same-origin POST body, no identity parameters, no token URL or retry',async()=>{
 const original=globalThis.fetch;const calls=[];
 globalThis.fetch=async(url,options)=>{calls.push({url,options});return new Response(null,{status:204});};
 try{
  const api=new LiveApi();await api.requestEmailVerification('synthetic@example.invalid');await api.requestPasswordReset('synthetic@example.invalid');
  await api.confirmEmail(token);await api.confirmReset(token,'synthetic-only-password');
  assert.equal(calls.length,4);
  assert.deepEqual(calls.map(c=>c.url),['/api/auth/email-verification/request','/api/auth/password-reset/request','/api/auth/email-verification/confirm','/api/auth/password-reset/confirm']);
  for(const call of calls){assert.equal(call.options.method,'POST');assert.equal(call.options.credentials,'omit');assert.equal(call.options.redirect,'error');assert.ok(!call.url.includes(token));assert.equal(JSON.parse(call.options.body).userId,undefined);}
 }finally{globalThis.fetch=original;}
});
