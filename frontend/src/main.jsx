import React, {useEffect, useRef, useState} from 'react';
import {createRoot} from 'react-dom/client';
import {LiveApi} from './api.js';
import {DemoApi} from './demo.js';
import './style.css';
import RecruiterWorkspace from './RecruiterWorkspace.jsx';
import AccountActionPanel from './AccountActionPanel.jsx';
import {takeAccountLink} from './accountLink.js';
import {takeInterviewLink} from './interviewLink.js';
import InterviewBooking from './InterviewBooking.jsx';

const accountLink=takeAccountLink(window.location,window.history);
const interviewLink=accountLink?null:takeInterviewLink(window.location,window.history);

const formatDate=value=>new Date(value).toLocaleDateString('vi-VN');
const isRecruiter=user=>['Recruiter','Admin'].includes(user?.role);
function App({mode,initialUser,sessionExpired,onModeChange,onAuthenticated,onSessionReset,onSessionExpired}){
 const [user]=useState(initialUser),[page,setPage]=useState(sessionExpired?'auth':'discover');
 const [jobs,setJobs]=useState([]),[query,setQuery]=useState(''),[selected,setSelected]=useState(null);
 const [error,setError]=useState(''),[notice,setNotice]=useState(sessionExpired?'Phiên đăng nhập đã hết hạn. Dữ liệu riêng đã được đóng; hãy đăng nhập lại.':''),[busy,setBusy]=useState(false);
 const [checks,setChecks]=useState([]),[applications,setApplications]=useState([]),[result,setResult]=useState(null);
 const [checkPage,setCheckPage]=useState(1),[moreChecks,setMoreChecks]=useState(false),[applicationPage,setApplicationPage]=useState(1),[moreApplications,setMoreApplications]=useState(false);
 const [consent,setConsent]=useState(false),[providerConsent,setProviderConsent]=useState(false);
 const [file,setFile]=useState(null),[authMode,setAuthMode]=useState('login'),[demoRole,setDemoRole]=useState('Candidate');
 const [managed,setManaged]=useState(null);
 const [listPage,setListPage]=useState(1),[hasMore,setHasMore]=useState(false);
 const token=useRef(initialUser?.accessToken??null),demo=useRef(new DemoApi()),live=useRef(new LiveApi(()=>token.current,onSessionExpired));
 const api=mode==='demo'?demo.current:live.current;
 const operationInFlight=useRef(false),listGeneration=useRef(0),cvInput=useRef(null);
 useEffect(()=>{
  if(mode!=='live'||!user?.expiresAt)return;
  const expires=Date.parse(user.expiresAt);if(!Number.isFinite(expires))return;
  let timer;const checkExpiry=()=>{clearTimeout(timer);const remaining=expires-Date.now();
   if(remaining<=0){token.current=null;onSessionExpired();}else timer=setTimeout(checkExpiry,Math.min(remaining,60000));};
  const visible=()=>{if(!document.hidden)checkExpiry();};
  checkExpiry();window.addEventListener('focus',checkExpiry);document.addEventListener('visibilitychange',visible);
  return()=>{clearTimeout(timer);window.removeEventListener('focus',checkExpiry);document.removeEventListener('visibilitychange',visible);};
 },[mode,user,onSessionExpired]);
 async function work(fn){if(operationInFlight.current)return;operationInFlight.current=true;setBusy(true);setError('');setNotice('');try{await fn();}catch(e){setError(e.message||'Có lỗi xảy ra.');}finally{operationInFlight.current=false;setBusy(false);}}
 async function loadJobs(q=query,p=1){const generation=++listGeneration.current;setJobs([]);setHasMore(false);const data=await api.list(q,p);if(generation!==listGeneration.current)return;setJobs(data.items);setListPage(p);setHasMore(data.hasMore);}
 useEffect(()=>{let active=true;const generation=++listGeneration.current;api.list('').then(d=>{if(active&&generation===listGeneration.current){setJobs(d.items);setHasMore(d.hasMore);}}).catch(e=>{if(active&&generation===listGeneration.current)setError(e.message);});return()=>{active=false;};},[mode]);
 function navigate(next){setPage(next);setError('');setNotice('');setConsent(false);}
 function switchMode(){onModeChange();}
 async function openJob(j){await work(async()=>{setSelected(await api.detail(j.id));setResult(null);setFile(null);setProviderConsent(false);navigate('job');});}
 async function history(nextCheckPage=1,nextApplicationPage=1){await work(async()=>{
  const [c,a]=await Promise.all([api.historyPage(nextCheckPage),api.applicationsPage(nextApplicationPage)]);
  setChecks(c.items);setCheckPage(c.page);setMoreChecks(c.hasMore);setApplications(a.items);setApplicationPage(a.page);setMoreApplications(a.hasMore);navigate('history');});}
 function signOut(){onSessionReset();}
 async function authenticate(event){
  event.preventDefault();const fields=new FormData(event.currentTarget);
  await work(async()=>{if(authMode==='register'){const r=await api.register(fields.get('email'),fields.get('password'));setNotice(r.message);setAuthMode('login');}
   else {const u=await api.login(fields.get('email'),fields.get('password'),demoRole);onAuthenticated(u);}});
 }
 async function apply(){
  await work(async()=>{if(!consent)throw Error('Hãy xác nhận đồng ý chia sẻ CV trước khi nộp.');await api.apply(result.id,consent);setConsent(false);setNotice('Đã nộp hồ sơ. Nhà tuyển dụng nhận CV, không nhận lịch sử tự check riêng tư.');});
 }
 const badge=<span className={'mode '+mode}>{mode==='demo'?'DEMO · DỮ LIỆU GIẢ':'LIVE · API LOCAL'}</span>;
 return <div className="shell">
  <header><button className="brand" disabled={busy} onClick={()=>navigate('discover')}><span className="brandmark">c<span>f</span></span>CVFlow<span className="branddot">.</span></button>
   <nav aria-label="Điều hướng chính"><button disabled={busy} className={page==='discover'?'active':''} onClick={()=>navigate('discover')}>Khám phá việc làm</button>
    {user?.role==='Candidate'&&<button disabled={busy} onClick={()=>history()}>CV của tôi</button>}
    {isRecruiter(user)&&<button disabled={busy} onClick={()=>navigate('recruiter')}>Không gian tuyển dụng</button>}
   </nav><div className="header-actions">{badge}<button className="mode-switch" disabled={busy} onClick={switchMode}>Chuyển {mode==='demo'?'Live':'Demo'}</button>
    {user?<button className="outline" disabled={busy} onClick={signOut}>Đăng xuất</button>:<button className="primary small" disabled={busy} onClick={()=>navigate('auth')}>Đăng nhập <span>↗</span></button>}</div>
  </header>
  <div className="demo-strip">{mode==='demo'?'Bạn đang xem bản demo. Kết quả được dựng sẵn; file, email và mật khẩu không được gửi lên server.':'Chế độ API thật. Chưa gửi CV cho AI hoặc recruiter nếu bạn chưa đồng ý. Backend phải được cấu hình riêng.'}</div>
  <main aria-busy={busy}>
   {user&&mode==='live'&&<div className="button-row"><button className="text-button" disabled={busy} onClick={()=>work(async()=>{await api.logoutAll();onSessionReset();})}>Đăng xuất mọi thiết bị</button><small>Yêu cầu đăng nhập lại trên mọi thiết bị.</small></div>}
   {error&&<div className="alert error" role="alert">{error}</div>}{notice&&<div className="alert success" role="status">{notice}</div>}
   {busy&&<div className="loading" role="status">Đang xử lý…</div>}
   {page==='discover'&&<>
    <section className="hero"><div className="hero-copy"><div className="eyebrow"><span className="pulse"/> ĐÚNG NGƯỜI. ĐÚNG CƠ HỘI.</div>
     <h1>Bước tiếp theo,<br/>bắt đầu từ <em>chính bạn.</em></h1>
     <p>Khám phá công việc phù hợp. Hiểu CV của bạn đáp ứng những gì — với minh chứng rõ ràng, trước khi quyết định ứng tuyển.</p>
     <form className="search" onSubmit={e=>{e.preventDefault();work(()=>loadJobs(query));}}><span aria-hidden="true">⌕</span><input disabled={busy} aria-label="Tìm việc theo vị trí hoặc bộ phận" placeholder="Vị trí, kỹ năng hoặc bộ phận…" value={query} onChange={e=>setQuery(e.target.value)}/><button className="primary" disabled={busy}>Tìm cơ hội <span>→</span></button></form>
     <div className="popular">GỢI Ý <button disabled={busy} onClick={()=>{setQuery('.NET');work(()=>loadJobs('.NET'));}}>.NET</button><button disabled={busy} onClick={()=>{setQuery('React');work(()=>loadJobs('React'));}}>React</button><button disabled={busy} onClick={()=>{setQuery('Design');work(()=>loadJobs('Design'));}}>Design</button></div>
    </div><div className="hero-art" aria-label="Minh họa phân tích CV riêng tư"><div className="orb orb-one"/><div className="orb orb-two"/>
     <div className="mini-tag"><span>✦</span> Sự phù hợp có cơ sở</div><div className="cv-card"><div className="cv-top"><div className="avatar">AN</div><div><strong>CV của bạn</strong><small>Không gian riêng tư</small></div><span className="lock">⌑</span></div><div className="cv-line wide"/><div className="cv-line"/><div className="match"><div><small>MỨC ĐỘ PHÙ HỢP</small><strong>76<span>/100</span></strong></div><div className="score-ring">↗</div></div><div className="mini-criteria"><span>✓ Kỹ năng chuyên môn</span><span>✓ Kinh nghiệm liên quan</span><span className="unknown">○ Cần bổ sung minh chứng</span></div><div className="card-note">SỐ MINH HỌA · KHÔNG PHẢI ĐÁNH GIÁ THỰC</div></div><div className="privacy-tag">⌑ CV chỉ được chia sẻ khi bạn đồng ý</div></div>
    </section>
    <section className="opportunities"><div className="section-heading"><div><div className="eyebrow">MỘT BƯỚC GẦN HƠN</div><h2>Cơ hội đang chờ bạn<span>.</span></h2></div><span>{mode==='demo'?'Danh sách minh họa':'Tin tuyển dụng công khai'}</span></div>
     <div className="jobs-grid">{jobs.map((j,i)=><button className="job-card" disabled={busy} key={j.id} onClick={()=>openJob(j)}><div className="job-card-top"><span className={'company-icon icon-'+(i%3)}>{j.department?.slice(0,1)||'J'}</span><span className="pill">{j.department||'Tuyển dụng'}</span><span className="arrow">↗</span></div><h3>{j.title}</h3><p>{j.description.slice(0,135)}…</p><div className="tags">{j.requirements.slice(0,2).map(r=><span key={r.id}>{r.category}</span>)}</div><div className="job-card-bottom"><span>{formatDate(j.publishedAt)}</span><strong>Xem & kiểm tra CV →</strong></div></button>)}</div>
     {!jobs.length&&<div className="empty">Chưa có tin phù hợp. Thử từ khóa khác hoặc quay lại sau.</div>}
     <div className="pagination"><button disabled={busy||listPage===1} onClick={()=>work(()=>loadJobs(query,listPage-1))}>← Trước</button><span>Trang {listPage}</span><button disabled={busy||!hasMore} onClick={()=>work(()=>loadJobs(query,listPage+1))}>Tiếp →</button></div>
    </section><section className="principles"><div><b>01</b><strong>Minh chứng, không phỏng đoán</strong><p>Đối chiếu từng tiêu chí với nội dung CV.</p></div><div><b>02</b><strong>Riêng tư từ bước đầu</strong><p>Bạn quyết định khi nào chia sẻ hồ sơ.</p></div><div><b>03</b><strong>Con người quyết định</strong><p>AI hỗ trợ đánh giá, không quyết định tuyển dụng.</p></div></section>
   </>}
   {page==='auth'&&<section className="auth-layout"><div><div className="eyebrow">KHÔNG GIAN CỦA BẠN</div><h1>Mỗi hành trình<br/>đều có điểm bắt đầu.</h1><p>Tự kiểm tra CV riêng tư, lưu kết quả và ứng tuyển khi bạn sẵn sàng.</p></div><form className="panel" onSubmit={authenticate}><h2>{authMode==='login'?'Chào mừng trở lại':'Tạo tài khoản ứng viên'}</h2><p>{mode==='demo'?'Dùng thông tin giả bất kỳ; không gửi server.':'Tài khoản recruiter do quản trị viên cấp.'}</p>
    <label>Email<input disabled={busy} name="email" type="email" autoComplete="username" required maxLength={255}/></label><label>Mật khẩu<input disabled={busy} name="password" type="password" autoComplete={authMode==='login'?'current-password':'new-password'} required minLength={authMode==='register'?12:1} maxLength={128}/></label>
    {mode==='demo'&&<label>Vai trò demo<select disabled={busy} value={demoRole} onChange={e=>setDemoRole(e.target.value)}><option value="Candidate">Ứng viên</option><option value="Recruiter">Recruiter</option></select></label>}
    <button className="primary" disabled={busy}>{authMode==='login'?'Đăng nhập':'Đăng ký'} →</button><button type="button" className="text-button" disabled={busy} onClick={()=>setAuthMode(authMode==='login'?'register':'login')}>{authMode==='login'?'Chưa có tài khoản? Đăng ký ứng viên':'Đã có tài khoản? Đăng nhập'}</button>
    {mode==='live'&&<div className="button-row">{[['Quên mật khẩu','reset'],['Gửi lại xác minh email','verify']].map(([label,action])=><button key={action} type="button" className="text-button" disabled={busy} onClick={event=>{const email=event.currentTarget.form.elements.namedItem('email').value;work(async()=>{const response=action==='reset'?await api.requestPasswordReset(email):await api.requestEmailVerification(email);setNotice(response.message);});}}>{label}</button>)}</div>}
    <small>Phiên đăng nhập chỉ ở bộ nhớ tab; không lưu token vào localStorage.</small></form></section>}
   {page==='job'&&selected&&<section><button className="back" disabled={busy} onClick={()=>navigate('discover')}>← Quay lại cơ hội</button><div className="detail-layout"><article className="panel"><div className="eyebrow">{selected.department}</div><h1>{selected.title}</h1><div className="meta">JD công khai · Phiên bản {selected.revision} · {formatDate(selected.publishedAt)}</div><h3>Về cơ hội này</h3><p className="prewrap">{selected.description}</p><h3>Những điều chúng tôi tìm kiếm</h3><ul className="requirement-list">{selected.requirements.map(r=><li key={r.id}><span>{r.isHardRequirement?'●':'○'}</span><div>{r.requirement}<small>{r.isHardRequirement?'Tiêu chí bắt buộc':'Tiêu chí ưu tiên'}</small></div></li>)}</ul></article>
    <aside><div className="panel check-panel"><span className="icon-label">⌑</span><h2>CV của bạn phù hợp đến đâu?</h2><p>Tự kiểm tra trước khi ứng tuyển. Recruiter không thấy CV và kết quả tự check của bạn.</p>
     {user?.role==='Candidate'?<form onSubmit={e=>{e.preventDefault();work(async()=>{setResult(null);setConsent(false);if(!file)throw Error('Hãy chọn CV.');if(mode==='live'&&file.size>5*1024*1024)throw Error('CV tối đa 5 MB.');setResult(await api.check(selected.id,file,providerConsent));setFile(null);if(cvInput.current)cvInput.current.value='';});}}>
      <label className="upload">↑ Chọn CV PDF / DOCX<input ref={cvInput} type="file" disabled={busy} accept=".pdf,.docx" onChange={e=>{setFile(e.target.files?.[0]||null);setResult(null);setConsent(false);}}/><small>Tối đa 5 MB · Kết quả riêng tư</small></label>
      <label className="checkbox"><input type="checkbox" disabled={busy} checked={providerConsent} onChange={e=>setProviderConsent(e.target.checked)}/><span>Tôi đồng ý gửi nội dung CV tới nhà cung cấp AI để tự đánh giá. {mode==='demo'&&'(Demo không đọc hoặc gửi file.)'}</span></label><button className="primary full" disabled={busy||!providerConsent||!file}>Kiểm tra CV →</button></form>:<button className="primary full" disabled={busy} onClick={()=>navigate('auth')}>Đăng nhập ứng viên để kiểm tra</button>}
     {isRecruiter(user)&&<button className="outline full" onClick={()=>work(async()=>{const r=await api.clone(selected.id);setManaged(await api.job(r.id));navigate('recruiter');})}>Sao chép thành Job riêng tư</button>}</div><p className="aside-note">AI hỗ trợ bạn hiểu hồ sơ. Điểm số không phải xác suất trúng tuyển.</p></aside></div>
    {result&&<ResultPanel result={result} consent={consent} onConsent={setConsent} onApply={apply} busy={busy} mode={mode}/>}</section>}
   {page==='history'&&user?.role==='Candidate'&&<section><div className="section-heading"><div><div className="eyebrow">CHỈ MÌNH BẠN</div><h1>CV & hành trình của tôi</h1></div><button className="outline" disabled={busy} onClick={()=>history(checkPage,applicationPage)}>Tải lại</button></div><div className="history-grid">{checks.map(c=><button className="panel history-card" key={c.id} disabled={busy} onClick={()=>{setSelected(null);setResult(c);navigate('check');}}><span className="pill">Riêng tư</span><h3>{c.fileName}</h3><p>{formatDate(c.createdAt)} · JD v{c.publicationRevision}</p><strong>{c.result.overallScore??'—'}<small> / 100</small></strong><span>Xem minh chứng →</span></button>)}</div>{!checks.length&&<div className="empty">Chưa có kết quả trên trang này. Chọn một Job công khai để bắt đầu.</div>}
    <div className="button-row" aria-label="Phân trang kết quả riêng"><button disabled={busy||checkPage===1} onClick={()=>history(checkPage-1,applicationPage)}>← Kết quả trước</button><span>Kết quả · Trang {checkPage}</span><button disabled={busy||!moreChecks} onClick={()=>history(checkPage+1,applicationPage)}>Kết quả tiếp →</button></div>
    <h2>Hồ sơ đã chủ động nộp</h2>{applications.map(a=><div className="application-row" key={a.id}><span>Job {a.jobId}</span><span>Đã đồng ý chia sẻ · {formatDate(a.consentedAt)}</span></div>)}
    <div className="button-row" aria-label="Phân trang hồ sơ đã nộp"><button disabled={busy||applicationPage===1} onClick={()=>history(checkPage,applicationPage-1)}>← Hồ sơ trước</button><span>Hồ sơ · Trang {applicationPage}</span><button disabled={busy||!moreApplications} onClick={()=>history(checkPage,applicationPage+1)}>Hồ sơ tiếp →</button></div>
   </section>}
   {page==='check'&&user?.role==='Candidate'&&result&&<section><button className="back" disabled={busy} onClick={()=>history(checkPage,applicationPage)}>← Lịch sử riêng tư</button><p>Kết quả được lưu theo phiên bản JD tại lần kiểm tra. Bạn vẫn xem được minh chứng khi tin đã đóng; việc nộp hồ sơ được server kiểm tra theo trạng thái hiện tại.</p><ResultPanel result={result} consent={consent} onConsent={setConsent} onApply={apply} busy={busy} mode={mode}/></section>}
   {page==='recruiter'&&isRecruiter(user)&&<RecruiterWorkspace api={api} mode={mode} initialJobId={managed?.id}/>}
  </main><footer><span className="brand">CVFlow.</span><p>AI assists. People decide.</p><small>{mode==='demo'?'Local prototype · Synthetic data only':'CVFlow · Không quyết định tuyển dụng tự động'}</small></footer>
 </div>;
}
function ResultPanel({result,consent,onConsent,onApply,busy,mode}){
 return <section className="panel result-panel"><div className="section-heading"><div><div className="eyebrow">KẾT QUẢ RIÊNG TƯ {mode==='demo'?'· MINH HỌA':''}</div><h2>Hiểu hồ sơ, chọn bước tiếp theo.</h2><p>{result.fileName} · JD v{result.publicationRevision}</p></div><div className="big-score">{result.result.overallScore??'—'}<small>/100</small></div></div><p>Hard filter: <strong>{result.result.hardFilter}</strong>. Điểm phù hợp /100 phản ánh tương đồng nội dung, không phải % tiêu chí đạt hay xác suất được tuyển.</p><div className="feedback">{result.result.requirements.map(r=><article key={r.requirementId}><div><strong>{r.requirement}</strong><span>{r.similarityScore==null?'Không chấm':r.similarityScore+'/100'} · {r.hardFilter}</span></div>{r.evidence&&<blockquote>{r.evidence}</blockquote>}</article>)}</div><div className="consent-box"><h3>Bạn muốn ứng tuyển?</h3><p>Bước này chia sẻ bản CV đã kiểm tra với recruiter của Job. Kết quả tự check và các lần kiểm tra khác vẫn riêng tư.</p><label className="checkbox"><input type="checkbox" disabled={busy} checked={consent} onChange={e=>onConsent(e.target.checked)}/><span>Tôi đồng ý chia sẻ CV này với nhà tuyển dụng để ứng tuyển.</span></label><button className="primary" disabled={busy||!consent} onClick={onApply}>Chủ động nộp hồ sơ →</button></div></section>;
}
function SessionRoot(){
 const [session,setSession]=useState({mode:'demo',generation:0,user:null,expired:false});
 const replace=change=>setSession(old=>({...old,...change,expired:false,generation:old.generation+1}));
 const expire=generation=>setSession(old=>old.generation!==generation||!old.user?old:{...old,user:null,expired:true,generation:old.generation+1});
 const reset=generation=>setSession(old=>old.generation!==generation?old:{...old,user:null,expired:false,generation:old.generation+1});
 return <App key={session.generation} mode={session.mode} initialUser={session.user} sessionExpired={session.expired} onSessionExpired={()=>expire(session.generation)} onModeChange={()=>replace({mode:session.mode==='demo'?'live':'demo',user:null})} onAuthenticated={user=>replace({user})} onSessionReset={()=>reset(session.generation)}/>;
}
createRoot(document.getElementById('root')).render(<React.StrictMode>{accountLink?<AccountActionPanel link={accountLink} onConsumed={()=>{accountLink.token='';}}/>:interviewLink?<InterviewBooking link={interviewLink} api={new LiveApi()}/>:<SessionRoot/>}</React.StrictMode>);
