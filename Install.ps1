# Per-user setup. Source builds and extracted Windows packages use the same script.
param([switch]$Remove)
$ErrorActionPreference='Stop'
$folder=Join-Path $env:LOCALAPPDATA 'PrismAltTab'
$exe=Join-Path $folder 'PrismAltTab.exe'
$startup=Join-Path ([Environment]::GetFolderPath('Startup')) 'Prism Alt+Tab.lnk'
$settings=Join-Path ([Environment]::GetFolderPath('Programs')) 'Prism Alt+Tab.lnk'
$wsh=New-Object -ComObject WScript.Shell

function Test-PrismFile([string]$Path) {
    if(!(Test-Path -LiteralPath $Path)) {return $false}
    $file=Get-Item -LiteralPath $Path -Force
    if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Refusing to modify a folder or link at $Path."
    }
    return $true
}

function Confirm-PrismBinary([string]$Path) {
    # Check the assembly identity before replacing, starting or removing an existing file.
    # ASCII decoding preserves embedded NULs, regardless of the offset of the
    # compiler's UTF-16 string table. This check prevents accidental collisions.
    $marker=[Text.Encoding]::ASCII.GetString([Text.Encoding]::Unicode.GetBytes('Local\Prism.AltTab.'))
    if([Reflection.AssemblyName]::GetAssemblyName($Path).Name -ne 'PrismAltTab' -or
       ![Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($Path)).Contains($marker)) {
        throw "Unrecognized executable at $Path."
    }
}

function Stop-PrismAltTab {
    $session=[Diagnostics.Process]::GetCurrentProcess().SessionId
    $running=@(Get-Process -Name PrismAltTab -ErrorAction SilentlyContinue |
        Where-Object {$_.SessionId -eq $session -and $_.Path -eq $exe})
    if($running.Count -eq 0) {return $false}
    $signal=[Threading.EventWaitHandle]::OpenExisting('Local\Prism.AltTab.Exit')
    try {[void]$signal.Set()} finally {$signal.Dispose()}
    foreach($process in $running) {
        if(!$process.WaitForExit(5000)){throw 'Prism Alt+Tab is still closing. Try again once it exits.'}
    }
    return $true
}

function Start-PrismAltTab {
    $app=Start-Process -FilePath $exe -ArgumentList '--startup' -WorkingDirectory $folder -WindowStyle Hidden -PassThru
    if($app.WaitForExit(1500)){
        throw "Prism Alt+Tab exited during startup. Check $folder\last-error.txt and close any other copy."
    }
    return $app
}

function Install-PrismAltTab {
    if((Test-Path -LiteralPath $folder) -and ((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
        throw "Refusing to install into a redirected folder at $folder."
    }
    $hadBinary=Test-PrismFile $exe
    if($hadBinary){Confirm-PrismBinary $exe}
    $links=@($settings,$startup)
    foreach($path in $links){
        if((Test-PrismFile $path) -and $wsh.CreateShortcut($path).TargetPath -ne $exe){
            throw "Unrelated shortcut at $path."
        }
    }
    if($Remove){
        if($hadBinary){[void](Stop-PrismAltTab)}
        foreach($path in $links+@($exe)){
            if(Test-PrismFile $path){Remove-Item -LiteralPath $path}
        }
        Write-Output 'Per-user installation removed. Preferences and any previous binary backup were retained.'
        return
    }

    if(Test-PrismFile "$exe.bak"){Confirm-PrismBinary "$exe.bak"}
    # Compile in isolation before stopping the running app. Backups stay on the same
    # volume as the installed executable so the final swap can be atomic.
    [void][IO.Directory]::CreateDirectory($folder)
    $stage=Join-Path $folder ('setup-'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    $candidate=Join-Path $stage 'PrismAltTab.exe'
    $previous=Join-Path $stage 'previous.exe'
    $discard=Join-Path $stage 'discard.exe'
    $saved=@{}
    $touched=@()
    $wasRunning=$false
    $replaced=$false
    $recovering=$false
    try {
        $build=Join-Path $PSScriptRoot 'Build.ps1'
        if(Test-Path -LiteralPath $build -PathType Leaf){
            & $build -Destination $stage
        } else {
            $binary=Join-Path $PSScriptRoot 'PrismAltTab.exe'
            if(!(Test-PrismFile $binary)){throw 'Extract the complete Windows package or source package first.'}
            Copy-Item -LiteralPath $binary -Destination $candidate
        }
        Confirm-PrismBinary $candidate
        foreach($path in $links){
            if(Test-PrismFile $path){
                $saved[$path]=Join-Path $stage ($saved.Count.ToString()+'.lnk')
                Copy-Item -LiteralPath $path -Destination $saved[$path]
            }
        }
        if($hadBinary){$wasRunning=Stop-PrismAltTab}
        if($hadBinary){[IO.File]::Replace($candidate,$exe,$previous)}
        else{[IO.File]::Move($candidate,$exe)}
        $replaced=$true
        $app=Start-PrismAltTab
        foreach($path in $links){
            $link=$wsh.CreateShortcut($path)
            $link.TargetPath=$exe
            $link.Arguments=if($path -eq $startup){'--startup'}else{'--settings'}
            $link.WorkingDirectory=$folder
            $link.Description='Prism Alt+Tab - Alt+Tab themes and preferences'
            $touched+=$path
            $link.Save()
        }
        if($hadBinary){
            if(Test-PrismFile "$exe.bak"){[IO.File]::Replace($previous,"$exe.bak",$discard)}
            else{[IO.File]::Move($previous,"$exe.bak")}
        }
        Write-Output "Prism Alt+Tab is running, PID $($app.Id)."
    } catch {
        $failure=$_
        $recovering=$true
        try {
            foreach($path in $touched){
                if($saved.ContainsKey($path)){Copy-Item -LiteralPath $saved[$path] -Destination $path -Force}
                elseif(Test-PrismFile $path){Remove-Item -LiteralPath $path}
            }
            if($replaced){
                [void](Stop-PrismAltTab)
                if($hadBinary){[IO.File]::Replace($previous,$exe,$discard)}
                else{Remove-Item -LiteralPath $exe}
            }
            if($wasRunning){[void](Start-PrismAltTab)}
            $recovering=$false
        } catch {
            throw "Setup failed ($failure). Recovery needs attention at $stage. $_"
        }
        throw $failure
    } finally {
        if(!$recovering){
            foreach($file in @($candidate,$discard,"$stage\PrismAltTab.ico") + @($saved.Values)){
                if(Test-Path -LiteralPath $file -PathType Leaf){Remove-Item -LiteralPath $file}
            }
            [IO.Directory]::Delete($stage)
        }
    }
}

$installLock=[Threading.Mutex]::new($false,'Local\Prism.AltTab.Install')
try {
    try {$held=$installLock.WaitOne(0)} catch [Threading.AbandonedMutexException] {$held=$true}
    if(!$held){throw 'Another Prism Alt+Tab installation is already running.'}
    Install-PrismAltTab
} finally {
    if($held){$installLock.ReleaseMutex()}
    $installLock.Dispose()
}
