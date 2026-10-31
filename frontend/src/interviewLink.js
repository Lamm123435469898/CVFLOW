const TOKEN=/^[A-Za-z0-9+/]+={0,2}$/;

export function takeInterviewLink(location,history){
 const fragment=location.hash;
 const query=new URLSearchParams(location.search);
 if(query.has('interview')){history.replaceState(null,'',location.pathname);return {invalid:true};}
 if(!fragment)return null;
 const values=new URLSearchParams(fragment.slice(1));
 if(!values.has('interview'))return null;
 history.replaceState(null,'',location.pathname+location.search);
 if(location.pathname!=='/'||location.search||[...values.keys()].length!==1||values.getAll('interview').length!==1)
  return {invalid:true};
 const token=values.get('interview');
 if(typeof token!=='string'||token.length>512||!TOKEN.test(token))return {invalid:true};
 return {token};
}
