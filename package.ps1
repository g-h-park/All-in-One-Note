# Run after build.cmd test. Only explicit files enter the distribution.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dest = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
function Write-AllInOneNoteBundle([string] $filename, [hashtable] $files) {
    $target = Join-Path $dest $filename
    $file = [System.IO.File]::Open($target, [System.IO.FileMode]::Create)
    try {
        $zip = [System.IO.Compression.ZipArchive]::new($file, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in $files.Keys) {
                $source = Join-Path $PSScriptRoot $files[$name]
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $source, $name) | Out-Null
            }
        } finally { $zip.Dispose() }
    } finally { $file.Dispose() }
}
Write-AllInOneNoteBundle 'All-in-One-Note-ChatGPT.zip' @{
    'plugin.json'='plugin.json'
    'mcp.json'='mcp.json'
    'server/AllInOneNote.exe'='bin/AllInOneNote.exe'
}
Write-AllInOneNoteBundle 'All-in-One-Note-Claude.mcpb' @{
    'manifest.json'='manifest.json'
    'server/AllInOneNote.exe'='bin/AllInOneNote.exe'
}
Write-AllInOneNoteBundle 'All-in-One-Note-Windows.zip' @{
    'AllInOneNote.exe'='bin/AllInOneNote.exe'
    'README.md'='README.md'
    'README.ko.md'='README.ko.md'
    'reader.png'='reader.png'
    'design.png'='design.png'
    'AI/All-in-One-Note-ChatGPT.zip'='dist/All-in-One-Note-ChatGPT.zip'
    'AI/All-in-One-Note-Claude.mcpb'='dist/All-in-One-Note-Claude.mcpb'
}
Get-FileHash -LiteralPath (Join-Path $dest 'All-in-One-Note-Windows.zip') -Algorithm SHA256
