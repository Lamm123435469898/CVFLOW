// Synthetic stored-XSS rendering checks. Fake HTTP only, no database or provider.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import {chromium} from 'playwright-core';
const root=path.resolve(process.argv[2]||'');
assert.equal(root.toLowerCase(),path.resolve('D:/CVFlow/scratch/release-account-frontend').toLowerCase());
const payload='<img src="/forbidden-xss" onerror="window.__syntheticXss=true">';
const job={id:'11111111-1111-4111-8111-111111111111',title:payload,description:payload,department:payload,
 revision:1,requirementVersion:1,publishedAt:'2026-10-01T00:00:00Z',
 requirements:[{id:'22222222-2222-4222-8222-222222222222',category:'Skills',requirement:payload,isHardRequirement:false}]};
const check={id:'33333333-3333-4333-8333-333333333333',jobId:job.id,fileName:payload+'.pdf',publicationRevision:1,
 createdAt:'2026-10-01T00:00:00Z',result:{hardFilter:'Pass',overallScore:76.43,
  requirements:[{requirementId:job.requirements[0].id,requirement:payload,hardFilter:'NotApplicable',similarityScore:76.43,evidence:payload}]}};
let browser,stage='server',forbidden=0,checkPosts=0,applyPosts=0;
const server=http.createServer((req,res)=>{
 const url=new URL(req.url,'http://localhost');
 const target=path.resolve(root,url.pathname==='/'?'index.html':'.'+url.pathname);
 if(!target.startsWith(root+path.sep)||!fs.existsSync(target)){res.writeHead(404);return res.end();}
 res.setHeader('Content-Type',target.endsWith('.js')?'text/javascript':target.endsWith('.css')?'text/css':'text/html');
 fs.createReadStream(target).pipe(res);
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));const origin='http://127.0.0.1:'+server.address().port;
try{
 const env={};for(const name of ['SystemRoot','TEMP','TMP','LOCALAPPDATA','USERPROFILE'])if(process.env[name])env[name]=process.env[name];
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,env,args:['--disable-background-networking','--no-first-run']});
 const context=await browser.newContext();
 await context.addInitScript(()=>{window.__syntheticXss=false;});
 const json=(route,data,status=200)=>route.fulfill({status,contentType:'application/json',body:JSON.stringify(data)});
 await context.route('**/*',async route=>{
  const url=new URL(route.request().url());
  if(url.origin!==origin)return route.abort();
  if(url.pathname==='/forbidden-xss'){forbidden++;return route.abort();}
  if(!url.pathname.startsWith('/api/'))return route.continue();
  if(url.pathname==='/api/public/jobs')return json(route,{items:[job],page:1,hasMore:false});
  if(url.pathname==='/api/public/jobs/'+job.id)return json(route,job);
  if(url.pathname==='/api/auth/login')return json(route,{role:'Candidate',userId:'synthetic-xss-candidate',accessToken:'synthetic-only-token'});
  if(url.pathname==='/api/candidate/checks'&&route.request().method()==='POST'){checkPosts++;return json(route,check);}
  if(url.pathname==='/api/candidate/checks/page')return json(route,{items:[check],page:1,hasMore:false});
  if(url.pathname==='/api/candidate/applications/page')return json(route,{items:[],page:1,hasMore:false});
  if(url.pathname.endsWith('/apply')){applyPosts++;return json(route,{},400);}
  return json(route,{error:'Synthetic fixture route absent'},404);
 });
 const page=await context.newPage();page.setDefaultTimeout(45000);
 stage='bootstrap';await page.goto(origin,{waitUntil:'domcontentloaded'});await page.locator('.job-card').nth(2).waitFor({timeout:60000});
 await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
 stage='public-title';await page.locator('.job-card h3').filter({hasText:payload}).waitFor();
 assert.equal(await page.locator('img[src="/forbidden-xss"]').count(),0);
 await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
 await page.getByLabel('Email',{exact:true}).fill('synthetic@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');
 await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();await page.getByRole('button',{name:'CV của tôi',exact:true}).waitFor();
 await page.locator('.job-card').first().click();
 stage='public-description';await page.locator('.prewrap').filter({hasText:payload}).waitFor();
 await page.locator('input[type=file]').setInputFiles({name:'synthetic.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-1.4\nSYNTHETIC ONLY')});
 await page.getByRole('checkbox',{name:/Tôi đồng ý gửi nội dung CV/}).check();await page.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
 stage='private-evidence';await page.locator('.result-panel blockquote').filter({hasText:payload}).waitFor();
 assert.equal(checkPosts,1);assert.equal(applyPosts,0);
 assert.equal(await page.locator('.result-panel img').count(),0);assert.equal(await page.evaluate(()=>window.__syntheticXss),false);
 stage='private-history';await page.getByRole('button',{name:'CV của tôi',exact:true}).click();await page.locator('.history-card h3').filter({hasText:payload+'.pdf'}).waitFor();
 assert.equal(await page.locator('.history-card img').count(),0);assert.equal(forbidden,0);
 assert.equal(await page.evaluate(()=>window.__syntheticXss),false);
 assert.equal(await page.evaluate(()=>Object.keys(localStorage).length+Object.keys(sessionStorage).length),0);
 await context.close();console.log(JSON.stringify({passed:1,failed:0,stage:'complete',provider:'MOCK_HTTP',database:false,forbiddenImageRequests:forbidden,checkPosts,applyPosts}));
}catch(error){console.log(JSON.stringify({passed:0,failed:1,stage,category:error.name}));process.exitCode=1;}
finally{if(browser)await browser.close();await new Promise(resolve=>server.close(resolve));}
