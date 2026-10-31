import React,{useEffect,useRef,useState} from 'react';
import {ApiError} from './api.js';

const date=value=>new Date(value).toLocaleString('vi-VN',{dateStyle:'medium',timeStyle:'short'});
const uuid=value=>typeof value==='string'&&/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(value)&&value!=='00000000-0000-0000-0000-000000000000';
export default function InterviewBooking({link,api}){
 const token=useRef(link?.token||'');
 const initialLoadStarted=useRef(false);
 const [slots,setSlots]=useState([]),[selected,setSelected]=useState(''),[busy,setBusy]=useState(false);
 const [error,setError]=useState(''),[state,setState]=useState(link?.invalid?'invalid':'loading'),[booked,setBooked]=useState(null);
 async function load(){
  if(!token.current)return;
  setBusy(true);setError('');
  try{const result=await api.interviewSlots(token.current);if(!Array.isArray(result)||result.some(slot=>!uuid(slot?.id)||slot.status!=='Available'||!Number.isInteger(slot.version)||!Number.isFinite(Date.parse(slot.startTime))||!(Date.parse(slot.endTime)>Date.parse(slot.startTime))))throw Error('API trả danh sách lịch không hợp lệ.');setSlots(result);setSelected('');setState('ready');}
  catch(e){setError(e.message||'Không tải được lịch phỏng vấn.');setState(e.status===401?'invalid':'load-error');}
  finally{setBusy(false);}
 }
 useEffect(()=>{if(state==='loading'&&!initialLoadStarted.current){initialLoadStarted.current=true;void load();}},[]);
 async function choose(event){
  event.preventDefault();const slot=slots.find(item=>item.id===selected);
  if(!slot||!token.current)return;
  setBusy(true);setError('');setState('submitting');
  try{const result=await api.selectInterviewSlot(token.current,slot.id,slot.version);if(!uuid(result?.selectedSlotId)||result.selectedSlotId.toLowerCase()!==slot.id.toLowerCase())throw new ApiError('Chưa nhận được xác nhận đặt lịch hợp lệ. Không gửi lại yêu cầu.',200,null,true);setBooked(slot);setState('booked');token.current='';if(link)link.token='';}
  catch(e){
   if(e.outcomeUnconfirmed){setState('uncertain');setError('Chưa xác nhận được kết quả đặt lịch. Để tránh đặt trùng, không gửi lại yêu cầu; hãy liên hệ người phụ trách phỏng vấn để kiểm tra.');}
   else if(e.status===409){setState('ready');setError('Khung giờ vừa được chọn hoặc thay đổi. Hãy tải lại danh sách rồi chọn giờ còn trống.');}
   else {setState(e.status===401?'invalid':'ready');setError(e.message||'Không đặt được lịch.');}
  }finally{setBusy(false);}
 }
 return <div className="shell booking-shell"><header><span className="brand">CVFlow<span className="branddot">.</span></span><span className="mode live">LỊCH PHỎNG VẤN</span></header>
  <main><section className="panel booking-panel" aria-labelledby="booking-title"><div className="eyebrow">LỜI MỜI PHỎNG VẤN</div><h1 id="booking-title">Chọn khung giờ phù hợp</h1>
   <p>Chọn một khung giờ bên dưới. Lịch chỉ được xác nhận sau khi hệ thống hoàn tất thao tác đặt lịch.</p>
   {error&&<div className="alert error" role="alert">{error}</div>}
   {state==='loading'&&<p role="status">Đang tải khung giờ…</p>}
   {state==='invalid'&&<p role="status">Liên kết mời không hợp lệ hoặc đã hết hạn. Hãy liên hệ nhà tuyển dụng để được hỗ trợ.</p>}
   {state==='load-error'&&<button className="outline" disabled={busy} onClick={load}>Tải lại khung giờ</button>}
   {state==='ready'&&<>
    {!slots.length?<p role="status">Hiện không còn khung giờ trống trong lời mời này.</p>:<form onSubmit={choose}>
     <fieldset className="slot-list" disabled={busy}><legend>Khung giờ còn trống</legend>
      {slots.map(slot=><label className="slot-option" key={slot.id}><input type="radio" name="slot" value={slot.id} checked={selected===slot.id} onChange={()=>setSelected(slot.id)}/><span><strong>{date(slot.startTime)}</strong><small>Kết thúc {date(slot.endTime)}</small></span></label>)}
     </fieldset><button className="primary" disabled={busy||!selected}>Xác nhận khung giờ →</button>
    </form>}
    {slots.length>0&&<button className="text-button" disabled={busy} onClick={load}>Tải lại khung giờ</button>}
   </>}
   {state==='submitting'&&<p role="status">Đang xác nhận khung giờ…</p>}
   {state==='uncertain'&&<p role="status">Hệ thống chưa xác nhận được kết quả. Không tự gửi lại.</p>}
   {state==='booked'&&<div className="alert success" role="status"><strong>Đã xác nhận khung giờ.</strong><br/>{date(booked.startTime)} – {date(booked.endTime)}<p>Thông tin xác nhận tiếp theo sẽ được gửi qua kênh liên hệ của bạn.</p></div>}
   <small>Liên kết cá nhân của bạn sẽ không được lưu vào tài khoản hoặc trình duyệt này.</small>
  </section></main><footer><span className="brand">CVFlow.</span><p>AI assists. People decide.</p></footer>
 </div>;
}
