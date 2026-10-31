import test from 'node:test';
import assert from 'node:assert/strict';
import {requirementBudgetError} from '../src/recruitmentLimits.js';
const row=(size=2)=>({category:'S',requirement:'x'.repeat(size)});
test('Twenty criteria remain usable; a twenty-first legacy criterion has explicit guidance',()=>{
 assert.equal(requirementBudgetError(Array.from({length:20},()=>row())), '');
 assert.match(requirementBudgetError(Array.from({length:21},()=>row())),/20 tiêu chí/);
});
test('Aggregate boundary includes category and rule values without silently dropping content',()=>{
 assert.equal(requirementBudgetError(Array.from({length:10},()=>row(1999))), '');
 const rows=Array.from({length:10},()=>row(1999));rows[0].evaluationRule={value:'x'};
 assert.match(requirementBudgetError(rows),/Tổng/);
});
test('Per-field boundaries and malformed rows prevent save/publication',()=>{
 assert.equal(requirementBudgetError([{category:'c'.repeat(100),requirement:'x'.repeat(2000),evaluationRule:{value:'r'.repeat(1000)}}]),'');
 for(const rows of [[],[null],[row(2001)],[{...row(),category:'c'.repeat(101)}],[{...row(),evaluationRule:{value:'r'.repeat(1001)}}]])assert.ok(requirementBudgetError(rows));
});
