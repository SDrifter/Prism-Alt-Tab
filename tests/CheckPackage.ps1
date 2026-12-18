# Inspect both archives without installing or running the packaged application.
param([string]$Destination=(Join-Path $env:LOCALAPPDATA 'PrismAltTabLab\release'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Destination=(Resolve-Path -LiteralPath $Destination).ProviderPath
$names=@('Prism-Alt-Tab-Source.zip','Prism-Alt-Tab-Windows-x64.zip')
$sums=@(Get-Content -LiteralPath "$Destination\SHA256SUMS.txt")
$setup='Prism-Alt-Tab-Setup-x64.exe'
if(Test-Path -LiteralPath "$Destination\$setup"){
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath "$Destination\$setup").Hash.ToLowerInvariant()
    if(($hash+'  '+$setup) -cnotin $sums){throw 'Setup checksum mismatch.'}
    $sums=@($sums | Where-Object {$_ -cne ($hash+'  '+$setup)})
}
if($sums.Count -ne $names.Count){throw 'Unexpected number of archive checksums.'}
$shared=@('Quick Start.txt','LICENSE','NOTICE')
$common=@{}
foreach($name in $names){
    $path=Join-Path $Destination $name
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
    if(($hash+'  '+$name) -cnotin $sums){throw "Checksum mismatch in $name"}
    $source=$name -eq $names[0]
    $required=if($source){
        @('.gitignore','Program.cs','Icon.ps1','Build.ps1','Package.ps1','Install.ps1','README.md','GUIDE.md',
            'tests/CheckSwitch.cs','tests/CheckPhotoStore.cs','tests/CheckPackage.ps1','installer/Build.ps1',
            'installer/PrismAltTab.iss','assets/showcase/switching.gif','assets/showcase/customize.gif',
            'assets/showcase/trailer.webp')
    } else {@('PrismAltTab.exe')}
    $seen=@{}
    $zip=[IO.Compression.ZipFile]::OpenRead($path)
    try {
        foreach($entry in $zip.Entries){
            $key=$entry.FullName
            if($seen.ContainsKey($key)){throw "Duplicate entry $key"}
            $seen[$key]=$true
            $same=$key -cin $shared
            $code=$key -cin $required -or $key -cmatch '^([A-Za-z][A-Za-z0-9]*\.cs|\.github/workflows/test\.yml|tests/[A-Za-z][A-Za-z0-9]*\.cs|docs/(compact|custom|focus|grid|layouts|photo|strip|studio|style|themes)\.png)$'
            if(!$same -and !(($source -and $code) -or (!$source -and $key -ceq 'PrismAltTab.exe'))){
                throw "Unexpected entry $key in $name"
            }
            if($entry.Length -le 0){throw "Empty entry $key in $name"}
            $stream=$entry.Open()
            try {
                if($key -ceq 'PrismAltTab.exe'){
                    $memory=[IO.MemoryStream]::new()
                    try {
                        $stream.CopyTo($memory)
                        # Check the PE signature, AMD64 machine, and app marker without
                        # loading the assembly into the current PowerShell process.
                        $bytes=$memory.ToArray()
                        $pe=[BitConverter]::ToInt32($bytes,0x3c)
                        $marker=[Text.Encoding]::ASCII.GetString([Text.Encoding]::Unicode.GetBytes('Local\Prism.AltTab.'))
                        if([BitConverter]::ToUInt16($bytes,0) -ne 0x5a4d -or
                           [BitConverter]::ToUInt32($bytes,$pe) -ne 0x4550 -or
                           [BitConverter]::ToUInt16($bytes,$pe+4) -ne 0x8664 -or
                           ![Text.Encoding]::ASCII.GetString($bytes).Contains($marker)){
                            throw 'Windows package has an unexpected executable.'
                        }
                    } finally {$memory.Dispose()}
                } elseif($same){
                    $digest=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                    if($source){$common[$key]=$digest}
                    elseif($digest -cne $common[$key]){throw "Different copies of $key in release archives."}
                }
            } finally {$stream.Dispose()}
        }
        foreach($expected in $shared+@($required)+@($common.Keys)){
            if(!$seen.ContainsKey($expected)){throw "Missing $expected in $name"}
        }
    } finally {$zip.Dispose()}
}
Write-Host 'Release checks passed for SHA-256, archive contents, shared files and the Windows executable.'
