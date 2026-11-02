// Verify the actual Render build: same-origin Live API only, no Demo adapter/fallback.
// All HTTP API responses below are synthetic and intercepted in the browser.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {chromium} from 'playwright-core';
const root=path.resolve('dist');
assert.ok(fs.existsSync(path.join(root,'index.html')),'Build production first.');
const bundle=fs.readdirSync(path.join(root,'assets')).filter(f=>f.endsWith('.js')).map(f=>fs.readFileSync(path.join(root,'assets',f),'utf8')).join('\n');
for(const marker of ['demo-check-','demo-resume-','candidate@example.invalid','Backend Engineer · .NET'])assert.ok(!bundle.includes(marker),'Demo fixture leaked into production: '+marker);
const server=http.createServer((req,res)=>{
 const filename=path.resolve(root,'.'+new URL(req.url,'http://localhost').pathname);
 if(filename!==root&&!filename.startsWith(root+path.sep)){res.writeHead(403).end();return;}
 const target=fs.existsSync(filename)&&fs.statSync(filename).isFile()?filename:path.join(root,'index.html');
 res.setHeader('content-type',({'.html':'text/html','.js':'text/javascript','.css':'text/css','.ttf':'font/ttf'})[path.extname(target)]||'application/octet-stream');fs.createReadStream(target).pipe(res);
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));const origin='http://127.0.0.1:'+server.address().port;
const jobId='11111111-1111-4111-8111-111111111111';
const job={id:jobId,title:'Synthetic production UI job',description:'Synthetic text only.',status:'Draft'};
const receipt={passed:[],pageErrors:[],externalRequests:0,syntheticHttpOnly:true,backendUsed:false,providerCalled:false};
let browser;
try{
 browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
 const page=await browser.newPage({viewport:{width:1440,height:1000}});page.setDefaultTimeout(15000);
 page.on('pageerror',e=>receipt.pageErrors.push(e.message));let publicReads=0;
 const json=(route,body,status=200)=>route.fulfill({status,contentType:'application/json',body:JSON.stringify(body)});
 await page.route('**/*',route=>{
  const url=new URL(route.request().url()),p=url.pathname;
  if(url.origin!==origin){receipt.externalRequests++;return route.abort();}
  if(!p.startsWith('/api/'))return route.continue();
  if(p==='/api/public/jobs'){publicReads++;return json(route,{error:'synthetic API unavailable'},503);}
  if(p==='/api/auth/login')return json(route,{role:'Recruiter',userId:'synthetic-owner',accessToken:'synthetic-local-only'});
  if(p==='/api/jobs')return json(route,{items:[job],page:1,hasMore:false});
  if(p==='/api/jobs/'+jobId)return json(route,job);
  if(p.endsWith('/requirements'))return json(route,{version:0,isConfirmed:false,requirements:[]});
  if(p.endsWith('/processing'))return json(route,{analysis:[],runs:[]});
  if(p.endsWith('/resumes/page')||p.endsWith('/screening-runs'))return json(route,{items:[],page:1,hasMore:false});
  throw Error('Unexpected API request: '+p);
 });
 await page.goto(origin+'/?demo=true');
 try{await page.getByRole('alert').waitFor();}catch(error){console.log(JSON.stringify({pageErrors:receipt.pageErrors,publicReads,body:await page.locator('body').innerText()}));throw error;}
 assert.ok(publicReads>0);assert.equal(await page.locator('.mode-switch').count(),0);assert.equal(await page.locator('.job-card').count(),0);
 assert.equal(await page.getByText(/DỮ LIỆU GIẢ|Vai trò demo|Bạn đang xem bản demo/).count(),0);
 receipt.passed.push('Production bundle excludes Demo fixtures','Production starts Live and ignores demo query','503 shows no fabricated jobs or Demo switch');
 await page.getByRole('button',{name:/Đăng nhập/}).click();assert.equal(await page.getByLabel('Vai trò demo').count(),0);
 await page.getByLabel('Email',{exact:true}).fill('operator@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
 await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();await page.locator('.managed-job').first().click();
 await page.getByRole('navigation',{name:'Các phần của Job'}).waitFor();assert.equal(await page.locator('.create-job-disclosure').getAttribute('open'),null);
 await page.locator('.create-job-disclosure summary').click();await page.getByLabel('Vị trí',{exact:true}).fill('Synthetic local draft');
 receipt.passed.push('Live login uses server role; no role picker','Recruiter can open draft creation');
 for(const width of [1440,768,390]){
  await page.setViewportSize({width,height:900});
  await page.getByRole('button',{name:'Hồ sơ CV',exact:true}).click();
  const position=await page.locator('#workspace-resumes-'+jobId).boundingBox();assert.ok(position.y>=0&&position.y<100,'CV shortcut must scroll to its section');
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);
 }
 receipt.passed.push('Recruiter shortcuts and layout work at 1440/768/390');
 assert.deepEqual(receipt.pageErrors,[]);assert.equal(receipt.externalRequests,0);
 fs.mkdirSync('artifacts',{recursive:true});fs.writeFileSync('artifacts/production-ui-receipt.json',JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));
}finally{if(browser)await browser.close();await new Promise(r=>server.close(r));}
