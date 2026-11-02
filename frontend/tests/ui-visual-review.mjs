// Local, synthetic UI review. Never uses live APIs, credentials or external services.
import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
const origin=process.argv[2]||'http://127.0.0.1:5175';
assert.equal(new URL(origin).hostname,'127.0.0.1');
const dir=path.resolve('../output/ui-refresh');fs.mkdirSync(dir,{recursive:true});
const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
const receipt={screens:[],pageErrors:[],apiRequests:0,externalRequests:0,syntheticOnly:true};
try {
 const page=await browser.newPage({viewport:{width:1440,height:1000}});page.setDefaultTimeout(15000);
 page.on('pageerror',e=>receipt.pageErrors.push(e.message));
 await page.route('**/*',r=>{
  const url=new URL(r.request().url());
  if(url.origin!==origin){receipt.externalRequests++;return r.abort();}
  if(url.pathname.startsWith('/api/')){receipt.apiRequests++;return r.abort();}
  return r.continue();
 });
 async function capture(name){
  for(const width of [1440,768,390]){
   await page.setViewportSize({width,height:width===390?844:1000});await page.evaluate(()=>document.fonts.ready);
   const metrics=await page.evaluate(()=>({viewport:innerWidth,scrollWidth:document.documentElement.scrollWidth,font:document.fonts.check('14px "DM Sans"')}));
   assert.ok(metrics.scrollWidth<=width,`${name} overflows at ${width}: ${metrics.scrollWidth}`);assert.equal(metrics.font,true);
   await page.screenshot({path:`${dir}/${name}-${width}.png`,fullPage:true});
   receipt.screens.push({name,width,...metrics});
  }
  await page.setViewportSize({width:1440,height:1000});
 }
 async function snapshot(name){
  const html=await page.evaluate(()=>{
   const css=[...document.styleSheets].flatMap(s=>[...s.cssRules].map(r=>r.cssText)).join('\n').replace(/url\(["']?(\/[^)"']+)["']?\)/g,(_,p)=>`url("${location.origin}${p}")`);
   const body=document.body.cloneNode(true);body.querySelectorAll('script').forEach(s=>s.remove());
   return `<!doctype html><html lang="vi"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>CVFlow UI review</title><style>${css}</style></head>${body.outerHTML}</html>`;
  });fs.writeFileSync(`${dir}/${name}.html`,html);
 }
 async function login(role){
  await page.getByRole('button',{name:/Đăng nhập/}).click();
  await page.getByLabel('Email',{exact:true}).fill('review@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');
  await page.getByLabel('Vai trò demo').selectOption(role);await page.locator('.auth-layout form button.primary').click();
 }
 await page.goto(origin);await page.locator('.job-card').first().waitFor();await capture('home');
 await page.getByRole('button',{name:/Đăng nhập/}).click();await capture('auth');
 await page.getByLabel('Email',{exact:true}).fill('review@example.invalid');await page.getByLabel('Mật khẩu',{exact:true}).fill('synthetic-only-password');await page.locator('.auth-layout form button.primary').click();
 await page.locator('.job-card').first().click();await capture('candidate-job');await snapshot('candidate-job');
 await page.locator('input[type=file]').setInputFiles({name:'synthetic.docx',mimeType:'application/vnd.openxmlformats-officedocument.wordprocessingml.document',buffer:Buffer.from('SYNTHETIC ONLY - demo never reads bytes')});
 const check=page.getByRole('button',{name:'Kiểm tra CV →',exact:true});assert.equal(await check.isDisabled(),true);
 await page.locator('.check-panel input[type=checkbox]').check();await check.click();
 await page.locator('.result-panel').waitFor();assert.equal(await page.getByRole('button',{name:'Chủ động nộp hồ sơ →'}).isDisabled(),true);await capture('candidate-result');
 await page.locator('.consent-box input[type=checkbox]').check();await page.getByRole('button',{name:'Chủ động nộp hồ sơ →'}).click();await page.getByRole('status').filter({hasText:'Đã nộp hồ sơ'}).waitFor();
 await page.getByRole('button',{name:'CV của tôi',exact:true}).click();await page.locator('.history-card').waitFor();await capture('candidate-history');
 await page.getByRole('button',{name:'Đăng xuất',exact:true}).click();await login('Recruiter');
 await page.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();await page.locator('.managed-job').first().waitFor();await page.locator('.managed-job').first().click();await page.locator('.workspace-detail h2').first().waitFor();
 await capture('recruiter');await snapshot('recruiter');
 const criterion=await page.locator('.requirement-edit').first().getByLabel('Tiêu chí',{exact:true}).boundingBox();assert.ok(criterion.width>200,'Criterion text needs a readable width on desktop');
 await page.locator('.create-job-disclosure > summary').click();
 await page.getByLabel('Vị trí',{exact:true}).fill('Synthetic UI QA');await page.getByLabel('Bộ phận',{exact:true}).fill('Quality');await page.getByLabel('Job Description',{exact:true}).fill('Fictional role for local UI verification only.');await page.getByRole('button',{name:'Tạo bản nháp →'}).click();
 await page.getByRole('status').filter({hasText:'Đã tạo Job riêng tư'}).waitFor();
 assert.deepEqual(receipt.pageErrors,[]);assert.equal(receipt.apiRequests,0);assert.equal(receipt.externalRequests,0);
 receipt.passed=true;fs.writeFileSync(`${dir}/browser-receipt.json`,JSON.stringify(receipt,null,2));console.log(JSON.stringify(receipt));
} finally {await browser.close();}
