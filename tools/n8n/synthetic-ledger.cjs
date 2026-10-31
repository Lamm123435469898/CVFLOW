// Separate durable fixture ledger. Not a production acceptance endpoint or a Gmail exactly-once guarantee.
'use strict';
const {DatabaseSync}=require('node:sqlite');
const fs=require('node:fs'),path=require('node:path');
class SyntheticLedger{
 constructor(filename){
  this.db=new DatabaseSync(filename);
  this.db.exec(`PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA busy_timeout=2000;
   CREATE TABLE IF NOT EXISTS synthetic_events(
    event_id TEXT PRIMARY KEY, event_type TEXT NOT NULL, identity_json TEXT NOT NULL,
    state TEXT NOT NULL CHECK(state IN ('Accepted','FakeCompleted')), accepted_utc TEXT NOT NULL);
   CREATE TABLE IF NOT EXISTS synthetic_effects(
    event_id TEXT NOT NULL, effect TEXT NOT NULL CHECK(effect IN ('FakeInvitation','FakeCalendar','FakeConfirmation')),
    PRIMARY KEY(event_id,effect));`);
 }
 accept(event){
  if(event?.syntheticOnly!==true||!event.envelope)throw Error('SYNTHETIC_ONLY');
  const e=event.envelope,p=e.payload;
  const uuid=v=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(v)&&!/^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(v);
  if(!uuid(e.eventId)||!uuid(p?.InterviewId))throw Error('INVALID_SYNTHETIC_EVENT');
  let identity;
  if(e.eventType==='InterviewApproved'&&p.Action==='Approve'&&uuid(p.CandidateId)&&uuid(p.JobId)){
   const u=new URL(p.InvitationUrl),fragment=new URLSearchParams(u.hash.slice(1));if(u.hostname!=='cvflow.example.invalid'||u.protocol!=='https:'||u.username||u.password||u.search||u.pathname!=='/'||[...fragment.keys()].length!==1||fragment.getAll('interview').length!==1||!fragment.get('interview'))throw Error('SYNTHETIC_URL_ONLY');
   identity={eventType:e.eventType,interviewId:p.InterviewId.toLowerCase(),candidateId:p.CandidateId.toLowerCase(),jobId:p.JobId.toLowerCase()};
  }else if(e.eventType==='InterviewConfirmed'&&p.Action==='Confirm'&&uuid(p.SlotId)){
   identity={eventType:e.eventType,interviewId:p.InterviewId.toLowerCase(),slotId:p.SlotId.toLowerCase()};
  }else throw Error('INVALID_SYNTHETIC_EVENT');
  const id=e.eventId.toLowerCase(),json=JSON.stringify(identity);
  this.db.exec('BEGIN IMMEDIATE');
  try{
   const row=this.db.prepare('SELECT identity_json FROM synthetic_events WHERE event_id=?').get(id);
   if(row){if(row.identity_json!==json)throw Error('EVENT_ID_CONFLICT');this.db.exec('COMMIT');return {accepted:true,duplicate:true};}
   this.db.prepare("INSERT INTO synthetic_events VALUES(?,?,?,'Accepted',?)").run(id,e.eventType,json,new Date().toISOString());
   this.db.exec('COMMIT');return {accepted:true,duplicate:false};
  }catch(error){this.db.exec('ROLLBACK');throw error;}
 }
 completeFake(eventId){
  this.db.exec('BEGIN IMMEDIATE');
  try{
   const row=this.db.prepare('SELECT event_type FROM synthetic_events WHERE event_id=?').get(eventId.toLowerCase());if(!row)throw Error('UNKNOWN_EVENT');
   const effects=row.event_type==='InterviewApproved'?['FakeInvitation']:['FakeCalendar','FakeConfirmation'];
   for(const effect of effects)this.db.prepare('INSERT OR IGNORE INTO synthetic_effects VALUES(?,?)').run(eventId.toLowerCase(),effect);
   this.db.prepare("UPDATE synthetic_events SET state='FakeCompleted' WHERE event_id=?").run(eventId.toLowerCase());
   this.db.exec('COMMIT');return {fakeCompleted:true,realEffects:false};
  }catch(error){this.db.exec('ROLLBACK');throw error;}
 }
 summary(){return {events:this.db.prepare('SELECT COUNT(*) AS n FROM synthetic_events').get().n,effects:this.db.prepare('SELECT COUNT(*) AS n FROM synthetic_effects').get().n,realEffects:false};}
 close(){this.db.close();}
}
if(require.main===module){
 const directory='D:/CVFlow/.local/automation-state';fs.mkdirSync(directory,{recursive:true});
 const ledger=new SyntheticLedger(path.join(directory,'synthetic-ledger.sqlite'));
 try{console.log(JSON.stringify({initialized:true,syntheticOnly:true,...ledger.summary(),productionDeduplicationVerified:false}));}finally{ledger.close();}
}
module.exports={SyntheticLedger};
