param(
    [string]$TerrariaExe,
    [string]$LauncherPath = (Join-Path $PSScriptRoot '../BLPC.exe')
)

$ErrorActionPreference = 'Stop'
$checkArguments = @('--check')
if ($TerrariaExe) {
    $checkArguments += '"' + $TerrariaExe + '"'
}
$result = Start-Process -FilePath $LauncherPath -ArgumentList $checkArguments -WindowStyle Hidden -Wait -PassThru
if ($result.ExitCode -ne 0) {
    throw 'Offline Terraria file check failed. Check the path, version and XNB files.'
}
Write-Output 'Terraria file check passed.'
