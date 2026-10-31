import React,{useEffect,useRef} from 'react';
import {ApiError} from './api.js';
const uuid=value=>typeof value==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(value)&&value!=='00000000-0000-0000-0000-000000000000';
export default function InterviewPanel({api,jobId,candidate,plan={},onChange,busy,work}){
 const active=useRef(true);useEffect(()=>{active.current=true;return()=>{active.current=false;};},[]);
 const phase=plan.phase||'draft',receipt=plan.receipt;
 function update(patch){if(active.current)onChange(patch);}
 function create(event){
  event.preventDefault();const fields=new FormData(event.currentTarget);
  work(async()=>{
   const start=new Date(fields.get('start')),end=new Date(fields.get('end'));
   if(!Number.isFinite(start.getTime())||!Number.isFinite(end.getTime())||end<=start)throw Error('Thời gian kết thúc phải sau thời gian bắt đầu.');
   try{
    const result=await api.createInterview(jobId,candidate.candidateId,[{startTime:start.toISOString(),endTime:end.toISOString()}]);
    if(!uuid(result?.interviewId)||!uuid(result?.jobId)||!uuid(result?.candidateId)||result.jobId.toLowerCase()!==jobId.toLowerCase()||result.candidateId.toLowerCase()!==candidate.candidateId.toLowerCase()||!Array.isArray(result?.proposedSlots)||!result.proposedSlots.length||result.proposedSlots.some(s=>!s||!uuid(s.id)||!Number.isFinite(Date.parse(s.startTime))||!(Date.parse(s.endTime)>Date.parse(s.startTime)))){
     throw new ApiError('Chưa nhận được xác nhận phỏng vấn hợp lệ. Kết quả chưa rõ; không tự tạo lại đề xuất.',201,null,true);
    }
    update({phase:'created',receipt:result});
   }catch(error){if(error.outcomeUnconfirmed)update({phase:'uncertain'});throw error;}
  });
 }
 function approve(){work(async()=>{
  try{await api.approveInterview(receipt.interviewId);update({phase:'approved'});}
  catch(error){if(error.outcomeUnconfirmed)update({phase:'uncertain'});throw error;}
 });}
 return <section className="panel" aria-label="Chuẩn bị phỏng vấn">
  <h3>Phỏng vấn · {candidate.fullName}</h3>
  <p>Chỉ tạo phỏng vấn cho ứng viên đã được Shortlist trên Job này. Tạo đề xuất và phê duyệt là hai thao tác riêng.</p>
  <p><small>Phê duyệt chỉ xếp hàng xử lý lời mời; chưa xác nhận email đã gửi hoặc lịch đã được tạo.</small></p>
  {phase==='draft'&&<form onSubmit={create}>
   <label>Bắt đầu phỏng vấn<input type="datetime-local" name="start" required value={plan.start||''} disabled={busy} onChange={e=>update({start:e.target.value})}/></label>
   <label>Kết thúc phỏng vấn<input type="datetime-local" name="end" required value={plan.end||''} disabled={busy} onChange={e=>update({end:e.target.value})}/></label>
   <small>Nhập theo múi giờ trình duyệt: {Intl.DateTimeFormat().resolvedOptions().timeZone}. Dữ liệu được gửi dưới dạng UTC.</small>
   <button className="outline" disabled={busy}>Tạo đề xuất phỏng vấn</button>
  </form>}
  {receipt&&<div><p>Mã phỏng vấn: <code>{receipt.interviewId}</code></p>
   <ul>{receipt.proposedSlots.map(s=><li key={s.id}>{new Date(s.startTime).toLocaleString('vi-VN')} → {new Date(s.endTime).toLocaleString('vi-VN')}</li>)}</ul></div>}
  {phase==='created'&&<button className="primary" disabled={busy} onClick={approve}>Phê duyệt và xếp hàng</button>}
  {phase==='approved'&&<p role="status">Đã phê duyệt và xếp hàng. Chưa xác nhận thư đã gửi.</p>}
  {phase==='uncertain'&&<p role="status">Kết quả phỏng vấn chưa rõ. Không tự gửi lại; hãy giữ mã phỏng vấn nếu có và liên hệ người quản trị để kiểm tra trước khi tiếp tục.</p>}
 </section>;
}
