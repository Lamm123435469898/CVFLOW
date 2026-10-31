'use strict';
const fs=require('node:fs'),crypto=require('node:crypto'),path=require('node:path');
const {startFixtureService}=require('./fixture-service.cjs');
(async()=>{
 const directory='D:/CVFlow/.local/automation-state';fs.mkdirSync(directory,{recursive:true});
 const service=await startFixtureService({filename:path.join(directory,'n8n-runtime-synthetic.sqlite'),key:crypto.randomBytes(32),demo:true});
 console.log('SYNTHETIC_ADAPTER_READY http://127.0.0.1:5677/demo; requires published isolated n8n workflow; real effects=0');
 let closing=false;const stop=async()=>{if(closing)return;closing=true;try{await service.close();process.exitCode=0;}catch{process.exitCode=1;}};
 process.on('SIGINT',stop);process.on('SIGTERM',stop);
})().catch(()=>{console.error('SYNTHETIC_ADAPTER_BLOCKED; no automatic retry');process.exitCode=1;});
