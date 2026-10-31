// UI guidance only. The server independently enforces these UTF-16 budgets.
export const recruitmentLimits=Object.freeze({description:20000,requirements:20,requirement:2000,total:20000,rule:1000});
export function requirementBudgetError(rows){
 if(!Array.isArray(rows)||!rows.length)return 'Cần ít nhất một tiêu chí.';
 if(rows.length>recruitmentLimits.requirements)return 'Tối đa 20 tiêu chí. Hãy review và lưu phiên bản phù hợp trước khi công khai.';
 let total=0;
 for(const row of rows){
  const category=row?.category??'',text=row?.requirement??'',value=row?.evaluationRule?.value??'';
  if(!category.trim()||category.length>100||!text.trim()||text.length>recruitmentLimits.requirement||value.length>recruitmentLimits.rule)
   return 'Nhóm cần 1–100 ký tự, tiêu chí 1–2.000 ký tự, giá trị quy tắc tối đa 1.000 ký tự.';
  total+=category.length+text.length+value.length;
 }
 return total>recruitmentLimits.total?'Tổng nội dung tiêu chí và quy tắc tối đa 20.000 ký tự.':'';
}
