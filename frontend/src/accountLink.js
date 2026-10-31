export function takeAccountLink(location, history) {
 if(location.pathname!=='/account')return null;
 const fragment=location.hash,search=location.search;
 // Drop the fragment before any API call or UI rendering. Never support query tokens.
 history.replaceState(null,'','/account');
 if(search)return {invalid:true};
 const values=new URLSearchParams(fragment.replace(/^#/,''));
 if([...values.keys()].length!==2||values.getAll('action').length!==1||values.getAll('token').length!==1)return {invalid:true};
 const action=values.get('action'),token=values.get('token');
 if(!['verify-email','reset-password'].includes(action)||!/^[0-9a-f]{32}\.[A-Za-z0-9_-]{43}$/.test(token)||/^0{32}\./.test(token))return {invalid:true};
 return {action,token};
}
