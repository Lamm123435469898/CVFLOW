import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import {chromium} from 'playwright-core';
const root=path.resolve(process.argv[2]);assert.ok(fs.existsSync(path.join(root,'index.html')));
const jobId='11111111-1111-4111-8111-111111111111',candidateId='33333333-3333-4333-8333-333333333333',runId='44444444-4444-4444-8444-444444444444',interviewId='22222222-2222-4222-8222-222222222222',slotId='66666666-6666-4666-8666-666666666666';
const job={id:jobId,title:'Synthetic interview Job',description:'SYNTHETIC ONLY',status:'Published'};
const server=http.createServer((req,res)=>{let pathname;try{pathname=decodeURIComponent(new URL(req.url,'http://localhost').pathname);}catch{res.writeHead(400).end();return;}
 const filename=path.resolve(root,'.'+pathname);if(filename!==root&&!filename.startsWith(root+path.sep)){res.writeHead(403).end();return;}
 const target=fs.existsSync(filename)&&fs.statSync(filename).isFile()?filename:path.join(root,'index.html');
 res.setHeader('content-type',({'.html':'text/html','.js':'text/javascript','.css':'text/css'})[path.extname(target)]||'application/octet-stream');fs.createReadStream(target).pipe(res);
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));const origin='http://127.0.0.1:'+server.address().port;
let browser;const receipt={passed:0,failed:0,cases:[],syntheticHttpOnly:true,backendDatabaseUsed:false,n8nUsed:false};
const json=(route,body,status=200)=>route.fulfill({status,contentType:'application/json',body:JSON.stringify(body)});
async function setup(mode){
 let stage='context';
 const context=await browser.newContext({viewport:{width:1440,height:1000},timezoneId:'Asia/Bangkok'}),state={creates:0,approvals:0,shortlisted:false};
 await context.route('**/*',async route=>{
  const url=new URL(route.request().url()),method=route.request().method(),p=url.pathname;
  if(url.origin!==origin)return route.abort();if(!p.startsWith('/api/'))return route.continue();
  if(p==='/api/auth/login')return json(route,{role:'Recruiter',userId:'synthetic-owner',accessToken:'synthetic-only-token'});
  if(p==='/api/public/jobs')return json(route,{items:[],page:1,hasMore:false});
  if(p==='/api/jobs')return json(route,{items:[job],page:1,hasMore:false});
  if(p==='/api/jobs/'+jobId)return json(route,job);
  if(p.endsWith('/requirements'))return json(route,{version:1,isConfirmed:true,requirements:[{category:'Skills',requirement:'C#',isHardRequirement:false}]});
  if(p.endsWith('/processing'))return json(route,{runs:[],analysis:[]});
  if(p.endsWith('/resumes/page'))return json(route,{items:[],page:1,hasMore:false});
  if(p.endsWith('/screening-runs'))return json(route,{items:[{id:runId,status:'Completed',requirementVersion:1}],page:1,hasMore:false});
  if(p==='/api/screening-runs/'+runId+'/results')return json(route,[{candidateId,jobId,fullName:'Synthetic Candidate',email:'synthetic@example.invalid',rank:1,overallScore:75,hardRequirementResult:'Pass'}]);
  if(p.endsWith('/decision')){assert.equal(route.request().postDataJSON().decision,'Shortlist');state.shortlisted=true;return json(route,{});}
  if(p==='/api/interviews'&&method==='POST'){
   state.creates++;const body=route.request().postDataJSON();assert.equal(body.jobId,jobId);assert.equal(body.candidateId,candidateId);assert.equal(body.proposedSlots.length,1);
   assert.equal(body.proposedSlots[0].startTime,'2030-01-01T02:00:00.000Z');
   if(mode==='eligibility'&&!state.shortlisted)return json(route,{error:'Shortlisted required'},422);
   if(mode==='lost-create')return json(route,{error:'synthetic store unavailable'},503);
   return json(route,{interviewId,jobId:mode==='malformed'?'77777777-7777-4777-8777-777777777777':jobId,candidateId,approvalStatus:'Pending',status:'Scheduled',proposedSlots:[{id:slotId,...body.proposedSlots[0]}]},201);
  }
  if(p==='/api/interviews/'+interviewId+'/approve'&&method==='POST'){
   state.approvals++;return mode==='lost-approve'?json(route,{},503):json(route,{message:'Queued'});
  }
  return json(route,{error:'Unknown synthetic route'},404);
 });
 const page=await context.newPage();page.setDefaultTimeout(15000);
 try{
  stage='load';await page.goto(origin);stage='switch-live';const switchLive=page.getByRole('button',{name:'Chuyển Live',exact:true});if(await switchLive.count())await switchLive.click();
  stage='login';
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();await page.getByLabel('Email',{exact:true}).fill('synthetic@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-password');
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();stage='workspace';await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();
  stage='select-job';await page.locator('.managed-job').first().click();stage='select-screening';await page.getByLabel('Đợt screening').selectOption(runId);stage='load-results';await page.getByRole('button',{name:'Tải kết quả',exact:true}).click();
  stage='open-interview';
  await page.getByRole('button',{name:'Chuẩn bị phỏng vấn',exact:true}).click();await page.getByLabel('Bắt đầu phỏng vấn').fill('2030-01-01T09:00');await page.getByLabel('Kết thúc phỏng vấn').fill('2030-01-01T10:00');
  return {page,context,state};
 }catch(error){
  const state=await page.evaluate(()=>{const b=[...document.querySelectorAll('button')].find(b=>b.textContent==='Chuyển Live');return {ready:document.readyState,visible:!document.hidden,liveButtonPresent:!!b,liveButtonDisabled:b?.disabled};}).catch(()=>({unavailable:true}));
  await page.screenshot({path:path.join(root,'interview-fixture-failure-'+mode+'.png'),timeout:3000,animations:'disabled'}).catch(()=>{});
  fs.writeFileSync(path.join(root,'interview-fixture-failure-'+mode+'.json'),JSON.stringify({stage,category:error.name,state}));
  await context.close();throw error;
 }
}
try{
 browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run','--disable-gpu','--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows']});
 for(const mode of process.argv[3]?[process.argv[3]]:['eligibility','lost-create','lost-approve','malformed']){
  let fixture;try{
   fixture=await setup(mode);const {page,state}=fixture;
   await page.getByRole('button',{name:'Tạo đề xuất phỏng vấn',exact:true}).click();
   if(mode==='eligibility'){
    await page.getByRole('alert').filter({hasText:'Shortlist'}).waitFor();assert.equal(state.approvals,0);
    await page.getByRole('button',{name:'Shortlist',exact:true}).click();await page.locator('.workspace-detail[aria-busy="false"]').waitFor();
    await page.getByRole('button',{name:'Tạo đề xuất phỏng vấn',exact:true}).click();
   }
   if(mode==='eligibility'||mode==='lost-approve'){
    await page.getByRole('button',{name:'Phê duyệt và xếp hàng',exact:true}).waitFor();assert.equal(state.approvals,0);
    await page.getByRole('button',{name:'Phê duyệt và xếp hàng',exact:true}).click();
   }
   if(mode==='eligibility'){
    await page.getByRole('status').filter({hasText:'Đã phê duyệt và xếp hàng. Chưa xác nhận thư đã gửi.'}).waitFor();assert.equal(state.creates,2);assert.equal(state.approvals,1);
   }else{
    await page.getByRole('status').filter({hasText:'Kết quả phỏng vấn chưa rõ.'}).waitFor();
    await page.getByRole('button',{name:'Chuẩn bị phỏng vấn',exact:true}).click();
    assert.equal(await page.getByRole('button',{name:'Tạo đề xuất phỏng vấn',exact:true}).count(),0);assert.equal(await page.getByRole('button',{name:'Phê duyệt và xếp hàng',exact:true}).count(),0);
    await page.waitForTimeout(300);assert.equal(state.creates,1);assert.equal(state.approvals,mode==='lost-approve'?1:0);
   }
   await page.screenshot({path:path.join(root,'interview-'+mode+'.png'),fullPage:true});
   receipt.passed++;receipt.cases.push({name:mode,result:'PASS'});
  }catch{receipt.failed++;receipt.cases.push({name:mode,result:'FAIL'});}
  finally{if(fixture)await fixture.context.close();}
 }
}finally{
 if(browser)await browser.close();await new Promise(resolve=>server.close(resolve));
 fs.writeFileSync(path.join(root,'interview-browser-receipt.json'),JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));if(receipt.failed)process.exitCode=1;
}
