'use strict';
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {SyntheticLedger}=require('./synthetic-ledger.cjs');
const fixtures=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../../integrations/n8n/synthetic-events.json'),'utf8'));
const item=name=>({syntheticOnly:true,envelope:structuredClone(fixtures[name])});
function target(){const directory=fs.mkdtempSync(path.join('D:/CVFlow/.local/n8n-temp','ledger-test-'));return path.join(directory,'state.sqlite');}
test('acceptance survives close/reopen; repeated fake completion does not duplicate effect records',()=>{
 const file=target(),a=new SyntheticLedger(file);const event=item('approved');assert.deepEqual(a.accept(event),{accepted:true,duplicate:false});a.close();
 const b=new SyntheticLedger(file);try{assert.deepEqual(b.accept(event),{accepted:true,duplicate:true});b.completeFake(event.envelope.eventId);b.completeFake(event.envelope.eventId);assert.deepEqual(b.summary(),{events:1,effects:1,realEffects:false});}finally{b.close();}
});
test('same event with changed invitation token is duplicate; changed candidate is conflict',()=>{
 const a=new SyntheticLedger(target());try{const e=item('approved');a.accept(e);e.envelope.payload.InvitationUrl+='-changed';assert.equal(a.accept(e).duplicate,true);e.envelope.payload.CandidateId='77777777-7777-4777-8777-777777777777';assert.throws(()=>a.accept(e),/EVENT_ID_CONFLICT/);assert.equal(a.summary().events,1);}finally{a.close();}
});
test('two independent connections observe one accepted event and the same conflict policy',()=>{
 const file=target(),a=new SyntheticLedger(file),b=new SyntheticLedger(file);try{assert.equal(a.accept(item('confirmed')).duplicate,false);assert.equal(b.accept(item('confirmed')).duplicate,true);b.completeFake(fixtures.confirmed.eventId);a.completeFake(fixtures.confirmed.eventId);assert.equal(a.summary().effects,2);}finally{a.close();b.close();}
});
test('non-synthetic or remote invitation input never accepted',()=>{
 const a=new SyntheticLedger(target());try{const e=item('approved');e.syntheticOnly=false;assert.throws(()=>a.accept(e),/SYNTHETIC_ONLY/);e.syntheticOnly=true;e.envelope.payload.InvitationUrl='https://example.com/#interview=fake';assert.throws(()=>a.accept(e),/SYNTHETIC_URL_ONLY/);assert.equal(a.summary().events,0);}finally{a.close();}
});
test('durable identity ledger excludes recipient, invitation token and booked times',()=>{
 const directory=fs.mkdtempSync(path.join('D:/CVFlow/.local/n8n-temp','ledger-pii-test-'));
 const file=path.join(directory,'state.sqlite'),a=new SyntheticLedger(file);
 try{
  a.accept(item('approved'));a.accept(item('confirmed'));
  const rows=a.db.prepare('SELECT identity_json FROM synthetic_events ORDER BY event_id').all();
  assert.equal(rows.length,2);
  const persisted=rows.map(row=>row.identity_json).join('\n');
  assert.equal(persisted.includes('candidate@example.invalid'),false);
  assert.equal(persisted.includes('SYNTHETIC-NOT-A-VALID-TOKEN'),false);
  assert.equal(persisted.includes('InvitationUrl'),false);
  assert.equal(persisted.includes('StartTimeUtc'),false);
  assert.equal(persisted.includes('EndTimeUtc'),false);
 }finally{
  a.close();
  for(const suffix of ['', '-wal', '-shm']){const candidate=file+suffix;if(fs.existsSync(candidate))fs.unlinkSync(candidate);}
  fs.rmdirSync(directory);
 }
});
