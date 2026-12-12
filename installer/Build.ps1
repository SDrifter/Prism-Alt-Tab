# Compile the per-user setup from the same binary as the portable release.
[CmdletBinding()]
param(
    [string]$Payload = (Join-Path $env:LOCALAPPDATA 'PrismAltTabLab'),
    [string]$Destination = (Join-Path $env:LOCALAPPDATA 'PrismAltTabLab\release'),
    [ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}(\.\d{1,5})?$')]
    [string]$AppVersion = '1.0.0'
)
$ErrorActionPreference = 'Stop'
foreach ($part in $AppVersion.Split('.')) {
    if ([int]$part -gt 65535) { throw 'Each Windows version component must fit in 16 bits.' }
}

$compiler = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    (Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
if (!$compiler) { throw 'Install Inno Setup 6.3 or newer to build the Windows installer.' }

$Payload = (Resolve-Path -LiteralPath $Payload).ProviderPath
$exe = Join-Path $Payload 'PrismAltTab.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf) -or
    [Reflection.AssemblyName]::GetAssemblyName($exe).Name -ne 'PrismAltTab') {
    throw 'Run the project Build.ps1 first or specify -Payload with the folder containing PrismAltTab.exe.'
}
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
[void][IO.Directory]::CreateDirectory($Destination)
$arguments = @('/Q', "/O$Destination", "/DPayload=$Payload", "/DAppVersion=$AppVersion")
$icon = Join-Path $Payload 'PrismAltTab.ico'
if (Test-Path -LiteralPath $icon -PathType Leaf) { $arguments += "/DAppIcon=$icon" }
& $compiler @arguments (Join-Path $PSScriptRoot 'PrismAltTab.iss')
if ($LASTEXITCODE) { throw "Inno Setup compiler exited with code $LASTEXITCODE." }
(Get-Item -LiteralPath (Join-Path $Destination 'Prism-Alt-Tab-Setup-x64.exe')).FullName
