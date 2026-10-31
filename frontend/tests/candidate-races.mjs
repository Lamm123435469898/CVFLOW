import {test} from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import {chromium} from 'playwright-core';

const root=path.resolve(process.argv[2]||'../scratch/input-account-hardening-frontend');
assert.ok(fs.existsSync(path.join(root,'index.html')),'Build the isolated frontend before running this suite.');
const server=http.createServer((req,res)=>{
 const file=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));
 if(!file.startsWith(root+path.sep)&&file!==root){res.writeHead(403).end();return;}
 const target=fs.existsSync(file)&&fs.statSync(file).isFile()?file:path.join(root,'index.html');
 res.setHeader('Content-Type',({'.html':'text/html','.js':'text/javascript','.css':'text/css'})[path.extname(target)]||'application/octet-stream');
 fs.createReadStream(target).pipe(res);
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
const origin='http://127.0.0.1:'+server.address().port;
const job={id:'11111111-1111-4111-8111-111111111111',title:'Synthetic current Job',description:'SYNTHETIC JD ONLY',department:'Synthetic',revision:1,requirementVersion:1,publishedAt:'2026-10-01T00:00:00Z',requirements:[{id:'22222222-2222-4222-8222-222222222222',category:'Skills',requirement:'C# APIs',isHardRequirement:false}]};
const list=j=>({items:[j],page:1,hasMore:false});
const json=(route,value)=>route.fulfill({status:200,contentType:'application/json',body:JSON.stringify(value)});
let browser;
async function pageFor(override,beforeLoad=async()=>{}){
 const context=await browser.newContext({viewport:{width:1440,height:1000}});
 await context.route('**/*',async route=>{
  const url=new URL(route.request().url());
  if(url.origin!==origin)return route.abort();
  if(!url.pathname.startsWith('/api/'))return route.continue();
  if(await override(route,url))return;
  if(url.pathname==='/api/auth/login')return json(route,{role:'Candidate',userId:'synthetic-candidate',accessToken:'synthetic-only-token'});
  if(url.pathname==='/api/public/jobs')return json(route,list(job));
  if(url.pathname==='/api/public/jobs/'+job.id)return json(route,job);
  return route.fulfill({status:404,contentType:'application/json',body:'{"error":"Synthetic fixture route absent"}'});
 });
 const page=await context.newPage();page.setDefaultTimeout(20000);
 try{
  await beforeLoad(page);
  await page.goto(origin,{waitUntil:'domcontentloaded'});
  await page.locator('.job-card').nth(2).waitFor();
  await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  return {page,context};
 }catch(error){
  await page.screenshot({path:path.join(root,'fixture-bootstrap-failure.png'),timeout:3000}).catch(()=>{});
  await context.close();throw error;
 }
}
async function login(page,alreadyOnAuth=false){
 if(!alreadyOnAuth)await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
 await page.getByLabel('Email',{exact:true}).fill('synthetic@example.invalid');
 await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');
 await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
 await page.getByRole('button',{name:/^(CV của tôi|Không gian tuyển dụng)$/}).waitFor();
 await page.locator('.job-card').first().waitFor();
}
try{
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run','--disable-gpu','--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows']});
 await test('Recruiter must repair an oversized legacy version; page screening selects only parsed candidates',{timeout:45000},async()=>{
  let rows=Array.from({length:21},(_,i)=>({id:'synthetic-criterion-'+i,category:'Skills',requirement:'C# '+i,isHardRequirement:false,evaluationRule:null}));
  let version=1,confirmed=true,published=0,screening=null,observe;const observed=new Promise(resolve=>{observe=resolve;});
  const ids=['aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','cccccccc-cccc-4ccc-8ccc-cccccccccccc'];
  const {page,context}=await pageFor(async(route,url)=>{
   const method=route.request().method(),base='/api/jobs/'+job.id;
   if(url.pathname==='/api/auth/login'){await json(route,{role:'Recruiter',userId:'synthetic-owner',accessToken:'synthetic-only-token'});return true;}
   if(url.pathname==='/api/jobs'){await json(route,{items:[{...job,status:'Published'}],page:1,hasMore:false});return true;}
   if(url.pathname===base){await json(route,{...job,status:'Published'});return true;}
   if(url.pathname===base+'/requirements'){
    if(method==='PUT'){rows=route.request().postDataJSON().requirements;version++;confirmed=false;}
    await json(route,{version,isConfirmed:confirmed,requirements:rows});return true;
   }
   if(url.pathname===base+'/requirements/confirm'){confirmed=true;await json(route,{version,isConfirmed:true,requirements:rows});return true;}
   if(url.pathname==='/api/marketplace/jobs/'+job.id+'/publish'){published++;assert.equal(rows.length,20);await json(route,{...job,requirements:rows});return true;}
   if(url.pathname===base+'/processing'){await json(route,{runs:[],analysis:[]});return true;}
   if(url.pathname===base+'/resumes/page'){
    await json(route,{items:[{id:'r1',candidateId:ids[0],fileName:'synthetic-a.pdf',parsingStatus:'Parsed'},
     {id:'r2',candidateId:ids[0],fileName:'synthetic-a-copy.pdf',parsingStatus:'Parsed'},
     {id:'r3',candidateId:ids[1],fileName:'synthetic-pending.pdf',parsingStatus:'Pending'},
     {id:'r4',candidateId:ids[2],fileName:'synthetic-c.pdf',parsingStatus:'Parsed'}],page:1,hasMore:false});return true;
   }
   if(url.pathname===base+'/screening-runs'){
    if(method==='POST'){screening=route.request().postDataJSON();observe();await json(route,{screeningRunId:'synthetic-run',status:'Pending'});}
    else await json(route,{items:[],page:1,hasMore:false});return true;
   }
   return false;
  });
  try{
   await login(page);await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();
   await page.locator('.managed-job').first().click();await page.getByLabel('Tiêu chí',{exact:true}).nth(20).waitFor();
   assert.equal(await page.getByRole('button',{name:'+ Thêm tiêu chí',exact:true}).isDisabled(),true);
   assert.equal(await page.getByRole('button',{name:'Công khai JD ↗',exact:true}).isDisabled(),true);
   await page.getByRole('status').filter({hasText:'Tối đa 20 tiêu chí.'}).waitFor();
   await page.getByRole('button',{name:'Xóa',exact:true}).last().click();
   await page.getByRole('button',{name:'Lưu phiên bản mới',exact:true}).click();await page.locator('.workspace-detail[aria-busy="false"]').waitFor();
   await page.getByRole('button',{name:'Xác nhận bản đã lưu',exact:true}).click();await page.locator('.workspace-detail[aria-busy="false"]').waitFor();
   assert.equal(await page.getByRole('button',{name:'Công khai JD ↗',exact:true}).isDisabled(),false);assert.equal(published,0);
   await page.getByRole('button',{name:'Công khai JD ↗',exact:true}).click();await page.locator('.workspace-detail[aria-busy="false"]').waitFor();assert.equal(published,1);
   await page.getByRole('button',{name:'Screening trang CV hiện tại (2)',exact:true}).click();await observed;
   assert.deepEqual(screening,{candidateIds:[ids[0],ids[2]]});
  }finally{await context.close();}
 });
 await test('Late logout acknowledgement cannot clear a newer authenticated session',{timeout:45000},async()=>{
  let pending,observe,logins=0;const observed=new Promise(resolve=>{observe=resolve;});
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname==='/api/auth/login'){
    logins++;await json(route,{role:'Candidate',userId:'synthetic-'+logins,accessToken:'synthetic-token-'+logins,
     expiresAt:new Date(Date.parse('2026-01-01T00:00:00Z')+(logins===1?61000:3600000)).toISOString()});return true;
   }
   if(url.pathname==='/api/auth/logout-all'){pending=route;observe();return true;}
   return false;
  },page=>page.clock.install({time:new Date('2026-01-01T00:00:00Z')}));
  try{
   await login(page);await page.getByRole('button',{name:'Đăng xuất mọi thiết bị',exact:true}).click();await observed;
   await page.clock.fastForward(62000);
   await page.getByRole('status').filter({hasText:'Phiên đăng nhập đã hết hạn'}).waitFor();
   await login(page,true);assert.equal(logins,2);
   await pending.fulfill({status:204});await page.waitForTimeout(100);
   assert.equal(await page.getByRole('button',{name:'CV của tôi',exact:true}).count(),1);
  }finally{await context.close();}
 });
 await test('Logout-all waits for server acknowledgement then clears local private UI',{timeout:45000},async()=>{
  let pending,requests=0,observe;const observed=new Promise(resolve=>{observe=resolve;});
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname==='/api/auth/logout-all'){requests++;assert.equal(route.request().method(),'POST');pending=route;observe();return true;}
   if(url.pathname==='/api/candidate/checks/page'){await json(route,{items:[{id:'synthetic-history',fileName:'synthetic-private-history.pdf',createdAt:'2026-01-01',publicationRevision:1,result:{overallScore:76,requirements:[]}}],page:1,hasMore:false});return true;}
   if(url.pathname==='/api/candidate/applications/page'){await json(route,{items:[],page:1,hasMore:false});return true;}
   return false;
  });
  try{
   await login(page);await page.setViewportSize({width:390,height:844});
   assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth),true);
   await page.getByRole('button',{name:'CV của tôi',exact:true}).click();await page.locator('.history-card').waitFor();
   await page.getByRole('button',{name:'Đăng xuất mọi thiết bị',exact:true}).click();
   await observed;
   await page.waitForFunction(()=>document.querySelector('main[aria-busy="true"]')!==null);
   assert.equal(await page.getByRole('button',{name:'Đăng xuất mọi thiết bị',exact:true}).isDisabled(),true);
   assert.equal(await page.locator('.history-card').count(),1);
   await pending.fulfill({status:204});
   await page.getByRole('button',{name:/Đăng nhập ↗/}).waitFor();
   assert.equal(await page.locator('.history-card').count(),0);assert.equal(requests,1);
   assert.equal(await page.evaluate(()=>Object.keys(localStorage).length),0);
  }finally{await context.close();}
 });
 await test('A late initial list cannot replace a newer completed public search',{timeout:45000},async()=>{
  const initial=[];
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname!=='/api/public/jobs')return false;
   if(!url.searchParams.get('q')){initial.push(route);return true;}
   await json(route,list({...job,title:'Synthetic newest search'}));return true;
  });
  try{
   await page.getByLabel('Tìm việc theo vị trí hoặc bộ phận').fill('new query');
   await page.getByRole('button',{name:/Tìm cơ hội/}).click();
   await page.getByRole('heading',{name:'Synthetic newest search',exact:true}).waitFor();
   assert.ok(initial.length>0);
   for(const route of initial)await json(route,list({...job,title:'Synthetic stale initial'}));
   await page.waitForTimeout(150);
   assert.equal(await page.getByRole('heading',{name:'Synthetic newest search',exact:true}).count(),1);
   assert.equal(await page.getByRole('heading',{name:'Synthetic stale initial',exact:true}).count(),0);
  }finally{await context.close();}
 });
 await test('Repeated Job clicks start one detail request',{timeout:45000},async()=>{
  const pending=[];
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname==='/api/public/jobs/'+job.id){pending.push(route);return true;}
   return false;
  });
  try{
   await page.locator('.job-card').first().waitFor();
   await page.evaluate(()=>{const card=document.querySelector('.job-card');card.click();card.click();});
   await page.waitForTimeout(150);
   assert.equal(pending.length,1);
   await json(pending[0],job);
   await page.getByRole('heading',{name:job.title,exact:true}).waitFor();
  }finally{await context.close();}
 });
 await test('Pending CV analysis locks navigation and rejects duplicate form submission',{timeout:45000},async()=>{
  const pending=[];
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname==='/api/candidate/checks'&&route.request().method()==='POST'){pending.push(route);return true;}
   return false;
  });
  try{
   await login(page);
   await page.locator('.job-card').first().click();
   await page.locator('input[type=file]').setInputFiles({name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-synthetic-only')});
   await page.getByRole('checkbox').first().check();
   await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
   await page.waitForTimeout(100);
   assert.equal(await page.getByRole('button',{name:'Khám phá việc làm',exact:true}).isDisabled(),true);
   assert.equal(await page.getByRole('button',{name:'← Quay lại cơ hội',exact:true}).isDisabled(),true);
   assert.equal(await page.locator('input[type=file]').isDisabled(),true);
   await page.evaluate(()=>document.querySelector('.check-panel form').dispatchEvent(new Event('submit',{bubbles:true,cancelable:true})));
   await page.waitForTimeout(100);
   assert.equal(pending.length,1);
   await json(pending[0],{id:'synthetic-check',jobId:job.id,publicationRevision:1,fileName:'synthetic.pdf',result:{hardFilter:'Pass',overallScore:76,requirements:[]}});
   await page.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
   assert.equal(await page.getByRole('button',{name:'Khám phá việc làm',exact:true}).isDisabled(),false);
   assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).isDisabled(),true);
  }finally{await context.close();}
 });
 await test('Selecting another CV clears the previous result and sharing consent even when local validation rejects it',{timeout:45000},async()=>{
  let checks=0;
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname!=='/api/candidate/checks'||route.request().method()!=='POST')return false;
   checks++;await json(route,{id:'synthetic-check',jobId:job.id,publicationRevision:1,fileName:'synthetic.pdf',result:{hardFilter:'Pass',overallScore:76,requirements:[]}});return true;
  });
  try{
   await login(page);
   await page.locator('.job-card').first().click();
   await page.locator('input[type=file]').setInputFiles({name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-synthetic-only')});
   await page.getByRole('checkbox').first().check();
   await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
   await page.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
   await page.getByRole('checkbox').last().check();
   assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).isDisabled(),false);
   await page.locator('input[type=file]').setInputFiles({name:'synthetic-too-large.pdf',mimeType:'application/pdf',buffer:Buffer.alloc(5*1024*1024+1)});
   assert.equal(await page.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).count(),0);
   assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).count(),0);
   await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
   await page.getByRole('alert').filter({hasText:'CV tối đa 5 MB.'}).waitFor();
   assert.equal(checks,1);
   assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).count(),0);
  }finally{await context.close();}
 });
 await test('Untrusted JD and CV evidence render as text without executing markup',{timeout:45000},async()=>{
  const payload='<img src="/synthetic-xss-probe" onerror="window.__syntheticXss=true">';
  const untrusted={...job,title:'Synthetic '+payload,description:payload,requirements:[{...job.requirements[0],requirement:payload}]};
  const {page,context}=await pageFor(async(route,url)=>{
   if(url.pathname==='/api/public/jobs'){await json(route,list(untrusted));return true;}
   if(url.pathname==='/api/public/jobs/'+job.id){await json(route,untrusted);return true;}
   if(url.pathname==='/api/candidate/checks'&&route.request().method()==='POST'){
    await json(route,{id:'synthetic-xss-check',jobId:job.id,publicationRevision:1,fileName:'synthetic.pdf',result:{hardFilter:'Pass',overallScore:76,requirements:[{requirementId:job.requirements[0].id,requirement:payload,hardFilter:'NotApplicable',similarityScore:76,evidence:payload}]}});return true;
   }
   return false;
  });
  let probeRequests=0;page.on('request',request=>{if(request.url().includes('/synthetic-xss-probe'))probeRequests++;});
  try{
   await login(page);await page.locator('.job-card').first().click();
   assert.ok((await page.locator('.detail-layout article').textContent()).includes(payload));
   assert.equal(await page.locator('.detail-layout article img').count(),0);
   await page.locator('input[type=file]').setInputFiles({name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-synthetic-only')});
   await page.getByRole('checkbox').first().check();await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
   await page.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
   assert.equal(await page.locator('.result-panel blockquote').textContent(),payload);
   assert.equal(await page.locator('.result-panel img').count(),0);
   await page.waitForTimeout(100);
   assert.equal(await page.evaluate(()=>typeof window.__syntheticXss),'undefined');
   assert.equal(probeRequests,0);
  }finally{await context.close();}
 });
}finally{
 await browser?.close();
 await new Promise(resolve=>server.close(resolve));
}
