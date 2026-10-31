// Session-owned PostgreSQL fixture only. Inputs are synthetic and arrive via stdin, never args.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import {chromium} from 'playwright-core';
let input='';let browser,primaryPage,stage='input',actualApiResponses=0;
try{
 for await(const chunk of process.stdin){input+=chunk;if(input.length>65536)throw Error('Input limit');}
 const fixture=JSON.parse(input);input='';
 assert.match(fixture.origin,/^http:\/\/127\.0\.0\.1:\d+\/?$/);
 const origin=fixture.origin.replace(/\/$/,'');
 const docx=Buffer.from(fixture.docx,'base64');fixture.docx='';
 stage='browser-start';
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true,
  args:['--disable-background-networking','--no-first-run']});
 async function pageFor(email){
  const context=await browser.newContext({viewport:{width:1440,height:1000},acceptDownloads:true});
  await context.route('**/*',route=>route.request().url().startsWith(origin+'/')?route.continue():route.abort());
  const page=await context.newPage();page.setDefaultTimeout(25000);page.setDefaultNavigationTimeout(60000);
  primaryPage=page; // Failure evidence must describe the currently failing context, not the first recruiter page.
  page.on('response',r=>{if(r.url().startsWith(origin+'/api/')&&r.status()>=200&&r.status()<300)actualApiResponses++;});
  stage='login-page-load';await page.goto(origin,{waitUntil:'domcontentloaded'});
  // DOMContentLoaded is not React readiness. Wait for the complete synthetic landing page.
  stage='login-react-ready';await page.locator('.job-card').nth(2).waitFor({timeout:60000});
  stage='login-switch-live';
  await page.getByRole('button',{name:'Chuyển Live',exact:true}).click();
  stage='login-open-form';
  await page.getByRole('button',{name:/Đăng nhập ↗/}).click();
  stage='login-fill-fields';
  await page.getByLabel('Email',{exact:true}).fill(email);
  await page.getByLabel('Mật khẩu',{exact:true}).fill(fixture.password);
  stage='login-submit';
  await page.getByRole('button',{name:'Đăng nhập →',exact:true}).click();
  stage='login-await-session';
  await page.getByRole('button',{name:'Đăng xuất',exact:true}).waitFor();return page;
 }
 async function until(action,condition){
  for(let i=0;i<25;i++){await action();await recruiter.locator('.workspace-detail[aria-busy="false"]').waitFor();if(await condition())return;await new Promise(r=>setTimeout(r,250));}
  throw Error('Bounded UI condition not reached');
 }
 stage='recruiter-login';const recruiter=await pageFor(fixture.owner);
 primaryPage=recruiter;
 await recruiter.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).click();
 stage='create-job';
 await recruiter.getByLabel('Vị trí',{exact:true}).fill(fixture.title);
 await recruiter.getByLabel('Bộ phận',{exact:true}).fill('Synthetic acceptance');
 await recruiter.getByLabel('Job Description',{exact:true}).fill('Synthetic C# and PostgreSQL requirements. No real personal data.');
 await recruiter.getByRole('button',{name:'Tạo bản nháp →',exact:true}).click();
 await recruiter.getByRole('heading',{name:fixture.title,exact:true}).waitFor();
 stage='analyze-review';
 await recruiter.getByRole('button',{name:'Phân tích JD',exact:true}).click();
 await until(()=>recruiter.getByRole('button',{name:'Tải lại tiêu chí',exact:true}).click(),async()=>await recruiter.getByLabel('Tiêu chí',{exact:true}).count()===2);
 await recruiter.getByLabel('Tiêu chí',{exact:true}).first().fill('C# programming');
 await recruiter.getByRole('checkbox').first().check();
 stage='set-hard-rule-select';
 await recruiter.getByLabel('Quy tắc đánh giá',{exact:true}).selectOption('required_skill');
 stage='set-hard-rule-validation';
 assert.equal(await recruiter.getByRole('button',{name:'Lưu phiên bản mới',exact:true}).isDisabled(),true);
 stage='set-hard-rule-value';
 await recruiter.getByLabel('Kỹ năng cần đối chiếu',{exact:true}).fill('C#');
 stage='save-requirements';
 await recruiter.getByRole('button',{name:'Lưu phiên bản mới',exact:true}).click();
 stage='confirm-requirements';
 await recruiter.getByRole('button',{name:'Xác nhận bản đã lưu',exact:true}).click();
 stage='publish-status';
 await recruiter.getByRole('button',{name:'Đặt trạng thái Published',exact:true}).click();
 await recruiter.locator('.managed-job').filter({hasText:fixture.title}).getByText('Published',{exact:true}).waitFor();
 stage='publish-snapshot';
 await recruiter.getByRole('button',{name:'Công khai JD ↗',exact:true}).click();
 await recruiter.getByRole('status').filter({hasText:'Đã công khai snapshot JD'}).waitFor();
 stage='private-jd-edit-open';
 await recruiter.getByText('Chỉnh sửa JD riêng tư',{exact:true}).click();
 stage='private-jd-edit-fill';
 await recruiter.getByLabel('Nội dung JD',{exact:true}).fill('Synthetic C# and PostgreSQL. PRIVATE_UNPUBLISHED_SENTINEL');
 stage='private-jd-edit-save';
 await recruiter.getByRole('button',{name:'Lưu JD riêng tư',exact:true}).click();
 stage='private-jd-edit-receipt';
 await recruiter.getByRole('status').filter({hasText:'Đã lưu JD riêng tư'}).waitFor();
 stage='candidate-private-check';const candidate=await pageFor(fixture.candidate);
 await candidate.locator('.job-card').filter({hasText:fixture.title}).click();
 assert.ok(!(await candidate.locator('.prewrap').innerText()).includes('PRIVATE_UNPUBLISHED_SENTINEL'));
 await candidate.locator('input[type=file]').setInputFiles({name:'browser-synthetic.docx',mimeType:'application/vnd.openxmlformats-officedocument.wordprocessingml.document',buffer:docx});
 assert.equal(await candidate.getByRole('button',{name:'Kiểm tra CV →',exact:true}).isDisabled(),true);
 await candidate.getByRole('checkbox').first().check();
 await candidate.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
 await candidate.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
 fs.mkdirSync('artifacts',{recursive:true});
 await candidate.screenshot({path:'artifacts/fake-postgres-private-check.png',fullPage:true});
 assert.match(await candidate.locator('.big-score').innerText(),/100/);
 assert.equal(await candidate.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).isDisabled(),true);
 stage='failed-recheck-clears-old-result';
 await candidate.locator('input[type=file]').setInputFiles({name:'invalid-synthetic.docx',mimeType:'application/vnd.openxmlformats-officedocument.wordprocessingml.document',buffer:Buffer.from('not a DOCX container')});
 const rejectedCheck=candidate.waitForResponse(r=>r.url()===origin+'/api/candidate/checks'&&r.request().method()==='POST');
 await candidate.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
 assert.equal((await rejectedCheck).status(),400);
 await candidate.getByRole('alert').waitFor();
 assert.equal(await candidate.locator('.result-panel').count(),0);
 assert.equal(await candidate.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).count(),0);
 stage='valid-recheck-after-error';
 await candidate.locator('input[type=file]').setInputFiles({name:'browser-synthetic.docx',mimeType:'application/vnd.openxmlformats-officedocument.wordprocessingml.document',buffer:docx});
 await candidate.getByRole('button',{name:'Kiểm tra CV →',exact:true}).click();
 await candidate.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
 await recruiter.getByRole('button',{name:'Cập nhật trạng thái',exact:true}).click();
 await recruiter.getByText('Chưa có CV được tiếp nhận trên trang này.',{exact:true}).waitFor();
 stage='separate-apply-consent';
 await candidate.getByRole('checkbox').last().check();
 await candidate.getByRole('button',{name:'Chủ động nộp hồ sơ →',exact:true}).click();
 await candidate.getByRole('status').filter({hasText:'Đã nộp hồ sơ'}).waitFor();
 await candidate.getByRole('button',{name:'CV của tôi',exact:true}).click();
 await candidate.locator('.history-card').filter({hasText:'browser-synthetic.docx'}).first().waitFor();
 stage='recruiter-private-download';
 await until(()=>recruiter.getByRole('button',{name:'Cập nhật trạng thái',exact:true}).click(),async()=>await recruiter.getByRole('button',{name:'Tải CV gốc',exact:true}).count()===1);
 const downloadEvent=recruiter.waitForEvent('download');
 await recruiter.getByRole('button',{name:'Tải CV gốc',exact:true}).click();
 const download=await downloadEvent;assert.equal(await download.failure(),null);
 const stream=await download.createReadStream();const chunks=[];for await(const chunk of stream)chunks.push(chunk);
 assert.deepEqual(Buffer.concat(chunks),docx);await download.delete();
 stage='screen-and-review';
 await until(()=>recruiter.getByRole('button',{name:'Cập nhật trạng thái',exact:true}).click(),async()=>await recruiter.locator('.application-row').filter({hasText:'Parsed'}).count()===1);
 await recruiter.getByRole('button',{name:'Bắt đầu screening',exact:true}).click();
 await until(()=>recruiter.getByRole('button',{name:'Tải kết quả',exact:true}).click(),async()=>await recruiter.locator('.review-row').count()===1);
 assert.match(await recruiter.getByLabel('Đợt screening',{exact:true}).innerText(),/Completed/);
 assert.match(await recruiter.locator('.review-row').innerText(),/Hạng 1/);
 await recruiter.getByRole('button',{name:'Minh chứng',exact:true}).click();
 await recruiter.locator('.evidence-panel article').first().waitFor();
 await recruiter.getByRole('button',{name:'OnHold',exact:true}).click();
 await recruiter.getByRole('status').filter({hasText:'Đã ghi nhận quyết định OnHold'}).waitFor();
 await recruiter.screenshot({path:'artifacts/fake-postgres-recruiter-review.png',fullPage:true});
 stage='closed-job-private-history';
 await recruiter.getByRole('button',{name:'Đóng Job',exact:true}).click();
 await recruiter.locator('.managed-job').filter({hasText:fixture.title}).getByText('Closed',{exact:true}).waitFor();
 await candidate.locator('.history-card').filter({hasText:'browser-synthetic.docx'}).first().click();
 await candidate.getByRole('heading',{name:'Hiểu hồ sơ, chọn bước tiếp theo.',exact:true}).waitFor();
 assert.ok(await candidate.locator('.feedback article').count()===2);
 assert.match(await candidate.locator('.result-panel').innerText(),/Hard filter: Pass/);
 stage='refresh-and-session-isolation';
 await candidate.reload();await candidate.getByRole('button',{name:'Chuyển Live',exact:true}).waitFor();
 assert.equal(await candidate.getByRole('button',{name:'CV của tôi',exact:true}).count(),0);
 assert.equal(await candidate.evaluate(()=>Object.keys(localStorage).length),0);
 stage='persisted-history-and-other-candidate';
 const returning=await pageFor(fixture.candidate);
 await returning.getByRole('button',{name:'CV của tôi',exact:true}).click();
 await returning.getByRole('heading',{name:'CV & hành trình của tôi',exact:true}).waitFor();
 assert.equal(await returning.locator('.history-card').count(),3);
 assert.equal(await returning.locator('.application-row').count(),2);
 const unrelated=await pageFor(fixture.candidateB);
 await unrelated.getByRole('button',{name:'CV của tôi',exact:true}).click();
 await unrelated.getByRole('heading',{name:'CV & hành trình của tôi',exact:true}).waitFor();
 assert.equal(await unrelated.locator('.history-card').count(),0);
 assert.equal(await unrelated.locator('.application-row').count(),0);
 assert.equal(await unrelated.getByRole('button',{name:'Không gian tuyển dụng',exact:true}).count(),0);
 await recruiter.getByRole('button',{name:'Đăng xuất',exact:true}).click();
 assert.equal(await recruiter.locator('.review-row').count(),0);
 assert.equal(await recruiter.evaluate(()=>Object.keys(localStorage).length),0);
 fixture.password='';stage='complete';
 const receipt={passed:1,failed:0,stage,actualApiResponses,provider:'SYNTHETIC',observedAt:new Date().toISOString()};
 fs.writeFileSync('artifacts/core-db-browser-receipt.json',JSON.stringify(receipt,null,2));
 console.log(JSON.stringify(receipt));
}catch(error){
 if(primaryPage){fs.mkdirSync('artifacts',{recursive:true});await primaryPage.screenshot({path:'artifacts/synthetic-browser-failure.png',fullPage:true}).catch(()=>{});}
 const diagnostic={locatorResolved:/locator resolved to/.test(error.message),unstable:/not stable/.test(error.message),invisible:/not visible/.test(error.message),intercepted:/intercepts pointer events/.test(error.message)};
 // Categorical UI state only: never serialize fields, DOM, tokens, emails or error text.
 if(primaryPage&&!primaryPage.isClosed()){
  const live=primaryPage.getByRole('button',{name:'Chuyển Live',exact:true});
  diagnostic.liveButtonCount=await live.count().catch(()=>-1);
  diagnostic.liveButtonEnabled=diagnostic.liveButtonCount===1?await live.isEnabled().catch(()=>false):false;
  diagnostic.mainBusy=await primaryPage.locator('main').getAttribute('aria-busy').catch(()=>null);
 }
 fs.mkdirSync('artifacts',{recursive:true});fs.writeFileSync('artifacts/core-db-browser-failure.json',JSON.stringify({passed:0,failed:1,stage,category:error.name,actualApiResponses,diagnostic}));
 console.log(JSON.stringify({passed:0,failed:1,stage,category:error.name,actualApiResponses}));process.exitCode=1;}
finally{if(browser)await browser.close();}
