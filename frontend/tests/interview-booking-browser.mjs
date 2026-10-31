import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import {chromium} from 'playwright-core';

const root=path.resolve('dist');
assert.ok(fs.existsSync(path.join(root,'index.html')),'Build frontend first.');
const server=http.createServer((req,res)=>{
 const pathname=decodeURIComponent(new URL(req.url,'http://localhost').pathname);
 const file=path.resolve(root,'.'+pathname);
 if(file!==root&&!file.startsWith(root+path.sep)){res.writeHead(403).end();return;}
 const target=fs.existsSync(file)&&fs.statSync(file).isFile()?file:path.join(root,'index.html');
 res.setHeader('Content-Type',({'.html':'text/html','.js':'text/javascript','.css':'text/css'})[path.extname(target)]||'application/octet-stream');
 fs.createReadStream(target).pipe(res);
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
const origin='http://127.0.0.1:'+server.address().port;
const token='c3ludGhldGljLWludml0YXRpb24tdG9rZW4=';
const slotId='66666666-6666-4666-8666-666666666666';
const slot={id:slotId,startTime:'2030-04-05T03:00:00.000Z',endTime:'2030-04-05T04:00:00.000Z',status:'Available',version:1};
let browser;
const receipt={passed:0,failed:0,cases:[],syntheticOnly:true,apiDatabaseUsed:false,providerEffects:false};
let stage='browser-launch';
try{
 browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-background-networking','--no-first-run']});
 for(const outcome of ['booked','uncertain']){
  stage=outcome+'-context';
  const context=await browser.newContext();let slotReads=0,selections=0;const errors=[];
  await context.route('**/*',async route=>{
   const request=route.request(),url=new URL(request.url());
   if(url.origin!==origin)return route.abort();
   if(!url.pathname.startsWith('/api/'))return route.continue();
   if(url.pathname==='/api/interviews/public/slots'&&request.method()==='POST'){
    slotReads++;assert.equal(url.search,'');assert.deepEqual(request.postDataJSON(),{token});
    return route.fulfill({status:200,contentType:'application/json',body:JSON.stringify([slot])});
   }
   if(url.pathname==='/api/interviews/public/select-slot'&&request.method()==='POST'){
    selections++;assert.equal(url.search,'');assert.deepEqual(request.postDataJSON(),{token,slotId,expectedVersion:1});
    return outcome==='booked'
     ?route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({selectedSlotId:slotId,message:'Synthetic confirmation'})})
     :route.fulfill({status:503,contentType:'application/json',body:JSON.stringify({error:'Synthetic unknown outcome'})});
   }
   return route.fulfill({status:404,contentType:'application/json',body:'{}'});
  });
  const page=await context.newPage();page.on('pageerror',error=>errors.push(error.message));
  stage=outcome+'-load';
  await page.goto(origin+'/#interview='+encodeURIComponent(token));
  stage=outcome+'-booking-screen';
  await page.getByRole('heading',{name:'Chọn khung giờ phù hợp'}).waitFor();
  stage=outcome+'-select-slot';
  await page.locator('.slot-option input[type="radio"]').check();
  stage=outcome+'-submit';
  await page.getByRole('button',{name:'Xác nhận khung giờ →'}).click();
  stage=outcome+'-outcome';
  if(outcome==='booked')await page.getByText('Đã xác nhận khung giờ.').waitFor();
  else{
   await page.getByRole('alert').filter({hasText:'Không gửi lại'}).waitFor();
   await page.waitForTimeout(300);
   assert.equal(selections,1,'Uncertain booking must not retry automatically.');
  }
  assert.equal(slotReads,1,'React StrictMode must not duplicate the initial slot read.');
  assert.equal(selections,1);
  assert.equal(new URL(page.url()).hash,'','Invitation fragment must be removed immediately.');
  assert.deepEqual(errors,[]);
  receipt.passed++;receipt.cases.push({name:outcome==='booked'?'candidate-booking-acknowledged':'candidate-booking-uncertain-no-retry',result:'PASS'});
  await context.close();
 }
}catch(error){receipt.failed++;receipt.cases.push({name:'candidate-booking-browser',result:'FAIL',category:stage+':'+error.name});}
finally{
 if(browser)await browser.close();
 await new Promise(resolve=>server.close(resolve));
 console.log(JSON.stringify(receipt));
 if(receipt.failed)process.exitCode=1;
}
