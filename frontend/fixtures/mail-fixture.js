const accounts=[
  {messages:[
    {from:'maya@example.org',subject:'Project timeline',body:'Can you confirm the review date by today?',known:true},
    {from:'events@example.net',subject:'Workshop invitation',body:'Would you like to join our workshop?',known:false}
  ]},
  {messages:[
    {from:'alex@example.org',subject:'Weekend plans',body:'Can you confirm by today?',known:true},
    {from:'events@example.net',subject:'Local fair',body:'Meet the exhibitors.',known:false}
  ]}
];
const fields=['to','subject','reply'];
let account=accounts[0];
for(const a of accounts){a.blocked=new Set();a.draft=['','',''];a.rule=0;}
$('account').onchange=()=>{
  cancelPending();
  account.draft=fields.map(k=>$(k).value);
  account.rule=$('rule').selectedIndex;
  account=accounts[$('account').selectedIndex];
  fields.forEach((k,i)=>$(k).value=account.draft[i]);
  $('rule').selectedIndex=account.rule;
  $('receipt').textContent='';
  paint();
};
for(const key of [...fields,'rule']){
  $(key).oninput=()=>{
    cancelPending();
    if(fields.includes(key))$('receipt').textContent='';
    if(key==='post')$('postStatus').textContent='Unapproved · publishing disabled';
  };
}
function mailReview(label,details,fn){
  const owner=account;
  reviewAction('mail','Demo '+(owner===accounts[0]?'Work':'Personal')+' · '+label,$('account').value+'\n'+details,()=>{
    if(owner!==account)return false;
    fn();paint();
  });
}
function paint(){
  const list=$('messages');list.replaceChildren();
  $('undo').disabled=!account.previous;
  for(const m of account.messages){
    const card=element(list,'article','');
    const blocked=account.blocked.has(m.from);
    const urgent=/today|urgent|deadline/i.test(m.body);
    element(card,'small',(m.trash?'Trash':'Inbox')+' · '+(m.known?'Known':'Unknown')+' · '+m.from+(blocked?' · Block marker':''));
    element(card,'h2',m.subject);
    element(card,'p',m.body);
    element(card,'strong',urgent?'Time-sensitive · review today':m.known?'Suggested · read later':'Suggested · verify sender first');
    const row=element(card,'div','');row.className='row';
    function button(label,action){element(row,'button',label).onclick=action;}
    const details=m.from+'\n'+m.subject;
    if(!m.trash){
      const flag=m.important?'Clear importance':'Mark important';
      button(flag,()=>mailReview(flag,details,()=>m.important=!m.important));
      button('Needs reply · draft',()=>{
        if($('reply').value && !confirm('Replace your current draft?'))return;
        cancelPending();
        $('to').value=m.from;$('subject').value='Re: '+m.subject;
        $('reply').value='Hello,\n\nThanks for your message about '+m.subject.toLowerCase()+'. I’ll review the details and get back to you.\n\nBest,';
        $('receipt').textContent='Edit before review. Sending is disabled.';
        $('reply').focus();
        logEvent('Practice reply drafted');
      });
    }
    const move=m.trash?'Restore':'Move to trash';
    button(move,()=>mailReview(move,details,()=>{m.trash=!m.trash;account.previous=null;}));
    const mark=blocked?'Undo block marker':'Mark blocked';
    button(mark,()=>mailReview(mark,details+'\nMarker only. No mail filtering.',()=>blocked?account.blocked.delete(m.from):account.blocked.add(m.from)));
  }
}
$('apply').onclick=()=>{
  const unknown=account.messages.filter(m=>!m.known);
  const trash=!!$('rule').selectedIndex;
  mailReview('Apply sample rule',$('rule').value+'\n'+unknown.map(m=>m.from+' · '+m.subject).join('\n'),()=>{
    account.previous=unknown.map(m=>[m,m.trash]);
    unknown.forEach(m=>m.trash=trash);
  });
};
$('undo').onclick=()=>mailReview('Undo sample rule',account.previous.map(([m,v])=>m.subject+' → '+(v?'Trash':'Inbox')).join('\n'),()=>{
  account.previous.forEach(([m,v])=>m.trash=v);account.previous=null;
});
$('send').onclick=()=>{
  if(!$('to').value||!$('to').reportValidity()||!$('subject').value.trim()||!$('reply').value.trim())return $('receipt').textContent='Check recipient, subject and message.';
  mailReview('Simulate send','To '+fields.map(k=>$(k).value).join('\n'),()=>$('receipt').textContent='Simulation complete. No email was sent.');
};

