// Appended only by Desk.exe audit. Synthetic data, no speech recognition.
(async function auditUI(){
  const results=[];
  function check(ok,name){
    if(!ok)throw Error(name);
    results.push(name);
  }
  const click=id=>$(id).click();
  const buttons=()=>$('messages').querySelector('article').querySelectorAll('button');
  const decide=(n=0)=>$('thread').lastElementChild.querySelectorAll('button')[n].click();
  const input=(id,value)=>{$(id).value=value;$(id).dispatchEvent(new Event('input'));};
  const switchTo=i=>{$('account').selectedIndex=i;$('account').onchange();};
  try{
    await initialPlans;
    input('prompt','profile');click('ask');check(!$('profile').hidden,'profile routing');
    click('compose');input('topic','SYNTHETIC');click('generate');click('postReview');
    check(!$('chat').hidden,'post in chat');decide();
    check($('postStatus').textContent.includes('Approved locally'),'post approval');
    input('post','SYNTHETIC edit');check($('postStatus').textContent.startsWith('Unapproved'),'edit revoked approval');
    const media=new DataTransfer();
    const pixel=Uint8Array.from(atob('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII='),c=>c.charCodeAt(0));
    media.items.add(new File([pixel],'pixel.png',{type:'image/png'}));
    $('media').files=media.files;await $('media').onchange();
    click('postReview');check($('thread').lastElementChild.querySelector('img'),'post image in chat');
    decide();click('detach');check($('postStatus').textContent.startsWith('Unapproved'),'image removal revoked approval');
    page('mail');buttons()[1].click();input('reply','SYNTHETIC');click('send');decide(1);
    check(!$('receipt').textContent.includes('complete'),'cancel email');
    click('send');decide();check($('receipt').textContent.includes('No email'),'simulate only');
    buttons()[2].click();switchTo(1);
    check(!$('reply').value&&!$('thread').lastElementChild.querySelector('button'),'switch expires review');
    switchTo(0);check($('reply').value==='SYNTHETIC','account isolation');
    buttons()[2].click();decide();check(account.messages[0].trash,'trash');
    buttons()[0].click();decide();check(!account.messages[0].trash,'restore');
    buttons()[3].click();decide();buttons()[3].click();decide();check(!account.blocked.size,'block undo');
    $('rule').selectedIndex=1;click('apply');decide();check(account.messages[1].trash,'unknown rule');
    click('undo');decide();check(!account.messages[1].trash,'rule undo');
    check((await important('important tomorrow')).includes('Nothing saved'),'date clarification');
    await important('important 2030-05-20 14:30 SYNTHETIC');
    await calendar('list');
    check(events[0].important&&$('plans').textContent.includes('SYNTHETIC'),'calendar list');
    page('calendar');$('plans').querySelector('button').click();
    await $('thread').lastElementChild.querySelector('button').onclick();
    check(!events.length,'review removal');
    click('pause');check(paused&&$('daily').disabled,'pause');click('pause');
    await gather();check($('links').children.length===1&&$('post').value==='SYNTHETIC edit','news preserves draft');
    const transfer=new DataTransfer();
    transfer.items.add(new File(['SYNTHETIC note.'],'test.txt'));
    $('file').files=transfer.files;await $('file').onchange();
    check(summarizePreview().includes('SYNTHETIC'),'attachment highlights');
    check(!/SYNTHETIC|@|timeline/i.test($('events').textContent),'activity privacy');
    click('clear');check(!$('events').children.length,'clear history');
  }catch(e){results.push('FAIL '+e.message);}
  finally{
    await calendar('list');
    page('chat');$('thread').replaceChildren();
    element($('thread'),'h2','Synthetic UI audit · '+(results.some(s=>s.startsWith('FAIL'))?'FAILED':results.length+' passed'));
    element($('thread'),'p',results.join(' · '));
    $('status').textContent='Audit only · mock feeds';
    $('talk').disabled=true;
  }
})();
