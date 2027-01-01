# Offline renderer regression check. No Desk server or real browser profile.
$ErrorActionPreference='Stop'
$edge=Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'
if(!(Test-Path -LiteralPath $edge)){throw 'Microsoft Edge unavailable'}
$root=Join-Path $PWD ('desk-render-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
$sourceRoot=Split-Path $PSScriptRoot -Parent
function Read-DeskSource($name){Get-Content -LiteralPath (Join-Path $sourceRoot $name) -Encoding UTF8 -Raw}
$html=(Read-DeskSource 'index.html').Replace('<link rel="stylesheet" href="/style.css">','<style>'+(Read-DeskSource 'style.css')+'</style>').Replace('<script defer src="/app.js"></script>','')
$mock=@'
window.addEventListener('error',e=>parent.record(innerWidth,innerHeight,[e.message+' '+e.lineno]));
let fixtureEvents=[];
window.fetch=async(url,o)=>{
 const p=JSON.parse(o.body);
 if(url!=='/api')throw Error();
 if(p.mode==='status')return {ok:true,json:async()=>({names:[]})};
 if(p.mode==='calendar'){
   if(p.action==='important'){
     if(p.text.includes('tomorrow'))return {ok:true,json:async()=>({question:'Nothing saved'})};
     fixtureEvents=[{title:'SYNTHETIC',time:'2030-05-20T14:30',important:true,id:'1'}];
   }
   if(p.action==='remove')fixtureEvents=[];
   return {ok:true,json:async()=>({events:fixtureEvents,audit:true,title:'SYNTHETIC',time:'2030-05-20T14:30'})};
 }
 return {ok:true,json:async()=>({text:p.mode==='news'?'Demo\nhttps://example.org/demo':'SYNTHETIC note.'})};
};
'@
$test=@'
(async()=>{
 const failures=[];
 function check(ok,name){if(!ok)failures.push(name);}
 function fit(name){
   check(document.documentElement.scrollWidth<=innerWidth,name+' document');
   for(const e of document.querySelectorAll('nav,main,header,section:not([hidden]),article,.box,.bubble,.row,button,summary,select')){
     if(!e.getClientRects().length)continue;
     const b=e.getBoundingClientRect();
     check(b.left>=-1&&b.right<=innerWidth+1,name+' clipped '+(e.id||e.tagName));
     if(e.clientWidth && e.tagName!=='SELECT')check(e.scrollWidth<=e.clientWidth+1,name+' overflow '+(e.id||e.className||e.tagName));
     if(innerWidth<=760 && e.matches('button,select,summary'))check(b.height>=44,name+' touch '+(e.id||e.tagName));
   }
 }
 try{
  await initialPlans;
  check(!$('file').getClientRects().length,'hidden file picker');
  check(document.querySelectorAll('nav .icon[aria-hidden=true]').length===5,'local navigation icons');
  for(const id of ['chat','mail','news','profile','calendar','activity']){page(id);fit(id);}
  page('chat');
  $('prompt').focus();
  check(parseFloat(getComputedStyle($('prompt')).fontSize)>=16,'input size');
  const files=new DataTransfer();
  files.items.add(new File(['SYNTHETIC note.'],'x'.repeat(130)+'.txt'));
  $('file').files=files.files;await $('file').onchange();
  check(document.activeElement===$('filename'),'file focus');
  $('filename').click();fit('preview');
  $('include').checked=true;$('remove').click();
  check(!$('include').checked&&document.activeElement===$('attach'),'clear file');
  page('news');$('post').value='DRAFT'.repeat(400);
  $('postReview').focus();$('postReview').click();
  const card=$('thread').lastElementChild;
  check(document.activeElement===card,'review focus');
  check(card.getBoundingClientRect().top>=-1 && card.getBoundingClientRect().top<innerHeight,'review start visible');
  fit('review');
  card.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}));
  check(document.activeElement===$('postReview')&&!$('news').hidden,'cancel focus');
  $('post').value='';
  await runAudit();
  check($('thread').textContent.includes('23 passed'),$('thread').textContent.slice(-140));
 } catch(e){failures.push(e.name+' '+e.message);}
 parent.record(innerWidth,innerHeight,failures);
})();
'@
$audit=(Read-DeskSource 'audit.js').Replace('(async function auditUI(){','async function runAudit(){').Replace('})();','}')
$html=$html.Replace('</body>',"<script>$mock`n$(Read-DeskSource 'app.js')`n$audit`n$test</script></body>")
$payload=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($html))
$wrapper=@'
<!doctype html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; frame-src 'self' about:; img-src blob:; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
<body><pre id="report"></pre><script>
const sizes=[[320,568],[360,640],[390,844],[430,932],[390,360],[844,390],[1366,768]];
function record(w,h,errors){document.getElementById('report').textContent+=w+'x'+h+' '+(errors.length?'FAIL '+errors.join('; '):'PASS')+'\n';}
const html=new TextDecoder().decode(Uint8Array.from(atob('PAYLOAD'),c=>c.charCodeAt(0)));
for(const [w,h] of sizes){
 const f=document.createElement('iframe');f.width=w;f.height=h;f.srcdoc=html;f.onload=()=>{if(!f.contentDocument?.getElementById('chat'))record(w,h,['missing page']);};document.body.append(f);
}
</script>
'@
$file=Join-Path $root 'test.html'
Set-Content -LiteralPath $file -Value $wrapper.Replace('PAYLOAD',$payload) -Encoding UTF8
$profileDir=Join-Path $root 'isolated'
$url=([uri]$file).AbsoluteUri
$psi=New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName=$edge
$psi.Arguments='--headless=new "--user-data-dir='+$profileDir+'" --no-first-run --no-default-browser-check --disable-background-networking --disable-sync --disable-extensions --disable-component-update --disable-gpu "--host-resolver-rules=MAP * ~NOTFOUND" --virtual-time-budget=10000 --dump-dom "'+$url+'"'
$psi.UseShellExecute=$false
$psi.CreateNoWindow=$true
$psi.RedirectStandardOutput=$true
$psi.RedirectStandardError=$true
$process=[Diagnostics.Process]::Start($psi)
$out=$process.StandardOutput.ReadToEndAsync()
$err=$process.StandardError.ReadToEndAsync()
if(!$process.WaitForExit(30000)){throw 'Edge did not exit'}
$dump=$out.Result
if(!$dump){Write-Output ($err.Result.Substring(0,[Math]::Min(500,$err.Result.Length)))}
Start-Sleep -Milliseconds 600
$report=[regex]::Match($dump,'(?s)<pre id="report">(.*?)</pre>').Groups[1].Value
Write-Output $report
if(!$report){Write-Output "exit $($process.ExitCode) size $($dump.Length) uri $url";Write-Output $dump.Substring(0,[Math]::Min(600,$dump.Length))}
if([IO.Path]::GetDirectoryName($root) -eq $PWD.Path -and [IO.Path]::GetFileName($root) -match '^desk-render-[a-f0-9]{32}$'){
 Remove-Item -LiteralPath $root -Recurse -Force
}
if(([regex]::Matches($report,'PASS')).Count -ne 7){throw 'Incomplete or failed viewport checks'}

