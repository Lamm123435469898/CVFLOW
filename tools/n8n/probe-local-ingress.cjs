// Optional actual-n8n boundary probe. Never calls CVFlow, Gmail, or Calendar.
// Run only after an approved n8n instance is available and the ingress is imported.
const fs=require('node:fs');
const path=require('node:path');
const crypto=require('node:crypto');
const assert=require('node:assert/strict');
async function main(){
  const endpoint=new URL(process.argv[2]||'');
  if(endpoint.protocol!=='http:' || !['localhost','127.0.0.1','[::1]'].includes(endpoint.hostname) ||
     endpoint.username || endpoint.password || endpoint.hash || endpoint.search ||
     !/^\/webhook(?:-test)?\/cvflow\/interview-events$/.test(endpoint.pathname))
    throw new Error('Only an explicit loopback n8n ingress URL is allowed.');
  const secret=process.env.CVFLOW_N8N_TEST_SECRET;
  if(!secret?.trim())throw new Error('Set private CVFLOW_N8N_TEST_SECRET in this process and n8n; do not paste it into JSON.');
  const fixtures=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/synthetic-events.json'),'utf8'));
  async function send(value,{bad=false,stale=false}={}){
    const rawBody=JSON.stringify(value),timestamp=String(Math.floor(Date.now()/1000)-(stale?301:0));
    const signature=bad?'0'.repeat(64):crypto.createHmac('sha256',secret).update(timestamp+'.','ascii').update(Buffer.from(rawBody)).digest('hex');
    const response=await fetch(endpoint,{method:'POST',redirect:'error',signal:AbortSignal.timeout(5000),
      headers:{'content-type':'application/json','x-cvflow-timestamp':timestamp,'x-cvflow-signature':signature},body:rawBody});
    const body=await response.json();
    return {status:response.status,body};
  }
  for(const value of Object.values(fixtures)){
    const r=await send(value);assert.equal(r.status,503);assert.equal(r.body.error,'DURABLE_DEDUPLICATION_NOT_CONFIGURED');
  }
  assert.equal((await send(fixtures.approved,{bad:true})).status,401);
  assert.equal((await send(fixtures.approved,{stale:true})).status,401);
  assert.equal((await send({...fixtures.approved,eventType:'Unsupported'})).status,400);
  const duplicate=await Promise.all(Array.from({length:5},()=>send(fixtures.approved)));
  for(const r of duplicate){assert.equal(r.status,503);assert.equal(r.body.accepted,false);}
  console.log('PASS: 10 local n8n HTTP probes; all valid deliveries blocked, invalid requests rejected.');
  console.log('This does not prove durable deduplication, side effects, or CVFlow callbacks.');
}
main().catch(error=>{console.error('FAIL: '+error.message);process.exitCode=1;});
