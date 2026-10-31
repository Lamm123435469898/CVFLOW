import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {chromium} from 'playwright-core';
const root=path.resolve(process.argv[2]||'');
assert.ok(root.startsWith('D:\\CVFlow\\scratch\\release-account-frontend'));
const token='11111111111141118111111111111111.'+'a'.repeat(43);
let browser,stage='server',passed=0;
const server=http.createServer((req,res)=>{
 const pathname=new URL(req.url,'http://localhost').pathname;
 const file=pathname==='/account'||pathname==='/'?'index.html':pathname.replace(/^\//,'');
 const target=path.resolve(root,file);
 if(!target.startsWith(root+path.sep)||!fs.existsSync(target)){res.writeHead(404);return res.end();}
 res.setHeader('Content-Type',file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':'text/html');
 fs.createReadStream(target).pipe(res);
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));const origin='http://127.0.0.1:'+server.address().port;
try{
 const env={};for(const name of ['SystemRoot','TEMP','TMP','LOCALAPPDATA','USERPROFILE'])if(process.env[name])env[name]=process.env[name];
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,env,args:['--disable-background-networking','--no-first-run']});
 for(const [action,status] of [['reset-password',204],['verify-email',204],['reset-password',504]]){
  stage=action;const context=await browser.newContext();let posts=0;
  await context.route('**/*',async route=>{
   const request=route.request(),url=new URL(request.url());
   assert.ok(!url.search.includes(token)&&!url.hash.includes(token));
   if(url.origin!==origin)return route.abort();
   if(url.pathname.startsWith('/api/')){
    assert.equal(request.method(),'POST');assert.equal(url.pathname,'/api/auth/'+(action==='reset-password'?'password-reset':'email-verification')+'/confirm');
    assert.ok(request.postDataJSON().token===token);assert.ok(!request.headers().referer?.includes(token));
    posts++;return route.fulfill(status===204?{status:204}:{status,contentType:'application/json',body:'{"error":"synthetic timeout"}'});
   }
   return route.continue();
  });
  const page=await context.newPage();page.setDefaultTimeout(30000);
  await page.goto(origin+'/account#action='+action+'&token='+token,{waitUntil:'domcontentloaded'});
  await page.getByRole('button',{name:'Xác nhận',exact:true}).waitFor({timeout:60000});
  assert.equal(new URL(page.url()).hash,'');assert.equal(posts,0);
  if(action==='reset-password'){
   await page.getByLabel('Mật khẩu mới',{exact:true}).fill('            ');
   await page.getByLabel('Nhập lại mật khẩu',{exact:true}).fill('            ');
   await page.getByRole('button',{name:'Xác nhận',exact:true}).click();await page.getByRole('alert').waitFor();assert.equal(posts,0);
   await page.getByLabel('Mật khẩu mới',{exact:true}).fill('synthetic-password-only');
   await page.getByLabel('Nhập lại mật khẩu',{exact:true}).fill('synthetic-other-password');
   await page.getByRole('button',{name:'Xác nhận',exact:true}).click();await page.getByRole('alert').waitFor();assert.equal(posts,0);
   await page.getByLabel('Nhập lại mật khẩu',{exact:true}).fill('synthetic-password-only');
  }
  await page.getByRole('button',{name:'Xác nhận',exact:true}).click();
  if(status===204){await page.getByRole('status').waitFor();assert.equal(await page.locator('input[type=password]').count(),0);}
  else{await page.getByRole('alert').waitFor();assert.match(await page.getByRole('alert').innerText(),/Chưa xác nhận/);await page.waitForTimeout(200);}
  assert.equal(posts,1);
  assert.equal(await page.evaluate(()=>Object.keys(localStorage).length+Object.keys(sessionStorage).length),0);
  await page.reload();await page.getByRole('alert').waitFor();assert.equal(posts,1);
  await context.close();passed++;
 }
 console.log(JSON.stringify({passed,failed:0,provider:'MOCK_HTTP',database:false,stage:'complete'}));
}catch(error){console.log(JSON.stringify({passed,failed:1,stage,category:error.name}));process.exitCode=1;}
finally{if(browser)await browser.close();await new Promise(r=>server.close(r));}
