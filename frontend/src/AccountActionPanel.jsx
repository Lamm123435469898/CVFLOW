import React,{useRef,useState} from 'react';
import {LiveApi} from './api.js';

export default function AccountActionPanel({link,onConsumed=()=>{}}){
 const [token,setToken]=useState(link?.token||''),[busy,setBusy]=useState(false),[error,setError]=useState(''),[done,setDone]=useState(false);
 const flight=useRef(false),api=new LiveApi();
 async function submit(event){
  event.preventDefault();if(flight.current||!token)return;
  const form=event.currentTarget,fields=new FormData(form),password=fields.get('password');
  if(link.action==='reset-password'&&(typeof password!=='string'||!password.trim()||password.length<12||password.length>128)){setError('Mật khẩu cần 12–128 ký tự và không chỉ chứa khoảng trắng.');return;}
  if(link.action==='reset-password'&&password!==fields.get('confirm')){setError('Hai mật khẩu chưa khớp.');return;}
  flight.current=true;setBusy(true);setError('');
  try{
   if(link.action==='verify-email')await api.confirmEmail(token);else await api.confirmReset(token,password);
   form.reset();setToken('');onConsumed();setDone(true);
  }catch{setError('Chưa xác nhận được kết quả. Liên kết có thể đã dùng, hết hạn hoặc dịch vụ chưa sẵn sàng. Chưa tự gửi lại.');}
  finally{flight.current=false;setBusy(false);}
 }
 return <main><section className="panel"><h1>{link?.action==='verify-email'?'Xác minh email':'Đặt lại mật khẩu'}</h1>
  {done?<><p role="status">Đã hoàn tất. Hãy đăng nhập lại; thao tác này không tự mở phiên đăng nhập.</p><a href="/">Về CVFlow</a></>:
   !token?<><p role="alert">Liên kết không hợp lệ. Hãy yêu cầu một liên kết mới.</p><a href="/">Về CVFlow</a></>:
   <form onSubmit={submit}>{link.action==='reset-password'&&<>
    <label>Mật khẩu mới<input name="password" type="password" autoComplete="new-password" minLength={12} maxLength={128} required disabled={busy}/></label>
    <label>Nhập lại mật khẩu<input name="confirm" type="password" autoComplete="new-password" minLength={12} maxLength={128} required disabled={busy}/></label>
   </>}<p>Liên kết chỉ dùng một lần. Mật khẩu được đặt lại sẽ yêu cầu các thiết bị đăng nhập lại.</p>
   {error&&<p role="alert">{error}</p>}<button className="primary" disabled={busy}>{busy?'Đang xử lý…':'Xác nhận'}</button><p><a href="/">Về đăng nhập</a></p></form>}
 </section></main>;
}
