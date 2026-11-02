import {test} from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import {chromium} from 'playwright-core';
// This suite intentionally exercises Demo + Live isolation. Never deploy this test build.
const root=path.resolve('dist-test-ui');
const types={'.html':'text/html','.js':'text/javascript','.css':'text/css','.svg':'image/svg+xml'};
const server=http.createServer((req,res)=>{
 const file=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));
 if(!file.startsWith(root+path.sep)&&file!==root){res.writeHead(403).end();return;}
 const target=fs.existsSync(file)&&fs.statSync(file).isFile()?file:path.join(root,'index.html');
 res.setHeader('Content-Type',types[path.extname(target)]||'application/octet-stream');
 fs.createReadStream(target).pipe(res);
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
const origin='http://127.0.0.1:'+server.address().port;
let browser;
try {
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  headless:true,args:['--disable-background-networking','--no-first-run']});
 await test('Browser: private check, separate consent, history, sign-out isolation, recruiter flow and mobile',async()=>{
  const context=await browser.newContext({viewport:{width:1440,height:1000}});
  let apiCalls=0;const errors=[];
  await context.route('**/*',route=>{
   const url=route.request().url();
   if(!url.startsWith(origin+'/'))return route.abort();
   if(url.includes('/api/')){apiCalls++;return route.abort();}
   return route.continue();
  });
  const page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));
  await page.goto(origin,{waitUntil:"domcontentloaded",timeout:60000});await page.getByRole('heading',{name:'Tìm việc phù hợp hơn.'}).waitFor();
  assert.equal(await page.locator('.job-card').count(),3);
  fs.mkdirSync('artifacts',{recursive:true});
  await page.screenshot({path:'artifacts/discover-desktop.png',fullPage:true});
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
  await page.getByLabel('Email',{exact:true}).fill('fictional@example.invalid');
  await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-password-only');
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
  await page.locator('.job-card').first().click();
  await page.locator('input[type=file]').setInputFiles({
   name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-synthetic-fixture')});
  assert.equal(await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).isDisabled(),true);
  await page.getByRole('checkbox').first().check();
  await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
  await page.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.'}).waitFor();
  assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →'}).isDisabled(),true);
  await page.screenshot({path:'artifacts/private-check-desktop.png',fullPage:true});
  await page.getByRole('checkbox').last().check();
  await page.getByRole('button',{name:'Chủ động nộp hồ sơ →'}).click();
  await page.getByRole('status').filter({hasText:'Đã nộp hồ sơ'}).waitFor();
  await page.getByRole('button',{name:'CV của tôi',exact:true}).click();
  await page.getByRole('heading',{name:'CV & hành trình của tôi'}).waitFor();
  assert.equal(await page.locator('.history-card').count(),1);
  assert.equal(await page.locator('.application-row').count(),1);
  await page.getByRole('button',{name:'Đăng xuất',exact:true}).click();
  assert.equal(await page.evaluate(()=>Object.keys(localStorage).length),0);
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
  await page.getByLabel('Email',{exact:true}).fill('another@example.invalid');
  await page.getByLabel('Mật khẩu',{exact:true}).fill('another-synthetic-password');
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
  await page.getByRole('button',{name:'CV của tôi',exact:true}).click();
  await page.getByRole('heading',{name:'CV & hành trình của tôi'}).waitFor();
  assert.equal(await page.locator('.history-card').count(),0);
  await page.getByRole('button',{name:'Đăng xuất',exact:true}).click();
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
  await page.getByLabel('Email',{exact:true}).fill('recruiter@example.invalid');
  await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');
  await page.getByLabel('Vai trò demo').selectOption('Recruiter');
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
  await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();
  await page.locator('.managed-job').first().waitFor();
  await page.locator('.create-job-disclosure > summary').click();
  await page.getByLabel('Vị trí',{exact:true}).fill('Synthetic QA Engineer');
  await page.getByLabel('Bộ phận',{exact:true}).fill('Quality');
  await page.getByLabel('Job Description',{exact:true}).fill('Fictional role, never persisted to a real database.');
  await page.getByRole('button',{name:'Tạo bản nháp →'}).click();
  await page.getByRole('status').filter({hasText:'Đã tạo Job riêng tư'}).waitFor();
  await page.screenshot({path:'artifacts/recruiter-desktop.png',fullPage:true});
  await page.getByRole('button',{name:'+ Thêm tiêu chí',exact:true}).click();
  await page.getByLabel('Tiêu chí',{exact:true}).fill('Synthetic test criterion');
  await page.getByRole('button',{name:'Lưu phiên bản mới',exact:true}).click();
  await page.getByRole('button',{name:'Xác nhận bản đã lưu',exact:true}).click();
  await page.getByLabel('Thêm CV PDF / DOCX',{exact:true}).setInputFiles({name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-synthetic-only')});
  await page.getByRole('button',{name:'Tải CV lên',exact:true}).click();
  await page.getByRole('button',{name:'Tải CV gốc',exact:true}).waitFor();
  assert.equal(await page.getByRole('button',{name:'Tải CV gốc',exact:true}).isDisabled(),true);
  await page.getByRole('button',{name:'Bắt đầu screening',exact:true}).click();
  await page.getByRole('button',{name:'Tải kết quả',exact:true}).click();
  await page.locator('.review-row').waitFor();
  await page.getByRole('button',{name:'Minh chứng',exact:true}).click();
  await page.locator('.evidence-panel').waitFor();
  await page.getByRole('button',{name:/Backend Engineer · .NET/}).click();
  await page.getByRole('heading',{name:'Backend Engineer · .NET',exact:true}).waitFor();
  assert.equal(await page.locator('.review-row').count(),0);
  assert.equal(await page.locator('.evidence-panel').count(),0);
  assert.equal(await page.getByLabel('Đợt screening',{exact:true}).inputValue(),'');
  assert.equal(await page.getByRole('button',{name:'Tải CV gốc',exact:true}).count(),0);
  await page.setViewportSize({width:390,height:844});
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);
  await page.screenshot({path:'artifacts/recruiter-mobile.png',fullPage:true});
  await page.getByRole('button',{name:'Đăng xuất',exact:true}).click();
  await page.setViewportSize({width:390,height:844});
  await page.getByRole('heading',{name:'Tìm việc phù hợp hơn.'}).waitFor();
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);
  await page.screenshot({path:'artifacts/discover-mobile.png',fullPage:true});
  assert.deepEqual(errors,[]);
  assert.equal(apiCalls,0);
  await context.close();
 });
 await test('Mode isolation: API 503 clears demo cards; late live response cannot enter demo session',async()=>{
  const context=await browser.newContext();
  let held=[];let hold=false;let intercepted=0;
  await context.route('**/*',async route=>{
   const url=route.request().url();
   if(!url.startsWith(origin+'/'))return route.abort();
   if(url.includes('/api/')){
    intercepted++;
    if(hold){held.push(route);return;}
    return route.fulfill({status:503,contentType:'application/json',body:'{}'});
   }
   return route.continue();
  });
  const page=await context.newPage();
  await page.goto(origin,{waitUntil:'domcontentloaded'});
  await page.locator('.job-card').nth(2).waitFor();
  await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  await page.getByRole('alert').waitFor();
  assert.equal(await page.locator('.job-card').count(),0);
  assert.equal(await page.locator('.mode.live').count(),1);
  await page.getByRole('button',{name:'Chuyển Demo',exact:true}).click();
  await page.locator('.job-card').nth(2).waitFor();
  hold=true;
  await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  await page.waitForFunction(()=>document.querySelector('.mode.live'));
  // Wait for the intercepted request, without issuing any backend traffic.
  for(let n=0;n<100&&held.length===0;n++)await new Promise(r=>setTimeout(r,20));
  assert.ok(held.length>0);
  assert.equal(await page.locator('.job-card').count(),0);
  await page.getByRole('button',{name:'Chuyển Demo',exact:true}).click();
  await page.locator('.job-card').nth(2).waitFor();
  for(const route of held)await route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({items:[],hasMore:false})});
  await page.waitForTimeout(100);
  assert.equal(await page.locator('.job-card').count(),3);
  assert.equal(await page.locator('.mode.demo').count(),1);
  assert.ok(intercepted>=2);
  await context.close();
 });
 await test('Expired Live session removes private history; delayed old 401 cannot clear a new session',async()=>{
  const context=await browser.newContext();let held=null,loginCount=0;
  await context.route('**/*',async route=>{
   const url=route.request().url();if(!url.startsWith(origin+'/'))return route.abort();
   if(!url.includes('/api/'))return route.continue();
   const path=new URL(url).pathname;
   if(path==='/api/auth/login'){loginCount++;return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({role:'Candidate',userId:'synthetic-'+loginCount,accessToken:'synthetic-token-'+loginCount})});}
   if(path==='/api/public/jobs')return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({items:[],page:1,hasMore:false})});
   const items=path.includes('/checks/')?[{id:'synthetic-check',fileName:'private-sentinel.pdf',createdAt:'2026-01-01',publicationRevision:1,result:{overallScore:50,requirements:[]}}]:[];
   return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({items,page:1,hasMore:false})});
  });
  const page=await context.newPage();await page.goto(origin,{waitUntil:'domcontentloaded'});
  await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  async function login(){await page.getByRole('button',{name:/Đăng nhập ↗/}).click();await page.getByLabel('Email',{exact:true}).fill('synthetic@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();await page.getByRole('button',{name:'CV của tôi',exact:true}).waitFor();}
  await login();await page.getByRole('button',{name:'CV của tôi',exact:true}).click();await page.locator('.history-card').waitFor();
  // First 401 must close all private UI. The other request in this pair is deliberately held.
  let denied=0;await context.unroute('**/*');
  await context.route('**/*',async route=>{
   const url=route.request().url();if(!url.startsWith(origin+'/'))return route.abort();
   if(!url.includes('/api/'))return route.continue();
   if(url.includes('/api/candidate/')){denied++;if(denied===1)return route.fulfill({status:401,contentType:'application/json',body:'{}'});held=route;return;}
   if(url.includes('/api/auth/login')){loginCount++;return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({role:'Candidate',userId:'synthetic-new',accessToken:'synthetic-new-token'})});}
   return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({items:[],page:1,hasMore:false})});
  });
  await page.getByRole('button',{name:'Tải lại',exact:true}).click();
  await page.getByRole('status').filter({hasText:'Phiên đăng nhập đã hết hạn'}).waitFor();
  assert.equal(await page.locator('.history-card').count(),0);assert.equal(await page.getByRole('button',{name:'CV của tôi',exact:true}).count(),0);
  await page.getByLabel('Email',{exact:true}).fill('synthetic-new@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
  await page.getByRole('button',{name:'CV của tôi',exact:true}).waitFor();
  assert.ok(held);await held.fulfill({status:401,contentType:'application/json',body:'{}'});
  await page.waitForTimeout(100);assert.equal(await page.getByRole('button',{name:'CV của tôi',exact:true}).count(),1);
  assert.equal(await page.evaluate(()=>Object.keys(localStorage).length),0);await context.close();
 });
 await test('Server-reported expiry closes an idle private session without waiting for another API request',async()=>{
  const context=await browser.newContext();const page=await context.newPage();
  await page.clock.install({time:new Date('2026-01-01T00:00:00Z')});
  await context.route('**/*',route=>{
   const url=route.request().url();if(!url.startsWith(origin+'/'))return route.abort();if(!url.includes('/api/'))return route.continue();
   if(url.includes('/auth/login'))return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({role:'Candidate',userId:'synthetic-idle',accessToken:'synthetic-only',expiresAt:'2026-01-01T00:01:00Z'})});
   const items=url.includes('/candidate/checks/page')?[{id:'synthetic-check',fileName:'private-idle.pdf',createdAt:'2026-01-01',publicationRevision:1,result:{overallScore:50,requirements:[]}}]:[];
   return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({items,page:1,hasMore:false})});
  });
  await page.goto(origin,{waitUntil:'domcontentloaded'});await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();await page.getByLabel('Email',{exact:true}).fill('synthetic@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();await page.getByRole('button',{name:'CV của tôi',exact:true}).click();await page.locator('.history-card').waitFor();
  await page.clock.fastForward(61000);
  await page.getByRole('status').filter({hasText:'Phiên đăng nhập đã hết hạn'}).waitFor();
  assert.equal(await page.locator('.history-card').count(),0);assert.equal(await page.getByRole('button',{name:'CV của tôi',exact:true}).count(),0);
  assert.equal(await page.evaluate(()=>Object.keys(localStorage).length),0);await context.close();
 });
}finally{if(browser)await browser.close();await new Promise(resolve=>server.close(resolve));}
