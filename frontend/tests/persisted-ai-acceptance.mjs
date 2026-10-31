// Opt-in fixture only; aborts before writes if provider is not FAKE.
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
import fs from 'node:fs/promises';
const origin='http://127.0.0.1:5090';
const state=await (await fetch(origin+'/acceptance/state')).json();
assert.equal(state.provider,'FAKE','Never run automatic browser acceptance with a live provider');
assert.equal(state.requestsAttempted,0);
const password='synthetic-only-fixture-password-2026';
const email=role=>`${role}-${state.id}@example.invalid`;
const jd='SYNTHETIC JD ONLY: fictional API developer. The only soft (preferred, not mandatory) criterion is experience developing C# ASP.NET APIs. Extract exactly this one criterion and no others.';
let passed=0;const pass=name=>{passed++;console.log('PASS '+name);};
async function api(path,token,method='GET',body){return fetch(origin+'/api'+path,{method,headers:{...(token?{Authorization:'Bearer '+token}:{}),...(body?{'Content-Type':'application/json'}:{})},body:body?JSON.stringify(body):undefined});}
async function json(response){assert.ok(response.ok,'HTTP '+response.status);return response.json();}
async function login(role){return (await json(await api('/auth/login',null,'POST',{email:email(role),password}))).accessToken;}
const ownerToken=await login('owner'),otherToken=await login('other'),candidateToken=await login('candidate'),bToken=await login('candidate-b');
assert.equal((await api('/jobs')).status,401);assert.equal((await api('/jobs',candidateToken)).status,403);pass('real JWT required and Candidate cannot manage jobs');
assert.equal((await api('/auth/register-candidate',null,'POST',{email:'no@example.invalid',password})).status,403);pass('fixture cannot register arbitrary accounts');
assert.equal((await api('/candidate/checks',candidateToken,'POST')).status,400);
assert.equal((await (await fetch(origin+'/acceptance/state')).json()).requestsAttempted,0);pass('unexpected upload rejected before provider');
const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run']});
let stage='start',primaryPage;
try{
 async function pageFor(role){const context=await browser.newContext({viewport:{width:1440,height:1000},acceptDownloads:true});await context.route('**/*',r=>r.request().url().startsWith(origin+'/')?r.continue():r.abort());const page=await context.newPage();page.setDefaultTimeout(20000);await page.goto(origin);await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();await page.getByRole('button',{name:/Đăng nhập ↗/}).click();await page.getByLabel('Email',{exact:true}).fill(email(role));await page.getByLabel('Mật khẩu',{exact:true}).fill(password);await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();await page.getByRole('button',{name:'Đăng xuất',exact:true}).waitFor();return page;}
 const recruiter=await pageFor('owner');
 stage='create';await recruiter.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();
 await recruiter.getByLabel('Vị trí',{exact:true}).fill('Persisted synthetic AI acceptance');await recruiter.getByLabel('Bộ phận',{exact:true}).fill('Synthetic only');await recruiter.getByLabel('Job Description',{exact:true}).fill(jd);await recruiter.getByRole('button',{name:'Tạo bản nháp →',exact:true}).click();await recruiter.getByRole('heading',{name:'Persisted synthetic AI acceptance',exact:true}).waitFor();
 const jobId=(await (await fetch(origin+'/acceptance/state')).json()).jobId;
 assert.notEqual(jobId,'00000000-0000-0000-0000-000000000000');
 assert.equal((await api('/jobs/'+jobId,otherToken)).status,404);pass('main React creates persisted owner Job and denies other Recruiter');
 stage='analyze';await recruiter.getByRole('button',{name:'Phân tích JD',exact:true}).click();
 for(let n=0;n<20;n++){await recruiter.getByRole('button',{name:'Tải lại tiêu chí',exact:true}).click();await recruiter.locator('.workspace-detail[aria-busy="false"]').waitFor();if(await recruiter.getByLabel('Tiêu chí',{exact:true}).count()===1)break;await new Promise(r=>setTimeout(r,250));}
 assert.equal(await recruiter.getByLabel('Tiêu chí',{exact:true}).count(),1);
 const analysisState=await (await fetch(origin+'/acceptance/state')).json();assert.equal(analysisState.analysisQueueStatus,'Completed');assert.equal(analysisState.analysisFailureCategory,null);assert.equal(analysisState.analysisFixtureRejection,null);assert.equal(analysisState.requestsAttempted,1);pass('targeted worker persists one extracted criterion and reports bounded queue outcome');
 assert.equal((await (await fetch(origin+'/acceptance/state')).json()).unrelatedQueueStatus,'Pending');pass('unrelated earlier Pending JD queue remains untouched');
 stage='confirm';await recruiter.getByRole('button',{name:'Xác nhận bản đã lưu',exact:true}).click();
 stage='publish';await recruiter.getByRole('button',{name:'Đặt trạng thái Published',exact:true}).click();await recruiter.getByRole('button',{name:'Công khai JD ↗',exact:true}).click();await recruiter.getByRole('status').filter({hasText:'Đã công khai snapshot JD'}).waitFor();pass('human confirmation and explicit publication through real APIs');
 const sample=Buffer.from(await (await fetch(origin+'/acceptance/cv.docx')).arrayBuffer());
 stage='candidate';const candidate=await pageFor('candidate');primaryPage=candidate;await candidate.getByRole('heading',{name:'Persisted synthetic AI acceptance',exact:true}).click();
 await candidate.locator('input[type=file]').setInputFiles({name:'synthetic.docx',mimeType:'application/vnd.openxmlformats-officedocument.wordprocessingml.document',buffer:sample});
 await candidate.getByRole('checkbox').first().check();
 const responsePromise=candidate.waitForResponse(r=>r.url()===origin+'/api/candidate/checks'&&r.request().method()==='POST');
 await candidate.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
 assert.equal((await responsePromise).status(),200,'candidate check must return200');
 await candidate.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
 const checks=await json(await api('/candidate/checks',candidateToken));assert.equal(checks.length,1);assert.equal(checks[0].result.overallScore,100);assert.match(checks[0].result.requirements[0].evidence,/synthetic@example.invalid/);
 assert.equal((await (await fetch(origin+'/acceptance/state')).json()).requestsAttempted,4);pass('actual DOCX/parser/evaluator persists check and evidence after four fake sends');
 assert.equal((await json(await api('/candidate/checks',bToken))).length,0);
 assert.equal((await api('/candidate/checks/'+checks[0].id+'/apply',bToken,'POST',{consentToShare:true})).status,404);
 assert.equal((await api('/candidate/checks/'+checks[0].id+'/apply',candidateToken,'POST',{consentToShare:false})).status,400);
 assert.equal((await json(await api('/marketplace/jobs/'+jobId+'/applications',ownerToken))).length,0);pass('private history and separate apply consent isolated by real identities');
 stage='apply';await candidate.getByRole('checkbox').last().check();await candidate.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).click();await candidate.getByRole('status').filter({hasText:'Đã nộp hồ sơ'}).waitFor();
 const applications=await json(await api('/candidate/applications',candidateToken));assert.equal(applications.length,1);
 const inbox=await json(await api('/marketplace/jobs/'+jobId+'/applications',ownerToken));assert.equal(inbox.length,1);assert.ok(!JSON.stringify(inbox).includes('overallScore'));assert.ok(!JSON.stringify(inbox).includes(checks[0].id));
 const file='/jobs/'+jobId+'/resumes/'+applications[0].resumeId+'/file';assert.equal((await api(file,otherToken)).status,404);assert.equal((await api(file,candidateToken)).status,403);
 const original=await api(file,ownerToken);assert.ok(original.headers.get('cache-control').split(',').map(s=>s.trim()).includes('no-store'));assert.deepEqual(Buffer.from(await original.arrayBuffer()),sample);pass('consented application persists; owner-only original CV; private score not shared');
 stage='duplicate';const repeat=new FormData();repeat.append('file',new Blob([sample]),'synthetic.docx');repeat.append('jobId',jobId);repeat.append('providerConsent','true');const denied=await fetch(origin+'/api/candidate/checks',{method:'POST',headers:{Authorization:'Bearer '+candidateToken},body:repeat});assert.equal(denied.status,409);assert.equal((await (await fetch(origin+'/acceptance/state')).json()).requestsAttempted,4);pass('repeat check refused without additional provider sends');
 await candidate.getByRole('button',{name:'CV của tôi',exact:true}).click();await candidate.locator('.history-card').first().waitFor();await candidate.reload();
 assert.equal((await json(await api('/candidate/checks',candidateToken))).length,1);pass('history survives browser reload in PostgreSQL');
 await fs.mkdir(new URL('../artifacts/',import.meta.url),{recursive:true});await recruiter.screenshot({path:new URL('../artifacts/persisted-ai-recruiter-fake.png',import.meta.url).pathname.replace(/^\/(\w:)/,'$1'),fullPage:true});
 console.log(`PERSISTED_FAKE PASS=${passed} FAIL=0; actual PostgreSQL/JWT/MVC/parser/storage; provider FAKE; live NOT EXECUTED`);
}catch(error){console.log('FAILED_STAGE='+stage);if(primaryPage){await fs.mkdir(new URL('../artifacts/',import.meta.url),{recursive:true});await primaryPage.screenshot({path:new URL('../artifacts/persisted-ai-failure-fake.png',import.meta.url).pathname.replace(/^\/(\w:)/,'$1'),fullPage:true});}throw error;}finally{await browser.close();}
