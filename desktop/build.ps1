param([string]$OutputPath = (Join-Path $PSScriptRoot '../BLPC.exe'))

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$output = [System.IO.Path]::GetFullPath($OutputPath)
$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -Recurse -File |
    Where-Object { $_.DirectoryName -ne (Join-Path $PSScriptRoot 'Scripting/TypedApi') } |
    ForEach-Object FullName)
$references = '/reference:System.Windows.Forms.dll,System.Drawing.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Web.Extensions.dll'
$icon = Join-Path $PSScriptRoot 'Launcher/BLPC.ico'
$worker = Join-Path $PSScriptRoot 'Scripting/runtime.js'
$typedApi = Join-Path $PSScriptRoot 'Scripting/TypedApi/VanillaGraphics.cs'
& $compiler /nologo /warnaserror+ /codepage:65001 /target:winexe /platform:x86 /optimize+ $references "/resource:$worker,BLPC.runtime.js" "/resource:$typedApi,BLPC.VanillaGraphics.cs" "/win32icon:$icon" "/out:$output" @sources
if ($LASTEXITCODE -ne 0) {
    throw "BLPC build failed with exit code $LASTEXITCODE."
}

# Match Terraria.exe's IMAGE_FILE_LARGE_ADDRESS_AWARE flag for the x86 host.
$image = [System.IO.File]::Open($output, 'Open', 'ReadWrite')
try {
    $reader = [System.IO.BinaryReader]::new($image)
    $writer = [System.IO.BinaryWriter]::new($image)
    $image.Position = 0x3c
    $peOffset = $reader.ReadInt32()
    $image.Position = $peOffset
    if ($reader.ReadUInt32() -ne 0x00004550 -or $reader.ReadUInt16() -ne 0x014c) {
        throw 'Expected an x86 PE executable.'
    }
    $image.Position = $peOffset + 22
    $characteristics = $reader.ReadUInt16()
    $image.Position = $peOffset + 22
    $writer.Write([uint16]($characteristics -bor 0x20))
}
finally {
    $image.Dispose()
}
