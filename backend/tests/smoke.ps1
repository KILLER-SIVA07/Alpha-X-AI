$ErrorActionPreference='Stop'
$project=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$binary=Join-Path $project 'backend\bin\Desk.exe'
& $binary test
if ($LASTEXITCODE -ne 0) {throw "Tests failed"}
$p=Start-Process -FilePath $binary -ArgumentList "desktop","no-browser" -WindowStyle Hidden -PassThru
try {
 Start-Sleep -Milliseconds 650
 if($p.HasExited){throw "Server failed"}
 $base='http://localhost:8732'
 foreach($path in '/','/style.css','/app.js','/pair.js'){
  $r=Invoke-WebRequest -UseBasicParsing ($base+$path)
  Write-Output "$path $($r.StatusCode)"
 }
 $headers=@{Origin=$base}
 $body='{"mode":"status"}'
 try {Invoke-WebRequest -UseBasicParsing "$base/api" -Method Post -Headers $headers -ContentType 'application/json' -Body $body;throw 'Unpaired request accepted'} catch {if($_.Exception.Response.StatusCode.value__ -ne 403){throw}}
 Write-Output "PASS unpaired API rejected"
 try {Invoke-WebRequest -UseBasicParsing "$base/api" -Method Post -ContentType 'application/json' -Body $body;throw 'Unsafe origin'} catch {if($_.Exception.Response.StatusCode.value__ -ne 400){throw}}
 Write-Output "PASS missing origin rejected"
} finally {if(!$p.HasExited){$p.Kill()}}


