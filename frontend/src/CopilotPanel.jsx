import React,{useEffect,useId,useRef,useState} from 'react';

const suggestions=['CV có minh chứng nào đáp ứng các tiêu chí của JD?','Những điểm nào trong CV cần xác minh thêm?','Gợi ý câu hỏi phỏng vấn dựa trên minh chứng.'];
// Only display server-controlled fallback explanations, never rejected provider prose.
const fallbackExplanations=new Set([
 'AI đã trả lời nhưng trích dẫn chưa khớp với CV hoặc minh chứng của hồ sơ này, nên câu trả lời chưa được hiển thị. Đây là lỗi kiểm chứng câu trả lời, không phải kết luận ứng viên thiếu kỹ năng.',
 'AI chưa kèm đoạn trích từ CV hoặc minh chứng để hỗ trợ câu trả lời này. Chưa thể kết luận CV có hay không có thông tin được hỏi.'
]);
const errorMessage=error=>({400:'Câu hỏi chưa hợp lệ. Tối đa 1.000 ký tự.',401:'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.',403:'Bạn không có quyền hỏi về hồ sơ này.',404:'Không tìm thấy hồ sơ trong đợt screening bạn được phép xem.',409:'Chưa xác định được CV hoặc ngữ cảnh screening phù hợp. Hãy tải lại minh chứng; nếu vẫn lỗi, liên hệ quản trị viên.',429:'Đã đạt giới hạn hỏi AI. Hãy đợi trước khi gửi câu hỏi tiếp theo.',502:'AI chưa trả về câu trả lời hợp lệ. Chưa tự gửi lại.',503:'AI tạm thời chưa sẵn sàng hoặc đã chạm ngân sách. Chưa tự gửi lại.',504:'AI trả lời quá thời hạn. Chưa tự gửi lại.'}[error?.status]||'Chưa nhận được câu trả lời. Yêu cầu có thể đã tiêu tốn lượt gọi AI; chưa tự gửi lại.');

function parseAnswer(value,runId,candidateId,requirements){
 if(value?.runId?.toLowerCase()!==runId.toLowerCase()||value?.candidateId?.toLowerCase()!==candidateId.toLowerCase()||typeof value.answer!=='string'||value.answer.length>16000||typeof value.contextCoverage!=='string')throw Error('INVALID_COPILOT_RESPONSE');
 for(const key of ['strengths','gaps','suggestedInterviewQuestions'])if(!Array.isArray(value[key])||value[key].length>20||value[key].some(item=>typeof item!=='string'||item.length>4000))throw Error('INVALID_COPILOT_RESPONSE');
 if(!Array.isArray(value.citations)||value.citations.length>20||value.citations.some(c=>!c||typeof c.jobRequirementId!=='string'||!requirements.some(r=>r.jobRequirementId?.toLowerCase()===c.jobRequirementId.toLowerCase())||typeof c.quote!=='string'||!c.quote.trim()||c.quote.length>12000))throw Error('INVALID_COPILOT_CITATIONS');
 if(value.contextCoverage!=='Fallback'&&!value.citations.length)throw Error('INVALID_COPILOT_CITATIONS');
 return value;
}

export default function CopilotPanel({api,runId,candidateId,candidateName,requirementVersion,requirements=[]}){
 const questionId=useId();
 const [open,setOpen]=useState(false),[question,setQuestion]=useState(''),[messages,setMessages]=useState([]),[busy,setBusy]=useState(false),[error,setError]=useState('');
 const flight=useRef(null),active=useRef(true),locked=useRef(false);
 useEffect(()=>{active.current=true;return()=>{active.current=false;flight.current?.abort();};},[]);
 async function ask(event){
  event.preventDefault();const text=question.trim();if(locked.current||!text||text.length>1000||messages.length>=10)return;
  locked.current=true;setBusy(true);setError('');const controller=new AbortController();flight.current=controller;
  try{
   const response=await api.askCopilot(runId,candidateId,text,controller.signal);
   if(!active.current)return;
   const answer=parseAnswer(response,runId,candidateId,requirements);
   setMessages(old=>[...old,{question:text,...answer}]);setQuestion('');
  }catch(error){if(active.current)setError(errorMessage(error));}
  finally{if(active.current){locked.current=false;setBusy(false);}flight.current=null;}
 }
 return <section className="copilot-panel" aria-label="Hỏi AI về hồ sơ">
  <div className="copilot-heading"><div><h3>Hỏi về hồ sơ này</h3><p>{candidateName} · Tiêu chí v{requirementVersion??'—'} · Đợt {runId.slice(0,8)}</p></div><button className="outline" type="button" onClick={()=>setOpen(value=>!value)} aria-expanded={open}>{open?'Thu gọn hỏi đáp':'Mở hỏi đáp AI'}</button></div>
  {open&&<>
   <p>AI đọc CV đã chia sẻ, tiêu chí và minh chứng trong đợt này. Câu trả lời không thay đổi điểm hay quyết định tuyển dụng. Mỗi câu hỏi được xử lý độc lập.</p>
   <div className="copilot-suggestions" aria-label="Câu hỏi gợi ý">{suggestions.map(text=><button key={text} type="button" className="outline" disabled={busy||messages.length>=10} onClick={()=>setQuestion(text)}>{text}</button>)}</div>
   <div className="copilot-messages" aria-live="polite" aria-relevant="additions">{messages.map((message,index)=><article className="copilot-message" key={index}>
    <p className="copilot-question"><strong>Bạn hỏi</strong>{message.question}</p>
    {message.contextCoverage==='Fallback'?<p role="status">{fallbackExplanations.has(message.answer)?message.answer:'Câu trả lời chưa qua kiểm chứng trích dẫn nên chưa được hiển thị. Chưa thể kết luận hồ sơ thiếu thông tin được hỏi.'}</p>:<>
     <div className="copilot-answer"><strong>Trả lời từ AI</strong><p className="prewrap">{message.answer}</p></div>
     {message.contextCoverage.startsWith('Partial')&&<p className="copilot-coverage" role="status">AI chỉ đọc được một phần CV do giới hạn ngữ cảnh. Không dùng câu trả lời để kết luận thông tin không tồn tại trong toàn bộ hồ sơ.</p>}
     {message.strengths.length>0&&<div><h4>Điểm có minh chứng</h4><ul>{message.strengths.map((text,i)=><li key={i}>{text}</li>)}</ul></div>}
     {message.gaps.length>0&&<div><h4>Điểm cần xác minh</h4><ul>{message.gaps.map((text,i)=><li key={i}>{text}</li>)}</ul></div>}
     <div className="copilot-citations"><h4>Trích dẫn đã đối chiếu</h4>{message.citations.map((citation,i)=><figure key={i}><figcaption>{citation.sourceReference==='candidate-resume'?'CV đã chia sẻ · ':''}{requirements.find(r=>r.jobRequirementId.toLowerCase()===citation.jobRequirementId.toLowerCase())?.requirementText||'Tiêu chí trong đợt screening'}</figcaption><blockquote>{citation.quote}</blockquote></figure>)}</div>
     {message.suggestedInterviewQuestions.length>0&&<div><h4>Câu hỏi phỏng vấn gợi ý</h4><ul>{message.suggestedInterviewQuestions.map((text,i)=><li key={i}>{text}</li>)}</ul></div>}
    </>}
   </article>)}</div>
   {error&&<div className="alert error" role="alert">{error}</div>}
   {busy&&<p role="status">Đang đối chiếu hồ sơ để trả lời…</p>}
   <form onSubmit={ask}><label htmlFor={questionId}>Câu hỏi về hồ sơ</label><textarea id={questionId} rows={3} maxLength={1000} value={question} onChange={e=>setQuestion(e.target.value)} disabled={busy||messages.length>=10} placeholder="Ví dụ: CV có minh chứng nào về ASP.NET Core?"/><div className="copilot-form-footer"><small>{question.length}/1.000 ký tự · {messages.length}/10 câu trong lượt xem này</small><button className="primary" disabled={busy||!question.trim()||messages.length>=10}>Hỏi AI</button></div></form>
   <small>Câu hỏi gửi tới nhà cung cấp AI khi bạn bấm Hỏi AI. Hội thoại chỉ giữ trong lượt xem; đổi ứng viên hoặc đợt screening sẽ đóng nội dung này.</small>
  </>}
 </section>;
}
