[CmdletBinding()]
param(
    [string]$SourceDirectory = $PSScriptRoot,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\GLM Switch'),
    [switch]$ActivateEveryday,
    [switch]$ActivateRecommended,
    [switch]$Launch
)
$ErrorActionPreference = 'Stop'
if ($ActivateEveryday -and $ActivateRecommended) { throw 'Choose one activation profile.' }
$version = '0.3.0'
$assetName = "GLM-Switch-v$version.exe"
$source = Join-Path $SourceDirectory $assetName
$checksums = Join-Path $SourceDirectory 'SHA256SUMS.txt'
if (!(Test-Path -LiteralPath $source) -or !(Test-Path -LiteralPath $checksums)) {
    throw "Download $assetName and SHA256SUMS.txt from the same GitHub release beside Install.ps1."
}
$entry = Get-Content -LiteralPath $checksums | Where-Object { $_ -match ('^[a-fA-F0-9]{64}\s+\*?' + [regex]::Escape($assetName) + '$') } | Select-Object -First 1
if (!$entry) { throw 'The release checksum entry is missing.' }
$expected = ($entry -split '\s+')[0]
if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $expected) { throw 'SHA256 mismatch. Installation stopped.' }
$destination = [IO.Path]::GetFullPath($InstallDirectory)
$programPath = Join-Path $destination 'GLM Switch.exe'
$running = Get-Process -Name 'GLM Switch' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $programPath }
foreach ($process in $running) {
    if (!$process.CloseMainWindow() -or !$process.WaitForExit(5000)) { throw 'Close GLM Switch before updating it.' }
}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
if (Test-Path -LiteralPath $programPath) { Copy-Item -LiteralPath $programPath -Destination (Join-Path $destination 'GLM Switch.previous.exe') -Force }
Copy-Item -LiteralPath $source -Destination $programPath -Force
if ((Get-FileHash -LiteralPath $programPath -Algorithm SHA256).Hash -ne $expected) { throw 'Installed file checksum mismatch.' }
$shell = New-Object -ComObject WScript.Shell
foreach ($folder in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'))) {
    $link = $shell.CreateShortcut((Join-Path $folder 'GLM Switch.lnk'))
    $link.TargetPath = $programPath
    $link.WorkingDirectory = $destination
    $link.IconLocation = "$programPath,0"
    $link.Description = 'GLM Switch by Kibertum - Claude Code model settings and usage'
    $link.Save()
}
if ($ActivateEveryday -or $ActivateRecommended) {
    $activationArgument = if ($ActivateRecommended) { '--activate-recommended' } else { '--activate-everyday' }
    $activation = Start-Process -FilePath $programPath -ArgumentList $activationArgument -WindowStyle Hidden -Wait -PassThru
    if ($activation.ExitCode -ne 0) { throw 'Installed successfully, but profile activation failed. Open the app to inspect settings.' }
}
Write-Output "Installed GLM Switch $version at $programPath"
if ($Launch) { Start-Process -FilePath $programPath -WorkingDirectory $destination }
