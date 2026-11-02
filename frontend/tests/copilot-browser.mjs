// Production UI with intercepted synthetic HTTP only. No database/provider requests.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {chromium} from 'playwright-core';
const root=path.resolve('dist'),out=path.resolve('../output/copilot');fs.mkdirSync(out,{recursive:true});
const ids={job:'11111111-1111-4111-8111-111111111111',run:'22222222-2222-4222-8222-222222222222',a:'33333333-3333-4333-8333-333333333333',b:'44444444-4444-4444-8444-444444444444',req:'55555555-5555-4555-8555-555555555555'};
const server=http.createServer((req,res)=>{
 const f=path.resolve(root,'.'+new URL(req.url,'http://localhost').pathname);if(f!==root&&!f.startsWith(root+path.sep)){res.writeHead(403).end();return;}
 const target=fs.existsSync(f)&&fs.statSync(f).isFile()?f:path.join(root,'index.html');res.setHeader('content-type',({'.html':'text/html','.js':'text/javascript','.css':'text/css','.ttf':'font/ttf'})[path.extname(target)]||'application/octet-stream');fs.createReadStream(target).pipe(res);
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));const origin='http://127.0.0.1:'+server.address().port;
let browser,page;const receipt={passed:[],pageErrors:[],providerCalled:false,databaseUsed:false,externalRequests:0,apiPaths:[]};
try{
 browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-background-networking','--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows']});page=await browser.newPage({viewport:{width:1440,height:1000}});page.setDefaultTimeout(45000);await page.bringToFront();
 page.on('pageerror',e=>receipt.pageErrors.push(e.message));
 let asks=0,mode='good',release,held=false,runStatus='Completed';const jobs={id:ids.job,title:'Synthetic API Developer',description:'Synthetic JD only',status:'Published'};
 const quote='Developed REST APIs with C# and ASP.NET Core.';
 const requirements=[{jobRequirementId:ids.req,requirementText:'Experience building C# ASP.NET Core APIs',isHardRequirement:false,evidence:{evidenceText:quote,score:78}}];
 const answer=candidateId=>({runId:ids.run,candidateId,answer:'Ứng viên mô tả xây dựng API bằng C# và ASP.NET Core.',strengths:['CV có minh chứng triển khai API.'],gaps:['Cần xác minh quy mô triển khai trong phỏng vấn.'],citations:[{jobRequirementId:ids.req,quote,sourceReference:'synthetic:chunk:0'}],suggestedInterviewQuestions:['Bạn tổ chức kiểm thử API như thế nào?'],contextCoverage:'Standard'});
 const json=(route,body,status=200)=>route.fulfill({status,contentType:'application/json',body:JSON.stringify(body)}).catch(()=>{});
 await page.route('**/*',async route=>{
  const url=new URL(route.request().url()),p=url.pathname;
  if(url.origin!==origin){receipt.externalRequests++;return route.abort();}if(!p.startsWith('/api/'))return route.continue();receipt.apiPaths.push(p);
  if(p==='/api/public/jobs')return json(route,{items:[],page:1,hasMore:false});
  if(p==='/api/auth/login')return json(route,{role:'Recruiter',userId:'synthetic-owner',accessToken:'synthetic-token'});
  if(p==='/api/jobs')return json(route,{items:[jobs],page:1,hasMore:false});
  if(p==='/api/jobs/'+ids.job)return json(route,jobs);
  if(p.endsWith('/requirements'))return json(route,{version:2,isConfirmed:true,requirements:[{id:ids.req,category:'Skills',requirement:'Experience building C# ASP.NET Core APIs',isHardRequirement:false}]});
  if(p.endsWith('/processing'))return json(route,{analysis:[],runs:[]});
  if(p.endsWith('/resumes/page'))return json(route,{items:[],page:1,hasMore:false});
  if(p.endsWith('/screening-runs'))return json(route,{items:[{id:ids.run,status:runStatus,requirementVersion:2}],page:1,hasMore:false});
  if(p==='/api/screening-runs/'+ids.run+'/results')return json(route,[ids.a,ids.b].map((id,i)=>({candidateId:id,jobId:ids.job,fullName:i?'Synthetic Candidate B':'Synthetic Candidate A',rank:i+1,overallScore:78,hardRequirementResult:'Unknown'})));
  if(p.includes('/results/'))return json(route,{jobId:ids.job,candidateId:p.split('/').at(-1),requirements});
  if(p.endsWith('/copilot/ask')){
   asks++;const candidateId=p.split('/')[5];const body=route.request().postDataJSON();assert.deepEqual(Object.keys(body),['question']);assert.ok(body.question.length<=1000);
   const current=mode;if(current==='held'){held=true;await new Promise(r=>release=r);return json(route,{...answer(candidateId),answer:'OLD_CANDIDATE_PRIVATE_ANSWER'});}
   if(current==='rate')return json(route,{error:'SYNTHETIC_SECRET'},429);
   if(current==='forbidden')return json(route,{error:'SYNTHETIC_SECRET'},403);
   if(current==='mismatch')return json(route,{...answer(ids.b),answer:'WRONG_CANDIDATE_PRIVATE_ANSWER'});
   if(current==='fallback')return json(route,{...answer(candidateId),answer:'UNSUPPORTED_PROVIDER_TEXT',strengths:['UNSUPPORTED_STRENGTH'],contextCoverage:'Fallback',citations:[]});
   if(current==='resume')return json(route,{...answer(candidateId),citations:[{jobRequirementId:ids.req,quote,sourceReference:'candidate-resume'}],strengths:[],gaps:[],suggestedInterviewQuestions:[]});
   if(current==='missing-quote')return json(route,{...answer(candidateId),answer:'AI chưa kèm đoạn trích từ CV hoặc minh chứng để hỗ trợ câu trả lời này. Chưa thể kết luận CV có hay không có thông tin được hỏi.',contextCoverage:'Fallback',citations:[]});
   if(current==='empty-citations')return json(route,{...answer(candidateId),answer:'UNCITED_PRIVATE_CLAIM',citations:[]});
   if(current==='bad-citation')return json(route,{...answer(candidateId),answer:'INVALID_QUOTE_TEXT',citations:[{jobRequirementId:ids.b,quote:'foreign quote'}]});
   if(current==='xss')return json(route,{...answer(candidateId),answer:'<img src="/forbidden-xss" onerror="window.__copilotXss=true">'});
   return json(route,answer(candidateId));
  }
  throw Error('Unexpected synthetic API request: '+p);
 });
 await page.goto(origin);await page.getByRole('button',{name:/Đăng nhập/}).click();await page.getByLabel('Email',{exact:true}).fill('recruiter@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-password');await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();await page.locator('.managed-job').first().click();
 await page.getByLabel('Đợt screening',{exact:true}).selectOption(ids.run);await page.getByRole('button',{name:'Tải kết quả',exact:true}).click();
 const candidate=id=>page.locator('.review-row').filter({hasText:'Synthetic Candidate '+id});
 async function openCandidate(name){await candidate(name).getByRole('button',{name:'Minh chứng',exact:true}).click();await page.getByRole('button',{name:'Mở hỏi đáp AI',exact:true}).click();}
 const question=page.getByLabel('Câu hỏi về hồ sơ',{exact:true}),send=page.getByRole('button',{name:'Hỏi AI',exact:true});
 await openCandidate('A');assert.equal(asks,0);await page.getByRole('button',{name:'CV có minh chứng nào đáp ứng các tiêu chí của JD?',exact:true}).click();assert.equal(asks,0);assert.ok(await question.inputValue());
 await send.click();await page.locator('.copilot-citations blockquote').waitFor();assert.equal(asks,1);assert.equal(await page.locator('.copilot-citations blockquote').innerText(),quote);receipt.passed.push('Explicit send only; scoped answer and citation visible');
 for(const width of [1440,768,390]){await page.setViewportSize({width,height:900});assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);await page.locator('.copilot-panel').scrollIntoViewIfNeeded();await page.screenshot({path:`${out}/copilot-${width}.png`,fullPage:true});await page.locator('.copilot-panel').screenshot({path:`${out}/copilot-panel-${width}.png`});}
 receipt.passed.push('Copilot renders at desktop/tablet/mobile without overflow');await page.setViewportSize({width:1440,height:1000});
 for(const [testMode,privateText] of [['mismatch','WRONG_CANDIDATE_PRIVATE_ANSWER'],['bad-citation','INVALID_QUOTE_TEXT'],['empty-citations','UNCITED_PRIVATE_CLAIM']]){
  mode=testMode;await question.fill('Synthetic question');await send.click();await page.locator('.copilot-panel [role=alert]').waitFor();assert.equal(await page.getByText(privateText,{exact:true}).count(),0);
 }receipt.passed.push('Wrong candidate, foreign citation and uncited prose never displayed');
 mode='fallback';await question.fill('Unknown fact');await send.click();await page.locator('.copilot-message').nth(1).waitFor();assert.equal(await page.getByText('UNSUPPORTED_PROVIDER_TEXT',{exact:true}).count(),0);assert.equal(await page.getByText('UNSUPPORTED_STRENGTH',{exact:true}).count(),0);receipt.passed.push('Fallback hides unsupported provider prose');
 mode='xss';await question.fill('Synthetic rendering');await send.click();await page.locator('.copilot-message').nth(2).waitFor();assert.equal(await page.locator('.copilot-messages img').count(),0);assert.equal(await page.evaluate(()=>Boolean(window.__copilotXss)),false);receipt.passed.push('Provider HTML rendered as inert text');
 mode='resume';await question.fill('Có kỹ năng C# không?');await send.click();await page.locator('.copilot-message').nth(3).waitFor();assert.match(await page.locator('.copilot-message').nth(3).innerText(),/CV đã chia sẻ/);assert.equal(await page.locator('.copilot-message').nth(3).getByRole('heading',{name:'Câu hỏi phỏng vấn gợi ý'}).count(),0);receipt.passed.push('Direct CV citation is labelled and narrow answers need no canned report sections');
 mode='missing-quote';await question.fill('Kiểm tra trích dẫn');await send.click();await page.locator('.copilot-message').nth(4).waitFor();assert.match(await page.locator('.copilot-message').nth(4).innerText(),/AI chưa kèm đoạn trích/);assert.doesNotMatch(await page.locator('.copilot-message').nth(4).innerText(),/Strong|Điểm có minh chứng/);receipt.passed.push('Trusted missing-citation explanation renders without unsupported strengths');
 for(const testMode of ['rate','forbidden']){mode=testMode;await question.fill('Synthetic access check');const before=asks;await send.click();await page.locator('.copilot-panel [role=alert]').waitFor();await page.waitForTimeout(150);assert.equal(asks,before+1);assert.equal(await page.getByText('SYNTHETIC_SECRET',{exact:true}).count(),0);}receipt.passed.push('429 and 403 are sanitized with no automatic retry');
 mode='held';await question.fill('Pending candidate A request');const before=asks;await send.click();await page.waitForFunction(()=>document.querySelector('.copilot-panel button.primary')?.disabled);for(let i=0;i<50&&!held;i++)await page.waitForTimeout(20);assert.equal(asks,before+1);assert.equal(await send.isDisabled(),true);
 assert.equal(held,true);await candidate('B').getByRole('button',{name:'Minh chứng',exact:true}).click();release();await page.getByRole('button',{name:'Mở hỏi đáp AI',exact:true}).click();await page.waitForTimeout(150);
 assert.equal(await page.locator('.copilot-message').count(),0);assert.equal(await page.getByText('OLD_CANDIDATE_PRIVATE_ANSWER',{exact:true}).count(),0);receipt.passed.push('Switch candidate drops old conversation and late response');
 await page.getByLabel('Đợt screening',{exact:true}).selectOption('');assert.equal(await page.locator('.copilot-panel').count(),0);receipt.passed.push('Changing run closes Copilot');
 runStatus='Processing';await page.getByLabel('Đợt screening',{exact:true}).selectOption(ids.run);await page.getByRole('button',{name:'Tải kết quả',exact:true}).click();await candidate('A').getByRole('button',{name:'Minh chứng',exact:true}).click();assert.equal(await page.locator('.copilot-panel').count(),0);receipt.passed.push('Incomplete run never opens Copilot');
 assert.deepEqual(receipt.pageErrors,[]);assert.equal(receipt.externalRequests,0);fs.writeFileSync(`${out}/browser-receipt.json`,JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));
}catch(error){console.log(JSON.stringify({error:error.message,receipt}));if(page)await page.screenshot({path:`${out}/failure.png`}).catch(()=>{});throw error;}
finally{if(browser)await browser.close();await new Promise(r=>server.close(r));}
