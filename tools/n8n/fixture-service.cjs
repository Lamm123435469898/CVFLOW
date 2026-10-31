'use strict';
// Synthetic-only adapter for the isolated n8n acceptance workflow. Never point the real dispatcher here.
const http=require('node:http'),crypto=require('node:crypto'),fs=require('node:fs'),path=require('node:path');
const {SyntheticLedger}=require('./synthetic-ledger.cjs');
const fixtureIds=new Set(['11111111-1111-4111-8111-111111111111','55555555-5555-4555-8555-555555555555']);
function verifyTransport(transport,key,now=Math.floor(Date.now()/1000)){
 const fail=(statusCode,error)=>({statusCode,response:{accepted:false,error}});
 const {timestamp,signature,rawBodyBase64}=transport||{};
 if(typeof rawBodyBase64!=='string'||rawBodyBase64.length>87384||!/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(rawBodyBase64))return fail(400,'RAW_BODY_INVALID');
 const bytes=Buffer.from(rawBodyBase64,'base64');if(bytes.length>65536)return fail(413,'BODY_TOO_LARGE');
 if(typeof timestamp!=='string'||!/^\d+$/.test(timestamp)||!Number.isSafeInteger(Number(timestamp))||Math.abs(now-Number(timestamp))>300||typeof signature!=='string'||!/^[a-f0-9]{64}$/i.test(signature))return fail(401,'INVALID_SIGNATURE_OR_TIMESTAMP');
 const expected=crypto.createHmac('sha256',key).update(timestamp+'.','ascii').update(bytes).digest();
 if(!crypto.timingSafeEqual(expected,Buffer.from(signature,'hex')))return fail(401,'INVALID_SIGNATURE_OR_TIMESTAMP');
 let event;try{event=JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(bytes));}catch{return fail(400,'MALFORMED_JSON');}
 const p=event?.payload;
 const common=p?.InterviewId==='22222222-2222-4222-8222-222222222222'&&p?.RecipientEmail==='candidate@example.invalid';
 const approved=event?.eventType==='InterviewApproved'&&event.eventId==='11111111-1111-4111-8111-111111111111'&&
  p?.Action==='Approve'&&p?.CandidateId==='33333333-3333-4333-8333-333333333333'&&p?.JobId==='44444444-4444-4444-8444-444444444444'&&
  typeof p?.InvitationUrl==='string'&&(()=>{try{const u=new URL(p.InvitationUrl),fragment=new URLSearchParams(u.hash.slice(1));return u.protocol==='https:'&&u.hostname==='cvflow.example.invalid'&&u.pathname==='/'&&!u.search&&!u.username&&!u.password&&[...fragment.keys()].length===1&&fragment.getAll('interview').length===1&&!!fragment.get('interview');}catch{return false;}})();
 const confirmed=event?.eventType==='InterviewConfirmed'&&event.eventId==='55555555-5555-4555-8555-555555555555'&&
  p?.Action==='Confirm'&&p?.SlotId==='66666666-6666-4666-8666-666666666666'&&
  p?.StartTimeUtc==='2030-04-05T03:00:00.0000000Z'&&p?.EndTimeUtc==='2030-04-05T04:00:00.0000000Z';
 if(!fixtureIds.has(event?.eventId)||!common||!(approved||confirmed))return fail(400,'FIXTURE_CONTRACT_REQUIRED');
 return {event};
}
async function startFixtureService({filename,key,port=5677,demo=false}){
 if(!Buffer.isBuffer(key)||key.length<32)throw Error('SYNTHETIC_KEY_REQUIRED');
 const ledger=new SyntheticLedger(filename);let calls=0;
 const server=http.createServer(async(req,res)=>{
  const send=(code,payload)=>{if(res.destroyed||res.writableEnded)return;res.writeHead(code,{'content-type':'application/json','cache-control':'no-store','x-content-type-options':'nosniff'});res.end(JSON.stringify(payload));};
  const origin=`http://127.0.0.1:${server.address().port}`;
  if((req.headers.origin&&req.headers.origin!==origin)||req.headers.host!==`127.0.0.1:${server.address().port}`)return send(403,{error:'LOOPBACK_SERVER_ONLY'});
  if(demo&&req.method==='GET'&&req.url==='/demo'){
   res.writeHead(200,{'content-type':'text/html; charset=utf-8','cache-control':'no-store','content-security-policy':"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'"});
   return res.end(fs.readFileSync(path.join(__dirname,'runtime-demo.html')));
  }
  if(demo&&req.method==='POST'&&['/demo/approved','/demo/confirmed'].includes(req.url)){
   if(req.headers.origin!==origin)return send(403,{error:'SAME_ORIGIN_DEMO_REQUIRED'});
   const fixtures=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/synthetic-events.json'),'utf8'));
   const event=req.url.endsWith('/approved')?fixtures.approved:fixtures.confirmed;
   const bytes=Buffer.from(JSON.stringify(event)),timestamp=String(Math.floor(Date.now()/1000));
   const signature=crypto.createHmac('sha256',key).update(timestamp+'.','ascii').update(bytes).digest('hex');
   try{
    const response=await fetch('http://127.0.0.1:5678/webhook/cvflow/local-synthetic-events',{method:'POST',headers:{'content-type':'application/json','x-cvflow-timestamp':timestamp,'x-cvflow-signature':signature},body:bytes,signal:AbortSignal.timeout(10000),redirect:'error'});
    const body=await response.json();
    if(response.status!==200||body.accepted!==true||body.syntheticOnly!==true||body.realEffects!==false)return send(503,{error:'N8N_DELIVERY_UNVERIFIED',httpStatus:response.status,outcomeUnconfirmed:true});
    return send(200,{accepted:true,duplicate:body.duplicate===true,syntheticOnly:true,realEffects:false,events:body.events,effects:body.effects});
   }catch{return send(503,{error:'N8N_UNAVAILABLE_OR_UNCERTAIN',outcomeUnconfirmed:true});}
  }
  if(req.method==='GET'&&req.url==='/health')return send(200,{syntheticOnly:true,...ledger.summary()});
  if(req.method!=='POST'||!['/synthetic-delivery','/synthetic-raw-delivery'].includes(req.url))return send(404,{error:'NOT_FOUND'});
  calls++;
  try{
   if(req.headers['content-type']?.split(';')[0]!=='application/json')return send(415,{error:'JSON_REQUIRED'});
   const chunks=[];let size=0;
   for await(const chunk of req){size+=chunk.length;if(size>98304){send(413,{error:'BODY_TOO_LARGE'});req.destroy();return;}chunks.push(chunk);}
   const bytes=Buffer.concat(chunks);
   let input;
   if(req.url==='/synthetic-raw-delivery')input={timestamp:req.headers['x-cvflow-timestamp'],signature:req.headers['x-cvflow-signature'],rawBodyBase64:bytes.toString('base64')};
   else try{input=JSON.parse(bytes.toString('utf8'));}catch{return send(400,{statusCode:400,response:{accepted:false,error:'MALFORMED_TRANSPORT'}});}
   const result=verifyTransport(input,key);
   if(!result.event)return send(result.statusCode,result);
   const accepted=ledger.accept({syntheticOnly:true,envelope:result.event});
   ledger.completeFake(result.event.eventId);
   return send(200,{statusCode:200,response:{...accepted,eventId:result.event.eventId,syntheticOnly:true,realEffects:false,...ledger.summary()}});
  }catch(error){
   const conflict=error.message==='EVENT_ID_CONFLICT';
   send(conflict?409:503,{statusCode:conflict?409:503,response:{accepted:false,error:conflict?'EVENT_ID_CONFLICT':'FIXTURE_STORE_UNAVAILABLE'}});
  }
 });
 server.requestTimeout=5000;server.headersTimeout=5000;server.maxConnections=20;
 try{await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(port,'127.0.0.1',resolve);});}
 catch(error){ledger.close();throw error;}
 return {origin:`http://127.0.0.1:${server.address().port}`,summary:()=>ledger.summary(),calls:()=>calls,
  close:async()=>{await new Promise((resolve,reject)=>server.close(e=>e?reject(e):resolve()));ledger.close();}};
}
module.exports={startFixtureService,verifyTransport};
