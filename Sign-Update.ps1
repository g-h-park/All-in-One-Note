# Run locally after packaging. The encrypted private key belongs outside the repository.
param(
 [Parameter(Mandatory=$true)][string]$KeyPath,
 [Parameter(Mandatory=$true)][string]$Notes
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ($Notes.Length -gt 800 -or $Notes -match '\p{Cc}') {throw 'Use one line of release notes, max 800 characters.'}
$zip=Join-Path $PSScriptRoot 'dist\All-in-One-Note-Windows.zip'
$exe=Join-Path $PSScriptRoot 'bin\AllInOneNote.exe'
$version=[Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
$image=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    $stream=$archive.GetEntry('AllInOneNote.exe').Open()
    try {if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $image){throw 'Stale ZIP'}}finally{$stream.Dispose()}
}finally{$archive.Dispose()}
$payload=@('all-in-one-note/windows/v1',$version,(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash,$image,$Notes) -join [char]10
$rsa=[Security.Cryptography.RSA]::Create()
try{
    $key=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $KeyPath).Path),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    try {$rsa.FromXmlString([Text.Encoding]::UTF8.GetString($key))}finally{[Array]::Clear($key,0,$key.Length)}
    if ($rsa.ToXmlString($false) -cne [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'UpdateKey.xml')).Trim()){throw 'Key mismatch'}
    $signature=$rsa.SignData([Text.Encoding]::UTF8.GetBytes($payload),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $json=[ordered]@{payload=$payload;signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'updates.json'),$json,[Text.UTF8Encoding]::new($false))
}finally{$rsa.Dispose()}
