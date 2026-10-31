// Invoked only by marketplace-live-smoke.ps1 with its disposable identity via stdin.
import assert from 'node:assert/strict';
import {chromium} from 'playwright-core';
let input='';for await(const chunk of process.stdin){input+=chunk;if(input.length>4096)throw Error('Input rejected');}
let browser;
try{
 const fixture=JSON.parse(input);input='';
 assert.match(fixture.email,/^cvflow-acceptance-[a-f0-9]{32}@example\.invalid$/);
 assert.equal(typeof fixture.password,'string');
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run']});
 const context=await browser.newContext();let actualApiResponses=0;
 await context.route('**/*',route=>route.request().url().startsWith('http://127.0.0.1:5173/')?route.continue():route.abort());
 const page=await context.newPage();page.setDefaultTimeout(10000);
 page.on('response',response=>{if(response.url().includes('/api/')&&response.status()===200)actualApiResponses++;});
 await page.goto('http://127.0.0.1:5173/',{waitUntil:'domcontentloaded'});
 await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
 await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
 await page.getByLabel('Email',{exact:true}).fill(fixture.email);
 await page.getByLabel('Mật khẩu',{exact:true}).fill(fixture.password);fixture.password='';
 await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
 await page.getByRole('button',{name:'CV của tôi',exact:true}).click();
 await page.getByRole('heading',{name:'CV & hành trình của tôi',exact:true}).waitFor();
 assert.equal(await page.locator('.history-card').count(),0);
 assert.equal(await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).count(),0);
 assert.equal(await page.locator('.mode.live').count(),1);
 assert.equal(await page.evaluate(()=>Object.keys(localStorage).length),0);
 await page.getByRole('button',{name:'Đăng xuất',exact:true}).click();
 assert.equal(await page.getByRole('button',{name:'CV của tôi',exact:true}).count(),0);
 assert.ok(actualApiResponses>=4);
 console.log(JSON.stringify({passed:1,failed:0,actualApiResponses}));
}catch(error){console.log(JSON.stringify({passed:0,failed:1,category:error.name}));process.exitCode=1;}
finally{if(browser)await browser.close();}
