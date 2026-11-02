export class ApiError extends Error {
 constructor(message,status,retryAfter=null,outcomeUnconfirmed=false){super(message);this.name='ApiError';this.status=status;this.retryAfter=retryAfter;this.outcomeUnconfirmed=outcomeUnconfirmed;}
}
const unconfirmedMessage='Kết quả thao tác chưa được xác nhận. Hãy tải lại dữ liệu trước khi gửi lại; chưa tự gửi lại yêu cầu.';
const mutates=method=>!['GET','HEAD'].includes(method.toUpperCase());
function retryDelay(value){
 if(!value)return null;
 const seconds=/^\d+$/.test(value)?Number(value):Math.ceil((Date.parse(value)-Date.now())/1000);
 return Number.isFinite(seconds)&&seconds>=0?Math.min(seconds,3600):null;
}
export class LiveApi {
 constructor(token=()=>null,onUnauthorized=()=>{}){this.token=token;this.onUnauthorized=onUnauthorized;}
 failure(response,data,path,hadToken,method='GET',readOnlyPost=false){
  const status=response.status,retryAfter=retryDelay(response.headers?.get('retry-after'));
  if(status===401&&hadToken)this.onUnauthorized();
  const messages={401:path==='/auth/login'?'Email hoặc mật khẩu không đúng.':'Phiên đăng nhập không hợp lệ. Hãy đăng nhập lại.',403:'Bạn không có quyền thực hiện thao tác này.',
   404:'Không tìm thấy tài nguyên hoặc bạn không có quyền truy cập.',409:'Dữ liệu đã thay đổi. Hãy tải lại trước khi tiếp tục.',413:'File hoặc yêu cầu vượt kích thước cho phép.',
   415:'Định dạng file chưa được hỗ trợ.',422:'Không đọc được nội dung file hoặc phản hồi phân tích.',429:'Đã đạt giới hạn yêu cầu. '+(retryAfter===null?'Hãy thử lại sau.':'Thử lại sau '+retryAfter+' giây.'),
   502:'Dịch vụ phân tích chưa trả kết quả hợp lệ. Hãy thử lại sau.',503:'Dịch vụ tạm thời chưa sẵn sàng hoặc đã chạm ngân sách. Chưa tự gửi lại yêu cầu.',504:'Phân tích vượt thời hạn cho phép. Chưa tự gửi lại yêu cầu.'};
  if(status===401&&path.startsWith('/interviews/public/'))messages[401]='Liên kết mời không hợp lệ hoặc đã hết hạn. Hãy liên hệ nhà tuyển dụng để được hỗ trợ.';
  const business=data?.error??data?.Error;
  if(status===422&&path==='/interviews')return new ApiError('Chưa đủ điều kiện tạo phỏng vấn. Hãy kiểm tra quyết định Shortlist của ứng viên trên Job này.',status,retryAfter);
  const message=[400,409].includes(status)&&typeof business==='string'&&business.length<=500?business:messages[status]||'Yêu cầu không thành công ('+status+').';
  const unconfirmed=mutates(method)&&!readOnlyPost&&status>=500;
  return new ApiError(unconfirmed?message+' '+unconfirmedMessage:message,status,retryAfter,unconfirmed);
 }
 async request(path,{method='GET',body,signal,readOnlyPost=false}={}){
  signal=AbortSignal.any([AbortSignal.timeout(75000),...(signal?[signal]:[])]);
  const headers={Accept:'application/json'};const token=this.token();if(token)headers.Authorization='Bearer '+token;
  if(body&&!(body instanceof FormData))headers['Content-Type']='application/json';
  const mutation=mutates(method)&&!readOnlyPost;
  let response;try{response=await fetch('/api'+path,{method,headers,signal,body:body instanceof FormData?body:body?JSON.stringify(body):undefined,credentials:'omit',redirect:'error'});}catch{
   throw new ApiError(mutation?unconfirmedMessage:'Không kết nối được API. Kiểm tra backend/proxy; không tự chuyển sang demo.',0,null,mutation);
  }
  if(response.status===204)return {};
  const data=await response.json().catch(()=>null);
  if(!response.ok)throw this.failure(response,data,path,Boolean(token)&&token===this.token(),method,readOnlyPost);
  if(data===null)throw new ApiError(mutation?unconfirmedMessage:'API chưa trả JSON. Cấu hình CVFLOW_API_ORIGIN trước khi dùng chế độ Live.',response.status,null,mutation);
  return data;
 }
 list(q='',page=1){return this.request('/public/jobs?q='+encodeURIComponent(q)+'&page='+page);}
 detail(id){return this.request('/public/jobs/'+encodeURIComponent(id));}
 login(email,password){return this.request('/auth/login',{method:'POST',body:{email,password}});}
 logoutAll(){return this.request('/auth/logout-all',{method:'POST'});}
 requestEmailVerification(email){return this.request('/auth/email-verification/request',{method:'POST',body:{email}});}
 requestPasswordReset(email){return this.request('/auth/password-reset/request',{method:'POST',body:{email}});}
 confirmEmail(token){return this.request('/auth/email-verification/confirm',{method:'POST',body:{token}});}
 confirmReset(token,password){return this.request('/auth/password-reset/confirm',{method:'POST',body:{token,password}});}
 register(email,password){return this.request('/auth/register-candidate',{method:'POST',body:{email,password}});}
 history(){return this.request('/candidate/checks');}
 applicationsList(){return this.request('/candidate/applications');}
 historyPage(page=1){return this.request('/candidate/checks/page?page='+page);}
 applicationsPage(page=1){return this.request('/candidate/applications/page?page='+page);}
 check(jobId,file,providerConsent){const body=new FormData();body.set('jobId',jobId);body.set('file',file);body.set('providerConsent',String(providerConsent));return this.request('/candidate/checks',{method:'POST',body});}
 apply(id,consentToShare){return this.request('/candidate/checks/'+encodeURIComponent(id)+'/apply',{method:'POST',body:{consentToShare}});}
 createJob(body){return this.request('/jobs',{method:'POST',body});}
 updateJob(id,body){return this.request('/jobs/'+encodeURIComponent(id),{method:'PUT',body});}
 managedJobs(page=1){return this.request('/jobs?page='+page);}
 resumes(id,signal){return this.request('/jobs/'+encodeURIComponent(id)+'/resumes',{signal:AbortSignal.any([AbortSignal.timeout(10000),...(signal?[signal]:[])])});}
 resumesPage(id,page=1,signal){return this.request('/jobs/'+encodeURIComponent(id)+'/resumes/page?page='+page,{signal:AbortSignal.any([AbortSignal.timeout(10000),...(signal?[signal]:[])])});}
 runsPage(id,page=1,signal){return this.request('/jobs/'+encodeURIComponent(id)+'/screening-runs?page='+page,{signal:AbortSignal.any([AbortSignal.timeout(10000),...(signal?[signal]:[])])});}
 processing(id,signal){return this.request('/jobs/'+encodeURIComponent(id)+'/processing',{signal:AbortSignal.any([AbortSignal.timeout(10000),...(signal?[signal]:[])])});}
 upload(id,files){const body=new FormData();for(const file of files)body.append('files',file);return this.request('/jobs/'+encodeURIComponent(id)+'/resumes',{method:'POST',body});}
 async download(jobId,resumeId){
  const token=this.token();
  const response=await fetch('/api/jobs/'+encodeURIComponent(jobId)+'/resumes/'+encodeURIComponent(resumeId)+'/file',
   {headers:token?{Authorization:'Bearer '+token}:{},credentials:'omit',redirect:'error',cache:'no-store',signal:AbortSignal.timeout(15000)});
  if(!response.ok)throw this.failure(response,null,'/download',Boolean(token)&&token===this.token());
  const type=response.headers.get('content-type')?.split(';')[0];
  if(!['application/pdf','application/vnd.openxmlformats-officedocument.wordprocessingml.document'].includes(type))throw Error('API không trả file CV hợp lệ.');
  return response.blob();
 }
 job(id){return this.request('/jobs/'+encodeURIComponent(id));}
 analyze(id){return this.request('/jobs/'+encodeURIComponent(id)+'/analyze',{method:'POST'});}
 requirements(id){return this.request('/jobs/'+encodeURIComponent(id)+'/requirements');}
 saveRequirements(id,baseVersion,requirements){return this.request('/jobs/'+encodeURIComponent(id)+'/requirements',{method:'PUT',body:{baseVersion,requirements}});}
 confirm(id,baseVersion){return this.request('/jobs/'+encodeURIComponent(id)+'/requirements/confirm',{method:'POST',body:{baseVersion}});}
 status(id,status){return this.request('/jobs/'+encodeURIComponent(id)+'/status',{method:'PATCH',body:{status}});}
 publish(id){return this.request('/marketplace/jobs/'+encodeURIComponent(id)+'/publish',{method:'POST'});}
 unpublish(id){return this.request('/marketplace/jobs/'+encodeURIComponent(id)+'/publish',{method:'DELETE'});}
 clone(id){return this.request('/public/jobs/'+encodeURIComponent(id)+'/clone',{method:'POST'});}
 recruiterApplications(id){return this.request('/marketplace/jobs/'+encodeURIComponent(id)+'/applications');}
 startScreening(id,candidateIds){return this.request('/jobs/'+encodeURIComponent(id)+'/screening-runs',{method:'POST',body:candidateIds===undefined?{}:{candidateIds}});}
 results(id){return this.request('/screening-runs/'+encodeURIComponent(id)+'/results');}
 result(run,candidate){return this.request('/screening-runs/'+encodeURIComponent(run)+'/results/'+encodeURIComponent(candidate));}
 askCopilot(run,candidate,question,signal){return this.request('/screening-runs/'+encodeURIComponent(run)+'/candidates/'+encodeURIComponent(candidate)+'/copilot/ask',{method:'POST',body:{question},signal,readOnlyPost:true});}
 decision(job,candidate,decision){return this.request('/jobs/'+encodeURIComponent(job)+'/candidates/'+encodeURIComponent(candidate)+'/decision',{method:'POST',body:{decision}});}
 createInterview(jobId,candidateId,proposedSlots){return this.request('/interviews',{method:'POST',body:{jobId,candidateId,proposedSlots}});}
 approveInterview(interviewId){return this.request('/interviews/'+encodeURIComponent(interviewId)+'/approve',{method:'POST'});}
 interviewSlots(token){return this.request('/interviews/public/slots',{method:'POST',body:{token},readOnlyPost:true});}
 selectInterviewSlot(token,slotId,expectedVersion){return this.request('/interviews/public/select-slot',{method:'POST',body:{token,slotId,expectedVersion}});}
}
