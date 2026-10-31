import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {chromium} from 'playwright-core';
const root=path.resolve('D:/CVFlow/scratch/automation-showcase');
const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run','--disable-renderer-backgrounding','--disable-background-timer-throttling','--disable-backgrounding-occluded-windows']});
let requests=0;const errors=[];
try{
 const page=await browser.newPage({viewport:{width:1440,height:1000}});
 await page.route('**/*',route=>{if(/^https?:/.test(route.request().url())){requests++;return route.abort();}return route.continue();});
 page.on('pageerror',()=>errors.push('PAGE_ERROR'));
 await page.goto(pathToFileURL(path.join(root,'index.html')).href);
 const invite=page.getByRole('button',{name:'Xem lời mời FAKE',exact:true}),confirm=page.getByRole('button',{name:'Xem xác nhận FAKE',exact:true});
 assert.equal(await confirm.isDisabled(),true);
 await invite.click();assert.equal(await invite.isDisabled(),true);assert.equal(await confirm.isEnabled(),true);
 assert.match(await page.locator('#invitation').innerText(),/"sent": false/);
 await confirm.click();assert.match(await page.getByRole('status').innerText(),/Không có HTTP callback/);
 assert.match(await page.locator('#confirmation').innerText(),/InterviewCalendarCreated/);
 assert.equal(await page.locator('.done').count(),3);
 await page.screenshot({path:path.join(root,'automation-showcase.png'),fullPage:true});
 await page.getByRole('button',{name:'Trình bày lại từ đầu'}).click();
 assert.equal(await invite.isEnabled(),true);assert.equal(await confirm.isDisabled(),true);
 assert.equal(await page.locator('.done').count(),0);assert.equal(await page.locator('#confirmation').isVisible(),false);
 assert.equal(requests,0);assert.deepEqual(errors,[]);
 const receipt={passed:1,failed:0,observedUtc:new Date().toISOString(),httpRequestsObserved:requests,externalEffects:false,n8nRuntimeVerified:false};
 fs.writeFileSync(path.join(root,'browser-receipt.json'),JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));
}finally{await browser.close();}
