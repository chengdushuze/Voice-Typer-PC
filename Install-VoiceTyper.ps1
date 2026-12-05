$ErrorActionPreference = "Stop"
$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$installDir = Join-Path $env:LOCALAPPDATA "Programs\VoiceTyper"
New-Item -ItemType Directory -Force -Path $installDir | Out-Null

$exeDest = Join-Path $installDir "VoiceTyper.exe"
Copy-Item (Join-Path $srcDir "VoiceTyper.exe") $exeDest -Force
$cerDest = Join-Path $installDir "ChengduShuze_CodeSigning.cer"
$cerSrc = Join-Path $srcDir "ChengduShuze_CodeSigning.cer"
if (Test-Path $cerSrc) {
    Copy-Item $cerSrc $cerDest -Force
}

$wsh = New-Object -ComObject WScript.Shell

# Start Menu shortcut (shows in Start Menu & Windows Search)
$startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Voice Typer.lnk"
$sc1 = $wsh.CreateShortcut($startMenu)
$sc1.TargetPath = $exeDest
$sc1.WorkingDirectory = $installDir
$sc1.IconLocation = "$exeDest,0"
$sc1.Description = "Voice Typer — Created by Chengdu Shuze International"
$sc1.Save()

# Desktop shortcut
$desktop = Join-Path ([Environment]::GetFolderPath("Desktop")) "Voice Typer.lnk"
$sc2 = $wsh.CreateShortcut($desktop)
$sc2.TargetPath = $exeDest
$sc2.WorkingDirectory = $installDir
$sc2.IconLocation = "$exeDest,0"
$sc2.Description = "Voice Typer — Created by Chengdu Shuze International"
$sc2.Save()

# Register in Windows Installed Apps (Current User)
$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VoiceTyper"
New-Item -Path $regPath -Force | Out-Null
Set-ItemProperty -Path $regPath -Name "DisplayName" -Value "Voice Typer"
Set-ItemProperty -Path $regPath -Name "DisplayVersion" -Value "1.0.0.0"
Set-ItemProperty -Path $regPath -Name "Publisher" -Value "Chengdu Shuze International"
Set-ItemProperty -Path $regPath -Name "URLInfoAbout" -Value "https://www.chengdushuze.com"
Set-ItemProperty -Path $regPath -Name "DisplayIcon" -Value "$exeDest,0"
Set-ItemProperty -Path $regPath -Name "InstallLocation" -Value $installDir
Set-ItemProperty -Path $regPath -Name "UninstallString" -Value "powershell -NoProfile -Command `"Remove-Item -Recurse -Force '$installDir'; Remove-Item -Force '$startMenu','$desktop' -ErrorAction SilentlyContinue; Remove-Item -Path '$regPath' -Force`""
Set-ItemProperty -Path $regPath -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $regPath -Name "NoRepair" -Value 1 -Type DWord

Write-Output "Installed Voice Typer to $installDir"
Write-Output "Start Menu: $startMenu"
Write-Output "Desktop: $desktop"

if (Test-Path $cerDest) {
    Add-Type -AssemblyName System.Windows.Forms
    $ans = [System.Windows.Forms.MessageBox]::Show(
        "Voice Typer is installed.`n`nWould you like to open ChengduShuze_CodeSigning.cer in Windows Certificate Viewer to review and optionally trust the custom publisher certificate?",
        "Voice Typer Setup — Certificate Consent",
        [System.Windows.Forms.MessageBoxButtons]::YesNo,
        [System.Windows.Forms.MessageBoxIcon]::Question
    )
    if ($ans -eq [System.Windows.Forms.DialogResult]::Yes) {
        Start-Process $cerDest
    }
}

Start-Process $exeDest
