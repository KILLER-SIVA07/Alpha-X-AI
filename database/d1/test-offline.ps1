$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class AlphaOfflineSql {
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    public static extern int sqlite3_open(byte[] file,out IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    public static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    public static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr callback,IntPtr context,out IntPtr error);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    public static extern void sqlite3_free(IntPtr value);
}
"@
function Encode-AlphaSql([string]$statement){[Text.Encoding]::UTF8.GetBytes($statement+[char]0)}
$database=[IntPtr]::Zero
if([AlphaOfflineSql]::sqlite3_open((Encode-AlphaSql ':memory:'),[ref]$database) -ne 0){throw 'In-memory database unavailable'}
function Check-AlphaSql([string]$statement,[bool]$expected,[string]$description){
    $errorPointer=[IntPtr]::Zero
    $result=[AlphaOfflineSql]::sqlite3_exec($database,(Encode-AlphaSql $statement),[IntPtr]::Zero,[IntPtr]::Zero,[ref]$errorPointer)
    try{
        if(($result -eq 0) -ne $expected){throw "$description returned $result"}
        "PASS $description"
    }finally{if($errorPointer -ne [IntPtr]::Zero){[AlphaOfflineSql]::sqlite3_free($errorPointer)}}
}
try{
    Check-AlphaSql (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '001-foundation.sql')) $true 'Schema applies in Windows SQLite'
    Check-AlphaSql @"
INSERT INTO owners(id,issuer,subject,enabled) VALUES ('a','test','a',1),('b','test','b',1);
INSERT INTO sessions VALUES ('a','s','test-digest',unixepoch()+60,NULL);
INSERT INTO grants VALUES ('a','g','gmail','test-mailbox',1,X'01','test-key',NULL);
INSERT INTO reviews VALUES ('a','r','s','g',1,'mail.send','payload',X'02','test-key',unixepoch()+60,NULL);
"@ $true 'Synthetic owner and grant setup'
    $prefix='INSERT INTO outbox(owner_id,review_id,session_id,grant_id,grant_version,operation,payload_digest,operation_key) VALUES '
    Check-AlphaSql ($prefix+"('b','r','s','g',1,'mail.send','payload','test')") $false 'Cross-owner approval rejected'
    Check-AlphaSql ($prefix+"('a','r','s','g',2,'mail.send','payload','test')") $false 'Grant revision mismatch rejected'
    Check-AlphaSql ($prefix+"('a','r','s','g',1,'mail.send','changed','test')") $false 'Payload mismatch rejected'
    Check-AlphaSql ($prefix+"('a','r','s','g',1,'mail.send','payload','test')") $true 'Bound review queues one operation'
    Check-AlphaSql ($prefix+"('a','r','s','g',1,'mail.send','payload','other')") $false 'Review replay rejected'
    Check-AlphaSql "INSERT INTO reviews VALUES ('a','r2','s','g',1,'mail.send','payload',X'02','test-key',unixepoch()+60,NULL); UPDATE grants SET revoked_at=unixepoch();" $true 'Synthetic revocation'
    Check-AlphaSql ($prefix+"('a','r2','s','g',1,'mail.send','payload','test2')") $false 'Revoked grant rejected'
}finally{[void][AlphaOfflineSql]::sqlite3_close($database)}
