'use strict';
const fs=require('node:fs'),path=require('node:path');
const workflow={id:'cvflowLocalDurableSynthetic',name:'CVFlow LOCAL Synthetic Durable Delivery - FAKE ONLY',active:false,
 nodes:[
  {id:'synthetic-webhook',name:'Synthetic Signed Webhook',type:'n8n-nodes-base.webhook',typeVersion:2,position:[0,0],webhookId:'cvflow-local-durable-synthetic',parameters:{httpMethod:'POST',path:'cvflow/local-synthetic-events',authentication:'none',responseMode:'responseNode',options:{rawBody:true}}},
  {id:'synthetic-durable-store',name:'Verify Raw HMAC and Durable FAKE Ledger',type:'n8n-nodes-base.httpRequest',typeVersion:4.2,position:[340,0],parameters:{method:'POST',url:'http://127.0.0.1:5677/synthetic-raw-delivery',sendHeaders:true,headerParameters:{parameters:[{name:'content-type',value:'application/json'},{name:'x-cvflow-timestamp',value:"={{ $json.headers['x-cvflow-timestamp'] || '' }}"},{name:'x-cvflow-signature',value:"={{ $json.headers['x-cvflow-signature'] || '' }}"}]},sendBody:true,contentType:'binaryData',inputDataFieldName:'data',options:{timeout:5000,response:{response:{neverError:true,responseFormat:'json'}}}}},
  {id:'explicit-durable-response',name:'Explicit Durable Acceptance Response',type:'n8n-nodes-base.respondToWebhook',typeVersion:1.4,position:[680,0],parameters:{respondWith:'json',responseBody:'={{ $json.response }}',options:{responseCode:'={{ $json.statusCode }}'}}}
 ],connections:{'Synthetic Signed Webhook':{main:[[{node:'Verify Raw HMAC and Durable FAKE Ledger',type:'main',index:0}]]},'Verify Raw HMAC and Durable FAKE Ledger':{main:[[{node:'Explicit Durable Acceptance Response',type:'main',index:0}]]}},
 settings:{executionOrder:'v1',saveDataErrorExecution:'none',saveDataSuccessExecution:'none',saveManualExecutions:false,saveExecutionProgress:false},pinData:{},tags:[]};
if(require.main===module){fs.writeFileSync(path.resolve(__dirname,'../../integrations/n8n/03-local-durable-synthetic.json'),JSON.stringify(workflow,null,2));console.log('LOCAL_SYNTHETIC_WORKFLOW_GENERATED_INACTIVE');}
module.exports={workflow};
