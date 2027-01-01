'use strict';
const pair=document.getElementById('pair'),digits=document.getElementById('digits'),result=document.getElementById('result');
pair.onclick=async()=>{
  pair.disabled=true;
  try{
    const code=String(crypto.getRandomValues(new Uint32Array(1))[0]%100000000).padStart(8,'0');
    digits.textContent=code;
    result.textContent='Enter these digits in the Alpha X console within 60 seconds. Esc cancels.';
    const response=await fetch('/api',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({mode:'pair',code})});
    if(!response.ok)throw Error();
    const check=await fetch('/',{cache:'no-store'});
    if(!check.ok||!(await check.text()).includes('name="alpha-view"'))throw Error();
    location.replace('/');
  }catch{
    result.textContent='Pairing unavailable. Check the console. If another browser is paired or the protected cookie was rejected, stop Alpha X and restart on this PC.';
  }finally{digits.textContent='';pair.disabled=false;}
};
