import assert from 'node:assert/strict';
import {chromium} from 'playwright-core';
import readline from 'node:readline';
let browser,stage='input',responses=0;
try {
 const input=readline.createInterface({input:process.stdin,crlfDelay:Infinity});
 const [line]=await new Promise(resolve=>input.once('line',line=>resolve([line])));input.close();
 const fixture=JSON.parse(line),origin=new URL(fixture.origin);
 assert.equal(origin.protocol,'http:');assert.equal(origin.hostname,'127.0.0.1');
 assert.ok(['verify-email','reset-password'].includes(fixture.action));
 assert.ok(fixture.email.startsWith('synthetic-browser-account-')&&fixture.email.endsWith('@example.invalid'));
 assert.match(fixture.token,/^[a-f0-9]{32}\.[A-Za-z0-9_-]{43}$/);
 const env={};for(const name of ['SystemRoot','TEMP','TMP','LOCALAPPDATA','USERPROFILE'])if(process.env[name])env[name]=process.env[name];
 stage='launch';browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,env,args:['--disable-background-networking','--no-first-run']});
 const context=await browser.newContext();
 await context.route('**/*',route=>{
  const request=route.request(),url=new URL(request.url());
  assert.ok(!url.search.includes(fixture.token)&&!url.hash.includes(fixture.token));
  assert.ok(!request.headers().referer?.includes(fixture.token));
  if(url.origin!==origin.origin)return route.abort();
  return route.continue(); // Real loopback API: no fulfill/mock.
 });
 const page=await context.newPage();page.setDefaultTimeout(45000);
 page.on('response',r=>{if(new URL(r.url()).pathname.startsWith('/api/')&&r.ok())responses++;});
 stage='account-panel';await page.goto(origin.origin+'/account#action='+fixture.action+'&token='+fixture.token,{waitUntil:'domcontentloaded'});
 const confirm=page.getByRole('button',{name:'Xác nhận',exact:true});await confirm.waitFor({timeout:60000});
 assert.equal(new URL(page.url()).hash,'');assert.equal(responses,0);
 if(fixture.action==='reset-password'){
  await page.getByLabel('Mật khẩu mới',{exact:true}).fill(fixture.password);
  await page.getByLabel('Nhập lại mật khẩu',{exact:true}).fill(fixture.password);
 }
 stage='confirm';await confirm.click();await page.getByRole('status').waitFor();assert.equal(responses,1);
 assert.equal(await page.evaluate(()=>Object.keys(localStorage).length+Object.keys(sessionStorage).length),0);
 assert.equal(await page.locator('input[type=password]').count(),0);
 stage='real-login';
 const auth=await context.request.post(origin.origin+'/api/auth/login',{data:{email:fixture.email,password:fixture.password}});
 assert.equal(auth.status(),200);const session=await auth.json();
 const own=await context.request.get(origin.origin+'/api/candidate/checks',{headers:{Authorization:'Bearer '+session.accessToken}});
 assert.equal(own.status(),200);assert.equal(own.headers()['cache-control'].includes('no-store'),true);
 const replay=await context.request.post(origin.origin+'/api/auth/'+(fixture.action==='verify-email'?'email-verification':'password-reset')+'/confirm',
  {data:{token:fixture.token,...(fixture.action==='reset-password'?{password:fixture.password}:{})}});
 assert.equal(replay.status(),400);
 stage='reload';await page.reload();await page.getByRole('alert').waitFor();assert.equal(responses,1);
 await context.close();
 console.log(JSON.stringify({passed:1,failed:0,stage:'complete',action:fixture.action,provider:'NONE',mail:'FAKE',database:'OWNED_POSTGRES',reactConfirmations:responses}));
}catch(error){console.log(JSON.stringify({passed:0,failed:1,stage,category:error.name}));process.exitCode=1;}
finally{if(browser)await browser.close();}
