// Entirely fictional, local-only adapter. Never used by LiveApi.
export const demoJobs = [
 {id:'10000000-0000-0000-0000-000000000001',title:'Backend Engineer · .NET',department:'Engineering',description:'Xây dựng các dịch vụ tuyển dụng rõ ràng, đáng tin cậy. Bạn sẽ phát triển API bằng .NET, thiết kế dữ liệu PostgreSQL và làm việc cùng nhóm sản phẩm.',requirementVersion:2,revision:1,publishedAt:'2026-10-28T08:00:00Z',requirements:[
 {id:'20000000-0000-0000-0000-000000000001',category:'Skills',requirement:'Kinh nghiệm C# và ASP.NET Core',isHardRequirement:true},
 {id:'20000000-0000-0000-0000-000000000002',category:'Skills',requirement:'Thiết kế API và PostgreSQL',isHardRequirement:false},
 {id:'20000000-0000-0000-0000-000000000003',category:'Collaboration',requirement:'Git, code review và làm việc nhóm',isHardRequirement:false}]},
 {id:'10000000-0000-0000-0000-000000000002',title:'Frontend Developer · React',department:'Product',description:'Thiết kế trải nghiệm tuyển dụng dễ sử dụng, chú trọng accessibility và bảo vệ dữ liệu cá nhân.',requirementVersion:1,revision:1,publishedAt:'2026-10-27T08:00:00Z',requirements:[
 {id:'20000000-0000-0000-0000-000000000004',category:'Skills',requirement:'React, JavaScript và CSS',isHardRequirement:true},
 {id:'20000000-0000-0000-0000-000000000005',category:'Quality',requirement:'Kiểm thử và accessibility',isHardRequirement:false}]},
 {id:'10000000-0000-0000-0000-000000000003',title:'Product Designer',department:'Design',description:'Biến những luồng nghiệp vụ phức tạp thành giao diện rõ ràng. Thiết kế dựa trên phản hồi của người dùng.',requirementVersion:1,revision:1,publishedAt:'2026-10-26T08:00:00Z',requirements:[
 {id:'20000000-0000-0000-0000-000000000006',category:'Design',requirement:'Nghiên cứu người dùng và thiết kế tương tác',isHardRequirement:true}]}
];
export class DemoApi {
 constructor(){this.checks=[];this.applications=[];this.resumesByJob=new Map();this.runsByJob=new Map();this.jobs=structuredClone(demoJobs).map(j=>({...j,status:"Published",isPublic:true,confirmed:true}));this.publicByJob=new Map(this.jobs.map(j=>[j.id,structuredClone(j)]));this.sequence=0;}
 async list(q=''){return {items:this.jobs.filter(j=>j.isPublic&&j.status==="Published").map(j=>structuredClone(this.publicByJob.get(j.id))).filter(j=>(j.title+' '+j.department).toLowerCase().includes(q.toLowerCase())),hasMore:false,page:1};}
 async detail(id){const job=this.jobs.find(j=>j.id===id&&j.isPublic&&j.status==="Published");if(!job)throw Error('Không tìm thấy tin demo.');return structuredClone(this.publicByJob.get(id));}
 async login(email,_password,role='Candidate'){return {role,userId:'demo-'+role,email,accessToken:null};}
 async register(){return {message:'Tài khoản demo sẵn sàng. Không có email hay mật khẩu nào được lưu.'};}
 async history(){return [...this.checks];}
 async applicationsList(){return [...this.applications];}
 async historyPage(page=1){const rows=await this.history();return {items:rows.slice((page-1)*20,page*20),page,hasMore:rows.length>page*20};}
 async applicationsPage(page=1){const rows=await this.applicationsList();return {items:rows.slice((page-1)*20,page*20),page,hasMore:rows.length>page*20};}
 async check(jobId,_file,consent){if(!consent)throw Error('Cần đồng ý xử lý CV.');const j=await this.detail(jobId);
 const c={id:'demo-check-'+(++this.sequence),jobId,publicationRevision:j.revision,fileName:'CV-minh-hoa.pdf',createdAt:new Date().toISOString(),result:{hardFilter:'Unknown',overallScore:76,requirements:j.requirements.map((r,i)=>({requirementId:r.id,requirement:r.requirement,hardFilter:r.isHardRequirement?'Unknown':'NotApplicable',similarityScore:i?68:84,evidence:'Trích đoạn minh họa; không được trích từ file của bạn.'}))}};
 this.checks.unshift(c);return c;}
 async apply(id,consent){if(!consent)throw Error('Cần đồng ý chia sẻ CV.');const c=this.checks.find(x=>x.id===id);if(!c)throw Error('Không tìm thấy kết quả.');
 const old=this.applications.find(a=>a.jobId===c.jobId);if(old)return old;
 const current=await this.detail(c.jobId);if(current.revision!==c.publicationRevision)throw Error('JD đã thay đổi. Hãy kiểm tra CV theo phiên bản mới.');
 const a={id:'demo-application-'+this.applications.length,jobId:c.jobId,resumeId:'demo-resume',consentedAt:new Date().toISOString()};this.applications.unshift(a);return a;}
 async createJob(input){const j={...input,id:'demo-job-'+(++this.sequence),status:'Draft',isPublic:false,confirmed:false,requirements:[],revision:0,requirementVersion:1};this.jobs.unshift(j);return j;}
 async updateJob(id,input){const j=await this.job(id);Object.assign(j,{title:input.title,department:input.department,description:input.description});return {...j};}
 async job(id){const j=this.jobs.find(j=>j.id===id);if(!j)throw Error("Không tìm thấy Job demo.");return j;}
 async managedJobs(){return {items:this.jobs.map(j=>({id:j.id,title:j.title,department:j.department,status:j.status})),page:1,hasMore:false};}
 async resumes(id){await this.job(id);return [...(this.resumesByJob.get(id)||[])];}
 async resumesPage(id,page=1){const rows=await this.resumes(id);return {items:rows.slice((page-1)*20,page*20),page,hasMore:rows.length>page*20};}
 async runsPage(id,page=1){await this.job(id);const rows=this.runsByJob.get(id)||[];return {items:rows.slice((page-1)*20,page*20),page,hasMore:rows.length>page*20};}
 async processing(id){await this.job(id);return {runs:this.runsByJob.get(id)||[],analysis:[]};}
 async upload(id,files){const job=await this.job(id);if(job.status==='Closed')throw Error('Job đã đóng.');if(!files.length||files.length>10)throw Error('Chọn 1–10 CV.');
  const rows=this.resumesByJob.get(id)||[];const results=[];
  for(const file of files){if(file.size>5*1024*1024||!/^.+\.(pdf|docx)$/i.test(file.name))throw Error('Chọn PDF/DOCX tối đa 5 MB.');
   const row={id:'demo-resume-'+(++this.sequence),fileName:file.name,candidateId:'demo-candidate',parsingStatus:'Parsed'};
   rows.push(row);results.push({originalFileName:file.name,accepted:true,resumeId:row.id,parsingStatus:'Parsed'});}
  this.resumesByJob.set(id,rows);return results;}
 async download(){throw Error('Demo không đọc hoặc lưu file của bạn. Chỉ tải CV thật qua Live có phân quyền.');}
 async analyze(){return {status:'Pending',processingJobId:'demo-processing'};}
 async requirements(id){const j=await this.job(id);return {version:j.requirementVersion,isConfirmed:j.confirmed,requirements:j.requirements};}
 async saveRequirements(id,baseVersion,requirements){const j=await this.job(id);j.confirmed=false;j.requirements=requirements;j.requirementVersion=baseVersion+1;return {version:j.requirementVersion,isConfirmed:false,requirements};}
 async confirm(id,baseVersion){const j=await this.job(id);j.confirmed=true;j.requirementVersion=baseVersion+1;return this.requirements(id);}
 async status(id,status){const j=await this.job(id);j.status=status;return j;}
 async publish(id){const j=await this.job(id);if(j.status!=="Published"||!j.confirmed||!j.requirements.length)throw Error("Cần Published và tiêu chí đã xác nhận.");j.isPublic=true;j.revision++;j.publishedAt=new Date().toISOString();this.publicByJob.set(id,structuredClone(j));return this.detail(id);}
 async unpublish(id){const j=await this.job(id);j.isPublic=false;return {};}
 async clone(id){const j=await this.detail(id);return {id:(await this.createJob({title:j.title,description:j.description,department:j.department})).id};}
 async recruiterApplications(){return this.applications.map(a=>({...a,parsingStatus:'Parsed'}));}
 async startScreening(id){const run={id:'demo-run-'+(++this.sequence),status:'Completed',requirementVersion:1};this.runsByJob.set(id,[run,...(this.runsByJob.get(id)||[])]);return {screeningRunId:run.id,status:run.status};}
 async results(){return [{candidateId:'demo-candidate',fullName:'Ứng viên minh họa',email:'candidate@example.invalid',overallScore:76,rank:1,hardRequirementResult:'Unknown'}];}
 async result(){return {requirements:[],overallScore:76,hardRequirementResult:'Unknown'};}
 async decision(){return {decisionId:'demo-decision'};}
}
