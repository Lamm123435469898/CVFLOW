import React,{useCallback,useEffect,useRef,useState} from 'react';
import {recruitmentLimits,requirementBudgetError} from './recruitmentLimits.js';
import InterviewPanel from './InterviewPanel.jsx';
import CopilotPanel from './CopilotPanel.jsx';

const hardLabel=value=>typeof value==='number'?['Pass','Fail','Unknown'][value]??'Unknown':value??'Unknown';
const terminal=value=>['Completed','Failed','DLQ','Parsed'].includes(value);

export default function RecruiterWorkspace({api,mode,initialJobId}){
 const [jobs,setJobs]=useState([]),[page,setPage]=useState(1),[more,setMore]=useState(false);
 const [selected,setSelected]=useState(initialJobId??''),[error,setError]=useState(''),[busy,setBusy]=useState(false);
 const updateJob=useCallback(updated=>setJobs(old=>old.map(j=>j.id===updated.id?{...j,...updated}:j)),[]);
 useEffect(()=>{let active=true;api.managedJobs(page).then(d=>{if(active){setJobs(d.items);setMore(d.hasMore);}}).catch(e=>{if(active)setError(e.message);});return()=>{active=false;};},[api,page]);
 async function create(e){e.preventDefault();const f=new FormData(e.currentTarget);setBusy(true);setError('');
  try{const job=await api.createJob({title:f.get('title'),department:f.get('department'),description:f.get('description')});
   setJobs(old=>[job,...old.filter(j=>j.id!==job.id)]);setSelected(job.id);
  }catch(e){setError(e.message);}finally{setBusy(false);}}
 return <section className="recruiter-home"><div className="page-title-row"><div><h1>Quản lý tuyển dụng</h1><p>Tạo JD, xem CV đã được chia sẻ và theo dõi các bước tuyển chọn.</p></div></div>
  {error&&<div className="alert error" role="alert">{error}</div>}
  <div className="recruiter-layout"><aside className="recruiter-sidebar" aria-label="Quản lý Job">
   <div className="panel job-directory"><div className="section-heading"><h2>Job bạn quản lý</h2><span>Trang {page}</span></div><p>Chọn Job để xem tiêu chí và hồ sơ.</p>
    <div className="managed-jobs">{jobs.map(j=><button aria-pressed={j.id===selected} className={'outline managed-job '+(j.id===selected?'selected':'')} key={j.id} onClick={()=>setSelected(j.id)}>
     <strong>{j.title}</strong><span>{j.status==='Draft'?'Bản nháp':j.status==='Closed'?'Đã đóng':j.status}</span></button>)}</div>
    {!jobs.length&&<p>Chưa có Job. Tạo bản nháp đầu tiên để bắt đầu.</p>}
    <div className="button-row directory-pagination"><button disabled={page===1} onClick={()=>setPage(p=>p-1)}>← Trước</button><span>Trang {page}</span><button disabled={!more} onClick={()=>setPage(p=>p+1)}>Tiếp →</button></div>
   </div>
   <details className="panel create-job-disclosure" open={!jobs.length}><summary>Tạo Job riêng tư <span aria-hidden="true">+</span></summary><form onSubmit={create}>
   <label>Vị trí<input name="title" required maxLength={255}/></label><label>Bộ phận<input name="department" maxLength={100}/></label>
   <label>Job Description<textarea name="description" required maxLength={recruitmentLimits.description} rows={7}/></label><small>JD tối đa 20.000 ký tự; tối đa 20 tiêu chí cho phân tích và công khai.</small><button className="primary" disabled={busy}>Tạo bản nháp →</button>
   <small>Job mới chưa công khai. Review và xác nhận tiêu chí trước khi xuất bản.</small></form></details>
  </aside>
  {selected?<JobWorkspace key={selected} api={api} mode={mode} id={selected} onJobChanged={updateJob}/>:<div className="panel workspace-welcome"><h2>Chọn Job để bắt đầu</h2><p>Mở một Job trong danh sách để review tiêu chí, tiếp nhận CV và chuẩn bị phỏng vấn.</p><p>Chưa có vị trí phù hợp? Tạo một bản nháp riêng tư ở mục Tạo Job.</p></div>}
  </div>
 </section>;
}

function JobWorkspace({api,mode,id,onJobChanged}){
 const [job,setJob]=useState(null),[requirements,setRequirements]=useState(null),[resumes,setResumes]=useState([]);
 const [processing,setProcessing]=useState({runs:[],analysis:[]}),[run,setRun]=useState(''),[results,setResults]=useState([]),[detail,setDetail]=useState(null);
 const [busy,setBusy]=useState(false),[error,setError]=useState(''),[notice,setNotice]=useState(''),[monitor,setMonitor]=useState(0),[pollStopped,setPollStopped]=useState(false);
 const [uploadFiles,setUploadFiles]=useState([]),[uploads,setUploads]=useState([]);
 const [interviewTarget,setInterviewTarget]=useState(null),[interviewPlans,setInterviewPlans]=useState({});
 const [resumePage,setResumePage]=useState(1),[moreResumes,setMoreResumes]=useState(false),[resumeLoading,setResumeLoading]=useState(true);
 const [runPage,setRunPage]=useState(1),[runRows,setRunRows]=useState([]),[moreRuns,setMoreRuns]=useState(false),[runLoading,setRunLoading]=useState(true);
 const selectedRun=runRows.find(r=>r.id===run);
 const operationInFlight=useRef(false);
 const pageCandidateIds=[...new Set(resumes.filter(r=>r.parsingStatus==='Parsed'&&r.candidateId).map(r=>r.candidateId))];
 const requirementError=requirementBudgetError(requirements?.requirements);
 const publicationError=requirementError||(!job?.description?.trim()||job.description.length>recruitmentLimits.description?'JD cần nội dung và tối đa 20.000 ký tự.':'');
 useEffect(()=>{let active=true;Promise.all([api.job(id),api.requirements(id)]).then(([j,r])=>{if(active){setJob(j);setRequirements(r);}}).catch(e=>{if(active)setError(e.message);});return()=>{active=false;};},[api,id]);
 useEffect(()=>{
  let active=true,timer,attempts=0;const abort=new AbortController();setPollStopped(false);
  async function refresh(){try{
   const [p,r,runs]=await Promise.all([api.processing(id,abort.signal),api.resumesPage(id,resumePage,abort.signal),api.runsPage(id,runPage,abort.signal)]);
   if(!active)return;setProcessing(p);setResumes(r.items);setMoreResumes(r.hasMore);setResumeLoading(false);setRunRows(runs.items);setMoreRuns(runs.hasMore);setRunLoading(false);attempts++;
   const states=[...runs.items,...p.analysis].map(x=>x.status).concat(r.items.map(x=>x.parsingStatus));
   if(states.some(s=>!terminal(s))&&attempts<12)timer=setTimeout(refresh,Math.min(3000*2**Math.floor(attempts/3),15000));
   else if(states.some(s=>!terminal(s)))setPollStopped(true);
  }catch(e){if(active){setError(e.message);setPollStopped(true);setResumeLoading(false);setRunLoading(false);}}}
  refresh();return()=>{active=false;abort.abort();clearTimeout(timer);};
 },[api,id,monitor,resumePage,runPage]);
 async function work(fn){if(operationInFlight.current)return;operationInFlight.current=true;setBusy(true);setError('');setNotice('');try{await fn();}catch(e){setError(e.message);}finally{operationInFlight.current=false;setBusy(false);}}
 async function startScreening(candidateIds){const r=await api.startScreening(id,candidateIds);setRunPage(1);setRun(r.screeningRunId);setRunRows(old=>[{id:r.screeningRunId,status:r.status||'Pending',requirementVersion:requirements.version},...old.filter(x=>x.id!==r.screeningRunId)].slice(0,20));setResults([]);setDetail(null);setMonitor(n=>n+1);}
 async function changeStatus(status){const updated=await api.status(id,status);setJob(updated);onJobChanged(updated);}
 function edit(index,key,value){setRequirements(old=>({...old,isConfirmed:false,dirty:true,requirements:old.requirements.map((r,i)=>i===index?{...r,[key]:value}:r)}));}
 async function download(resume){await work(async()=>{const blob=await api.download(id,resume.id);const url=URL.createObjectURL(blob);
  try{const a=document.createElement('a');a.href=url;a.download=resume.fileName;a.click();}finally{setTimeout(()=>URL.revokeObjectURL(url),1000);}});}
 if(!job)return <div className="panel">{error?<div role="alert">{error}</div>:<p role="status">Đang tải Job…</p>}</div>;
 return <div className="workspace-detail" aria-busy={busy}>
  {error&&<div className="alert error" role="alert">{error}</div>}{notice&&<div className="alert success" role="status">{notice}</div>}
  <div className="workspace-guide"><div className="workspace-shortcuts" role="navigation" aria-label="Các phần của Job">{[['overview','Nội dung JD'],['criteria','Tiêu chí'],['resumes','Hồ sơ CV'],['screening','Screening & quyết định']].map(([section,label])=><button key={section} type="button" onClick={()=>document.getElementById('workspace-'+section+'-'+id)?.scrollIntoView({block:'start',behavior:'instant'})}>{label}</button>)}</div>
   <p>{job.status==='Closed'?'Job đã đóng. Bạn vẫn có thể xem hồ sơ và kết quả trước đây.':!requirements?.requirements?.length?'Bước tiếp theo: phân tích JD để lấy tiêu chí, hoặc thêm tiêu chí thủ công.':!requirements.isConfirmed?'Bước tiếp theo: review tiêu chí, lưu phiên bản mới và xác nhận bản đã lưu.':!pageCandidateIds.length?'Bước tiếp theo: công khai JD để nhận hồ sơ ứng tuyển, hoặc tải CV đã được phép xử lý.':'Bước tiếp theo: chạy screening, đọc minh chứng và chọn quyết định cho từng ứng viên.'}</p>
  </div>
  <div className="panel job-overview" id={'workspace-overview-'+id}><div className="section-heading"><h2>{job.title}</h2><span className="pill">{job.status==='Draft'?'Bản nháp':job.status==='Closed'?'Đã đóng':job.status}</span></div>
   <p role="status">{job.status==='Draft'?'Đã tạo Job riêng tư. Phân tích và xác nhận tiêu chí trước khi công khai.':'Trạng thái hiện tại: '+job.status+'. Tin chỉ công khai sau thao tác Công khai JD; Job Closed không xuất hiện trên trang tìm việc.'}</p>
   <div className="button-row"><button className="outline" disabled={busy} onClick={()=>work(async()=>{await api.analyze(id);setMonitor(n=>n+1);setNotice('Đã xếp hàng phân tích JD. Theo dõi trạng thái xử lý bên dưới.');})}>Phân tích JD</button>
    <button className="outline" disabled={busy} onClick={()=>work(async()=>setRequirements(await api.requirements(id)))}>Tải lại tiêu chí</button>
    <button className="outline" disabled={busy} onClick={()=>work(()=>changeStatus('Published'))}>Đặt trạng thái Published</button>
    <button className="outline" disabled={busy||job.status==='Closed'} onClick={()=>work(()=>changeStatus('Closed'))}>Đóng Job</button></div>
   {processing.analysis.map((p,i)=><p key={i}>Phân tích JD: <strong>{p.status}</strong></p>)}
   <details><summary>Chỉnh sửa JD riêng tư</summary><form key={job.id+':'+job.title+':'+job.description} onSubmit={e=>{e.preventDefault();const f=new FormData(e.currentTarget);work(async()=>{const updated=await api.updateJob(id,{title:f.get('title'),department:f.get('department'),description:f.get('description')});setJob(updated);onJobChanged(updated);setNotice('Đã lưu JD riêng tư. Bản công khai và tiêu chí chưa tự thay đổi; hãy phân tích/review lại nếu cần, rồi chủ động công khai phiên bản mới.');});}}>
    <label>Tiêu đề JD<input name="title" required maxLength={255} defaultValue={job.title} disabled={busy}/></label>
    <label>Bộ phận JD<input name="department" maxLength={100} defaultValue={job.department||''} disabled={busy}/></label>
    <label htmlFor="private-jd-description">Nội dung JD</label><textarea id="private-jd-description" name="description" rows={7} required maxLength={recruitmentLimits.description} defaultValue={job.description||''} disabled={busy}/><small>JD tối đa 20.000 ký tự.</small>
    <button className="outline" disabled={busy}>Lưu JD riêng tư</button><small>Lưu không tự gửi sang AI và không tự cập nhật tin công khai. Tránh cùng chỉnh sửa JD với người khác; thay đổi lưu sau có thể ghi đè thay đổi trước.</small>
   </form></details>
  </div>
  {requirements&&<div className="panel requirements-editor" id={'workspace-criteria-'+id}><div className="section-heading"><h2>Review & chỉnh sửa tiêu chí</h2><span>v{requirements.version} · {requirements.isConfirmed?'Đã xác nhận':'Chưa xác nhận'}</span></div>
   <fieldset disabled={busy} style={{border:0,padding:0,margin:0,minWidth:0}}>{requirements.requirements.map((r,i)=><div className="requirement-edit" key={r.id||i}>
    <label>Nhóm<input maxLength={100} value={r.category} onChange={e=>edit(i,'category',e.target.value)}/></label>
    <label>Tiêu chí<input maxLength={recruitmentLimits.requirement} value={r.requirement} onChange={e=>edit(i,'requirement',e.target.value)}/></label>
    <label className="checkbox"><input type="checkbox" checked={r.isHardRequirement} onChange={e=>{edit(i,'isHardRequirement',e.target.checked);if(!e.target.checked)edit(i,'evaluationRule',null);}}/> Bắt buộc</label>
    {r.isHardRequirement&&<div className="rule-editor"><label htmlFor={'requirement-rule-'+i}>Quy tắc đánh giá</label><select id={'requirement-rule-'+i} value={r.evaluationRule?'required_skill':''} onChange={e=>edit(i,'evaluationRule',e.target.value?{type:'required_skill',operator:'equals_normalized',value:''}:null)}><option value="">Chưa định nghĩa — Unknown</option><option value="required_skill">Kỹ năng bắt buộc</option></select>
     {r.evaluationRule&&<label>Kỹ năng cần đối chiếu<input maxLength={recruitmentLimits.rule} value={r.evaluationRule.value} onChange={e=>edit(i,'evaluationRule',{...r.evaluationRule,value:e.target.value})}/></label>}<small>Đối chiếu tên kỹ năng đã chuẩn hóa; không suy luận số năm kinh nghiệm. Không có rule sẽ giữ Unknown.</small></div>}
    <button className="text-button" disabled={busy} onClick={()=>setRequirements(old=>({...old,isConfirmed:false,dirty:true,requirements:old.requirements.filter((_,n)=>n!==i)}))}>Xóa</button></div>)}
   <div className="button-row"><button className="outline" disabled={busy||requirements.requirements.length>=recruitmentLimits.requirements} onClick={()=>setRequirements(old=>old.requirements.length>=recruitmentLimits.requirements?old:{...old,isConfirmed:false,dirty:true,requirements:[...old.requirements,{category:'Skills',requirement:'',isHardRequirement:false,evaluationRule:null}]})}>+ Thêm tiêu chí</button>
    <button className="outline" disabled={busy||Boolean(requirementError)||requirements.requirements.some(r=>r.evaluationRule&&!r.evaluationRule.value.trim())} onClick={()=>work(async()=>setRequirements(await api.saveRequirements(id,requirements.version,requirements.requirements)))}>Lưu phiên bản mới</button>
    <button className="primary" disabled={busy||requirements.dirty||!requirements.requirements.length} onClick={()=>work(async()=>setRequirements(await api.confirm(id,requirements.version)))}>Xác nhận bản đã lưu</button></div></fieldset>
   <small>Tiêu chí bắt buộc chưa có rule sẽ cho Unknown. Tối đa 20 tiêu chí; hãy lưu rồi xác nhận bản mới trước khi screening.</small>{requirements.requirements.length>0&&publicationError&&<p role="status">{publicationError}</p>}<hr/>
   <p className="publication-help">Để công khai tin: xác nhận tiêu chí, đặt trạng thái Job thành Published rồi bấm Công khai JD. Trạng thái Published riêng lẻ chưa đưa tin lên trang tìm việc.</p>
   <div className="button-row"><button className="primary" disabled={busy||Boolean(publicationError)||!requirements.isConfirmed||job.status!=='Published'} onClick={()=>work(async()=>{await api.publish(id);setNotice('Đã công khai snapshot JD. Không chia sẻ CV hay lịch sử self-check.');})}>Công khai JD ↗</button>
    <button className="outline" disabled={busy} onClick={()=>work(async()=>{await api.unpublish(id);setNotice('Đã ngừng công khai.');})}>Ngừng công khai</button></div>
  </div>}
  <div className="panel job-resumes" id={'workspace-resumes-'+id}><h2>CV của Job</h2><p>CV recruiter tải lên và CV ứng viên đã chủ động đồng ý nộp. Self-check chưa nộp không xuất hiện ở đây.</p>
   <form onSubmit={e=>{e.preventDefault();work(async()=>{setUploads(await api.upload(id,uploadFiles));setUploadFiles([]);setResumePage(1);e.target.reset();setMonitor(n=>n+1);});}}>
    <label>Thêm CV PDF / DOCX<input type="file" multiple accept=".pdf,.docx" onChange={e=>setUploadFiles([...e.target.files])}/></label><small>Tối đa 10 file/lần, 5 MB/file. {mode==='demo'&&'Demo chỉ ghi tên giả lập, không đọc hoặc lưu file.'}</small>
    <button className="primary" disabled={busy||!uploadFiles.length||uploadFiles.length>10||job.status==='Closed'}>Tải CV lên</button></form>
    {uploads.map((u,i)=><p key={i} role="status">{u.originalFileName}: {u.outcomeUnconfirmed?'Chưa xác nhận được kết quả. Hãy tải lại danh sách CV trước khi gửi lại.':u.accepted?'Đã tiếp nhận':u.error}</p>)}
   <p><small>20 CV mỗi trang, chỉ trong Job bạn được phép quản lý.</small></p>
   {resumes.map(r=><div className="application-row" key={r.id}><span>{r.fileName}</span><span>{r.parsingStatus}</span><button className="outline" disabled={busy||mode==='demo'} onClick={()=>download(r)}>Tải CV gốc</button></div>)}
   {resumeLoading?<p role="status">Đang tải CV…</p>:!resumes.length&&<p>Chưa có CV được tiếp nhận trên trang này.</p>}
   <div className="button-row" aria-label="Phân trang CV"><button disabled={busy||resumeLoading||resumePage===1} onClick={()=>{setResumes([]);setResumeLoading(true);setResumePage(p=>p-1);}}>← CV trước</button><span>CV · Trang {resumePage}</span><button disabled={busy||resumeLoading||!moreResumes} onClick={()=>{setResumes([]);setResumeLoading(true);setResumePage(p=>p+1);}}>CV tiếp →</button></div>
   <button className="outline" disabled={busy} onClick={()=>setMonitor(n=>n+1)}>Cập nhật trạng thái</button>
   {pollStopped&&<p role="status">Đã dừng tự theo dõi. Công việc có thể đang chờ worker; bấm cập nhật để kiểm tra lại.</p>}
  </div>
  <div className="panel" id={'workspace-screening-'+id}><h2>Screening & recruiter review</h2><p>AI hỗ trợ. Quyết định tuyển dụng luôn do bạn xác nhận.</p>
   <p><small>Tối đa 100 ứng viên mỗi đợt. Với Job lớn hơn, screening nhóm ứng viên đã parse trên trang CV hiện tại; điểm và hạng thuộc riêng từng đợt.</small></p>
   <div className="button-row"><button className="primary" disabled={busy||job.status==='Closed'||!requirements?.isConfirmed} onClick={()=>work(()=>startScreening())}>Bắt đầu screening</button>
   <button className="outline" disabled={busy||resumeLoading||!pageCandidateIds.length||job.status==='Closed'||!requirements?.isConfirmed} onClick={()=>work(()=>startScreening(pageCandidateIds))}>Screening trang CV hiện tại ({pageCandidateIds.length})</button></div>
   <label>Đợt screening<select aria-label="Đợt screening" disabled={busy||runLoading} value={run} onChange={e=>{setRun(e.target.value);setResults([]);setDetail(null);}}><option value="">Chọn đợt screening</option>{runRows.map(r=><option key={r.id} value={r.id}>Tiêu chí v{r.requirementVersion} · {r.status} · {r.id.slice(0,8)}</option>)}</select></label>
   {selectedRun&&<p role="status">{selectedRun.status==='Pending'?'Đợt này đang chờ worker; chưa có kết quả AI.':selectedRun.status==='Processing'?'Đang xử lý. Kết quả chỉ xuất hiện sau khi cả đợt hoàn tất.':selectedRun.status==='Failed'?'Đợt screening đã lỗi. Kết quả chưa được xác nhận; không tự gửi lại hoặc thay đổi quyết định tuyển dụng.':'Đợt screening đã hoàn tất. Bấm tải kết quả để xem minh chứng.'}</p>}
   <div className="button-row" aria-label="Phân trang screening"><button disabled={busy||runLoading||runPage===1} onClick={()=>{setRun('');setResults([]);setDetail(null);setRunRows([]);setRunLoading(true);setRunPage(p=>p-1);}}>← Đợt trước</button><span>Screening · Trang {runPage}</span><button disabled={busy||runLoading||!moreRuns} onClick={()=>{setRun('');setResults([]);setDetail(null);setRunRows([]);setRunLoading(true);setRunPage(p=>p+1);}}>Đợt tiếp →</button></div>
   <button className="outline" disabled={busy||!run} onClick={()=>work(async()=>{const [r,p]=await Promise.all([api.results(run),api.runsPage(id,runPage)]);if(r.some(x=>x.jobId&&x.jobId!==id))throw Error('Kết quả không thuộc Job đang xem.');setRunRows(p.items);setMoreRuns(p.hasMore);setResults(r);setDetail(null);})}>Tải kết quả</button>
   {results.map(r=><div className="review-row" key={r.candidateId}><div><strong>{r.fullName}</strong><small>{r.email}</small></div><span>Hạng {r.rank??'—'} · {r.overallScore??'—'} /100 · {hardLabel(r.hardRequirementResult)}</span>
    <button className="outline" disabled={busy} onClick={()=>work(async()=>{const d=await api.result(run,r.candidateId);if((d.jobId&&d.jobId!==id)||(d.candidateId&&d.candidateId!==r.candidateId)||(d.runId&&d.runId!==run))throw Error('Minh chứng không thuộc hồ sơ đang xem.');setDetail({...d,candidateId:r.candidateId,candidateName:r.fullName});})}>Minh chứng</button>
    {['Shortlist','OnHold','Reject'].map(decision=><button className="text-button" key={decision} disabled={busy} onClick={()=>work(async()=>{await api.decision(id,r.candidateId,decision);if(decision!=='Shortlist'&&interviewTarget?.candidateId===r.candidateId)setInterviewTarget(null);setNotice('Đã ghi nhận quyết định '+decision);})}>{decision}</button>)}
    {typeof api.createInterview==='function'&&<button className="outline" disabled={busy} onClick={()=>setInterviewTarget(r)}>Chuẩn bị phỏng vấn</button>}</div>)}
   {interviewTarget&&<InterviewPanel key={id+':'+interviewTarget.candidateId} api={api} jobId={id} candidate={interviewTarget} busy={busy} work={work}
    plan={interviewPlans[interviewTarget.candidateId]||{}} onChange={patch=>setInterviewPlans(old=>({...old,[interviewTarget.candidateId]:{...(old[interviewTarget.candidateId]||{}),...patch}}))}/>}
   {detail&&<div className="evidence-panel"><h3>Minh chứng theo tiêu chí</h3><p>Điểm phù hợp /100, không phải % tiêu chí đạt hoặc xác suất tuyển dụng.</p>
    {(detail.requirements||[]).map((r,i)=><article key={r.jobRequirementId||i}><h4>{r.requirementText||'Tiêu chí'}</h4><p>{r.isHardRequirement?hardLabel(r.hardFilterStatus):'Ưu tiên · không áp dụng hard filter'} · {r.evidence?.score??'—'} /100</p>
     {r.evidence?.evidenceText?<blockquote>{r.evidence.evidenceText}</blockquote>:<p>Chưa có minh chứng.</p>}</article>)}
    {mode==='live'&&selectedRun?.status==='Completed'&&typeof api.askCopilot==='function'&&detail.candidateId&&<CopilotPanel key={id+':'+run+':'+detail.candidateId} api={api} runId={run} candidateId={detail.candidateId} candidateName={detail.candidateName} requirementVersion={selectedRun.requirementVersion} requirements={detail.requirements||[]}/>}
   </div>}
  </div>
 </div>;
}
