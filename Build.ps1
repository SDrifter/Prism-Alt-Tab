# Windows PowerShell 5.1, no SDK or package restore required.
param(
    [string]$Destination=(Join-Path $env:LOCALAPPDATA 'PrismAltTabLab'),
    [string]$Harness,
    [string]$Main='Prism.Program'
)
$ErrorActionPreference='Stop'
$Destination=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path -LiteralPath "$fx\csc.exe" -PathType Leaf) -or
   !(Test-Path -LiteralPath "$fx\WPF\PresentationFramework.dll" -PathType Leaf)) {
    throw 'This build requires 64-bit Windows with .NET Framework 4.8 and WPF.'
}
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object {"/r:$fx\WPF\$_.dll"}
$source=@(Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs' | Sort-Object Name | ForEach-Object {$_.FullName})
$target='winexe'
$name='PrismAltTab'
if($Harness){
    $source+=(Get-Item -LiteralPath $Harness).FullName
    $name='SwitchReview'
    $target='exe'
}
[void][IO.Directory]::CreateDirectory($Destination)
. (Join-Path $PSScriptRoot 'Icon.ps1')
$icon=Join-Path $Destination 'PrismAltTab.ico'
New-PrismIcon -Path $icon
& "$fx\csc.exe" /nologo /optimize+ /debug- /codepage:65001 "/target:$target" "/main:$Main" /platform:x64 "/win32icon:$icon" "/out:$Destination\$name.exe" $refs /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Xaml.dll $source
if($LASTEXITCODE){throw "Build failed with compiler exit code $LASTEXITCODE."}
